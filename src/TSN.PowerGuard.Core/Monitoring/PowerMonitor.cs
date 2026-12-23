using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Logging;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The power watcher: decides from network responses, fresh Wi-Fi broadcasts and directly connected cables
    /// whether mains power is on, optionally wakes closed connections when no signal is found, and warns the user and
    /// shuts the computer down during an outage.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Any positive signal from any watched device confirms mains power. Wi-Fi scanning is only performed when faster
    /// signals are absent, and a full check must complete before an outage warning can start.
    /// </para>
    /// <para>
    /// <see cref="Tick"/> performs one non-blocking step and returns the delay until the next step.
    /// </para>
    /// </remarks>
    public sealed class PowerMonitor : IDisposable
    {
        /// <summary>Initializes a power watcher.</summary>
        /// <param name="settings">The settings. A copy is taken.</param>
        /// <param name="clock">The time source.</param>
        /// <param name="pinger">Checks whether devices respond over the network.</param>
        /// <param name="wifi">The Wi-Fi adapter and scan operations.</param>
        /// <param name="adapters">The physical network adapter queries and controls.</param>
        /// <param name="log">The event log.</param>
        /// <param name="shutdown">Shuts the computer down.</param>
        /// <param name="presenter">Ensures that a warning can be seen.</param>
        /// <param name="stateStore">Persists temporarily woken adapters across restarts.</param>
        /// <param name="deviceStore">Persists what is learned about the devices.</param>
        /// <param name="sweeper">Looks for devices that changed their address.</param>
        /// <param name="uptime">The time since the computer started.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public PowerMonitor(PowerGuardSettings settings, IClock clock, IPinger pinger, IWifiClient wifi, INetworkAdapters adapters, IEventLog log, ISystemShutdown shutdown, IAlertPresenter presenter, IAdapterStateStore stateStore, ILearnedDeviceStore deviceStore, ILanSweeper sweeper, TimeSpan uptime)
        {
            _settings = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _pinger = pinger ?? throw new ArgumentNullException(nameof(pinger));
            _wifi = wifi ?? throw new ArgumentNullException(nameof(wifi));
            _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
            _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            _identities = new DeviceIdentities(deviceStore ?? throw new ArgumentNullException(nameof(deviceStore)), _settings);
            _sweeper = sweeper ?? throw new ArgumentNullException(nameof(sweeper));
            _commands = new ConcurrentQueue<Action<TimeSpan>>();
            _wake = new AutoResetEvent(false);
            _rememberedAdapters = new Dictionary<string, string>(StringComparer.Ordinal);
            _missingDevices = new HashSet<string>(StringComparer.Ordinal);
            _otherDeviceLogged = new HashSet<string>(StringComparer.Ordinal);
            _wokenAdapters = new List<WokenAdapterRecord>();
            _wakesTried = new HashSet<WokenAdapterRecord>();
            _devices = Array.Empty<DeviceStatus>();
            _stateArgument = string.Empty;
            _unassignedWifiName = string.Empty;
            _unknownNetworkName = string.Empty;
            _armFrom = _clock.Elapsed - uptime;
            _status = new MonitorStatus(_clock.Now, MonitorState.None, string.Empty, false, _settings.PowerWatcherEnabled, _settings.TestMode, string.Empty, false, false, _devices, null, null, null, AlertKind.None, null, false);
        }



        private const int _pingAttempts = 2;
        private const int _maximumPauseMinutes = 10080;
        private const int _missesBeforeSweep = 2;
        private const int _negativeChecksBeforeLog = 2;
        /// <summary>The number of times the watcher tries to close a connection it opened. Afterwards the connection is left as it is, for example because its adapter was removed.</summary>
        private const int _maximumRestoreAttempts = 30;
        private const string _nameSeparator = ", ";
        private const string _timeFormat = "HH:mm:ss";

        private static readonly TimeSpan _minimumDelay = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan _alertPoll = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan _wakeSettle = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan _scanStartGrace = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _bssMaxAge = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan _earliestForcedShutdown = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan _earliestFinalWarning = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan _shutdownGrace = TimeSpan.FromSeconds(120);
        private static readonly TimeSpan _failedShutdownRetry = TimeSpan.FromSeconds(30);
        /// <summary>The time a step may take on top of the poll interval. A longer gap between two steps means that the computer slept.</summary>
        private static readonly TimeSpan _longestStep = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan _errorRetry = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan _deferredScanRetry = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan _outagePoll = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan[] _sweepIntervals = { TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60) };

        private readonly IClock _clock;
        private readonly IPinger _pinger;
        private readonly IWifiClient _wifi;
        private readonly INetworkAdapters _adapters;
        private readonly IEventLog _log;
        private readonly ISystemShutdown _shutdown;
        private readonly IAlertPresenter _presenter;
        private readonly IAdapterStateStore _stateStore;
        private readonly ILanSweeper _sweeper;
        private readonly DeviceIdentities _identities;
        private readonly ConcurrentQueue<Action<TimeSpan>> _commands;
        private readonly AutoResetEvent _wake;
        private readonly Dictionary<string, string> _rememberedAdapters;
        private readonly HashSet<string> _missingDevices;
        private readonly HashSet<string> _otherDeviceLogged;
        private readonly List<WokenAdapterRecord> _wokenAdapters;
        private readonly HashSet<WokenAdapterRecord> _wakesTried;
        private PowerGuardSettings _settings;
        private volatile MonitorStatus _status;
        private DeviceStatus[] _devices;
        private MonitorState _state;
        private string _stateArgument;
        private string _connectedWifiProfile;
        private string _unassignedWifiName;
        private string _suggestedDeviceId;
        private string _unknownNetworkName;
        private string _connectedWifiName = string.Empty;
        private bool _disconnectedLogged;
        private string _unknownNetworkLogged;
        private string _sweptConnectionId;
        private int _missedChecks;
        private int _sweepCount;
        private int _negativeChecks;
        private bool _started;
        private bool _outageLogged;
        private bool _armed;
        private bool _networkOff;
        private bool _notConfiguredLogged;
        private bool _wasPaused;
        private bool _finalStopped;
        private bool _fullCheckCompleted;
        private bool _wifiLocationDenied;
        private bool _locationDeniedLogged;
        private bool _wifiConfirmedOnly;
        private bool _keptOpenLogged;
        private bool _wakeAttemptedInCycle;
        private bool _onOtherNetwork;
        private bool _isLinkSeen;
        private bool _isLinkConfirmed;
        private bool _isOutageMeasured;
        private bool _isNotTestable;
        private bool _isWakeFailed;
        private int _restoreAttempts;
        private bool _pauseEndsWithPower;
        private volatile bool _publishedPauseEndsWithPower;
        private bool _retryShutdown;
        private string _lastError;
        private CheckPhase _checkPhase;
        private TimeSpan _shutdownWait;
        private TimeSpan _lastStep;
        private TimeSpan _armFrom;
        private TimeSpan _phaseReadyAt;
        private DateTime _scanStartedUtc;
        private TimeSpan? _nextSweep;
        private TimeSpan? _suspectSince;
        private TimeSpan? _downSince;
        private TimeSpan? _outageOrigin;
        private TimeSpan? _lastWakeCheck;
        private TimeSpan? _pauseUntil;
        private TimeSpan? _warningDeadline;
        private TimeSpan? _shutdownRequestedAt;
        private ManualMode _manual;

        /// <summary>Occurs when <see cref="Status"/> has changed. It is raised on the thread that runs the watcher; handlers must return quickly.</summary>
        public event EventHandler StatusChanged;

        private TimeSpan PollInterval => TimeSpan.FromSeconds(_settings.PollSeconds);
        private MonitorState PendingState => _warningDeadline.HasValue ? MonitorState.Warning : _downSince.HasValue ? MonitorState.AllDown : _isNotTestable ? MonitorState.NotTestable : _armed ? MonitorState.Checking : _unknownNetworkName.Length > 0 ? MonitorState.UnknownNetwork : MonitorState.Arming;
        /// <summary>Gets the latest snapshot of the watcher.</summary>
        public MonitorStatus Status => _status;
        /// <summary>Gets whether the current pause was given for a false alarm and therefore ends as soon as a watched device confirms mains power again. Updated together with <see cref="Status"/>.</summary>
        public bool PauseEndsWhenPowerReturns => _publishedPauseEndsWithPower;



        private void Post(Action<TimeSpan> command)
        {
            _commands.Enqueue(command);
            _wake.Set();
        }
        private void ResetOutage(bool keepOrigin = false)
        {
            if (!keepOrigin)
            {
                _outageOrigin = null;
                _isOutageMeasured = false;
                _wakesTried.Clear();
            }
            _suspectSince = null;
            _downSince = null;
            _warningDeadline = null;
            _manual = null;
            _finalStopped = false;
            _fullCheckCompleted = false;
            _checkPhase = CheckPhase.Idle;
            _wakeAttemptedInCycle = false;
            _keptOpenLogged = false;
            _negativeChecks = 0;
            _outageLogged = false;
            _retryShutdown = false;
        }
        private void RestoreStartupWokenAdapters()
        {
            var pending = _stateStore.LoadWokenAdapters();
            if (pending.Count == 0)
                return;
            _wokenAdapters.AddRange(pending);
            if (_settings.RestoreWokenAdapters)
            {
                if (RestoreWokenAdaptersCore())
                    _log.Write(EventIds.AdaptersRestoredOnStartup);
            }
            else
            {
                _wokenAdapters.Clear();
                _stateStore.SaveWokenAdapters(Array.Empty<WokenAdapterRecord>());
            }
        }
        /// <summary>Closes the connections that the watcher opened. A record is kept until its connection is closed, so that it is tried again at the next confirmed check.</summary>
        private bool RestoreWokenAdaptersCore()
        {
            if (_wokenAdapters.Count == 0)
                return false;
            var wifiAdapters = _wifi.GetAdapters();
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var closed = new List<WokenAdapterRecord>();
            var changed = false;
            foreach (var record in _wokenAdapters)
                if (record.Kind == WokenTargetKind.WifiRadio && Guid.TryParse(record.AdapterId, out var interfaceId))
                {
                    var current = wifiAdapters.FirstOrDefault(x => x.InterfaceId == interfaceId);
                    if (current == null || (current.SoftwareRadioOn && !_wifi.SetSoftwareRadio(interfaceId, false)))
                        continue;
                    changed |= current.SoftwareRadioOn;
                    closed.Add(record);
                }
                else
                {
                    var current = physicalAdapters.FirstOrDefault(x => string.Equals(x.AdapterId, record.AdapterId, StringComparison.OrdinalIgnoreCase));
                    if (current == null || (current.IsEnabled && !_adapters.SetAdapterEnabled(record.AdapterId, false)))
                        continue;
                    changed |= current.IsEnabled;
                    closed.Add(record);
                }
            _keptOpenLogged = false;
            if (closed.Count < _wokenAdapters.Count && ++_restoreAttempts < _maximumRestoreAttempts)
            {
                if (closed.Count == 0)
                    return false;
                _wokenAdapters.RemoveAll(closed.Contains);
            }
            else
            {
                _restoreAttempts = 0;
                _wokenAdapters.Clear();
            }
            _stateStore.SaveWokenAdapters(_wokenAdapters);
            return changed;
        }
        private void UpdatePause(TimeSpan now)
        {
            if (_pauseUntil.HasValue && now >= _pauseUntil.Value)
                _pauseUntil = null;
            if (_pauseUntil.HasValue)
                _wasPaused = true;
            else if (_wasPaused)
            {
                _wasPaused = false;
                _pauseEndsWithPower = false;
                _outageOrigin = _outageOrigin ?? (_outageLogged ? _downSince : null);
                ResetOutage(true);
            }
        }
        private void ApplyPause(TimeSpan duration, bool endsWithPower, TimeSpan now)
        {
            var falseAlarm = _warningDeadline.HasValue || _manual != null;
            if (falseAlarm)
            {
                _log.Write(EventIds.Paused);
                _outageOrigin = _outageOrigin ?? (_outageLogged ? _downSince : null);
                ResetOutage(true);
            }
            if (_settings.RestoreWokenAdapters && _wokenAdapters.Count > 0 && RestoreWokenAdaptersCore())
                _log.Write(EventIds.AdaptersRestored);
            _pauseUntil = now + duration;
            _pauseEndsWithPower = falseAlarm || endsWithPower;
            _wasPaused = true;
        }
        private void ApplyAnswer(AlertAnswer answer, TimeSpan now)
        {
            if (answer == AlertAnswer.Manual && _warningDeadline.HasValue)
                ChooseManual(now);
            else if (answer == AlertAnswer.ShutdownNow && (_warningDeadline.HasValue || _manual != null))
            {
                _log.Write(EventIds.ShutdownRequested);
                ShutDown(now);
            }
            else if (answer == AlertAnswer.StopFinal && _manual != null && _manual.FinalShown)
            {
                _log.Write(EventIds.FinalWarningStopped);
                _finalStopped = true;
                _manual = new ManualMode(null, null, null);
            }
        }
        private void ApplySmallWindowClosed(TimeSpan now)
        {
            if (_manual == null || _manual.FinalShown || _manual.ClosedAt.HasValue)
                return;
            _manual.ClosedAt = now;
            _log.Write(EventIds.SmallWindowClosed, _settings.ManualReminderSeconds);
        }
        private void ApplyResumed(TimeSpan now)
        {
            ResetOutage();
            _shutdownRequestedAt = null;
            _armed = false;
            _armFrom = now;
            _wifiConfirmedOnly = false;
            _isLinkConfirmed = false;
            _isNotTestable = false;
            if (_settings.PowerWatcherEnabled)
                _log.Write(EventIds.SystemResumed, _settings.ArmAfterSeconds);
        }
        private void ChooseManual(TimeSpan now)
        {
            TimeSpan? forceAt = null;
            TimeSpan? finalAt = null;
            if (_settings.ForceShutdownAtUpsLimit && !_finalStopped)
            {
                var start = _outageOrigin ?? _downSince ?? now;
                forceAt = Later(start + TimeSpan.FromSeconds(_settings.UpsRuntimeSeconds - _settings.UpsLimitMarginSeconds), now + _earliestForcedShutdown);
                finalAt = Later(forceAt.Value - TimeSpan.FromSeconds(_settings.WarningSeconds), now + _earliestFinalWarning);
            }
            _warningDeadline = null;
            _manual = new ManualMode(forceAt, finalAt, now);
            _log.Write(EventIds.ManualChosen);
            if (forceAt.HasValue)
                _log.Write(EventIds.UpsLimitTime, (_clock.Now + (forceAt.Value - _clock.Elapsed)).ToString(_timeFormat, CultureInfo.InvariantCulture));
        }
        private void Present()
        {
            if (!_presenter.TryPresent(out var error))
                _log.Write(EventIds.WarningNotShown, error);
        }
        private void Publish()
        {
            var elapsed = _clock.Elapsed;
            var time = _clock.Now;
            var shutdownAt = _warningDeadline ?? _manual?.ForceAt;
            var alert = _warningDeadline.HasValue ? AlertKind.Warning : _manual == null || (_manual.ClosedAt.HasValue && !_manual.FinalShown) ? AlertKind.None : _manual.FinalShown ? AlertKind.FinalWarning : AlertKind.Manual;
            _status = new MonitorStatus(time, _state, _stateArgument, _armed, _settings.PowerWatcherEnabled, _settings.TestMode, _connectedWifiProfile, _wifiLocationDenied, _wokenAdapters.Count > 0, _devices, ToLocal(_downSince, elapsed, time), ToLocal(_pauseUntil, elapsed, time), ToLocal(shutdownAt, elapsed, time), alert, shutdownAt.HasValue ? (int?)Math.Max(0, (int)Math.Ceiling((shutdownAt.Value - elapsed).TotalSeconds)) : null, _settings.HibernateInsteadOfShutdown && _shutdown.CanHibernate);
            if (_unassignedWifiName.Length > 0 && !_downSince.HasValue && alert == AlertKind.None)
                _status = _status.WithUnassignedWifi(_unassignedWifiName, _suggestedDeviceId);
            _publishedPauseEndsWithPower = _pauseUntil.HasValue && _pauseEndsWithPower;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        /// <summary>Publishes the status without letting a failure of a receiver stop the shutdown that follows.</summary>
        private void TryPublish()
        {
            try
            {
                Publish();
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                _log.Write(EventIds.PowerWatcherError, ex.GetType().Name + ": " + ex.Message);
            }
        }
        /// <summary>Determines whether a device could be checked now. A wired connection counts while the Wi-Fi of the computer is turned off only if the devices are, or were, reached through it.</summary>
        private bool HasAnyUsablePhysicalChannel(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            if (wifiAdapters.Any(x => x.IsRadioOn))
                return true;
            var hasWifiAdapter = physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Wifi);
            foreach (var device in devices)
            {
                if (device.HasDirectCable)
                {
                    var adapter = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && string.Equals(x.AdapterId, device.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
                    if (adapter != null && adapter.IsEnabled)
                        return true;
                }
                if (device.HasPing)
                {
                    var route = _adapters.FindAdapter(device.Address);
                    if (!string.IsNullOrEmpty(route) && _adapters.IsUsable(route) && (!hasWifiAdapter || _adapters.IsAddressOnAdapterSubnet(device.Address, route)))
                        return true;
                    if (_rememberedAdapters.TryGetValue(device.Id, out var remembered) && _adapters.IsUsable(remembered))
                        return true;
                }
            }
            if (!hasWifiAdapter && physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected))
                return true;
            return physicalAdapters.Count == 0 && wifiAdapters.Count == 0 && devices.Any(x => x.HasPing && !string.IsNullOrEmpty(_adapters.FindAdapter(x.Address)));
        }
        private bool TryStartWake(IReadOnlyList<PowerDevice> devices, TimeSpan now, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            if (!_settings.WakeClosedAdapters || _wakeAttemptedInCycle)
                return false;
            if (!_suspectSince.HasValue && _lastWakeCheck.HasValue && now - _lastWakeCheck.Value < TimeSpan.FromSeconds(_settings.WakeCheckIntervalSeconds))
                return false;
            var targets = new List<WokenAdapterRecord>();
            foreach (var adapter in physicalAdapters)
                if (!adapter.IsEnabled && CanAdapterWakeDevices(adapter, devices))
                    targets.Add(new WokenAdapterRecord(adapter.AdapterId, WokenTargetKind.AdapterEnable));
            if (devices.Any(x => x.HasWifi || x.HasPing))
                foreach (var wifi in wifiAdapters)
                    if (!wifi.SoftwareRadioOn && wifi.HardwareRadioOn)
                        targets.Add(new WokenAdapterRecord(wifi.InterfaceId.ToString("D"), WokenTargetKind.WifiRadio));
            if (targets.Count == 0)
                return false;
            var added = targets.Where(x => !_wokenAdapters.Contains(x)).ToArray();
            _wokenAdapters.AddRange(added);
            _stateStore.SaveWokenAdapters(_wokenAdapters);
            var isNew = false;
            foreach (var target in targets)
                isNew |= _wakesTried.Add(target);
            if (isNew)
                _log.Write(EventIds.WakingAdapters);
            var opened = targets.Where(TryOpen).ToArray();
            var notOpened = added.Except(opened).ToArray();
            if (notOpened.Length > 0)
            {
                _wokenAdapters.RemoveAll(notOpened.Contains);
                _stateStore.SaveWokenAdapters(_wokenAdapters);
            }
            _isWakeFailed = opened.Length == 0;
            if (_isWakeFailed)
            {
                _lastWakeCheck = now;
                return false;
            }
            if (_armed && !_suspectSince.HasValue)
            {
                _suspectSince = now;
                _fullCheckCompleted = false;
            }
            _wakeAttemptedInCycle = true;
            _checkPhase = CheckPhase.WaitingWakeSettle;
            _phaseReadyAt = now + _wakeSettle;
            return true;
        }
        private bool TryOpen(WokenAdapterRecord target) => target.Kind == WokenTargetKind.AdapterEnable ? _adapters.SetAdapterEnabled(target.AdapterId, true) : Guid.TryParse(target.AdapterId, out var id) && _wifi.SetSoftwareRadio(id, true);
        private LocalConnection DescribeConnection(string adapterId, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<ArpNeighborInfo> neighbors)
        {
            var wifi = Guid.TryParse(adapterId, out var id) ? wifiAdapters.FirstOrDefault(x => x.InterfaceId == id && x.IsConnected) : null;
            var gateway = _adapters.GetGatewayAddress(adapterId);
            return new LocalConnection(adapterId, wifi?.ConnectedSsid, wifi?.ConnectedBssid, gateway, FindHardwareAddress(neighbors, adapterId, gateway));
        }
        private void CheckAddresses(IReadOnlyList<DeviceCheck> checks, IReadOnlyList<WifiAdapterState> wifiAdapters, TimeSpan now)
        {
            var neighbors = _adapters.GetLanNeighbors();
            var connections = new Dictionary<string, LocalConnection>(StringComparer.OrdinalIgnoreCase);
            LocalConnection GetConnection(string adapterId) => connections.TryGetValue(adapterId, out var connection) ? connection : connections[adapterId] = DescribeConnection(adapterId, wifiAdapters, neighbors);
            var probes = new List<AddressProbe>();
            foreach (var check in checks.Where(x => x.Signal == DeviceSignalKind.None && x.Device.HasPing))
            {
                check.Route = _adapters.FindAdapter(check.Address);
                if (!string.IsNullOrEmpty(check.Route) && _adapters.IsUsable(check.Route))
                {
                    check.IsLocal = _adapters.IsAddressOnAdapterSubnet(check.Address, check.Route);
                    probes.Add(new AddressProbe(check.Device, check.Address, check.Route, false));
                }
                probes.AddRange(_identities.FindElsewhere(check.Device, neighbors, GetConnection).Select(x => new AddressProbe(check.Device, x.IpAddress, x.AdapterId, true)));
            }
            if (probes.Count == 0)
                return;
            var results = _pinger.Ping(probes.Select(x => x.Address).ToArray(), _settings.PingTimeoutMs, _pingAttempts);
            for (var i = 0; i < probes.Count; i++)
                probes[i].Answered = results[i];
            if (probes.Any(x => x.Answered))
            {
                neighbors = _adapters.GetLanNeighbors();
                connections.Clear();
                foreach (var probe in probes.Where(x => x.Answered))
                    probe.HardwareAddress = FindHardwareAddress(neighbors, probe.AdapterId, probe.Address);
            }
            foreach (var group in probes.GroupBy(x => x.AdapterId, StringComparer.OrdinalIgnoreCase))
                ApplyAnswers(checks, GetConnection(group.Key), group.OrderBy(x => x.IsElsewhere).ToArray());
            UpdateSweep(checks, GetConnection, now);
        }
        private void ApplyAnswers(IReadOnlyList<DeviceCheck> checks, LocalConnection connection, IReadOnlyList<AddressProbe> probes)
        {
            var answers = probes.Where(x => x.Answered).ToArray();
            var isHome = _identities.IsHome(connection, _settings, answers);
            foreach (var probe in probes)
            {
                var check = checks.First(x => ReferenceEquals(x.Device, probe.Device));
                if (!isHome)
                    check.IsAway = true;
                else if (probe.IsElsewhere)
                    ApplyMove(check, probe);
                else if (!probe.Answered)
                {
                    _identities.Miss(probe.Device);
                    check.IsTested = check.IsLocal;
                    if (check.IsLocal)
                        _rememberedAdapters[probe.Device.Id] = probe.AdapterId;
                }
                else if (_identities.Accept(probe, connection, answers))
                {
                    check.Confirm(DeviceSignalKind.Ping, probe.Address);
                    _rememberedAdapters[probe.Device.Id] = probe.AdapterId;
                    _otherDeviceLogged.Remove(probe.Device.Id);
                }
                else
                {
                    check.IsTested = true;
                    check.OtherDeviceAnswers = true;
                }
            }
        }
        private void ApplyMove(DeviceCheck check, AddressProbe probe)
        {
            if (check.Signal != DeviceSignalKind.None || !probe.Answered || !_identities.IsKnown(probe.Device, probe.HardwareAddress))
                return;
            check.Confirm(DeviceSignalKind.Ping, probe.Address);
            check.OtherDeviceAnswers = false;
            _rememberedAdapters[probe.Device.Id] = probe.AdapterId;
            if (!_identities.ConfirmMove(probe, _settings))
                return;
            check.Address = probe.Address;
            _otherDeviceLogged.Remove(probe.Device.Id);
            _log.Write(EventIds.DeviceAddressUpdated, probe.Device.Name, probe.Address);
        }
        private void UpdateSweep(IReadOnlyList<DeviceCheck> checks, Func<string, LocalConnection> getConnection, TimeSpan now)
        {
            var missing = checks.Where(x => x.Signal == DeviceSignalKind.None && x.IsTested && x.IsLocal && _identities.HasLearned(x.Device)).ToArray();
            var connectionId = missing.Length == 0 ? null : getConnection(missing[0].Route).Id;
            if (connectionId == null || !string.Equals(connectionId, _sweptConnectionId, StringComparison.OrdinalIgnoreCase) || missing.Any(x => !_missingDevices.Contains(x.Device.Id)))
            {
                _missedChecks = 0;
                _sweepCount = 0;
                _nextSweep = null;
            }
            _sweptConnectionId = connectionId;
            _missingDevices.Clear();
            if (missing.Length == 0)
                return;
            _missingDevices.UnionWith(missing.Select(x => x.Device.Id));
            _missedChecks++;
            if ((_missedChecks < _missesBeforeSweep && checks.Any(x => x.Signal != DeviceSignalKind.None)) || (_nextSweep.HasValue && now < _nextSweep.Value) || !_sweeper.TryStart(missing[0].Route))
                return;
            _nextSweep = now + _sweepIntervals[Math.Min(_sweepCount, _sweepIntervals.Length - 1)];
            _sweepCount++;
        }
        private DeviceStatus[] EvaluateDevices(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<WifiBssEntry> freshBss, bool wifiScanTested)
        {
            var checks = devices.Select(x => new DeviceCheck(x, _identities.GetAddress(x))).ToArray();
            foreach (var check in checks)
                CheckCable(check, physicalAdapters);
            CheckAddresses(checks, wifiAdapters, _clock.Elapsed);
            _onOtherNetwork = checks.Any(x => x.IsAway) || (_unknownNetworkName.Length > 0 && !_identities.IsHomeNetwork(_unknownNetworkName, _settings));
            foreach (var check in checks.Where(x => x.Signal == DeviceSignalKind.None))
            {
                var device = check.Device;
                if (device.HasPing && string.IsNullOrEmpty(check.Route) && !device.HasWifi && !_onOtherNetwork && HasAnyUsablePhysicalChannel(new[] { device }, physicalAdapters, wifiAdapters))
                    check.IsTested = true;
                CheckWifi(check, wifiAdapters, freshBss, wifiScanTested);
            }
            _isLinkSeen = checks.Any(x => x.IsLinked);
            foreach (var check in checks.Where(x => x.OtherDeviceAnswers))
                if (_otherDeviceLogged.Add(check.Device.Id))
                    _log.Write(EventIds.OtherDeviceAtAddress, check.Device.Name, check.Address);
            return checks.Select(x => x.ToStatus()).ToArray();
        }
        private TimeSpan Suspend(MonitorState state)
        {
            ResetOutage();
            _devices = Array.Empty<DeviceStatus>();
            _unassignedWifiName = string.Empty;
            _isLinkConfirmed = false;
            _isNotTestable = false;
            _state = state;
            return PollInterval;
        }
        private TimeSpan ShutDown(TimeSpan now)
        {
            _warningDeadline = null;
            _manual = null;
            if (_settings.TestMode)
            {
                _log.Write(EventIds.TestModeShutdown);
                _downSince = now;
                _suspectSince = now;
                _state = MonitorState.AllDown;
                return PollInterval;
            }
            var retry = _retryShutdown;
            _shutdownRequestedAt = now;
            _shutdownWait = _shutdownGrace;
            _state = MonitorState.ShuttingDown;
            TryPublish();
            if (_settings.HibernateInsteadOfShutdown && !retry)
            {
                if (!_shutdown.CanHibernate)
                    _log.Write(EventIds.HibernationUnavailable);
                else
                {
                    _log.Write(EventIds.Hibernating);
                    if (_shutdown.TryHibernate(out var hibernateError))
                        return PollInterval;
                    _log.Write(EventIds.HibernationFailed, hibernateError);
                }
            }
            _log.Write(EventIds.ShuttingDown);
            if (!_shutdown.TryShutdown(_settings.ForceCloseApplications || retry, out var error))
            {
                _log.Write(EventIds.ShutdownFailed, error);
                _shutdownWait = _failedShutdownRetry;
            }
            return PollInterval;
        }
        private void LogOutage(int deviceCount)
        {
            if (_outageLogged)
                return;
            _outageLogged = true;
            _log.Write(EventIds.AllDevicesDown, deviceCount);
        }
        private TimeSpan ShowWarning(string eventId, TimeSpan now, params object[] values)
        {
            LogOutage(_devices.Length);
            _log.Write(eventId, values);
            _manual = null;
            _warningDeadline = now + TimeSpan.FromSeconds(_settings.WarningSeconds);
            _state = MonitorState.Warning;
            Present();
            return Earliest(_alertPoll, _warningDeadline, now);
        }
        private void ShowFinalWarningIfDue(TimeSpan now)
        {
            if (_manual == null || _manual.FinalShown || !_manual.FinalAt.HasValue || now < _manual.FinalAt.Value)
                return;
            _manual.FinalShown = true;
            _log.Write(EventIds.FinalWarningShown, (int)Math.Ceiling((_manual.ForceAt.Value - now).TotalSeconds));
            Present();
        }
        private TimeSpan UpdateManual(TimeSpan delay, TimeSpan now)
        {
            var manual = _manual;
            if (manual.ForceAt.HasValue)
            {
                if (now >= manual.ForceAt.Value)
                {
                    _log.Write(EventIds.UpsLimitReached);
                    return ShutDown(now);
                }
                ShowFinalWarningIfDue(now);
                if (manual.FinalShown)
                    return Earliest(_alertPoll, manual.ForceAt, now);
                delay = Earliest(delay, manual.FinalAt, now);
            }
            var since = manual.ClosedAt ?? manual.ChosenAt;
            if (!since.HasValue)
                return delay;
            var reminder = since.Value + TimeSpan.FromSeconds(_settings.ManualReminderSeconds);
            return now < reminder ? Earliest(delay, reminder, now) : ShowWarning(EventIds.WarningShownAgain, now);
        }
        private TimeSpan CheckOutage(TimeSpan now)
        {
            if (!_downSince.HasValue || !_fullCheckCompleted)
                return PollInterval;
            var poll = _outagePoll < PollInterval ? _outagePoll : PollInterval;
            if (_pauseUntil.HasValue)
                return poll;
            if (_manual != null)
                return UpdateManual(poll, now);
            var threshold = _downSince.Value + TimeSpan.FromSeconds(_settings.OutageSeconds);
            return now < threshold ? Earliest(poll, threshold, now) : ShowWarning(EventIds.WarningShown, now, _settings.OutageSeconds);
        }
        private TimeSpan EvaluatePowerOn(DeviceStatus[] results, TimeSpan now)
        {
            var up = results.Where(x => x.IsUp).ToArray();
            var upNames = string.Join(_nameSeparator, up.Select(x => x.Name));
            if (_pauseUntil.HasValue && _pauseEndsWithPower)
            {
                _pauseUntil = null;
                _pauseEndsWithPower = false;
                _log.Write(EventIds.PauseEndedByPower, upNames);
            }
            if (_warningDeadline.HasValue)
                _log.Write(EventIds.RecoveredDuringWarning, upNames);
            else if (_outageOrigin.HasValue || (_downSince.HasValue && _outageLogged))
                _log.Write(EventIds.OutageEnded, upNames, (int)(now - (_outageOrigin ?? _downSince).Value).TotalSeconds);
            if (_wokenAdapters.Count > 0)
            {
                _lastWakeCheck = now;
                if (_settings.RestoreWokenAdapters && RestoreWokenAdaptersCore())
                    _log.Write(EventIds.AdaptersRestored);
            }
            ResetOutage();
            _disconnectedLogged = false;
            _isLinkConfirmed = _isLinkSeen;
            _isNotTestable = false;
            if (_connectedWifiName.Length > 0 && up.Any(x => x.Signal == DeviceSignalKind.Ping))
                _identities.RememberHomeNetwork(_connectedWifiName);
            var wifiOnly = up.All(x => x.Signal == DeviceSignalKind.Wifi) && results.Any(x => x.Health == DeviceHealth.Unknown);
            if (wifiOnly && !_wifiConfirmedOnly)
            {
                _wifiConfirmedOnly = true;
                _log.Write(EventIds.WifiSignalConfirmed, upNames);
            }
            else if (!wifiOnly)
            {
                _wifiConfirmedOnly = false;
            }
            _state = MonitorState.Normal;
            return PollInterval;
        }
        private void ArmByDelay(TimeSpan now)
        {
            if (_armed || now - _armFrom < TimeSpan.FromSeconds(_settings.ArmAfterSeconds))
                return;
            if (_unknownNetworkName.Length == 0)
            {
                _armed = true;
                _log.Write(EventIds.ArmedByDelay, (int)(now - _armFrom).TotalSeconds);
            }
            else if (!string.Equals(_unknownNetworkLogged, _unknownNetworkName, StringComparison.Ordinal))
            {
                _unknownNetworkLogged = _unknownNetworkName;
                _log.Write(EventIds.UnknownNetwork, _unknownNetworkName);
            }
        }
        private bool IsDisconnected(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters) => _identities.HasHomeNetwork(_settings) && !devices.Any(x => x.HasWifi) && !wifiAdapters.Any(x => x.IsConnected) && !physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected);
        /// <summary>Ends a check that could not reach any device because the computer left the network, although the network is still on the air.</summary>
        private TimeSpan CompleteDisconnectedCheck()
        {
            if (!_disconnectedLogged)
                _log.Write(EventIds.LocalNetworkOff);
            _disconnectedLogged = true;
            ResetOutage();
            _state = MonitorState.LocalNetworkOff;
            return PollInterval;
        }
        /// <summary>Ends a check that could not test any device for a known reason that is not an outage. Protection stays active.</summary>
        private TimeSpan CompleteUntestableCheck(DeviceStatus[] results)
        {
            if (!_isNotTestable)
                _log.Write(EventIds.DevicesNotTestable);
            _isNotTestable = true;
            ResetOutage();
            _devices = results;
            _state = MonitorState.NotTestable;
            return PollInterval;
        }
        /// <summary>Determines whether nothing can be said about the devices: they are watched only by their Wi-Fi broadcasts, Windows does not allow scanning, and no connection to one of them was lost. While Windows denies it, it does not tell the name of a connected network either.</summary>
        private bool IsScanDeniedWithoutLoss(IReadOnlyList<PowerDevice> devices, IReadOnlyList<WifiAdapterState> wifiAdapters) => _wifiLocationDenied && devices.All(x => x.HasWifi && !x.HasPing && !x.HasDirectCable) && !(_isLinkConfirmed && !wifiAdapters.Any(x => x.IsConnected && x.ConnectedSsid.Length == 0));
        private TimeSpan CompleteNegativeCheck(IReadOnlyList<PowerDevice> devices, IReadOnlyList<WifiAdapterState> wifiAdapters, DeviceStatus[] results, TimeSpan now)
        {
            _checkPhase = CheckPhase.Idle;
            _wakeAttemptedInCycle = false;
            _fullCheckCompleted = true;
            _wifiConfirmedOnly = false;
            if (_wokenAdapters.Count > 0 && !_keptOpenLogged)
            {
                _keptOpenLogged = true;
                _log.Write(EventIds.AdaptersKeptOpenForOutage);
            }
            if (!_armed)
            {
                ArmByDelay(now);
                if (!_armed)
                {
                    _state = PendingState;
                    return PollInterval;
                }
            }
            if (results.Any(x => x.Health == DeviceHealth.NoResponse))
                _isOutageMeasured = true;
            else if (!_isOutageMeasured && IsScanDeniedWithoutLoss(devices, wifiAdapters))
                return CompleteUntestableCheck(results);
            _isNotTestable = false;
            if (!_downSince.HasValue)
                _downSince = _suspectSince ?? now;
            if (++_negativeChecks >= _negativeChecksBeforeLog)
                LogOutage(devices.Count);
            if (_retryShutdown && !_pauseUntil.HasValue)
            {
                _log.Write(EventIds.ShutdownRetried);
                return ShutDown(now);
            }
            if (_warningDeadline.HasValue)
            {
                _state = MonitorState.Warning;
                return now < _warningDeadline.Value ? Earliest(_alertPoll, _warningDeadline, now) : ShutDown(now);
            }
            _state = MonitorState.AllDown;
            return CheckOutage(now);
        }
        private TimeSpan StartScanOrWakeOrComplete(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, DeviceStatus[] results, bool allowScan, TimeSpan now)
        {
            if (allowScan && (devices.Any(x => x.HasWifi) || IsDisconnected(devices, physicalAdapters, wifiAdapters) || (_armed && _onOtherNetwork && _identities.HasHomeNetwork(_settings))) && wifiAdapters.Any(x => x.IsRadioOn))
            {
                _scanStartedUtc = _clock.UtcNow;
                var outcome = _wifi.StartScan();
                if (outcome == WifiScanOutcome.Started)
                {
                    _checkPhase = CheckPhase.Scanning;
                    _phaseReadyAt = now + _scanWait;
                    _state = PendingState;
                    return ClampWithDeadlines(_scanWait, now);
                }
                if (outcome == WifiScanOutcome.Deferred && !_downSince.HasValue)
                {
                    if (_suspectSince == now)
                        _suspectSince = null;
                    _state = PendingState;
                    return _deferredScanRetry;
                }
                if (outcome == WifiScanOutcome.AccessDenied)
                {
                    _wifiLocationDenied = true;
                    if (!_locationDeniedLogged)
                    {
                        _locationDeniedLogged = true;
                        _log.Write(EventIds.WifiLocationDenied);
                    }
                }
            }
            if (TryStartWake(devices, now, physicalAdapters, wifiAdapters))
            {
                _state = PendingState;
                return ClampWithDeadlines(_wakeSettle, now);
            }
            return CompleteNegativeCheck(devices, wifiAdapters, results, now);
        }
        private TimeSpan ContinuePendingPhase(IReadOnlyList<PowerDevice> devices, TimeSpan now)
        {
            if (_warningDeadline.HasValue && now >= _warningDeadline.Value)
                return ShutDown(now);
            if (_manual != null && _manual.ForceAt.HasValue && now >= _manual.ForceAt.Value)
            {
                _log.Write(EventIds.UpsLimitReached);
                return ShutDown(now);
            }
            ShowFinalWarningIfDue(now);
            if (now < _phaseReadyAt)
            {
                _state = PendingState;
                return ClampWithDeadlines(_phaseReadyAt - now, now);
            }
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var wifiAdapters = _wifi.GetAdapters();
            UpdateConnectedWifi(wifiAdapters, physicalAdapters);
            if (_checkPhase == CheckPhase.WaitingWakeSettle)
            {
                _checkPhase = CheckPhase.Idle;
                var fastResults = EvaluateDevices(devices, physicalAdapters, wifiAdapters, null, false);
                _devices = fastResults;
                now = _clock.Elapsed;
                if (fastResults.Any(x => x.IsUp))
                {
                    if (!_armed)
                    {
                        _armed = true;
                        _log.Write(EventIds.ArmedByResponse, string.Join(_nameSeparator, fastResults.Where(x => x.IsUp).Select(x => x.Name)));
                    }
                    return EvaluatePowerOn(fastResults, now);
                }
                return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, fastResults, true, now);
            }
            _checkPhase = CheckPhase.Idle;
            var bssResult = _wifi.GetVisibleNetworks();
            if (bssResult.AccessDenied)
            {
                _wifiLocationDenied = true;
                if (!_locationDeniedLogged)
                {
                    _locationDeniedLogged = true;
                    _log.Write(EventIds.WifiLocationDenied);
                }
            }
            else if (bssResult.Entries.Count > 0)
            {
                _wifiLocationDenied = false;
                _locationDeniedLogged = false;
            }
            var cutoff = _scanStartedUtc - _scanStartGrace;
            var maxAge = _clock.UtcNow - _bssMaxAge;
            var fresh = bssResult.Entries.Where(x => x.LastSeenUtc >= cutoff && x.LastSeenUtc >= maxAge).ToArray();
            var scanResults = EvaluateDevices(devices, physicalAdapters, wifiAdapters, fresh, !bssResult.AccessDenied);
            _devices = scanResults;
            now = _clock.Elapsed;
            if (scanResults.Any(x => x.IsUp))
            {
                if (!_armed)
                {
                    _armed = true;
                    _log.Write(EventIds.ArmedByResponse, string.Join(_nameSeparator, scanResults.Where(x => x.IsUp).Select(x => x.Name)));
                }
                return EvaluatePowerOn(scanResults, now);
            }
            if (IsDisconnected(devices, physicalAdapters, wifiAdapters) && fresh.Any(x => _identities.IsHomeNetwork(x.Ssid, _settings)))
                return CompleteDisconnectedCheck();
            if (_armed && _onOtherNetwork && !_isOutageMeasured && scanResults.All(x => x.Health != DeviceHealth.NoResponse) && fresh.Any(x => _identities.IsHomeNetwork(x.Ssid, _settings)))
                return CompleteUntestableCheck(scanResults);
            return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, scanResults, false, now);
        }
        private TimeSpan ClampWithDeadlines(TimeSpan delay, TimeSpan now)
        {
            delay = Earliest(delay, _warningDeadline, now);
            if (_manual != null)
            {
                if (!_manual.FinalShown)
                    delay = Earliest(delay, _manual.FinalAt, now);
                delay = Earliest(delay, _manual.ForceAt, now);
            }
            return delay;
        }
        private void UpdateConnectedWifi(IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters)
        {
            _connectedWifiProfile = wifiAdapters.FirstOrDefault(x => x.IsConnected && !string.IsNullOrEmpty(x.ConnectedProfile))?.ConnectedProfile ?? string.Empty;
            var connected = wifiAdapters.Where(x => x.IsConnected && x.ConnectedSsid.Length > 0).ToArray();
            var unassigned = connected.FirstOrDefault(x => !_settings.Devices.SelectMany(y => y.WifiNetworks).Select(y => y.Ssid).Concat(_settings.HomeWifiNames).Concat(_settings.OtherWifiNames).Contains(x.ConnectedSsid, StringComparer.OrdinalIgnoreCase));
            _connectedWifiName = connected.FirstOrDefault()?.ConnectedSsid ?? string.Empty;
            _unassignedWifiName = unassigned?.ConnectedSsid ?? string.Empty;
            _suggestedDeviceId = unassigned == null ? null : _identities.FindOwner(unassigned.ConnectedBssid, _settings);
            var isUnknown = connected.Length > 0 && !physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected) && !connected.Any(x => _identities.IsRecognized(new LocalConnection(x.InterfaceId.ToString("B"), x.ConnectedSsid, x.ConnectedBssid, null, null), _settings));
            _unknownNetworkName = isUnknown ? connected[0].ConnectedSsid : string.Empty;
        }
        private TimeSpan Evaluate(TimeSpan now)
        {
            if (_shutdownRequestedAt.HasValue)
            {
                if (now - _lastStep > PollInterval + _longestStep)
                    _shutdownRequestedAt = now;
                if (now - _shutdownRequestedAt.Value < _shutdownWait)
                {
                    _state = MonitorState.ShuttingDown;
                    return Earliest(PollInterval, _shutdownRequestedAt.Value + _shutdownWait, now);
                }
                _shutdownRequestedAt = null;
                _retryShutdown = true;
            }
            if (!_settings.PowerWatcherEnabled)
            {
                if (_warningDeadline.HasValue)
                    _log.Write(EventIds.DisabledDuringWarning);
                if (_settings.RestoreWokenAdapters && _wokenAdapters.Count > 0 && RestoreWokenAdaptersCore())
                    _log.Write(EventIds.AdaptersRestored);
                return Suspend(MonitorState.Disabled);
            }
            var devices = _settings.GetMonitoredDevices();
            if (devices.Count == 0)
            {
                if (!_notConfiguredLogged)
                    _log.Write(EventIds.NotConfigured);
                _notConfiguredLogged = true;
                return Suspend(MonitorState.NotConfigured);
            }
            _notConfiguredLogged = false;
            if (_checkPhase != CheckPhase.Idle)
                return ContinuePendingPhase(devices, now);
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var wifiAdapters = _wifi.GetAdapters();
            UpdateConnectedWifi(wifiAdapters, physicalAdapters);
            var anyUsable = HasAnyUsablePhysicalChannel(devices, physicalAdapters, wifiAdapters);
            if (!_settings.TestMode && !anyUsable)
            {
                if (_settings.WakeClosedAdapters && TryStartWake(devices, now, physicalAdapters, wifiAdapters))
                {
                    _state = PendingState;
                    return ClampWithDeadlines(_wakeSettle, now);
                }
                if (!_settings.WakeClosedAdapters || !CanWakeAny(devices, physicalAdapters, wifiAdapters))
                {
                    if (!_networkOff)
                        _log.Write(EventIds.LocalNetworkOff);
                    _networkOff = true;
                    _armed = false;
                    return Suspend(MonitorState.LocalNetworkOff);
                }
                if (!_lastWakeCheck.HasValue || _isWakeFailed)
                    return Suspend(MonitorState.LocalNetworkOff);
                _state = _armed ? MonitorState.Normal : MonitorState.Arming;
                return Earliest(PollInterval, _lastWakeCheck.Value + TimeSpan.FromSeconds(_settings.WakeCheckIntervalSeconds), now);
            }
            if (_networkOff)
            {
                _log.Write(EventIds.LocalNetworkOn, _settings.ArmAfterSeconds);
                _networkOff = false;
                _armFrom = now;
            }
            var fastResults = EvaluateDevices(devices, physicalAdapters, wifiAdapters, null, false);
            now = _clock.Elapsed;
            if (fastResults.Any(x => x.IsUp))
            {
                _devices = fastResults;
                if (!_armed)
                {
                    _armed = true;
                    _log.Write(EventIds.ArmedByResponse, string.Join(_nameSeparator, fastResults.Where(x => x.IsUp).Select(x => x.Name)));
                }
                return EvaluatePowerOn(fastResults, now);
            }
            if (_devices.Length != devices.Count || !(devices.Any(x => x.HasWifi) && wifiAdapters.Any(x => x.IsRadioOn)))
                _devices = fastResults;
            ArmByDelay(now);
            if (_armed && !_suspectSince.HasValue)
            {
                _suspectSince = now;
                _fullCheckCompleted = false;
            }
            return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, fastResults, true, now);
        }

        private static bool CanAdapterWakeDevices(PhysicalAdapterInfo adapter, IReadOnlyList<PowerDevice> devices)
        {
            if (adapter.Kind == PhysicalAdapterKind.Wifi)
                return devices.Any(x => x.HasWifi || x.HasPing);
            return devices.Any(x => x.HasPing || (x.HasDirectCable && string.Equals(x.DirectCableAdapterId, adapter.AdapterId, StringComparison.OrdinalIgnoreCase)));
        }
        private static bool CanWakeAny(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters) => physicalAdapters.Any(x => !x.IsEnabled && CanAdapterWakeDevices(x, devices)) || (devices.Any(x => x.HasWifi || x.HasPing) && wifiAdapters.Any(x => !x.SoftwareRadioOn && x.HardwareRadioOn));
        private static string FindHardwareAddress(IReadOnlyList<ArpNeighborInfo> neighbors, string adapterId, string address) => string.IsNullOrEmpty(address) ? null : neighbors.FirstOrDefault(x => string.Equals(x.IpAddress, address, StringComparison.OrdinalIgnoreCase) && string.Equals(x.AdapterId, adapterId, StringComparison.OrdinalIgnoreCase))?.MacAddress;
        private static void CheckCable(DeviceCheck check, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters)
        {
            if (!check.Device.HasDirectCable)
                return;
            var adapter = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && string.Equals(x.AdapterId, check.Device.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
            if (adapter == null)
                return;
            if (adapter.IsMediaConnected)
                check.Confirm(DeviceSignalKind.DirectCable, adapter.Name);
            else
                check.IsTested = true;
        }
        private static void CheckWifi(DeviceCheck check, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<WifiBssEntry> freshBss, bool wifiScanTested)
        {
            if (!check.Device.HasWifi)
                return;
            var linked = wifiAdapters.FirstOrDefault(x => x.IsConnected && check.Device.Broadcasts(x.ConnectedSsid, x.ConnectedBssid))?.ConnectedSsid;
            var network = linked ?? freshBss?.FirstOrDefault(x => check.Device.Broadcasts(x.Ssid, x.Bssid))?.Ssid;
            check.IsLinked = linked != null;
            if (network != null)
                check.Confirm(DeviceSignalKind.Wifi, network);
            else if (freshBss != null && wifiScanTested)
                check.IsTested = true;
        }
        private static int CountIndependentEnabled(IReadOnlyList<PowerDevice> devices)
        {
            var byId = devices.GroupBy(x => x.Id, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            var count = 0;
            foreach (var device in devices)
            {
                var independent = true;
                var seen = new HashSet<string>(StringComparer.Ordinal) { device.Id };
                var parentId = device.ConnectedToDeviceId;
                while (!string.IsNullOrEmpty(parentId) && seen.Add(parentId) && byId.TryGetValue(parentId, out var parent))
                {
                    if (parent.IsMonitored)
                    {
                        independent = false;
                        break;
                    }
                    parentId = parent.ConnectedToDeviceId;
                }
                if (independent)
                    count++;
            }
            return count;
        }
        private static DateTime? ToLocal(TimeSpan? moment, TimeSpan elapsed, DateTime time) => moment.HasValue ? time + (moment.Value - elapsed) : (DateTime?)null;
        private static TimeSpan LimitPause(TimeSpan duration) => duration <= TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(duration)) : duration.TotalMinutes > _maximumPauseMinutes ? TimeSpan.FromMinutes(_maximumPauseMinutes) : duration;
        private static TimeSpan Later(TimeSpan first, TimeSpan second) => first > second ? first : second;
        private static TimeSpan Earliest(TimeSpan delay, TimeSpan? moment, TimeSpan now) => moment.HasValue && moment.Value - now < delay ? moment.Value - now : delay;
        private static PowerGuardSettings Copy(PowerGuardSettings settings) => PowerGuardSettings.FromJson(settings.ToJson());

        private TimeSpan TickCore()
        {
            var now = _clock.Elapsed;
            if (!_started)
            {
                RestoreStartupWokenAdapters();
                if (CountIndependentEnabled(_settings.GetMonitoredDevices()) == 1)
                    _log.Write(EventIds.SingleUplink);
            }
            _started = true;
            while (_commands.TryDequeue(out var command))
                command(now);
            UpdatePause(now);
            _state = MonitorState.None;
            var delay = Evaluate(now);
            _lastStep = now;
            _stateArgument = _state == MonitorState.UnknownNetwork ? _unknownNetworkName : string.Empty;
            if (_pauseUntil.HasValue && _state != MonitorState.Disabled && _state != MonitorState.ShuttingDown)
                _state = MonitorState.Paused;
            else if (_manual != null && (_state == MonitorState.AllDown || _state == MonitorState.Checking))
                _state = _manual.FinalShown ? MonitorState.FinalWarning : MonitorState.Manual;
            Publish();
            return delay < _minimumDelay ? _minimumDelay : delay;
        }
        /// <summary>Performs one step of the watcher: applies the requests received since the previous step, checks the devices when it is time to, and publishes the new <see cref="Status"/>.</summary>
        /// <returns>The time after which the next step is to be performed.</returns>
        /// <remarks>An unexpected error in a step is logged once (until a step succeeds again) and the step is repeated after a short wait, so that a single failing check cannot stop the protection.</remarks>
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
                    _log.Write(EventIds.PowerWatcherError, error);
                _lastError = error;
                return _errorRetry;
            }
        }
        /// <summary>Runs the watcher until cancellation is requested. A request made through another member is applied without waiting for the next check of the devices.</summary>
        /// <param name="cancellationToken">The token that stops the watcher.</param>
        public void Run(CancellationToken cancellationToken)
        {
            var handles = new[] { cancellationToken.WaitHandle, _wake };
            while (!cancellationToken.IsCancellationRequested)
                WaitHandle.WaitAny(handles, Tick());
        }
        /// <summary>Replaces the settings. Any pending check phase is restarted cleanly.</summary>
        /// <param name="settings">The new settings. A copy is taken.</param>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public void ApplySettings(PowerGuardSettings settings)
        {
            var copy = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            Post(_ =>
            {
                _settings = copy;
                _identities.ApplySettings(copy);
                _checkPhase = CheckPhase.Idle;
                _wakeAttemptedInCycle = false;
            });
        }
        /// <summary>Pauses the warning and the shutdown. The devices are still checked. When the pause ends, the outage count starts again.</summary>
        /// <param name="duration">The length of the pause; it is limited to one week.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
        public void Pause(TimeSpan duration) => Pause(duration, false);
        /// <summary>Pauses the warning and the shutdown. The devices are still checked. When the pause ends, the outage count starts again.</summary>
        /// <param name="duration">The length of the pause; it is limited to one week.</param>
        /// <param name="endsWhenPowerReturns"><see langword="true"/> to end the pause as soon as a watched device confirms mains power, as for a pause given for a false alarm (for example when such a pause is restored after a restart of the service). A pause given while a warning is shown always ends this way.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
        public void Pause(TimeSpan duration, bool endsWhenPowerReturns)
        {
            var limited = LimitPause(duration);
            Post(now => ApplyPause(limited, endsWhenPowerReturns, now));
        }
        /// <summary>Pauses the warning and the shutdown only if a warning is still open when the request is applied; otherwise the request is ignored. It is meant for users who may answer a warning but may not pause the protection.</summary>
        /// <param name="duration">The length of the pause; it is limited to one week.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
        public void PauseWarning(TimeSpan duration)
        {
            var limited = LimitPause(duration);
            Post(now =>
            {
                if (_warningDeadline.HasValue || _manual != null)
                    ApplyPause(limited, true, now);
            });
        }
        /// <summary>Ends a pause. The outage count starts again.</summary>
        public void Resume() => Post(_ => _pauseUntil = null);
        /// <summary>Applies the answer a user gave to a warning. An answer that does not fit what is shown is ignored.</summary>
        /// <param name="answer">The answer.</param>
        public void Answer(AlertAnswer answer) => Post(now => ApplyAnswer(answer, now));
        /// <summary>Reports that a user closed the small window shown after choosing to shut the computer down. The full warning returns after the reminder delay if the outage continues.</summary>
        public void NotifySmallWindowClosed() => Post(ApplySmallWindowClosed);
        /// <summary>Reports that the computer resumed from sleep. Protection is armed again as after startup, because the network needs time to reconnect.</summary>
        public void NotifyResumed() => Post(ApplyResumed);
        /// <summary>Accepts whatever currently answers at the address of a device as that device, for example after the device was replaced.</summary>
        /// <param name="deviceId">The identifier of the device.</param>
        public void TrustDevice(string deviceId) => Post(_ => _identities.Trust(deviceId ?? string.Empty));
        /// <inheritdoc/>
        public void Dispose() => _wake.Dispose();



        private enum CheckPhase
        {
            Idle = 0,
            Scanning = 1,
            WaitingWakeSettle = 2
        }

        private sealed class DeviceCheck
        {
            public DeviceCheck(PowerDevice device, string address)
            {
                Device = device;
                Address = address;
                Detail = string.Empty;
            }



            public PowerDevice Device { get; }
            public string Address { get; set; }
            public string Route { get; set; }
            public DeviceSignalKind Signal { get; private set; }
            public string Detail { get; private set; }
            public bool IsLocal { get; set; }
            public bool IsTested { get; set; }
            public bool IsAway { get; set; }
            public bool IsLinked { get; set; }
            public bool OtherDeviceAnswers { get; set; }



            public void Confirm(DeviceSignalKind signal, string detail)
            {
                Signal = signal;
                Detail = detail;
            }
            public DeviceStatus ToStatus()
            {
                var isUp = Signal != DeviceSignalKind.None;
                return new DeviceStatus(Device.Id, Device.Name, isUp ? DeviceHealth.Working : IsTested ? DeviceHealth.NoResponse : DeviceHealth.Unknown, Signal, isUp ? Detail : Device.HasPing ? Address : Device.WifiSsid, Address, OtherDeviceAnswers);
            }
        }

        private sealed class ManualMode
        {
            public ManualMode(TimeSpan? forceAt, TimeSpan? finalAt, TimeSpan? chosenAt)
            {
                ForceAt = forceAt;
                FinalAt = finalAt;
                ChosenAt = chosenAt;
            }



            public TimeSpan? ForceAt { get; }
            public TimeSpan? FinalAt { get; }
            public TimeSpan? ChosenAt { get; }
            public TimeSpan? ClosedAt { get; set; }
            public bool FinalShown { get; set; }
        }
    }
}