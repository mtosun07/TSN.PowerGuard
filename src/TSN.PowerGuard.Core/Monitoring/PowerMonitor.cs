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
        /// <param name="uptime">The time since the computer started.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public PowerMonitor(PowerGuardSettings settings, IClock clock, IPinger pinger, IWifiClient wifi, INetworkAdapters adapters, IEventLog log, ISystemShutdown shutdown, IAlertPresenter presenter, IAdapterStateStore stateStore, TimeSpan uptime)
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
            _commands = new ConcurrentQueue<Action<TimeSpan>>();
            _wake = new AutoResetEvent(false);
            _rememberedAdapters = new Dictionary<string, string>(StringComparer.Ordinal);
            _wokenAdapters = new List<WokenAdapterRecord>();
            _devices = Array.Empty<DeviceStatus>();
            _stateArgument = string.Empty;
            _armFrom = _clock.Elapsed - uptime;
            _status = new MonitorStatus(_clock.Now, MonitorState.None, string.Empty, false, _settings.PowerWatcherEnabled, _settings.TestMode, string.Empty, false, false, _devices, null, null, null, AlertKind.None, null);
        }



        private const int _pingAttempts = 2;
        private const int _maximumPauseMinutes = 10080;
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

        private readonly IClock _clock;
        private readonly IPinger _pinger;
        private readonly IWifiClient _wifi;
        private readonly INetworkAdapters _adapters;
        private readonly IEventLog _log;
        private readonly ISystemShutdown _shutdown;
        private readonly IAlertPresenter _presenter;
        private readonly IAdapterStateStore _stateStore;
        private readonly ConcurrentQueue<Action<TimeSpan>> _commands;
        private readonly AutoResetEvent _wake;
        private readonly Dictionary<string, string> _rememberedAdapters;
        private readonly List<WokenAdapterRecord> _wokenAdapters;
        private PowerGuardSettings _settings;
        private volatile MonitorStatus _status;
        private DeviceStatus[] _devices;
        private MonitorState _state;
        private string _stateArgument;
        private string _connectedWifiProfile;
        private bool _started;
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
        private CheckPhase _checkPhase;
        private TimeSpan _armFrom;
        private TimeSpan _phaseReadyAt;
        private DateTime _scanStartedUtc;
        private TimeSpan? _suspectSince;
        private TimeSpan? _downSince;
        private TimeSpan? _lastWakeCheck;
        private TimeSpan? _pauseUntil;
        private TimeSpan? _warningDeadline;
        private TimeSpan? _shutdownRequestedAt;
        private ManualMode _manual;

        /// <summary>Occurs when <see cref="Status"/> has changed. It is raised on the thread that runs the watcher; handlers must return quickly.</summary>
        public event EventHandler StatusChanged;

        private TimeSpan PollInterval => TimeSpan.FromSeconds(_settings.PollSeconds);
        /// <summary>Gets the latest snapshot of the watcher.</summary>
        public MonitorStatus Status => _status;



        private void Post(Action<TimeSpan> command)
        {
            _commands.Enqueue(command);
            _wake.Set();
        }
        private void ResetOutage()
        {
            _suspectSince = null;
            _downSince = null;
            _warningDeadline = null;
            _manual = null;
            _finalStopped = false;
            _fullCheckCompleted = false;
            _checkPhase = CheckPhase.Idle;
            _wakeAttemptedInCycle = false;
            _keptOpenLogged = false;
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
        private bool RestoreWokenAdaptersCore()
        {
            if (_wokenAdapters.Count == 0)
                return false;
            var wifiAdapters = _wifi.GetAdapters();
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var changed = false;
            foreach (var record in _wokenAdapters)
                if (record.Kind == WokenTargetKind.WifiRadio && Guid.TryParse(record.AdapterId, out var interfaceId))
                {
                    var current = wifiAdapters.FirstOrDefault(x => x.InterfaceId == interfaceId);
                    if (current != null && current.SoftwareRadioOn && _wifi.SetSoftwareRadio(interfaceId, false))
                        changed = true;
                }
                else if (record.Kind == WokenTargetKind.AdapterEnable)
                {
                    var current = physicalAdapters.FirstOrDefault(x => string.Equals(x.AdapterId, record.AdapterId, StringComparison.OrdinalIgnoreCase));
                    if (current != null && current.IsEnabled && _adapters.SetAdapterEnabled(record.AdapterId, false))
                        changed = true;
                }
            _wokenAdapters.Clear();
            _keptOpenLogged = false;
            _stateStore.SaveWokenAdapters(Array.Empty<WokenAdapterRecord>());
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
                ResetOutage();
            }
        }
        private void ApplyPause(TimeSpan duration, TimeSpan now)
        {
            if (_warningDeadline.HasValue || _manual != null)
            {
                _log.Write(EventIds.Paused);
                ResetOutage();
            }
            if (_settings.RestoreWokenAdapters && _wokenAdapters.Count > 0 && RestoreWokenAdaptersCore())
                _log.Write(EventIds.AdaptersRestored);
            _pauseUntil = now + duration;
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
                _manual = new ManualMode(null, null);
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
            _armed = false;
            _armFrom = now;
            _wifiConfirmedOnly = false;
            if (_settings.PowerWatcherEnabled)
                _log.Write(EventIds.SystemResumed, _settings.ArmAfterSeconds);
        }
        private void ChooseManual(TimeSpan now)
        {
            TimeSpan? forceAt = null;
            TimeSpan? finalAt = null;
            if (_settings.ForceShutdownAtUpsLimit && !_finalStopped)
            {
                var start = _downSince ?? now;
                forceAt = Later(start + TimeSpan.FromSeconds(_settings.UpsRuntimeSeconds - _settings.UpsLimitMarginSeconds), now + _earliestForcedShutdown);
                finalAt = Later(forceAt.Value - TimeSpan.FromSeconds(_settings.WarningSeconds), now + _earliestFinalWarning);
            }
            _warningDeadline = null;
            _manual = new ManualMode(forceAt, finalAt);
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
            _status = new MonitorStatus(time, _state, _stateArgument, _armed, _settings.PowerWatcherEnabled, _settings.TestMode, _connectedWifiProfile, _wifiLocationDenied, _wokenAdapters.Count > 0, _devices, ToLocal(_downSince, elapsed, time), ToLocal(_pauseUntil, elapsed, time), ToLocal(shutdownAt, elapsed, time), alert, shutdownAt.HasValue ? (int?)Math.Max(0, (int)Math.Ceiling((shutdownAt.Value - elapsed).TotalSeconds)) : null);
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        private bool HasAnyUsablePhysicalChannel(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            if (wifiAdapters.Any(x => x.IsRadioOn))
                return true;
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
                    if (!string.IsNullOrEmpty(route) && _adapters.IsUsable(route))
                        return true;
                    if (_rememberedAdapters.TryGetValue(device.Id, out var remembered) && _adapters.IsUsable(remembered))
                        return true;
                }
            }
            if (physicalAdapters.Any(x => x.Kind == PhysicalAdapterKind.Ethernet && x.IsEnabled && x.IsMediaConnected))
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
            foreach (var target in targets)
                if (!_wokenAdapters.Contains(target))
                    _wokenAdapters.Add(target);
            _stateStore.SaveWokenAdapters(_wokenAdapters);
            _log.Write(EventIds.WakingAdapters);
            var openedAny = false;
            foreach (var target in targets)
                if (target.Kind == WokenTargetKind.AdapterEnable)
                {
                    if (_adapters.SetAdapterEnabled(target.AdapterId, true))
                        openedAny = true;
                }
                else if (Guid.TryParse(target.AdapterId, out var id) && _wifi.SetSoftwareRadio(id, true))
                {
                    openedAny = true;
                }
            if (!openedAny)
            {
                _wokenAdapters.Clear();
                _stateStore.SaveWokenAdapters(Array.Empty<WokenAdapterRecord>());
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
        private DeviceStatus[] EvaluateDevices(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, IReadOnlyList<WifiBssEntry> freshBss, bool wifiScanTested)
        {
            var byId = _settings.Devices.ToDictionary(x => x.Id, StringComparer.Ordinal);
            var workingSignal = new DeviceSignalKind[devices.Count];
            var workingDetail = new string[devices.Count];
            var testedNegative = new bool[devices.Count];
            var pingCandidates = new List<int>();
            var pingRoutes = new string[devices.Count];
            var pingOnOtherNetwork = new bool[devices.Count];
            var anyActiveWifiDifferentNetwork = false;
            for (var i = 0; i < devices.Count; i++)
            {
                var device = devices[i];
                if (device.HasDirectCable)
                {
                    var nic = physicalAdapters.FirstOrDefault(x => x.Kind == PhysicalAdapterKind.Ethernet && string.Equals(x.AdapterId, device.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
                    if (nic != null && nic.IsEnabled)
                    {
                        if (nic.IsMediaConnected)
                        {
                            workingSignal[i] = DeviceSignalKind.DirectCable;
                            workingDetail[i] = nic.Name;
                            continue;
                        }
                        testedNegative[i] = true;
                    }
                }
                if (device.HasPing)
                {
                    var route = _adapters.FindAdapter(device.Address);
                    pingRoutes[i] = route;
                    var blockedByWifi = IsBlockedByDifferentWifi(device, byId, route, wifiAdapters, out var onDifferentConnectedWifi);
                    if (blockedByWifi)
                    {
                        pingOnOtherNetwork[i] = true;
                        if (onDifferentConnectedWifi)
                            anyActiveWifiDifferentNetwork = true;
                    }
                    else if (!string.IsNullOrEmpty(route) && _adapters.IsUsable(route))
                    {
                        pingCandidates.Add(i);
                    }
                }
            }
            if (pingCandidates.Count > 0)
            {
                var pingResults = _pinger.Ping(pingCandidates.Select(x => devices[x].Address).ToArray(), _settings.PingTimeoutMs, _pingAttempts);
                for (var idx = 0; idx < pingCandidates.Count; idx++)
                {
                    var deviceIndex = pingCandidates[idx];
                    var device = devices[deviceIndex];
                    var route = pingRoutes[deviceIndex];
                    if (pingResults[idx])
                    {
                        workingSignal[deviceIndex] = DeviceSignalKind.Ping;
                        workingDetail[deviceIndex] = device.Address;
                        _rememberedAdapters[device.Id] = route;
                    }
                    else if (_adapters.IsAddressOnAdapterSubnet(device.Address, route))
                    {
                        testedNegative[deviceIndex] = true;
                        _rememberedAdapters[device.Id] = route;
                    }
                    else
                    {
                        pingOnOtherNetwork[deviceIndex] = true;
                    }
                }
            }
            for (var i = 0; i < devices.Count; i++)
            {
                if (workingSignal[i] != DeviceSignalKind.None)
                    continue;
                var device = devices[i];
                if (device.HasPing && string.IsNullOrEmpty(pingRoutes[i]) && !pingOnOtherNetwork[i] && !device.HasWifi && !anyActiveWifiDifferentNetwork && HasAnyUsablePhysicalChannel(new[] { device }, physicalAdapters, wifiAdapters))
                    testedNegative[i] = true;
                if (device.HasWifi && freshBss != null)
                {
                    var matched = freshBss.FirstOrDefault(x => string.Equals(x.Ssid, device.WifiSsid, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(device.WifiBssid) || string.Equals(x.Bssid, device.WifiBssid, StringComparison.OrdinalIgnoreCase)));
                    if (matched != null)
                    {
                        workingSignal[i] = DeviceSignalKind.Wifi;
                        workingDetail[i] = device.WifiSsid;
                    }
                    else if (wifiScanTested)
                    {
                        testedNegative[i] = true;
                    }
                }
            }
            var statuses = new DeviceStatus[devices.Count];
            for (var i = 0; i < devices.Count; i++)
            {
                var device = devices[i];
                var health = workingSignal[i] != DeviceSignalKind.None ? DeviceHealth.Working : testedNegative[i] ? DeviceHealth.NoResponse : DeviceHealth.Unknown;
                var detail = workingSignal[i] != DeviceSignalKind.None ? workingDetail[i] : device.HasPing ? device.Address : device.WifiSsid;
                statuses[i] = new DeviceStatus(device.Id, device.Name, health, workingSignal[i], detail);
            }
            return statuses;
        }
        private TimeSpan Suspend(MonitorState state)
        {
            ResetOutage();
            _devices = Array.Empty<DeviceStatus>();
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
            _log.Write(EventIds.ShuttingDown);
            _shutdownRequestedAt = now;
            _state = MonitorState.ShuttingDown;
            Publish();
            if (!_shutdown.TryShutdown(_settings.ForceCloseApplications, out var error))
                _log.Write(EventIds.ShutdownFailed, error);
            return PollInterval;
        }
        private TimeSpan ShowWarning(string eventId, TimeSpan now, params object[] values)
        {
            _log.Write(eventId, values);
            _manual = null;
            _warningDeadline = now + TimeSpan.FromSeconds(_settings.WarningSeconds);
            _state = MonitorState.Warning;
            Present();
            return Earliest(_alertPoll, _warningDeadline, now);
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
                if (!manual.FinalShown && now >= manual.FinalAt.Value)
                {
                    manual.FinalShown = true;
                    _log.Write(EventIds.FinalWarningShown, (int)Math.Ceiling((manual.ForceAt.Value - now).TotalSeconds));
                    Present();
                }
                if (manual.FinalShown)
                    return Earliest(_alertPoll, manual.ForceAt, now);
                delay = Earliest(delay, manual.FinalAt, now);
            }
            if (!manual.ClosedAt.HasValue)
                return delay;
            var reminder = manual.ClosedAt.Value + TimeSpan.FromSeconds(_settings.ManualReminderSeconds);
            return now < reminder ? Earliest(delay, reminder, now) : ShowWarning(EventIds.WarningShownAgain, now);
        }
        private TimeSpan CheckOutage(TimeSpan now)
        {
            if (!_downSince.HasValue || !_fullCheckCompleted)
                return PollInterval;
            if (_pauseUntil.HasValue)
                return PollInterval;
            if (_manual != null)
                return UpdateManual(PollInterval, now);
            var threshold = _downSince.Value + TimeSpan.FromSeconds(_settings.OutageSeconds);
            return now < threshold ? Earliest(PollInterval, threshold, now) : ShowWarning(EventIds.WarningShown, now, _settings.OutageSeconds);
        }
        private TimeSpan EvaluatePowerOn(DeviceStatus[] results, TimeSpan now)
        {
            var up = results.Where(x => x.IsUp).ToArray();
            var upNames = string.Join(_nameSeparator, up.Select(x => x.Name));
            if (_warningDeadline.HasValue)
                _log.Write(EventIds.RecoveredDuringWarning, upNames);
            else if (_downSince.HasValue)
                _log.Write(EventIds.OutageEnded, upNames, (int)(now - _downSince.Value).TotalSeconds);
            if (_wokenAdapters.Count > 0)
            {
                _lastWakeCheck = now;
                if (_settings.RestoreWokenAdapters && RestoreWokenAdaptersCore())
                    _log.Write(EventIds.AdaptersRestored);
            }
            ResetOutage();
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
        private TimeSpan CompleteNegativeCheck(IReadOnlyList<PowerDevice> devices, TimeSpan now)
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
                if (now - _armFrom >= TimeSpan.FromSeconds(_settings.ArmAfterSeconds))
                {
                    _armed = true;
                    _log.Write(EventIds.ArmedByDelay, (int)(now - _armFrom).TotalSeconds);
                }
                if (!_armed)
                {
                    _state = MonitorState.Arming;
                    return PollInterval;
                }
            }
            if (!_downSince.HasValue)
            {
                _downSince = _suspectSince ?? now;
                _log.Write(EventIds.AllDevicesDown, devices.Count);
            }
            if (_warningDeadline.HasValue)
            {
                _state = MonitorState.Warning;
                return now < _warningDeadline.Value ? Earliest(_alertPoll, _warningDeadline, now) : ShutDown(now);
            }
            _state = MonitorState.AllDown;
            return CheckOutage(now);
        }
        private TimeSpan StartScanOrWakeOrComplete(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters, bool allowScan, TimeSpan now)
        {
            if (allowScan && devices.Any(x => x.HasWifi) && wifiAdapters.Any(x => x.IsRadioOn))
            {
                _scanStartedUtc = _clock.UtcNow;
                var outcome = _wifi.StartScan();
                if (outcome == WifiScanOutcome.Started)
                {
                    _checkPhase = CheckPhase.Scanning;
                    _phaseReadyAt = now + _scanWait;
                    _state = _warningDeadline.HasValue ? MonitorState.Warning : _downSince.HasValue ? MonitorState.AllDown : _armed ? MonitorState.Checking : MonitorState.Arming;
                    return ClampWithDeadlines(_scanWait, now);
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
                _state = _warningDeadline.HasValue ? MonitorState.Warning : _downSince.HasValue ? MonitorState.AllDown : _armed ? MonitorState.Checking : MonitorState.Arming;
                return ClampWithDeadlines(_wakeSettle, now);
            }
            return CompleteNegativeCheck(devices, now);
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
            if (now < _phaseReadyAt)
            {
                _state = _warningDeadline.HasValue ? MonitorState.Warning : _downSince.HasValue ? MonitorState.AllDown : _armed ? MonitorState.Checking : MonitorState.Arming;
                return ClampWithDeadlines(_phaseReadyAt - now, now);
            }
            var physicalAdapters = _adapters.GetPhysicalAdapters();
            var wifiAdapters = _wifi.GetAdapters();
            UpdateConnectedProfile(wifiAdapters);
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
                return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, true, now);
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
            return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, false, now);
        }
        private TimeSpan ClampWithDeadlines(TimeSpan delay, TimeSpan now)
        {
            delay = Earliest(delay, _warningDeadline, now);
            if (_manual != null)
            {
                delay = Earliest(delay, _manual.FinalAt, now);
                delay = Earliest(delay, _manual.ForceAt, now);
            }
            return delay;
        }
        private void UpdateConnectedProfile(IReadOnlyList<WifiAdapterState> wifiAdapters)
        {
            var connected = wifiAdapters.FirstOrDefault(x => x.IsConnected && !string.IsNullOrEmpty(x.ConnectedProfile));
            _connectedWifiProfile = connected?.ConnectedProfile ?? string.Empty;
        }
        private TimeSpan Evaluate(TimeSpan now)
        {
            if (_shutdownRequestedAt.HasValue)
            {
                if (now - _shutdownRequestedAt.Value < _shutdownGrace)
                {
                    _state = MonitorState.ShuttingDown;
                    return PollInterval;
                }
                _shutdownRequestedAt = null;
                ResetOutage();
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
            UpdateConnectedProfile(wifiAdapters);
            var anyUsable = HasAnyUsablePhysicalChannel(devices, physicalAdapters, wifiAdapters);
            if (!_settings.TestMode && !anyUsable)
            {
                if (_settings.WakeClosedAdapters && TryStartWake(devices, now, physicalAdapters, wifiAdapters))
                {
                    _state = _armed ? MonitorState.Checking : MonitorState.Arming;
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
                if (!_lastWakeCheck.HasValue)
                    return Suspend(MonitorState.LocalNetworkOff);
                _state = _armed ? MonitorState.Normal : MonitorState.Arming;
                var nextWake = _lastWakeCheck.Value + TimeSpan.FromSeconds(_settings.WakeCheckIntervalSeconds);
                return nextWake > now ? nextWake - now : PollInterval;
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
            if (!_armed && now - _armFrom >= TimeSpan.FromSeconds(_settings.ArmAfterSeconds))
            {
                _armed = true;
                _log.Write(EventIds.ArmedByDelay, (int)(now - _armFrom).TotalSeconds);
            }
            if (_armed && !_suspectSince.HasValue)
            {
                _suspectSince = now;
                _fullCheckCompleted = false;
            }
            return StartScanOrWakeOrComplete(devices, physicalAdapters, wifiAdapters, true, now);
        }

        private static bool CanAdapterWakeDevices(PhysicalAdapterInfo adapter, IReadOnlyList<PowerDevice> devices)
        {
            if (adapter.Kind == PhysicalAdapterKind.Wifi)
                return devices.Any(x => x.HasWifi || x.HasPing);
            return devices.Any(x => x.HasPing || (x.HasDirectCable && string.Equals(x.DirectCableAdapterId, adapter.AdapterId, StringComparison.OrdinalIgnoreCase)));
        }
        private static bool CanWakeAny(IReadOnlyList<PowerDevice> devices, IReadOnlyList<PhysicalAdapterInfo> physicalAdapters, IReadOnlyList<WifiAdapterState> wifiAdapters) => physicalAdapters.Any(x => !x.IsEnabled && CanAdapterWakeDevices(x, devices)) || (devices.Any(x => x.HasWifi || x.HasPing) && wifiAdapters.Any(x => !x.SoftwareRadioOn && x.HardwareRadioOn));
        private static bool IsBlockedByDifferentWifi(PowerDevice device, Dictionary<string, PowerDevice> byId, string routeAdapterId, IReadOnlyList<WifiAdapterState> wifiAdapters, out bool connectedToDifferentWifi)
        {
            connectedToDifferentWifi = false;
            if (string.IsNullOrEmpty(routeAdapterId) || !Guid.TryParse(routeAdapterId, out var routeGuid))
                return false;
            var wifiAdapter = wifiAdapters.FirstOrDefault(x => x.InterfaceId == routeGuid);
            if (wifiAdapter == null)
                return false;
            if (!TryGetWifiConstraint(device, byId, out var requiredSsid, out var requiredBssid))
                return false;
            if (!wifiAdapter.IsConnected)
                return true;
            if (!string.Equals(wifiAdapter.ConnectedSsid, requiredSsid, StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrEmpty(requiredBssid) && !string.Equals(wifiAdapter.ConnectedBssid, requiredBssid, StringComparison.OrdinalIgnoreCase)))
            {
                connectedToDifferentWifi = true;
                return true;
            }
            return false;
        }
        private static bool TryGetWifiConstraint(PowerDevice device, Dictionary<string, PowerDevice> byId, out string ssid, out string bssid)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var current = device;
            while (current != null && seen.Add(current.Id))
            {
                if (!string.IsNullOrEmpty(current.WifiSsid))
                {
                    ssid = current.WifiSsid;
                    bssid = current.WifiBssid;
                    return true;
                }
                current = string.IsNullOrEmpty(current.ConnectedToDeviceId) || !byId.TryGetValue(current.ConnectedToDeviceId, out var parent) ? null : parent;
            }
            ssid = string.Empty;
            bssid = string.Empty;
            return false;
        }
        private static int CountIndependentEnabled(IReadOnlyList<PowerDevice> devices)
        {
            var byId = devices.ToDictionary(x => x.Id, StringComparer.Ordinal);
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
        private static TimeSpan Later(TimeSpan first, TimeSpan second) => first > second ? first : second;
        private static TimeSpan Earliest(TimeSpan delay, TimeSpan? moment, TimeSpan now) => moment.HasValue && moment.Value - now < delay ? moment.Value - now : delay;
        private static PowerGuardSettings Copy(PowerGuardSettings settings) => PowerGuardSettings.FromJson(settings.ToJson());

        /// <summary>Performs one step of the watcher: applies the requests received since the previous step, checks the devices when it is time to, and publishes the new <see cref="Status"/>.</summary>
        /// <returns>The time after which the next step is to be performed.</returns>
        public TimeSpan Tick()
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
            _stateArgument = string.Empty;
            var delay = Evaluate(now);
            if (_pauseUntil.HasValue && _state != MonitorState.Disabled && _state != MonitorState.ShuttingDown)
                _state = MonitorState.Paused;
            else if (_manual != null && (_state == MonitorState.AllDown || _state == MonitorState.Checking))
                _state = _manual.FinalShown ? MonitorState.FinalWarning : MonitorState.Manual;
            Publish();
            return delay < _minimumDelay ? _minimumDelay : delay;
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
                _checkPhase = CheckPhase.Idle;
                _wakeAttemptedInCycle = false;
            });
        }
        /// <summary>Pauses the warning and the shutdown. The devices are still checked. When the pause ends, the outage count starts again.</summary>
        /// <param name="duration">The length of the pause; it is limited to one week.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
        public void Pause(TimeSpan duration)
        {
            if (duration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(duration));
            var limited = duration.TotalMinutes > _maximumPauseMinutes ? TimeSpan.FromMinutes(_maximumPauseMinutes) : duration;
            Post(now => ApplyPause(limited, now));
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
        /// <inheritdoc/>
        public void Dispose() => _wake.Dispose();



        private enum CheckPhase
        {
            Idle = 0,
            Scanning = 1,
            WaitingWakeSettle = 2
        }

        private sealed class ManualMode
        {
            public ManualMode(TimeSpan? forceAt, TimeSpan? finalAt)
            {
                ForceAt = forceAt;
                FinalAt = finalAt;
            }



            public TimeSpan? ForceAt { get; }
            public TimeSpan? FinalAt { get; }
            public TimeSpan? ClosedAt { get; set; }
            public bool FinalShown { get; set; }
        }
    }
}