using System;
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
    /// </remarks>
    internal sealed class ServiceHost : IDisposable
    {
        public ServiceHost()
        {
            _gate = new object();
            _bootTime = SystemClock.BootTime;
            _log = new EventLogFile(AppPaths.LogFile, AppPaths.OldLogFile, () => DateTime.Now);
            _settings = LoadSettings();
            ApplyPresentation(_settings);
            _server = new IpcServer(IpcServer.DefaultPipeName);
            _monitor = new PowerMonitor(_settings, new SystemClock(), new Pinger(), new WlanClient(), new NetworkAdapters(), _log, new SystemShutdown(() => _translator[_shutdownCommentKey]), new SessionLauncher(_server, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _applicationFile)), SystemClock.Uptime);
            _cancellation = new CancellationTokenSource();
            _thread = new Thread(Watch) { IsBackground = true, Name = nameof(PowerMonitor) };
        }



        private const string _applicationFile = "TSN.PowerGuard.exe";
        private const string _shutdownCommentKey = "shutdown.comment";
        private const string _firstUplinkName = "Modem";
        private const int _versionFieldCount = 3;

        private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

        private readonly object _gate;
        private readonly DateTime _bootTime;
        private readonly EventLogFile _log;
        private readonly IpcServer _server;
        private readonly PowerMonitor _monitor;
        private readonly CancellationTokenSource _cancellation;
        private readonly Thread _thread;
        private volatile Translator _translator;
        private PowerGuardSettings _settings;
        private DateTime? _savedPause;
        private int _state;



        private void ApplyPresentation(PowerGuardSettings settings)
        {
            _translator = Translator.Load(AppPaths.LanguageDirectory, settings.Language, CultureInfo.InstalledUICulture);
            _log.Translator = _translator;
            _log.MaxKilobytes = settings.LogMaxKB;
        }
        private void Watch() => _monitor.Run(_cancellation.Token);
        private void Save(IpcChannel channel, PowerGuardSettings settings)
        {
            var validation = SettingsValidator.Validate(settings);
            if (validation.IsValid)
                try
                {
                    lock (_gate)
                    {
                        SettingsFile.Save(AppPaths.ConfigFile, settings);
                        _settings = settings;
                        ApplyPresentation(settings);
                    }
                    _monitor.ApplySettings(settings);
                    _log.Write(EventIds.SettingsSaved);
                    _server.Broadcast(IpcMessage.Settings(settings));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    channel.Send(IpcMessage.SaveFailed(ex.Message));
                    return;
                }
            channel.Send(IpcMessage.SaveResult(validation));
        }
        private void OnStatusChanged(object sender, EventArgs e)
        {
            var status = _monitor.Status;
            _server.Broadcast(IpcMessage.Status(status));
            if (status.PausedUntil == _savedPause)
                return;
            _savedPause = status.PausedUntil;
            PauseStateFile.Save(AppPaths.StateFile, _savedPause, _bootTime);
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e)
        {
            switch (e.Message.Type)
            {
                case IpcMessageTypes.Hello:
                    lock (_gate)
                        e.Channel.Send(IpcMessage.Settings(_settings));
                    e.Channel.Send(IpcMessage.Status(_monitor.Status));
                    break;
                case IpcMessageTypes.Pause when e.Message.TryGetMinutes(out var minutes):
                    _monitor.Pause(TimeSpan.FromMinutes(minutes));
                    break;
                case IpcMessageTypes.Resume:
                    _monitor.Resume();
                    break;
                case IpcMessageTypes.Answer when e.Message.TryGetAnswer(out var answer):
                    _monitor.Answer(answer);
                    break;
                case IpcMessageTypes.SmallWindowClosed:
                    _monitor.NotifySmallWindowClosed();
                    break;
                case IpcMessageTypes.SaveSettings when e.Message.TryGetSettings(out var settings):
                    Save(e.Channel, settings);
                    break;
            }
        }

        private static PowerGuardSettings LoadSettings()
        {
            if (File.Exists(AppPaths.ConfigFile))
                return SettingsFile.TryLoad(AppPaths.ConfigFile, out var loaded) ? loaded : new PowerGuardSettings();
            var settings = new PowerGuardSettings();
            var gateway = NetworkAdapters.GetDefaultGateway();
            if (gateway != null)
                settings.Uplinks = new[] { new Uplink(_firstUplinkName, gateway, ConnectionKind.Automatic, null, true) };
            try
            {
                SettingsFile.Save(AppPaths.ConfigFile, settings);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return settings;
        }

        public void Start()
        {
            if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
                return;
            _log.Write(EventIds.WatcherStarted, typeof(ServiceHost).Assembly.GetName().Version.ToString(_versionFieldCount));
            var pause = PauseStateFile.Load(AppPaths.StateFile, DateTime.Now, _bootTime);
            if (pause.HasValue)
                _monitor.Pause(pause.Value);
            _monitor.StatusChanged += OnStatusChanged;
            _server.MessageReceived += OnMessageReceived;
            _server.Start();
            _thread.Start();
        }
        public void NotifyResumed() => _monitor.NotifyResumed();
        public void Dispose()
        {
            var state = Interlocked.Exchange(ref _state, 2);
            if (state == 2)
                return;
            _cancellation.Cancel();
            if (state == 1 && _thread.Join(_stopTimeout))
                _log.Write(EventIds.WatcherStopped);
            _monitor.StatusChanged -= OnStatusChanged;
            _server.MessageReceived -= OnMessageReceived;
            _server.Dispose();
            if (state == 0 || !_thread.IsAlive)
            {
                _monitor.Dispose();
                _cancellation.Dispose();
            }
        }
    }
}