using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Logging;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Service
{
    /// <summary>
    /// Everything the service runs: the watcher on its own thread, the settings, the event log and the named pipe
    /// over which the applications of the signed-in users follow the status and send their requests.
    /// </summary>
    /// <remarks>
    /// The settings file is written only here. An application sends the settings it wants saved; they are validated
    /// again before they are written, so the file never holds settings the watcher cannot run with.
    /// Changing the settings, pausing outside a warning and trusting a device are allowed only to members of the
    /// Administrators group; every signed-in user can answer a warning, so that protection never depends on who is at
    /// the computer.
    /// </remarks>
    internal sealed class ServiceHost : IDisposable
    {
        public ServiceHost()
        {
            _gate = new object();
            _bootTime = SystemClock.BootTime;
            _log = new EventLogFile(AppPaths.LogFile, AppPaths.OldLogFile, () => DateTime.Now);
            _refusals = new RefusedRequestLog(_log, () => _uptime.Elapsed);
            _settings = LoadSettings(out _migratedLegacy, out _settingsUnread, out _settingsFromCopy);
            ApplyPresentation(_settings);
            var clock = new SystemClock();
            var pinger = new Pinger();
            var wifi = new WlanClient();
            var adapters = new NetworkAdapters();
            _server = new IpcServer(AppPaths.PipeName);
            _launcher = new SessionLauncher(_server, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _applicationFile));
            _monitor = new PowerMonitor(_settings, clock, pinger, wifi, adapters, _log, new SystemShutdown(() => _translator[_shutdownCommentKey]), _launcher, new FileAdapterStateStore(AppPaths.StateFile), new FileLearnedDeviceStore(AppPaths.LearnedDevicesFile), new LanSweeper(), SystemClock.Uptime);
            _internetMonitor = new InternetMonitor(_settings, clock, pinger, wifi, adapters, _log, new FileMetricStateStore(AppPaths.StateFile));
            _cancellation = new CancellationTokenSource();
            _thread = new Thread(Watch) { IsBackground = true, Name = nameof(PowerMonitor) };
            _internetThread = new Thread(WatchInternet) { IsBackground = true, Name = nameof(InternetMonitor) };
            _settingsTimer = new Timer(OnSettingsRetry);
        }



        private const string _applicationFile = "TSN.PowerGuard.exe";
        private const string _shutdownCommentKey = "shutdown.comment";
        private const string _firstDeviceName = "Modem";
        private const int _versionFieldCount = 3;

        private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan _settingsRetry = TimeSpan.FromSeconds(5);
        private static readonly string _serviceVersion = typeof(ServiceHost).Assembly.GetName().Version.ToString(_versionFieldCount);

        private readonly object _gate;
        private readonly DateTime _bootTime;
        private readonly EventLogFile _log;
        private readonly RefusedRequestLog _refusals;
        private readonly Stopwatch _uptime = Stopwatch.StartNew();
        private readonly IpcServer _server;
        private readonly SessionLauncher _launcher;
        private readonly PowerMonitor _monitor;
        private readonly InternetMonitor _internetMonitor;
        private readonly CancellationTokenSource _cancellation;
        private readonly Thread _thread;
        private readonly Thread _internetThread;
        private readonly Timer _settingsTimer;
        private readonly bool _migratedLegacy;
        private readonly bool _settingsFromCopy;
        private volatile Translator _translator;
        private PowerGuardSettings _settings;
        private DateTime? _savedPowerPause;
        private DateTime? _savedInternetPause;
        private bool _savedPauseEndsWithPower;
        private bool _settingsUnread;
        private int _state;



        private void ApplyPresentation(PowerGuardSettings settings)
        {
            _translator = Translator.Load(AppPaths.LanguageDirectory, settings.Language, CultureInfo.InstalledUICulture);
            _log.Translator = _translator;
            _log.MaxKilobytes = settings.LogMaxKB;
        }
        private void Watch() => _monitor.Run(_cancellation.Token);
        private void WatchInternet() => _internetMonitor.Run(_cancellation.Token);
        private MonitorStatus CombinedStatus() => _monitor.Status.WithInternet(_internetMonitor.Status);
        private void Save(IpcChannel channel, PowerGuardSettings settings)
        {
            var validation = SettingsValidator.Validate(settings);
            if (validation.IsValid)
                try
                {
                    lock (_gate)
                    {
                        SettingsFile.Save(AppPaths.ConfigFile, settings);
                        SaveSettingsCopy(settings);
                        _settings = settings;
                        _settingsUnread = false;
                        ApplyPresentation(settings);
                    }
                    _monitor.ApplySettings(settings);
                    _internetMonitor.ApplySettings(settings);
                    _log.Write(EventIds.SettingsSaved);
                    _server.Broadcast(IpcMessage.Settings(settings, _serviceVersion));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    _log.Write(EventIds.SettingsSaveFailed, ex.GetType().Name + ": " + ex.Message);
                    channel.Send(IpcMessage.SaveFailed());
                    return;
                }
            channel.Send(IpcMessage.SaveResult(validation));
        }
        /// <summary>Reads the settings file again when it could not be read at startup, for example because another program held it open. Without this the service would keep running with its copy of the settings, or without any device to watch if there is none.</summary>
        private void OnSettingsRetry(object state)
        {
            lock (_gate)
            {
                if (_state == 2)
                    return;
                if (!_settingsUnread)
                {
                    _settingsTimer.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }
                var settings = LoadSettings(out var migratedLegacy, out var unread, out _);
                if (unread)
                    return;
                _settingsUnread = false;
                _settings = settings;
                ApplyPresentation(settings);
                _monitor.ApplySettings(settings);
                _internetMonitor.ApplySettings(settings);
                _log.Write(EventIds.SettingsReadLater);
                if (migratedLegacy)
                    _log.Write(EventIds.SettingsMigrated);
                _server.Broadcast(IpcMessage.Settings(settings, _serviceVersion));
            }
        }
        private void OnFaultChanged(object sender, EventArgs e)
        {
            var fault = _server.Fault;
            if (fault == null)
                _log.Write(EventIds.ChannelOpened);
            else
                _log.Write(EventIds.ChannelBlocked, fault);
        }
        private void OnStatusChanged(object sender, EventArgs e)
        {
            _refusals.Flush();
            _log.Flush();
            MonitorStatus status;
            lock (_gate)
            {
                status = CombinedStatus();
                _server.Broadcast(IpcMessage.Status(status));
                var endsWithPower = _monitor.PauseEndsWhenPowerReturns;
                if (status.PausedUntil == _savedPowerPause && status.InternetPausedUntil == _savedInternetPause && endsWithPower == _savedPauseEndsWithPower)
                    return;
                _savedPowerPause = status.PausedUntil;
                _savedInternetPause = status.InternetPausedUntil;
                _savedPauseEndsWithPower = endsWithPower;
            }
            WatcherStateFile.SavePauses(AppPaths.StateFile, _savedPowerPause, _savedInternetPause, _bootTime, _savedPauseEndsWithPower);
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e)
        {
            switch (e.Message.Type)
            {
                case IpcMessageTypes.Pause when !e.Channel.IsAdministrator && _monitor.Status.Alert == AlertKind.None:
                case IpcMessageTypes.PauseInternet when !e.Channel.IsAdministrator:
                case IpcMessageTypes.PauseBoth when !e.Channel.IsAdministrator:
                case IpcMessageTypes.TrustDevice when !e.Channel.IsAdministrator:
                    _refusals.Write(e.Message.Type, e.Channel.SessionId);
                    break;
                case IpcMessageTypes.SaveSettings when !e.Channel.IsAdministrator:
                    _refusals.Write(e.Message.Type, e.Channel.SessionId);
                    e.Channel.Send(IpcMessage.SaveRefused());
                    break;
                case IpcMessageTypes.Hello:
                    e.Channel.Send(IpcMessage.Access(e.Channel.IsAdministrator));
                    lock (_gate)
                        e.Channel.Send(IpcMessage.Settings(_settings, _serviceVersion));
                    e.Channel.Send(IpcMessage.Status(CombinedStatus()));
                    break;
                case IpcMessageTypes.Pause when e.Message.TryGetMinutes(out var minutes):
                    if (e.Channel.IsAdministrator)
                        _monitor.Pause(TimeSpan.FromMinutes(minutes));
                    else
                        _monitor.PauseWarning(TimeSpan.FromMinutes(minutes));
                    break;
                case IpcMessageTypes.Resume:
                    _monitor.Resume();
                    break;
                case IpcMessageTypes.PauseInternet when e.Message.TryGetMinutes(out var internetMinutes):
                    _internetMonitor.Pause(TimeSpan.FromMinutes(internetMinutes));
                    break;
                case IpcMessageTypes.ResumeInternet:
                    _internetMonitor.Resume();
                    break;
                case IpcMessageTypes.PauseBoth when e.Message.TryGetMinutes(out var bothMinutes):
                    _monitor.Pause(TimeSpan.FromMinutes(bothMinutes));
                    _internetMonitor.Pause(TimeSpan.FromMinutes(bothMinutes));
                    break;
                case IpcMessageTypes.ResumeBoth:
                    _monitor.Resume();
                    _internetMonitor.Resume();
                    break;
                case IpcMessageTypes.Answer when e.Message.TryGetAnswer(out var answer):
                    _monitor.Answer(answer);
                    break;
                case IpcMessageTypes.SmallWindowClosed:
                    _monitor.NotifySmallWindowClosed();
                    break;
                case IpcMessageTypes.TrustDevice:
                    _monitor.TrustDevice(e.Message.DeviceId);
                    break;
                case IpcMessageTypes.SaveSettings when e.Message.TryGetSettings(out var settings):
                    Save(e.Channel, settings);
                    break;
            }
        }

        /// <summary>Writes the copy of the settings that is used when the settings file cannot be read. The settings file itself was written or read before, so a copy that cannot be written is not a failure.</summary>
        private static void SaveSettingsCopy(PowerGuardSettings settings)
        {
            try
            {
                SettingsFile.SaveCopy(AppPaths.ConfigCopyFile, settings);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
        private static PowerGuardSettings LoadSettings(out bool migratedLegacy, out bool unread, out bool isCopy)
        {
            migratedLegacy = false;
            unread = false;
            isCopy = false;
            if (File.Exists(AppPaths.ConfigFile))
            {
                if (!SettingsFile.TryLoad(AppPaths.ConfigFile, out var loaded, out migratedLegacy))
                {
                    unread = true;
                    isCopy = File.Exists(AppPaths.ConfigCopyFile) && SettingsFile.TryLoad(AppPaths.ConfigCopyFile, out loaded);
                    return isCopy ? loaded : new PowerGuardSettings();
                }
                if (migratedLegacy)
                    try
                    {
                        SettingsFile.BackupLegacyIfNeeded(AppPaths.ConfigFile, AppPaths.LegacyConfigBackupFile);
                        SettingsFile.Save(AppPaths.ConfigFile, loaded);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                    }
                SaveSettingsCopy(loaded);
                return loaded;
            }
            var settings = new PowerGuardSettings();
            var gateway = NetworkAdapters.GetDefaultGateway();
            if (gateway != null)
                settings.Devices = new[] { new PowerDevice(null, _firstDeviceName, true, true, gateway, string.Empty, false, string.Empty, string.Empty, false, string.Empty) };
            try
            {
                SettingsFile.Save(AppPaths.ConfigFile, settings);
                SaveSettingsCopy(settings);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return settings;
        }

        /// <summary>Starts the watchers and accepts the applications.</summary>
        /// <param name="reopensApplications"><see langword="true"/> to start the application in the sessions in which it was running when the service was last stopped.</param>
        public void Start(bool reopensApplications)
        {
            if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
                return;
            _log.Write(EventIds.WatcherStarted, _serviceVersion);
            if (_migratedLegacy)
                _log.Write(EventIds.SettingsMigrated);
            if (_settingsUnread)
            {
                _log.Write(_settingsFromCopy ? EventIds.SettingsCopyUsed : EventIds.SettingsUnreadable, (int)_settingsRetry.TotalSeconds);
                _settingsTimer.Change(_settingsRetry, _settingsRetry);
            }
            var powerPause = WatcherStateFile.LoadPowerPause(AppPaths.StateFile, DateTime.Now, _bootTime);
            if (powerPause.HasValue)
                _monitor.Pause(powerPause.Value, WatcherStateFile.LoadPowerPauseEndsWithPower(AppPaths.StateFile));
            var internetPause = WatcherStateFile.LoadInternetPause(AppPaths.StateFile, DateTime.Now, _bootTime);
            if (internetPause.HasValue)
                _internetMonitor.Pause(internetPause.Value);
            _monitor.StatusChanged += OnStatusChanged;
            _internetMonitor.StatusChanged += OnStatusChanged;
            _server.MessageReceived += OnMessageReceived;
            _server.FaultChanged += OnFaultChanged;
            _server.Start();
            _thread.Start();
            _internetThread.Start();
            var sessions = ApplicationSessionsFile.Take(AppPaths.SessionsFile, _bootTime);
            if (reopensApplications)
                _launcher.Reopen(sessions);
        }
        public void NotifyResumed() => _monitor.NotifyResumed();
        public void Dispose()
        {
            var state = Interlocked.Exchange(ref _state, 2);
            if (state == 2)
                return;
            lock (_gate)
            {
                _settingsUnread = false;
                _settingsTimer.Dispose();
            }
            if (state == 1)
                ApplicationSessionsFile.Save(AppPaths.SessionsFile, _server.Sessions, _bootTime);
            _cancellation.Cancel();
            var threadsStopped = state != 1 || (_thread.Join(_stopTimeout) && _internetThread.Join(_stopTimeout));
            if (state == 1 && threadsStopped)
                _log.Write(EventIds.WatcherStopped);
            _monitor.StatusChanged -= OnStatusChanged;
            _internetMonitor.StatusChanged -= OnStatusChanged;
            _server.MessageReceived -= OnMessageReceived;
            _server.FaultChanged -= OnFaultChanged;
            _server.Dispose();
            if (state == 0 || (!_thread.IsAlive && !_internetThread.IsAlive))
            {
                _monitor.Dispose();
                _internetMonitor.Dispose();
                _cancellation.Dispose();
            }
        }
    }
}