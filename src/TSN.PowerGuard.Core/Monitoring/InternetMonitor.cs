using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Logging;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The internet watcher: checks external IP reachability independently from mains-power detection and, when
    /// enabled by the user, switches through a priority list of Wi-Fi profiles and physical Ethernet adapters without
    /// ever returning automatically to a primary network while internet access works.
    /// </summary>
    public sealed class InternetMonitor : IDisposable
    {
        /// <summary>Initializes an internet watcher.</summary>
        /// <param name="settings">The settings. A copy is taken.</param>
        /// <param name="clock">The time source.</param>
        /// <param name="pinger">Checks external IP probe addresses.</param>
        /// <param name="wifi">The Wi-Fi adapter queries, scans and profile connections.</param>
        /// <param name="adapters">The physical network adapter queries and metric controls.</param>
        /// <param name="log">The event log.</param>
        /// <param name="metricStore">Persists temporary wired metric overrides across restarts.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public InternetMonitor(PowerGuardSettings settings, IClock clock, IPinger pinger, IWifiClient wifi, INetworkAdapters adapters, IEventLog log, IMetricStateStore metricStore)
        {
            _settings = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _pinger = pinger ?? throw new ArgumentNullException(nameof(pinger));
            _wifi = wifi ?? throw new ArgumentNullException(nameof(wifi));
            _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _metricStore = metricStore ?? throw new ArgumentNullException(nameof(metricStore));
            _commands = new ConcurrentQueue<Action<TimeSpan>>();
            _wake = new AutoResetEvent(false);
            _eligible = new List<CandidateEntry>();
            _metrics = new List<MetricOverrideRecord>();
            _metricsNotRestored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _stateArgument = string.Empty;
            _activeNetworkName = string.Empty;
            _activeNetworkId = string.Empty;
            _status = new InternetStatus(InternetState.None, string.Empty, _settings.InternetWatcherEnabled, _settings.InternetSwitchEnabled, string.Empty, false, null);
        }



        private const int _probeAttempts = 2;
        private const int _failuresBeforeLoss = 3;
        private const int _maximumPauseMinutes = 10080;
        private const string _noNetworkPlaceholder = "-";

        private static readonly int[] _backoffMinutes = { 1, 5, 15 };
        private static readonly TimeSpan _minimumDelay = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan _errorRetry = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan _recheckDelay = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan _deferredScanRetry = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan _scanStartGrace = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _bssMaxAge = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan _connectPoll = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan _routeSettle = TimeSpan.FromSeconds(2);

        private readonly IClock _clock;
        private readonly IPinger _pinger;
        private readonly IWifiClient _wifi;
        private readonly INetworkAdapters _adapters;
        private readonly IEventLog _log;
        private readonly IMetricStateStore _metricStore;
        private readonly ConcurrentQueue<Action<TimeSpan>> _commands;
        private readonly AutoResetEvent _wake;
        private readonly List<CandidateEntry> _eligible;
        /// <summary>The original priorities of the adapters whose priority is changed or could not be restored yet.</summary>
        private readonly List<MetricOverrideRecord> _metrics;
        private readonly HashSet<string> _metricsNotRestored;
        private PowerGuardSettings _settings;
        private volatile InternetStatus _status;
        private InternetState _state;
        private string _stateArgument;
        private string _activeNetworkName;
        private string _activeNetworkId;
        private bool _metricsLoaded;
        private string _lastError;
        private bool _onBackupNetwork;
        private bool _offlineLogged;
        private bool _wasPaused;
        private SwitchPhase _phase;
        private int _candidatePos;
        private int _failedProbes;
        private int? _firstConnectedPos;
        private int _backoffIndex;
        private string _originalWifiProfile;
        private string _originalName;
        private string _originalId;
        private string _originalMetricAdapterId;
        private bool _originalIsBackup;
        private DateTime _scanStartedUtc;
        private TimeSpan _phaseReadyAt;
        private TimeSpan _connectDeadline;
        private TimeSpan? _nextRetryAt;
        private TimeSpan? _pauseUntil;
        private string _preferredAdapter;
        private bool _metricsUnsaved;

        /// <summary>Occurs when <see cref="Status"/> has changed.</summary>
        public event EventHandler StatusChanged;

        private TimeSpan PollInterval => TimeSpan.FromSeconds(_settings.PollSeconds);
        /// <summary>Gets the latest snapshot of the internet watcher.</summary>
        public InternetStatus Status => _status;



        private void Post(Action<TimeSpan> command)
        {
            _commands.Enqueue(command);
            _wake.Set();
        }
        private static bool IsSameAdapter(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        private void SaveMetrics() => _metricsUnsaved = !_metricStore.TrySaveMetricOverrides(_metrics);
        /// <summary>Restores the original priority of every adapter except the preferred one. A record is kept until that succeeds, for example until an adapter that was unplugged is back, and the attempt is repeated at every step.</summary>
        private void RestoreMetrics()
        {
            var restored = 0;
            foreach (var record in _metrics.Where(x => !IsSameAdapter(x.AdapterId, _preferredAdapter)).ToArray())
                if (_adapters.TryRestoreMetric(record))
                {
                    _metrics.Remove(record);
                    _metricsNotRestored.Remove(record.AdapterId);
                    restored++;
                }
                else if (_metricsNotRestored.Add(record.AdapterId))
                    _log.Write(EventIds.InternetMetricNotRestored);
            if (restored > 0)
                _log.Write(EventIds.InternetMetricRestored);
            if (restored > 0 || _metricsUnsaved)
                SaveMetrics();
        }
        private void LoadMetrics()
        {
            if (!_metricStore.TryLoadMetricOverrides(out var records))
                return;
            _metrics.AddRange(records);
            _metricsLoaded = true;
        }
        private void ReleasePreferredAdapter()
        {
            _preferredAdapter = null;
            RestoreMetrics();
        }
        private void ResetSwitchState()
        {
            _phase = SwitchPhase.Idle;
            _eligible.Clear();
            _candidatePos = -1;
            _firstConnectedPos = null;
        }
        private void UpdatePause(TimeSpan now)
        {
            if (_pauseUntil.HasValue && now >= _pauseUntil.Value)
                _pauseUntil = null;
            if (_pauseUntil.HasValue)
            {
                _wasPaused = true;
            }
            else if (_wasPaused)
            {
                _wasPaused = false;
                ResetSwitchState();
                _nextRetryAt = null;
                _backoffIndex = 0;
                _failedProbes = 0;
            }
        }
        private void Publish(TimeSpan elapsed, DateTime now)
        {
            var pausedUntil = _pauseUntil.HasValue ? now + (_pauseUntil.Value - elapsed) : (DateTime?)null;
            _status = new InternetStatus(_state, _stateArgument, _settings.InternetWatcherEnabled, _settings.InternetSwitchEnabled, _activeNetworkName, _onBackupNetwork, pausedUntil, _activeNetworkId);
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        private bool ProbeInternet()
        {
            var probes = _settings.InternetProbeAddresses;
            if (probes.Count == 0)
                return false;
            var results = _pinger.Ping(probes, _settings.PingTimeoutMs, _probeAttempts);
            return results.Any(x => x);
        }
        private string DescribeActiveConnection(IReadOnlyList<MonitoredNetwork> networks, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, out bool onBackup)
        {
            var active = FindActiveAdapter(physicalAdapters, wifiAdapters);
            var wifi = wifiAdapters.FirstOrDefault(x => x.IsConnected && string.Equals(x.InterfaceId.ToString("B"), active, StringComparison.OrdinalIgnoreCase));
            var index = wifi == null ? FindNetworkIndex(networks, NetworkTargetKind.Ethernet, active) : FindNetworkIndex(networks, NetworkTargetKind.Wifi, wifi.ConnectedProfile);
            onBackup = index > 0;
            _activeNetworkId = index >= 0 ? networks[index].Id : string.Empty;
            if (index >= 0)
                return networks[index].Name;
            return wifi == null ? physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && string.Equals(x.AdapterId, active, StringComparison.OrdinalIgnoreCase))?.Name ?? string.Empty : string.IsNullOrEmpty(wifi.ConnectedProfile) ? wifi.ConnectedSsid : wifi.ConnectedProfile;
        }
        private void RememberOriginalConnection(IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            _originalWifiProfile = wifiAdapters.FirstOrDefault(x => x.IsConnected && !string.IsNullOrEmpty(x.ConnectedProfile))?.ConnectedProfile ?? string.Empty;
            _originalMetricAdapterId = _preferredAdapter;
            _originalName = _activeNetworkName;
            _originalId = _activeNetworkId;
            _originalIsBackup = _onBackupNetwork;
        }
        private string FindActiveAdapter(IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var route = _preferredAdapter ?? _settings.InternetProbeAddresses.Select(_adapters.FindAdapter).FirstOrDefault(x => !string.IsNullOrEmpty(x));
            if (physicalAdapters.Any(x => string.Equals(x.AdapterId, route, StringComparison.OrdinalIgnoreCase)))
                return route;
            return physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected)?.AdapterId ?? wifiAdapters.FirstOrDefault(x => x.IsConnected)?.InterfaceId.ToString("B");
        }
        private void BuildEligibleCandidates(IReadOnlyList<MonitoredNetwork> networks, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<WifiBssEntry> freshBss)
        {
            _eligible.Clear();
            var wifiRadioOn = wifiAdapters.Any(x => x.IsRadioOn);
            var activeAdapter = FindActiveAdapter(physicalAdapters, wifiAdapters);
            for (var i = 0; i < networks.Count; i++)
            {
                var net = networks[i];
                if (net.Kind == NetworkTargetKind.Ethernet)
                {
                    var nic = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && string.Equals(x.AdapterId, net.AdapterId, StringComparison.OrdinalIgnoreCase));
                    if (nic != null && nic.IsEnabled && nic.IsMediaConnected && !string.Equals(nic.AdapterId, activeAdapter, StringComparison.OrdinalIgnoreCase))
                        _eligible.Add(new CandidateEntry(i, net));
                }
                else if (net.Kind == NetworkTargetKind.Wifi && wifiRadioOn)
                {
                    var connected = wifiAdapters.FirstOrDefault(x => x.IsConnected && string.Equals(x.ConnectedProfile, net.WifiProfile, StringComparison.OrdinalIgnoreCase));
                    if (connected != null && string.Equals(connected.InterfaceId.ToString("B"), activeAdapter, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var ssid = _wifi.GetProfileSsid(net.WifiProfile);
                    if (connected != null || freshBss == null || freshBss.Any(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Ssid, net.WifiProfile, StringComparison.OrdinalIgnoreCase)))
                        _eligible.Add(new CandidateEntry(i, net));
                }
            }
        }
        private TimeSpan BeginNextCandidate(TimeSpan now, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            while (++_candidatePos < _eligible.Count)
            {
                var candidate = _eligible[_candidatePos];
                _state = InternetState.Switching;
                _stateArgument = candidate.Network.Name;
                _log.Write(EventIds.InternetSwitchingNetwork, candidate.Network.Name);
                if (candidate.Network.Kind == NetworkTargetKind.Wifi)
                {
                    ReleasePreferredAdapter();
                    if (wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, candidate.Network.WifiProfile, StringComparison.OrdinalIgnoreCase)) || _wifi.Connect(candidate.Network.WifiProfile))
                    {
                        _phase = SwitchPhase.ConnectingWifi;
                        _connectDeadline = now + TimeSpan.FromSeconds(_settings.ConnectTimeoutSeconds);
                        return _connectPoll;
                    }
                }
                else if (TryPreferAdapter(candidate.Network.AdapterId))
                {
                    _phase = SwitchPhase.WaitingRoute;
                    _phaseReadyAt = now + _routeSettle;
                    return _routeSettle;
                }
            }
            return CompleteFailedSwitchRound(now, wifiAdapters);
        }
        /// <summary>Gives an adapter the highest priority. Its original priority is written to the disk first, so that it can be restored even if the service stops at once.</summary>
        private bool TryPreferAdapter(string adapterId)
        {
            if (IsSameAdapter(_preferredAdapter, adapterId))
                return true;
            _preferredAdapter = null;
            if (!_metricsLoaded)
                return false;
            var isKnown = _metrics.Any(x => IsSameAdapter(x.AdapterId, adapterId));
            if (!isKnown)
            {
                if (!_adapters.TryReadMetric(adapterId, out var record))
                    return false;
                _metrics.Add(record);
                SaveMetrics();
            }
            if (!_metricsUnsaved && _adapters.TryApplyLowMetric(adapterId))
            {
                _preferredAdapter = adapterId;
                RestoreMetrics();
                return true;
            }
            if (!isKnown)
            {
                _metrics.RemoveAll(x => IsSameAdapter(x.AdapterId, adapterId));
                SaveMetrics();
            }
            RestoreMetrics();
            return false;
        }
        private TimeSpan HandleCandidateConnected(TimeSpan now, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var candidate = _eligible[_candidatePos];
            if (!_firstConnectedPos.HasValue)
                _firstConnectedPos = _candidatePos;
            if (ProbeInternet())
            {
                ResetSwitchState();
                _offlineLogged = false;
                _failedProbes = 0;
                _backoffIndex = 0;
                _nextRetryAt = null;
                _onBackupNetwork = candidate.OriginalIndex > 0;
                _activeNetworkName = candidate.Network.Name;
                _activeNetworkId = candidate.Network.Id;
                _state = _onBackupNetwork ? InternetState.BackupOnline : InternetState.Online;
                _stateArgument = _activeNetworkName;
                _log.Write(EventIds.InternetSwitchedNetwork, _activeNetworkName);
                return PollInterval;
            }
            _log.Write(EventIds.InternetNetworkNoAccess, candidate.Network.Name);
            return BeginNextCandidate(now, wifiAdapters);
        }
        private void ReturnToOriginalConnection(IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            if (_originalMetricAdapterId == null || !TryPreferAdapter(_originalMetricAdapterId))
                ReleasePreferredAdapter();
            if (_originalWifiProfile.Length > 0 && !wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, _originalWifiProfile, StringComparison.OrdinalIgnoreCase)))
                _wifi.Connect(_originalWifiProfile);
            _onBackupNetwork = _originalIsBackup;
            _activeNetworkName = _originalName;
            _activeNetworkId = _originalId;
        }
        /// <summary>Ends a switch that a request interrupts and returns to the connection from which it started, because the network being tried is not verified.</summary>
        /// <returns><see langword="true"/> if the previous connection is being established again; otherwise <see langword="false"/>.</returns>
        private bool AbandonSwitch()
        {
            var isChanged = _phase == SwitchPhase.ConnectingWifi || _phase == SwitchPhase.WaitingRoute;
            ResetSwitchState();
            if (!isChanged)
                return false;
            var isReturned = false;
            try
            {
                if (string.IsNullOrEmpty(_originalName))
                    ReleasePreferredAdapter();
                else
                    ReturnToOriginalConnection(_wifi.GetAdapters());
                isReturned = true;
            }
            finally
            {
                if (!isReturned)
                    _preferredAdapter = null;
            }
            return true;
        }
        private TimeSpan CompleteFailedSwitchRound(TimeSpan now, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var stayName = string.Empty;
            if (!string.IsNullOrEmpty(_originalName))
            {
                stayName = _originalName;
                ReturnToOriginalConnection(wifiAdapters);
            }
            else if (_firstConnectedPos.HasValue)
            {
                var best = _eligible[_firstConnectedPos.Value];
                stayName = best.Network.Name;
                if (best.Network.Kind == NetworkTargetKind.Ethernet)
                    TryPreferAdapter(best.Network.AdapterId);
                else
                {
                    ReleasePreferredAdapter();
                    if (!wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, best.Network.WifiProfile, StringComparison.OrdinalIgnoreCase)))
                        _wifi.Connect(best.Network.WifiProfile);
                }
                _onBackupNetwork = best.OriginalIndex > 0;
                _activeNetworkName = best.Network.Name;
                _activeNetworkId = best.Network.Id;
            }
            else
            {
                ReleasePreferredAdapter();
                _onBackupNetwork = false;
                _activeNetworkName = string.Empty;
                _activeNetworkId = string.Empty;
            }
            var waitMinutes = _backoffMinutes[Math.Min(_backoffIndex, _backoffMinutes.Length - 1)];
            if (_backoffIndex < _backoffMinutes.Length - 1)
                _backoffIndex++;
            _nextRetryAt = now + TimeSpan.FromMinutes(waitMinutes);
            ResetSwitchState();
            _state = InternetState.Offline;
            _stateArgument = string.Empty;
            if (stayName.Length == 0)
                _log.Write(EventIds.InternetAllFailedNoNetwork, waitMinutes);
            else
                _log.Write(EventIds.InternetAllFailedBackoff, stayName, waitMinutes);
            return PollInterval;
        }
        private TimeSpan ContinueSwitchPhase(TimeSpan now, IReadOnlyList<MonitoredNetwork> networks, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            if (_phase == SwitchPhase.Scanning)
            {
                if (now < _phaseReadyAt)
                {
                    _state = InternetState.Switching;
                    _stateArgument = string.Empty;
                    return _phaseReadyAt - now;
                }
                if (ProbeInternet())
                {
                    ResetSwitchState();
                    return ReportOnline(networks, physicalAdapters, wifiAdapters);
                }
                var bssResult = _wifi.GetVisibleNetworks();
                var cutoff = _scanStartedUtc - _scanStartGrace;
                var maxAge = _clock.UtcNow - _bssMaxAge;
                var fresh = bssResult.Entries.Where(x => x.LastSeenUtc >= cutoff && x.LastSeenUtc >= maxAge).ToArray();
                BuildEligibleCandidates(networks, physicalAdapters, wifiAdapters, bssResult.AccessDenied ? null : fresh);
                _candidatePos = -1;
                return BeginNextCandidate(now, wifiAdapters);
            }
            var current = _eligible[_candidatePos];
            if (_phase == SwitchPhase.WaitingRoute)
            {
                if (now < _phaseReadyAt)
                {
                    _state = InternetState.Switching;
                    _stateArgument = current.Network.Name;
                    return _phaseReadyAt - now;
                }
                if (current.Network.Kind == NetworkTargetKind.Wifi && !HasGateway(current.Network.WifiProfile, wifiAdapters))
                {
                    if (now >= _connectDeadline)
                    {
                        _log.Write(EventIds.InternetNetworkNoAccess, current.Network.Name);
                        return BeginNextCandidate(now, wifiAdapters);
                    }
                    _state = InternetState.Switching;
                    _stateArgument = current.Network.Name;
                    return _connectPoll;
                }
                return HandleCandidateConnected(now, wifiAdapters);
            }
            var connected = wifiAdapters.FirstOrDefault(x => x.IsConnected && string.Equals(x.ConnectedProfile, current.Network.WifiProfile, StringComparison.OrdinalIgnoreCase));
            if (connected != null)
            {
                if (physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected))
                    TryPreferAdapter(connected.InterfaceId.ToString("B"));
                _phase = SwitchPhase.WaitingRoute;
                _phaseReadyAt = now + _routeSettle;
                _connectDeadline = now + TimeSpan.FromSeconds(_settings.ConnectTimeoutSeconds);
                _state = InternetState.Switching;
                _stateArgument = current.Network.Name;
                return _routeSettle;
            }
            if (now >= _connectDeadline)
                return BeginNextCandidate(now, wifiAdapters);
            _state = InternetState.Switching;
            _stateArgument = current.Network.Name;
            return _connectPoll;
        }
        /// <summary>Determines whether the adapter that uses a profile received an address and a gateway, which can take several seconds after the connection.</summary>
        private bool HasGateway(string profile, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var connected = wifiAdapters.FirstOrDefault(x => x.IsConnected && string.Equals(x.ConnectedProfile, profile, StringComparison.OrdinalIgnoreCase));
            return connected != null && !string.IsNullOrEmpty(_adapters.GetGatewayAddress(connected.InterfaceId.ToString("B")));
        }
        private TimeSpan ReportOnline(IReadOnlyList<MonitoredNetwork> networks, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            _activeNetworkName = DescribeActiveConnection(networks, physicalAdapters, wifiAdapters, out _onBackupNetwork);
            if (_offlineLogged)
            {
                _offlineLogged = false;
                _log.Write(EventIds.InternetConnectionRestored, string.IsNullOrEmpty(_activeNetworkName) ? _noNetworkPlaceholder : _activeNetworkName);
            }
            _failedProbes = 0;
            _backoffIndex = 0;
            _nextRetryAt = null;
            _state = _onBackupNetwork ? InternetState.BackupOnline : InternetState.Online;
            _stateArgument = _activeNetworkName;
            return PollInterval;
        }
        private TimeSpan Evaluate(TimeSpan now)
        {
            if (!_settings.InternetWatcherEnabled)
            {
                ResetSwitchState();
                ReleasePreferredAdapter();
                _offlineLogged = false;
                _failedProbes = 0;
                _backoffIndex = 0;
                _nextRetryAt = null;
                _onBackupNetwork = false;
                _activeNetworkName = string.Empty;
                _activeNetworkId = string.Empty;
                _state = InternetState.Disabled;
                return PollInterval;
            }
            var networks = _settings.GetMonitoredNetworks();
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var wifiAdapters = _wifi.GetAdapters();
            if (_pauseUntil.HasValue)
            {
                ResetSwitchState();
                _state = InternetState.Paused;
                return PollInterval;
            }
            if (!HasLocalNetwork(physicalAdapters, wifiAdapters))
            {
                ResetSwitchState();
                _onBackupNetwork = false;
                _activeNetworkName = string.Empty;
                _activeNetworkId = string.Empty;
                _state = InternetState.LocalNetworkOff;
                return PollInterval;
            }
            if (_phase != SwitchPhase.Idle)
                return ContinueSwitchPhase(now, networks, physicalAdapters, wifiAdapters);
            if (_preferredAdapter != null && !physicalAdapters.Any(x => x.IsMediaConnected && IsSameAdapter(x.AdapterId, _preferredAdapter)))
                ReleasePreferredAdapter();
            if (ProbeInternet())
                return ReportOnline(networks, physicalAdapters, wifiAdapters);
            _activeNetworkName = DescribeActiveConnection(networks, physicalAdapters, wifiAdapters, out _onBackupNetwork);
            if (!_offlineLogged)
            {
                if (++_failedProbes < _failuresBeforeLoss)
                {
                    _state = InternetState.Checking;
                    _stateArgument = _activeNetworkName;
                    return _recheckDelay;
                }
                _offlineLogged = true;
                _log.Write(EventIds.InternetConnectionLost);
            }
            if (!_settings.InternetSwitchEnabled || networks.Count == 0)
            {
                ReleasePreferredAdapter();
                _state = InternetState.Offline;
                return PollInterval;
            }
            if (_nextRetryAt.HasValue && now < _nextRetryAt.Value)
            {
                _state = InternetState.Offline;
                return _nextRetryAt.Value - now < PollInterval ? _nextRetryAt.Value - now : PollInterval;
            }
            RememberOriginalConnection(wifiAdapters);
            var scanOutcome = networks.Any(x => x.Kind == NetworkTargetKind.Wifi) && wifiAdapters.Any(x => x.IsRadioOn) ? StartScan() : WifiScanOutcome.None;
            if (scanOutcome == WifiScanOutcome.Started)
            {
                _phase = SwitchPhase.Scanning;
                _phaseReadyAt = now + _scanWait;
                _state = InternetState.Switching;
                return _scanWait;
            }
            if (scanOutcome == WifiScanOutcome.Deferred)
            {
                _state = InternetState.Offline;
                return _deferredScanRetry;
            }
            BuildEligibleCandidates(networks, physicalAdapters, wifiAdapters, scanOutcome == WifiScanOutcome.AccessDenied ? null : Array.Empty<WifiBssEntry>());
            _candidatePos = -1;
            return BeginNextCandidate(now, wifiAdapters);
        }
        private WifiScanOutcome StartScan()
        {
            _scanStartedUtc = _clock.UtcNow;
            return _wifi.StartScan();
        }

        private static bool HasLocalNetwork(IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters) => wifiAdapters.Any(x => x.IsRadioOn) || physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected);
        private static int FindNetworkIndex(IReadOnlyList<MonitoredNetwork> networks, NetworkTargetKind kind, string target)
        {
            for (var i = 0; i < networks.Count; i++)
            {
                var net = networks[i];
                if (net.Kind != kind)
                    continue;
                var id = kind == NetworkTargetKind.Wifi ? net.WifiProfile : net.AdapterId;
                if (string.Equals(id, target, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }
        private static PowerGuardSettings Copy(PowerGuardSettings settings) => PowerGuardSettings.FromJson(settings.ToJson());

        /// <summary>Performs one step of the internet watcher and returns the delay until the next step.</summary>
        /// <returns>The wait before the next step.</returns>
        /// <remarks>An unexpected error in a step is logged once (until a step succeeds again) and the step is repeated after a short wait.</remarks>
        public TimeSpan Tick()
        {
            try
            {
                var delay = TickCore();
                _lastError = null;
                return delay;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                var error = ex.GetType().Name + ": " + ex.Message;
                if (!string.Equals(error, _lastError, StringComparison.Ordinal))
                    _log.Write(EventIds.InternetWatcherError, error);
                _lastError = error;
                return _errorRetry;
            }
        }
        private TimeSpan TickCore()
        {
            var elapsed = _clock.Elapsed;
            if (!_metricsLoaded)
                LoadMetrics();
            RestoreMetrics();
            while (_commands.TryDequeue(out var command))
                command(elapsed);
            UpdatePause(elapsed);
            _state = InternetState.None;
            _stateArgument = string.Empty;
            var delay = Evaluate(elapsed);
            if (_pauseUntil.HasValue && _state != InternetState.Disabled)
                _state = InternetState.Paused;
            Publish(elapsed, _clock.Now);
            return delay < _minimumDelay ? _minimumDelay : delay;
        }
        /// <summary>Runs the internet watcher loop until cancellation is requested. Then the original priority of an adapter that is preferred for a backup network is restored.</summary>
        /// <param name="cancellationToken">The token that stops the watcher.</param>
        public void Run(CancellationToken cancellationToken)
        {
            var handles = new[] { cancellationToken.WaitHandle, _wake };
            while (!cancellationToken.IsCancellationRequested)
                WaitHandle.WaitAny(handles, Tick());
            try
            {
                ReleasePreferredAdapter();
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                _log.Write(EventIds.InternetWatcherError, ex.GetType().Name + ": " + ex.Message);
            }
        }
        /// <summary>Applies new settings cleanly on the next step.</summary>
        /// <param name="settings">The updated settings.</param>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public void ApplySettings(PowerGuardSettings settings)
        {
            var copy = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            Post(now =>
            {
                _settings = copy;
                _failedProbes = 0;
                _nextRetryAt = null;
                _backoffIndex = 0;
                if (AbandonSwitch())
                    _nextRetryAt = now + TimeSpan.FromSeconds(copy.ConnectTimeoutSeconds);
            });
        }
        /// <summary>Pauses internet checks and switching for a chosen duration.</summary>
        /// <param name="duration">The pause length, capped at one week.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
        public void Pause(TimeSpan duration)
        {
            if (duration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(duration));
            var limited = duration.TotalMinutes > _maximumPauseMinutes ? TimeSpan.FromMinutes(_maximumPauseMinutes) : duration;
            Post(now =>
            {
                if (!_pauseUntil.HasValue)
                    _log.Write(EventIds.InternetPaused);
                _pauseUntil = now + limited;
                _wasPaused = true;
                AbandonSwitch();
            });
        }
        /// <summary>Resumes internet checks immediately.</summary>
        public void Resume() => Post(_ => _pauseUntil = null);
        /// <inheritdoc/>
        public void Dispose() => _wake.Dispose();



        private enum SwitchPhase
        {
            Idle = 0,
            Scanning = 1,
            ConnectingWifi = 2,
            WaitingRoute = 3
        }

        private sealed class CandidateEntry
        {
            public CandidateEntry(int originalIndex, MonitoredNetwork network)
            {
                OriginalIndex = originalIndex;
                Network = network;
            }



            public int OriginalIndex { get; }
            public MonitoredNetwork Network { get; }
        }
    }
}