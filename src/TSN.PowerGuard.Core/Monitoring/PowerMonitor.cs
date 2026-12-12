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
    /// The watcher: decides from the responses of the monitored devices whether mains power is on, switches between
    /// the Wi-Fi connection points, and warns the user and shuts the computer down during a power outage.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mains power is assumed to be on while any connection point or witness responds. When none responds, the Wi-Fi
    /// connection points are tried in order; when still none responds for the outage threshold, the warning is shown
    /// and the computer is shut down at the end of its countdown.
    /// </para>
    /// <para>
    /// The watcher never waits or blocks beyond a ping: <see cref="Tick"/> does one step and returns the time after
    /// which it wants to be called again. <see cref="Tick"/> and <see cref="Run(CancellationToken)"/> must be called
    /// from one thread; all other members may be called from any thread and take effect at the next step.
    /// </para>
    /// </remarks>
    public sealed class PowerMonitor : IDisposable
    {
        /// <summary>Initializes a watcher.</summary>
        /// <param name="settings">The settings. A copy is taken.</param>
        /// <param name="clock">The time source.</param>
        /// <param name="pinger">Checks whether devices respond.</param>
        /// <param name="wifi">The Wi-Fi operations.</param>
        /// <param name="adapters">The network adapter queries.</param>
        /// <param name="log">The event log.</param>
        /// <param name="shutdown">Shuts the computer down.</param>
        /// <param name="presenter">Makes sure that a warning can be seen.</param>
        /// <param name="uptime">The time since the computer started. Protection becomes active when the arming delay has passed since then, or earlier when a device responds.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public PowerMonitor(PowerGuardSettings settings, IClock clock, IPinger pinger, IWifiClient wifi, INetworkAdapters adapters, IEventLog log, ISystemShutdown shutdown, IAlertPresenter presenter, TimeSpan uptime)
        {
            _settings = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _pinger = pinger ?? throw new ArgumentNullException(nameof(pinger));
            _wifi = wifi ?? throw new ArgumentNullException(nameof(wifi));
            _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
            _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            _commands = new ConcurrentQueue<Action<TimeSpan>>();
            _wake = new AutoResetEvent(false);
            _uplinkAdapters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _devices = Array.Empty<DeviceStatus>();
            _stateArgument = string.Empty;
            _armFrom = _clock.Elapsed - uptime;
            _status = new MonitorStatus(_clock.Now, MonitorState.None, null, false, _settings.TestMode, null, _devices, null, null, null, AlertKind.None, null);
        }



        private const int _pingAttempts = 2;
        private const int _maximumPauseMinutes = 10080;
        private const string _nameSeparator = ", ";
        private const string _timeFormat = "HH:mm:ss";

        private static readonly TimeSpan _minimumDelay = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan _alertPoll = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan _connectPoll = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan _failoverRetry = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan _failbackScanInterval = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan _failbackBlock = TimeSpan.FromMinutes(10);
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
        private readonly ConcurrentQueue<Action<TimeSpan>> _commands;
        private readonly AutoResetEvent _wake;
        private readonly HashSet<string> _uplinkAdapters;
        private PowerGuardSettings _settings;
        private volatile MonitorStatus _status;
        private IReadOnlyList<DeviceStatus> _devices;
        private MonitorState _state;
        private string _stateArgument;
        private MonitorState _powerState;
        private bool _started;
        private bool _armed;
        private bool _networkOff;
        private bool _notConfiguredLogged;
        private bool _wasPaused;
        private bool _finalStopped;
        private int _failoverCount;
        private TimeSpan _armFrom;
        private TimeSpan? _downSince;
        private TimeSpan? _lastFailover;
        private TimeSpan? _pauseUntil;
        private TimeSpan? _warningDeadline;
        private TimeSpan? _shutdownRequestedAt;
        private TimeSpan? _primarySeenSince;
        private TimeSpan? _failbackBlockedUntil;
        private TimeSpan? _lastScan;
        private ManualMode _manual;
        private SwitchOperation _switch;

        /// <summary>Occurs when <see cref="Status"/> has changed. It is raised on the thread that runs the watcher; handlers must return quickly.</summary>
        public event EventHandler StatusChanged;

        private TimeSpan PollInterval => TimeSpan.FromSeconds(_settings.PollSeconds);
        private bool IsLocalNetworkOff => _uplinkAdapters.Count > 0 && !_uplinkAdapters.Any(_adapters.IsUsable);
        /// <summary>Gets the latest snapshot of the watcher.</summary>
        public MonitorStatus Status => _status;



        private void Post(Action<TimeSpan> command)
        {
            _commands.Enqueue(command);
            _wake.Set();
        }
        private void ResetOutage()
        {
            _downSince = null;
            _lastFailover = null;
            _failoverCount = 0;
            _warningDeadline = null;
            _manual = null;
            _finalStopped = false;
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
            _switch = null;
            _armed = false;
            _armFrom = now;
            _powerState = MonitorState.None;
            _primarySeenSince = null;
            if (_settings.Enabled)
                _log.Write(EventIds.SystemResumed, _settings.ArmAfterSeconds);
        }
        private void ChooseManual(TimeSpan now)
        {
            TimeSpan? forceAt = null;
            TimeSpan? finalAt = null;
            if (_settings.ForceShutdownAtUpsLimit && !_finalStopped)
            {
                forceAt = Later(_downSince.Value + TimeSpan.FromSeconds(_settings.UpsRuntimeSeconds - _settings.UpsLimitMarginSeconds), now + _earliestForcedShutdown);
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
            _status = new MonitorStatus(time, _state, _stateArgument, _armed, _settings.TestMode, _wifi.CurrentProfile, _devices, ToLocal(_downSince, elapsed, time), ToLocal(_pauseUntil, elapsed, time), ToLocal(shutdownAt, elapsed, time), alert, shutdownAt.HasValue ? (int?)Math.Max(0, (int)Math.Ceiling((shutdownAt.Value - elapsed).TotalSeconds)) : null);
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        private void RememberAdapters(IEnumerable<DeviceStatus> up)
        {
            foreach (var id in up.Where(x => x.Role == DeviceRole.Uplink).Select(x => _adapters.FindAdapter(x.Address)).Where(x => !string.IsNullOrEmpty(x)))
                _uplinkAdapters.Add(id);
        }
        private void FailTarget(SwitchOperation operation, TimeSpan now)
        {
            var target = operation.Target;
            operation.Target = null;
            if (operation.Kind == SwitchKind.Failover)
            {
                if (operation.Verbose)
                    _log.Write(EventIds.ConnectFailed, target.Name);
            }
            else if (operation.Kind == SwitchKind.Failback)
            {
                _log.Write(EventIds.FailbackFailed, target.Name);
                _failbackBlockedUntil = now + _failbackBlock;
                operation.Kind = SwitchKind.Restore;
                var previous = _settings.GetMonitoredUplinks().FirstOrDefault(x => x.IsSwitchable && IsSameProfile(x.WifiProfile, operation.PreviousProfile));
                if (previous != null)
                    operation.Candidates.Enqueue(previous);
            }
        }
        private bool IsConnected(Uplink target) => IsSameProfile(_wifi.CurrentProfile, target.WifiProfile) && _pinger.Ping(new[] { target.Address }, _settings.PingTimeoutMs, _pingAttempts)[0];
        private bool IsFailoverCandidate(Uplink candidate, bool verbose)
        {
            if (!_wifi.IsAvailable || IsSameProfile(_wifi.CurrentProfile, candidate.WifiProfile))
                return false;
            if (!_wifi.IsProfileInRange(candidate.WifiProfile))
            {
                if (verbose)
                    _log.Write(EventIds.NotInRange, candidate.Name, candidate.WifiProfile);
                return false;
            }
            if (verbose)
                _log.Write(EventIds.Connecting, candidate.Name, candidate.WifiProfile);
            return true;
        }
        private bool StartFailoverIfDue(IReadOnlyList<Uplink> uplinks, TimeSpan now)
        {
            if (now - _downSince.Value < TimeSpan.FromSeconds(_settings.FailoverSeconds) || (_lastFailover.HasValue && now - _lastFailover.Value < _failoverRetry))
                return false;
            _lastFailover = now;
            var verbose = _failoverCount++ == 0;
            var candidates = uplinks.Where(x => x.IsSwitchable).ToArray();
            if (candidates.Length == 0 || !_wifi.IsAvailable)
                return false;
            _wifi.Scan();
            _switch = new SwitchOperation(SwitchKind.Failover, candidates, verbose, null, now + _scanWait);
            return true;
        }
        private bool StartFailbackIfDue(Uplink primary, TimeSpan now)
        {
            if (!_settings.FailbackEnabled || !primary.IsSwitchable)
            {
                _primarySeenSince = null;
                return false;
            }
            if ((_failbackBlockedUntil.HasValue && now < _failbackBlockedUntil.Value) || !_wifi.IsAvailable)
                return false;
            var current = _wifi.CurrentProfile;
            if (string.IsNullOrEmpty(current) || IsSameProfile(current, primary.WifiProfile))
            {
                _primarySeenSince = null;
                return false;
            }
            if (!_lastScan.HasValue || now - _lastScan.Value >= _failbackScanInterval)
            {
                _wifi.Scan();
                _lastScan = now;
            }
            if (!_wifi.IsProfileInRange(primary.WifiProfile))
            {
                _primarySeenSince = null;
                return false;
            }
            if (!_primarySeenSince.HasValue)
            {
                _primarySeenSince = now;
                return false;
            }
            if (now - _primarySeenSince.Value < TimeSpan.FromSeconds(_settings.FailbackStableSeconds))
                return false;
            _primarySeenSince = null;
            _log.Write(EventIds.FailbackStarted, primary.Name);
            _switch = new SwitchOperation(SwitchKind.Failback, new[] { primary }, false, current, now);
            return true;
        }
        private DeviceStatus[] Probe(IReadOnlyList<Uplink> uplinks)
        {
            var witnesses = _settings.GetMonitoredWitnesses();
            var results = _pinger.Ping(uplinks.Select(x => x.Address).Concat(witnesses.Select(x => x.Address)).ToArray(), _settings.PingTimeoutMs, _pingAttempts);
            return uplinks.Select((x, i) => new DeviceStatus(x.Name, x.Address, DeviceRole.Uplink, i, results[i])).Concat(witnesses.Select((x, i) => new DeviceStatus(x.Name, x.Address, DeviceRole.Witness, -1, results[uplinks.Count + i]))).ToArray();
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
                _lastFailover = null;
                _state = MonitorState.AllDown;
                return PollInterval;
            }
            _log.Write(EventIds.ShuttingDown);
            _switch = null;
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
            if (!_downSince.HasValue)
                return PollInterval;
            var delay = Earliest(PollInterval, _lastFailover.HasValue ? _lastFailover.Value + _failoverRetry : _downSince.Value + TimeSpan.FromSeconds(_settings.FailoverSeconds), now);
            if (_pauseUntil.HasValue)
                return delay;
            if (_manual != null)
                return UpdateManual(delay, now);
            var threshold = _downSince.Value + TimeSpan.FromSeconds(_settings.OutageSeconds);
            return now < threshold ? Earliest(delay, threshold, now) : ShowWarning(EventIds.WarningShown, now, _settings.OutageSeconds);
        }
        private TimeSpan CompleteSwitch(SwitchOperation operation)
        {
            _switch = null;
            if (operation.Kind == SwitchKind.Failover)
                _log.Write(EventIds.Connected, operation.Target.Name);
            else if (operation.Kind == SwitchKind.Failback)
                _log.Write(EventIds.FailbackSucceeded, operation.Target.Name);
            _state = MonitorState.Switched;
            _stateArgument = operation.Target.Name;
            return PollInterval;
        }
        private TimeSpan KeepSwitching(Uplink target)
        {
            _state = MonitorState.Switching;
            _stateArgument = target.Name;
            return _connectPoll;
        }
        private TimeSpan ContinueSwitch(TimeSpan now)
        {
            var operation = _switch;
            if (operation.Target == null && now < operation.ReadyAt)
            {
                _state = operation.Kind == SwitchKind.Failover ? MonitorState.AllDown : _powerState;
                return operation.ReadyAt - now;
            }
            if (operation.Target != null)
            {
                if (IsConnected(operation.Target))
                    return CompleteSwitch(operation);
                if (now < operation.Deadline)
                    return KeepSwitching(operation.Target);
                FailTarget(operation, now);
            }
            while (operation.Candidates.Count > 0)
            {
                var candidate = operation.Candidates.Dequeue();
                if (operation.Kind == SwitchKind.Failover && !IsFailoverCandidate(candidate, operation.Verbose))
                    continue;
                operation.Target = candidate;
                if (_wifi.Connect(candidate.WifiProfile))
                {
                    operation.Deadline = now + TimeSpan.FromSeconds(_settings.ConnectTimeoutSeconds);
                    return KeepSwitching(candidate);
                }
                FailTarget(operation, now);
            }
            _switch = null;
            if (operation.Kind == SwitchKind.Failover)
            {
                _state = MonitorState.AllDown;
                return CheckOutage(now);
            }
            _state = _powerState;
            return PollInterval;
        }
        private TimeSpan EvaluatePowerOn(Uplink primary, DeviceStatus[] up, bool primaryUp, TimeSpan now)
        {
            var upNames = string.Join(_nameSeparator, up.Select(x => x.Name));
            if (_warningDeadline.HasValue)
                _log.Write(EventIds.RecoveredDuringWarning, upNames);
            else if (_downSince.HasValue)
                _log.Write(EventIds.OutageEnded, upNames, (int)(now - _downSince.Value).TotalSeconds);
            ResetOutage();
            var state = primaryUp ? MonitorState.Normal : up.Any(x => x.Role == DeviceRole.Uplink) ? MonitorState.OnBackup : MonitorState.WitnessOnly;
            if (state != _powerState)
            {
                if (state == MonitorState.OnBackup)
                    _log.Write(EventIds.PrimaryDown, primary.Name, upNames);
                else if (state == MonitorState.WitnessOnly)
                    _log.Write(EventIds.WitnessOnly, upNames);
                else if (_powerState != MonitorState.None)
                    _log.Write(EventIds.PrimaryUp, primary.Name);
                _powerState = state;
            }
            _state = state;
            return StartFailbackIfDue(primary, now) ? ContinueSwitch(now) : PollInterval;
        }
        private TimeSpan EvaluateOutage(IReadOnlyList<Uplink> uplinks, int witnessCount, TimeSpan now)
        {
            _powerState = MonitorState.None;
            if (!_downSince.HasValue)
            {
                _downSince = now;
                _log.Write(EventIds.AllDown, uplinks.Count, witnessCount);
            }
            if (_warningDeadline.HasValue)
            {
                _state = MonitorState.Warning;
                return now < _warningDeadline.Value ? Earliest(_alertPoll, _warningDeadline, now) : ShutDown(now);
            }
            _state = MonitorState.AllDown;
            return StartFailoverIfDue(uplinks, now) ? ContinueSwitch(now) : CheckOutage(now);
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
            var uplinks = _settings.GetMonitoredUplinks();
            if (!_settings.Enabled)
            {
                if (_warningDeadline.HasValue)
                    _log.Write(EventIds.DisabledDuringWarning);
                return Suspend(MonitorState.Disabled);
            }
            if (uplinks.Count == 0)
            {
                if (!_notConfiguredLogged)
                    _log.Write(EventIds.NotConfigured);
                _notConfiguredLogged = true;
                return Suspend(MonitorState.NotConfigured);
            }
            if (!_settings.TestMode && IsLocalNetworkOff)
            {
                if (!_networkOff)
                    _log.Write(EventIds.LocalNetworkOff);
                _networkOff = true;
                _armed = false;
                return Suspend(MonitorState.LocalNetworkOff);
            }
            _notConfiguredLogged = false;
            if (_networkOff)
            {
                _log.Write(EventIds.LocalNetworkOn, _settings.ArmAfterSeconds);
                _networkOff = false;
                _armFrom = now;
            }
            var devices = Probe(uplinks);
            var up = devices.Where(x => x.IsUp).ToArray();
            _devices = devices;
            now = _clock.Elapsed;
            if (up.Length > 0)
                RememberAdapters(up);
            if (!_armed && up.Length > 0)
            {
                _armed = true;
                _log.Write(EventIds.ArmedByResponse, string.Join(_nameSeparator, up.Select(x => x.Name)));
            }
            else if (!_armed && now - _armFrom >= TimeSpan.FromSeconds(_settings.ArmAfterSeconds))
            {
                _armed = true;
                _log.Write(EventIds.ArmedByDelay, (int)(now - _armFrom).TotalSeconds);
            }
            if (_armed)
                return up.Length > 0 ? EvaluatePowerOn(uplinks[0], up, devices[0].IsUp, now) : EvaluateOutage(uplinks, devices.Length - uplinks.Count, now);
            _state = MonitorState.Arming;
            return PollInterval;
        }

        private static bool IsSameProfile(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        private static DateTime? ToLocal(TimeSpan? moment, TimeSpan elapsed, DateTime time) => moment.HasValue ? time + (moment.Value - elapsed) : (DateTime?)null;
        private static TimeSpan Later(TimeSpan first, TimeSpan second) => first > second ? first : second;
        private static TimeSpan Earliest(TimeSpan delay, TimeSpan? moment, TimeSpan now) => moment.HasValue && moment.Value - now < delay ? moment.Value - now : delay;
        private static PowerGuardSettings Copy(PowerGuardSettings settings) => PowerGuardSettings.FromJson(settings.ToJson());

        /// <summary>Performs one step of the watcher: applies the requests received since the previous step, checks the devices when it is time to, and publishes the new <see cref="Status"/>.</summary>
        /// <returns>The time after which the next step is to be performed.</returns>
        public TimeSpan Tick()
        {
            var now = _clock.Elapsed;
            if (!_started && _settings.GetMonitoredUplinks().Count == 1)
                _log.Write(EventIds.SingleUplink);
            _started = true;
            while (_commands.TryDequeue(out var command))
                command(now);
            UpdatePause(now);
            _state = MonitorState.None;
            _stateArgument = string.Empty;
            var delay = _switch != null ? ContinueSwitch(now) : Evaluate(now);
            if (_pauseUntil.HasValue && _state != MonitorState.Disabled && _state != MonitorState.ShuttingDown)
                _state = MonitorState.Paused;
            else if (_manual != null && _state == MonitorState.AllDown)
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
        /// <summary>Replaces the settings. A switch to another connection point that is in progress is abandoned.</summary>
        /// <param name="settings">The new settings. A copy is taken.</param>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public void ApplySettings(PowerGuardSettings settings)
        {
            var copy = Copy(settings ?? throw new ArgumentNullException(nameof(settings)));
            Post(_ =>
            {
                _settings = copy;
                _switch = null;
            });
        }
        /// <summary>Pauses the warning and the shutdown. The devices are still checked, and switching between connection points goes on. When the pause ends, the outage count starts again.</summary>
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



        private enum SwitchKind
        {
            None = 0,
            Failover = 1,
            Failback = 2,
            Restore = 3
        }

        private sealed class SwitchOperation
        {
            public SwitchOperation(SwitchKind kind, IEnumerable<Uplink> candidates, bool verbose, string previousProfile, TimeSpan readyAt)
            {
                Kind = kind;
                Candidates = new Queue<Uplink>(candidates);
                Verbose = verbose;
                PreviousProfile = previousProfile;
                ReadyAt = readyAt;
            }



            public SwitchKind Kind { get; set; }
            public Queue<Uplink> Candidates { get; }
            public bool Verbose { get; }
            public string PreviousProfile { get; }
            public TimeSpan ReadyAt { get; }
            public Uplink Target { get; set; }
            public TimeSpan Deadline { get; set; }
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