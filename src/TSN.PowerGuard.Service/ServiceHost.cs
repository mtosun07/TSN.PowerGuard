using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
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
            _saveGate = new object();
            _bootTime = SystemClock.BootTime;
            _log = new EventLogFile(AppPaths.LogFile, AppPaths.OldLogFile, () => DateTime.Now);
            _refusals = new RefusedRequestLog(_log, () => _uptime.Elapsed);
            if (!AppPaths.IsCustomData)
                DataFolder.Protect(AppPaths.DataDirectory);
            _loaded = LoadSettings();
            _settings = _loaded.Settings;
            _settingsUnread = _loaded.IsUnread;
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
        private static readonly TimeSpan _pauseTolerance = TimeSpan.FromSeconds(2);
        private static readonly string _serviceVersion = typeof(ServiceHost).Assembly.GetName().Version.ToString(_versionFieldCount);

        private readonly object _gate;
        /// <summary>Held while settings are written, applied and sent, so that the file, the watchers and the applications end up with the same settings. It is always taken before <see cref="_gate"/>.</summary>
        private readonly object _saveGate;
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
        private readonly LoadedSettings _loaded;
        private volatile Translator _translator;
        private PowerGuardSettings _settings;
        private DateTime? _savedPowerPause;
        private DateTime? _savedInternetPause;
        private bool _savedPauseEndsWithPower;
        private bool _settingsUnread;
        private bool _folderRefused;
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
                    lock (_saveGate)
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
            lock (_saveGate)
            lock (_gate)
            {
                if (_state == 2)
                    return;
                if (!_settingsUnread)
                {
                    _settingsTimer.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }
                var loaded = LoadSettings();
                if (loaded.IsUnread)
                    return;
                var settings = loaded.Settings;
                _settingsUnread = false;
                _settings = settings;
                ApplyPresentation(settings);
                _monitor.ApplySettings(settings);
                _internetMonitor.ApplySettings(settings);
                _log.Write(loaded.EventId ?? EventIds.SettingsReadLater);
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
        /// <summary>Reports once when the data folder can no longer be used. The event log lies in that folder and keeps the event in memory, so it is written to the Windows event log as well.</summary>
        private void CheckDataFolder()
        {
            var isRefused = !DataFolder.IsTrusted(AppPaths.DataDirectory);
            lock (_gate)
            {
                if (isRefused == _folderRefused)
                    return;
                _folderRefused = isRefused;
            }
            if (!isRefused)
                return;
            _log.Write(EventIds.DataFolderRefused, AppPaths.DataDirectory);
            try
            {
                if (_translator.TryFormatEvent(EventIds.DataFolderRefused, new object[] { AppPaths.DataDirectory }, out var description))
                    EventLog.WriteEntry(PowerGuardService.Name, description, EventLogEntryType.Error);
            }
            catch (Exception ex) when (ex is SecurityException || ex is InvalidOperationException || ex is Win32Exception)
            {
            }
        }
        private void OnStatusChanged(object sender, EventArgs e)
        {
            CheckDataFolder();
            _refusals.Flush();
            _log.Flush();
            MonitorStatus status;
            lock (_gate)
            {
                status = CombinedStatus();
                _server.Broadcast(IpcMessage.Status(status));
                var endsWithPower = _monitor.PauseEndsWhenPowerReturns;
                if (IsSamePause(status.PausedUntil, _savedPowerPause) && IsSamePause(status.InternetPausedUntil, _savedInternetPause) && endsWithPower == _savedPauseEndsWithPower)
                    return;
                if (!WatcherStateFile.SavePauses(AppPaths.StateFile, status.PausedUntil, status.InternetPausedUntil, _bootTime, endsWithPower))
                    return;
                _savedPowerPause = status.PausedUntil;
                _savedInternetPause = status.InternetPausedUntil;
                _savedPauseEndsWithPower = endsWithPower;
            }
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

        /// <summary>Compares the ends of two pauses. The end is calculated from two clocks at every step, so it varies by some milliseconds.</summary>
        private static bool IsSamePause(DateTime? first, DateTime? second) => first.HasValue == second.HasValue && (!first.HasValue || (first.Value - second.Value).Duration() < _pauseTolerance);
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
        private static void TrySaveSettings(PowerGuardSettings settings)
        {
            try
            {
                SettingsFile.Save(AppPaths.ConfigFile, settings);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
        /// <summary>Creates settings that watch the router, which is the usual first device.</summary>
        private static PowerGuardSettings CreateFirstSettings()
        {
            var settings = new PowerGuardSettings();
            var gateway = NetworkAdapters.GetDefaultGateway();
            if (gateway != null)
                settings.Devices = new[] { new PowerDevice(null, _firstDeviceName, true, true, gateway, string.Empty, false, string.Empty, string.Empty, false, string.Empty) };
            return settings;
        }
        /// <summary>Reads the settings. The copy is used when the settings file cannot be read, and the file is written again from it when it is missing. New settings are created only when neither of them exists.</summary>
        private static LoadedSettings LoadSettings()
        {
            if (!DataFolder.IsTrusted(AppPaths.DataDirectory))
                return new LoadedSettings(CreateFirstSettings(), null, true);
            var isPresent = File.Exists(AppPaths.ConfigFile);
            if (isPresent && SettingsFile.TryLoad(AppPaths.ConfigFile, out var loaded, out var isMigrated))
            {
                if (isMigrated)
                    try
                    {
                        SettingsFile.BackupLegacyIfNeeded(AppPaths.ConfigFile, AppPaths.LegacyConfigBackupFile);
                        SettingsFile.Save(AppPaths.ConfigFile, loaded);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                    }
                SaveSettingsCopy(loaded);
                return new LoadedSettings(loaded, isMigrated ? EventIds.SettingsMigrated : null, false);
            }
            if (File.Exists(AppPaths.ConfigCopyFile) && SettingsFile.TryLoad(AppPaths.ConfigCopyFile, out var copy))
            {
                if (isPresent)
                    return new LoadedSettings(copy, EventIds.SettingsCopyUsed, true);
                TrySaveSettings(copy);
                return new LoadedSettings(copy, EventIds.SettingsRestored, false);
            }
            if (isPresent || SettingsFile.IsLocked(AppPaths.ConfigCopyFile))
                return new LoadedSettings(new PowerGuardSettings(), EventIds.SettingsUnreadable, true);
            var settings = CreateFirstSettings();
            TrySaveSettings(settings);
            SaveSettingsCopy(settings);
            return new LoadedSettings(settings, null, false);
        }

        /// <summary>Starts the watchers and accepts the applications.</summary>
        /// <param name="reopensApplications"><see langword="true"/> to start the application in the sessions in which it was running when the service was last stopped.</param>
        public void Start(bool reopensApplications)
        {
            if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
                return;
            _log.Write(EventIds.WatcherStarted, _serviceVersion);
            CheckDataFolder();
            if (_loaded.EventId != null)
                _log.Write(_loaded.EventId, (int)_settingsRetry.TotalSeconds);
            if (_loaded.IsUnread)
                _settingsTimer.Change(_settingsRetry, _settingsRetry);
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

        /// <summary>Restores the original priority of the network adapters if a service that was not stopped normally left it changed. The setup calls it when the program is removed.</summary>
        public static void RestoreNetwork()
        {
            if (!AppPaths.IsCustomData)
                DataFolder.Protect(AppPaths.DataDirectory);
            var store = new FileMetricStateStore(AppPaths.StateFile);
            var adapters = new NetworkAdapters();
            if (store.TryLoadMetricOverrides(out var records) && records.Count > 0)
                store.TrySaveMetricOverrides(records.Where(x => !adapters.TryRestoreMetric(x)).ToArray());
        }



        private sealed class LoadedSettings
        {
            public LoadedSettings(PowerGuardSettings settings, string eventId, bool isUnread)
            {
                Settings = settings;
                EventId = eventId;
                IsUnread = isUnread;
            }



            public PowerGuardSettings Settings { get; }
            /// <summary>Gets the event that describes how the settings were found, or <see langword="null"/> for the usual case.</summary>
            public string EventId { get; }
            /// <summary>Gets a value indicating whether the settings file must be tried again.</summary>
            public bool IsUnread { get; }
        }
    }
}