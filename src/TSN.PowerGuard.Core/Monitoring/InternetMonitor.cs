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
            _stateArgument = string.Empty;
            _activeNetworkName = string.Empty;
            _status = new InternetStatus(InternetState.None, string.Empty, _settings.InternetWatcherEnabled, _settings.InternetSwitchEnabled, string.Empty, false, null);
        }



        private const int _probeAttempts = 2;
        private const int _maximumPauseMinutes = 10080;
        private const string _noNetworkPlaceholder = "-";

        private static readonly int[] _backoffMinutes = { 1, 5, 15 };
        private static readonly TimeSpan _minimumDelay = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan _scanStartGrace = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _bssMaxAge = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan _connectPoll = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan _ethernetSettle = TimeSpan.FromSeconds(2);

        private readonly IClock _clock;
        private readonly IPinger _pinger;
        private readonly IWifiClient _wifi;
        private readonly INetworkAdapters _adapters;
        private readonly IEventLog _log;
        private readonly IMetricStateStore _metricStore;
        private readonly ConcurrentQueue<Action<TimeSpan>> _commands;
        private readonly AutoResetEvent _wake;
        private readonly List<CandidateEntry> _eligible;
        private PowerGuardSettings _settings;
        private volatile InternetStatus _status;
        private InternetState _state;
        private string _stateArgument;
        private string _activeNetworkName;
        private bool _started;
        private bool _onBackupNetwork;
        private bool _offlineLogged;
        private bool _wasPaused;
        private SwitchPhase _phase;
        private int _candidatePos;
        private int? _firstConnectedPos;
        private int? _lastConnectedPos;
        private int _backoffIndex;
        private DateTime _scanStartedUtc;
        private TimeSpan _phaseReadyAt;
        private TimeSpan _connectDeadline;
        private TimeSpan? _nextRetryAt;
        private TimeSpan? _pauseUntil;
        private MetricOverrideRecord _activeMetric;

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
        private void RestoreStartupMetric()
        {
            var leftover = _metricStore.LoadMetricOverride();
            if (leftover == null)
                return;
            if (_adapters.TryRestoreMetric(leftover))
                _log.Write(EventIds.InternetMetricRestored);
            _metricStore.SaveMetricOverride(null);
            _activeMetric = null;
        }
        private void RestoreActiveMetricIfAny()
        {
            if (_activeMetric == null)
                return;
            if (_adapters.TryRestoreMetric(_activeMetric))
                _log.Write(EventIds.InternetMetricRestored);
            _metricStore.SaveMetricOverride(null);
            _activeMetric = null;
        }
        private void ResetSwitchState()
        {
            _phase = SwitchPhase.Idle;
            _eligible.Clear();
            _candidatePos = -1;
            _firstConnectedPos = null;
            _lastConnectedPos = null;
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
            }
        }
        private void Publish(TimeSpan elapsed, DateTime now)
        {
            var pausedUntil = _pauseUntil.HasValue ? now + (_pauseUntil.Value - elapsed) : (DateTime?)null;
            _status = new InternetStatus(_state, _stateArgument, _settings.InternetWatcherEnabled, _settings.InternetSwitchEnabled, _activeNetworkName, _onBackupNetwork, pausedUntil);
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
            onBackup = false;
            var connectedWifi = wifiAdapters.FirstOrDefault(x => x.IsConnected && !string.IsNullOrEmpty(x.ConnectedProfile));
            if (_activeMetric != null)
            {
                var overriddenIndex = FindNetworkIndex(networks, NetworkTargetKind.Ethernet, _activeMetric.AdapterId);
                if (overriddenIndex >= 0)
                {
                    onBackup = overriddenIndex > 0;
                    return networks[overriddenIndex].Name;
                }
            }
            if (connectedWifi != null)
            {
                var wifiIndex = FindNetworkIndex(networks, NetworkTargetKind.Wifi, connectedWifi.ConnectedProfile);
                if (wifiIndex >= 0)
                {
                    onBackup = wifiIndex > 0;
                    return networks[wifiIndex].Name;
                }
                return connectedWifi.ConnectedProfile;
            }
            var routeAdapter = _settings.InternetProbeAddresses.Select(_adapters.FindAdapter).FirstOrDefault(x => !string.IsNullOrEmpty(x) && _adapters.IsUsable(x));
            if (!string.IsNullOrEmpty(routeAdapter))
            {
                var ethIndex = FindNetworkIndex(networks, NetworkTargetKind.Ethernet, routeAdapter);
                if (ethIndex >= 0)
                {
                    onBackup = ethIndex > 0;
                    return networks[ethIndex].Name;
                }
                var adapter = physicalAdapters.FirstOrDefault(x => string.Equals(x.AdapterId, routeAdapter, StringComparison.OrdinalIgnoreCase));
                if (adapter != null)
                    return adapter.Name;
            }
            var wired = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected);
            return wired?.Name ?? string.Empty;
        }
        private void BuildEligibleCandidates(IReadOnlyList<MonitoredNetwork> networks, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<WifiBssEntry> freshBss)
        {
            _eligible.Clear();
            var wifiRadioOn = wifiAdapters.Any(x => x.IsRadioOn);
            for (var i = 0; i < networks.Count; i++)
            {
                var net = networks[i];
                if (net.Kind == NetworkTargetKind.Ethernet)
                {
                    var nic = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && string.Equals(x.AdapterId, net.AdapterId, StringComparison.OrdinalIgnoreCase));
                    if (nic != null && nic.IsEnabled && nic.IsMediaConnected)
                        _eligible.Add(new CandidateEntry(i, net));
                }
                else if (net.Kind == NetworkTargetKind.Wifi && wifiRadioOn)
                {
                    var alreadyConnected = wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, net.WifiProfile, StringComparison.OrdinalIgnoreCase));
                    var ssid = _wifi.GetProfileSsid(net.WifiProfile);
                    var visible = freshBss != null && freshBss.Any(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Ssid, net.WifiProfile, StringComparison.OrdinalIgnoreCase));
                    if (alreadyConnected || visible)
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
                    RestoreActiveMetricIfAny();
                    if (wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, candidate.Network.WifiProfile, StringComparison.OrdinalIgnoreCase)) || _wifi.Connect(candidate.Network.WifiProfile))
                    {
                        _phase = SwitchPhase.ConnectingWifi;
                        _connectDeadline = now + TimeSpan.FromSeconds(_settings.ConnectTimeoutSeconds);
                        return _connectPoll;
                    }
                }
                else if (TryConnectEthernet(candidate.Network))
                {
                    _phase = SwitchPhase.WaitingEthernet;
                    _phaseReadyAt = now + _ethernetSettle;
                    return _ethernetSettle;
                }
            }
            return CompleteFailedSwitchRound(now);
        }
        private bool TryConnectEthernet(MonitoredNetwork network)
        {
            if (_activeMetric != null && string.Equals(_activeMetric.AdapterId, network.AdapterId, StringComparison.OrdinalIgnoreCase))
                return true;
            RestoreActiveMetricIfAny();
            if (!_adapters.TryApplyLowMetric(network.AdapterId, out var previous))
                return false;
            _activeMetric = previous;
            _metricStore.SaveMetricOverride(previous);
            return true;
        }
        private TimeSpan HandleCandidateConnected(TimeSpan now, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var candidate = _eligible[_candidatePos];
            _lastConnectedPos = _candidatePos;
            if (!_firstConnectedPos.HasValue)
                _firstConnectedPos = _candidatePos;
            if (ProbeInternet())
            {
                ResetSwitchState();
                _offlineLogged = false;
                _backoffIndex = 0;
                _nextRetryAt = null;
                _onBackupNetwork = candidate.OriginalIndex > 0;
                _activeNetworkName = candidate.Network.Name;
                _state = _onBackupNetwork ? InternetState.BackupOnline : InternetState.Online;
                _stateArgument = _activeNetworkName;
                _log.Write(EventIds.InternetSwitchedNetwork, _activeNetworkName);
                return PollInterval;
            }
            _log.Write(EventIds.InternetNetworkNoAccess, candidate.Network.Name);
            return BeginNextCandidate(now, wifiAdapters);
        }
        private TimeSpan CompleteFailedSwitchRound(TimeSpan now)
        {
            var stayName = _noNetworkPlaceholder;
            if (_firstConnectedPos.HasValue)
            {
                var best = _eligible[_firstConnectedPos.Value];
                stayName = best.Network.Name;
                if (_lastConnectedPos != _firstConnectedPos)
                {
                    if (best.Network.Kind == NetworkTargetKind.Wifi)
                    {
                        RestoreActiveMetricIfAny();
                        _wifi.Connect(best.Network.WifiProfile);
                    }
                    else
                    {
                        TryConnectEthernet(best.Network);
                    }
                }
                _onBackupNetwork = best.OriginalIndex > 0;
                _activeNetworkName = best.Network.Name;
            }
            else
            {
                RestoreActiveMetricIfAny();
                _onBackupNetwork = false;
                _activeNetworkName = string.Empty;
            }
            var waitMinutes = _backoffMinutes[Math.Min(_backoffIndex, _backoffMinutes.Length - 1)];
            if (_backoffIndex < _backoffMinutes.Length - 1)
                _backoffIndex++;
            _nextRetryAt = now + TimeSpan.FromMinutes(waitMinutes);
            ResetSwitchState();
            _state = InternetState.Offline;
            _stateArgument = string.Empty;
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
                var bssResult = _wifi.GetVisibleNetworks();
                var cutoff = _scanStartedUtc - _scanStartGrace;
                var maxAge = _clock.UtcNow - _bssMaxAge;
                var fresh = bssResult.Entries.Where(x => x.LastSeenUtc >= cutoff && x.LastSeenUtc >= maxAge).ToArray();
                BuildEligibleCandidates(networks, physicalAdapters, wifiAdapters, fresh);
                _candidatePos = -1;
                return BeginNextCandidate(now, wifiAdapters);
            }
            var current = _eligible[_candidatePos];
            if (_phase == SwitchPhase.WaitingEthernet)
            {
                if (now < _phaseReadyAt)
                {
                    _state = InternetState.Switching;
                    _stateArgument = current.Network.Name;
                    return _phaseReadyAt - now;
                }
                return HandleCandidateConnected(now, wifiAdapters);
            }
            var connected = wifiAdapters.Any(x => x.IsConnected && string.Equals(x.ConnectedProfile, current.Network.WifiProfile, StringComparison.OrdinalIgnoreCase));
            if (connected)
                return HandleCandidateConnected(now, wifiAdapters);
            if (now >= _connectDeadline)
                return BeginNextCandidate(now, wifiAdapters);
            _state = InternetState.Switching;
            _stateArgument = current.Network.Name;
            return _connectPoll;
        }
        private TimeSpan Evaluate(TimeSpan now)
        {
            if (!_settings.InternetWatcherEnabled)
            {
                ResetSwitchState();
                RestoreActiveMetricIfAny();
                _offlineLogged = false;
                _backoffIndex = 0;
                _nextRetryAt = null;
                _onBackupNetwork = false;
                _activeNetworkName = string.Empty;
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
                _state = InternetState.LocalNetworkOff;
                return PollInterval;
            }
            if (_phase != SwitchPhase.Idle)
                return ContinueSwitchPhase(now, networks, physicalAdapters, wifiAdapters);
            var activeName = DescribeActiveConnection(networks, physicalAdapters, wifiAdapters, out var onBackup);
            if (ProbeInternet())
            {
                if (_offlineLogged)
                {
                    _offlineLogged = false;
                    _log.Write(EventIds.InternetConnectionRestored, string.IsNullOrEmpty(activeName) ? _noNetworkPlaceholder : activeName);
                }
                _backoffIndex = 0;
                _nextRetryAt = null;
                _activeNetworkName = activeName;
                _onBackupNetwork = onBackup;
                _state = onBackup ? InternetState.BackupOnline : InternetState.Online;
                _stateArgument = activeName;
                return PollInterval;
            }
            _activeNetworkName = activeName;
            _onBackupNetwork = onBackup;
            if (!_offlineLogged)
            {
                _offlineLogged = true;
                _log.Write(EventIds.InternetConnectionLost);
            }
            if (!_settings.InternetSwitchEnabled || networks.Count == 0)
            {
                RestoreActiveMetricIfAny();
                _state = InternetState.Offline;
                return PollInterval;
            }
            if (_nextRetryAt.HasValue && now < _nextRetryAt.Value)
            {
                _state = InternetState.Offline;
                return _nextRetryAt.Value - now < PollInterval ? _nextRetryAt.Value - now : PollInterval;
            }
            if (networks.Any(x => x.Kind == NetworkTargetKind.Wifi) && wifiAdapters.Any(x => x.IsRadioOn))
            {
                _scanStartedUtc = _clock.UtcNow;
                if (_wifi.StartScan() == WifiScanOutcome.Started)
                {
                    _phase = SwitchPhase.Scanning;
                    _phaseReadyAt = now + _scanWait;
                    _state = InternetState.Switching;
                    return _scanWait;
                }
            }
            BuildEligibleCandidates(networks, physicalAdapters, wifiAdapters, Array.Empty<WifiBssEntry>());
            _candidatePos = -1;
            return BeginNextCandidate(now, wifiAdapters);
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
        public TimeSpan Tick()
        {
            var elapsed = _clock.Elapsed;
            if (!_started)
            {
                _started = true;
                RestoreStartupMetric();
            }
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
        /// <summary>Runs the internet watcher loop until cancellation is requested.</summary>
        /// <param name="cancellationToken">The token that stops the watcher.</param>
        public void Run(CancellationToken cancellationToken)
        {
            var handles = new[] { cancellationToken.WaitHandle, _wake };
            while (!cancellationToken.IsCancellationRequested)
                WaitHandle.WaitAny(handles, Tick());
        }
        /// <summary>Applies new settings cleanly on the next step.</summary>
        /// <param name="settings">The updated settings.</param>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public void ApplySettings(PowerGuardSettings settings)
        {
            var copy = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            Post(_ =>
            {
                _settings = copy;
                ResetSwitchState();
                _nextRetryAt = null;
                _backoffIndex = 0;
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
                ResetSwitchState();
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
            WaitingEthernet = 3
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