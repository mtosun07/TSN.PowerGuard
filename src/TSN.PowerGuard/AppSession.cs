using System;
using System.Globalization;
using System.Windows.Threading;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard
{
    /// <summary>
    /// What the application knows about the service: the connection, the settings in effect, the latest status and
    /// the texts of the selected language. Every event is raised on the thread of the user interface.
    /// </summary>
    /// <remarks>
    /// Until the service has sent the settings, the settings file is read directly, so that the language and the
    /// values shown by the windows are right from the start.
    /// </remarks>
    internal sealed class AppSession : IDisposable
    {
        public AppSession(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _settings = SettingsFile.TryLoad(AppPaths.ConfigFile, out var settings) ? settings : new PowerGuardSettings();
            _translator = Translator.Load(AppPaths.LanguageDirectory, _settings.Language, CultureInfo.CurrentUICulture);
            _client = new IpcClient(AppPaths.PipeName);
            _client.MessageReceived += OnMessageReceived;
            _client.ConnectionChanged += OnConnectionChanged;
        }



        private readonly Dispatcher _dispatcher;
        private readonly IpcClient _client;
        private Translator _translator;
        private PowerGuardSettings _settings;
        private MonitorStatus _status;
        private string _serviceVersion = string.Empty;
        private bool _incompatible;
        private bool _canChange = true;

        public event EventHandler StatusChanged;
        public event EventHandler SettingsChanged;
        public event EventHandler<SaveResultEventArgs> SaveCompleted;

        public Translator Translator => _translator;
        public PowerGuardSettings Settings => _settings;
        public MonitorStatus Status => _status;
        public string ServiceVersion => _serviceVersion;
        public bool IsConnected => _client.IsConnected;
        public bool IsIncompatible => _incompatible;
        /// <summary>Gets a value indicating whether the user may change the settings and pause the watchers. Only members of the Administrators group may; services older than 2.2.0 do not tell, and allow it.</summary>
        public bool CanChange => _canChange;



        private void Apply(IpcMessage message)
        {
            switch (message.Type)
            {
                case IpcMessageTypes.Status when message.TryGetStatus(out var status):
                    _status = status;
                    StatusChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case IpcMessageTypes.Settings when message.TryGetSettings(out var settings):
                    if (!string.Equals(settings.Language, _settings.Language, StringComparison.OrdinalIgnoreCase))
                        _translator = Translator.Load(AppPaths.LanguageDirectory, settings.Language, CultureInfo.CurrentUICulture);
                    _settings = settings;
                    _serviceVersion = message.ServiceVersion;
                    SettingsChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case IpcMessageTypes.SaveResult:
                    SaveCompleted?.Invoke(this, new SaveResultEventArgs(message.IsSaved, message.Errors, message.Notes));
                    break;
                case IpcMessageTypes.Access:
                    _canChange = message.CanChange;
                    SettingsChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case IpcMessageTypes.Incompatible:
                    _incompatible = true;
                    StatusChanged?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        private void ApplyConnection()
        {
            if (!_client.IsConnected)
            {
                _status = null;
                _serviceVersion = string.Empty;
                _canChange = true;
            }
            _incompatible = false;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e) => _dispatcher.BeginInvoke(new Action(() => Apply(e.Message)));
        private void OnConnectionChanged(object sender, EventArgs e) => _dispatcher.BeginInvoke(new Action(ApplyConnection));

        public void Start() => _client.Start();
        public bool Send(IpcMessage message) => _client.Send(message);
        public void Dispose()
        {
            _client.MessageReceived -= OnMessageReceived;
            _client.ConnectionChanged -= OnConnectionChanged;
            _client.Dispose();
        }
    }
}