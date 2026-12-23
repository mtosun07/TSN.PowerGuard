using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
            _saveRequesters = new Queue<object>();
            _settings = SettingsFile.TryLoad(AppPaths.ConfigFile, out var settings) ? settings : new PowerGuardSettings();
            _translator = Translator.Load(AppPaths.LanguageDirectory, _settings.Language, CultureInfo.CurrentUICulture);
            _client = new IpcClient(AppPaths.PipeName);
            _client.MessageReceived += OnMessageReceived;
            _client.ConnectionChanged += OnConnectionChanged;
        }



        private const string _notConfirmedKey = "save.notConfirmed";
        private const string _noServiceKey = "status.noService";
        private const string _tooLargeKey = "validation.tooLarge";

        private readonly Dispatcher _dispatcher;
        private readonly IpcClient _client;
        /// <summary>The objects whose settings were sent and not answered yet. The service answers in the order in which it was asked.</summary>
        private readonly Queue<object> _saveRequesters;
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
        /// <summary>Gets the object that asked for the oldest save that is not answered yet, or <see langword="null"/>.</summary>
        public object PendingSaveRequester => _saveRequesters.Count > 0 ? _saveRequesters.Peek() : null;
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
                case IpcMessageTypes.SaveResult when _saveRequesters.Count > 0:
                    SaveCompleted?.Invoke(this, new SaveResultEventArgs(_saveRequesters.Dequeue(), message.IsSaved, message.Errors, message.Notes));
                    break;
                case IpcMessageTypes.Access:
                    _canChange = message.CanChange;
                    SettingsChanged?.Invoke(this, EventArgs.Empty);
                    break;
                case IpcMessageTypes.Incompatible:
                    _incompatible = true;
                    FailPendingSaves();
                    StatusChanged?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        /// <summary>Reports the saves that the service can no longer answer. Whether it had written the settings before the connection was lost is not known.</summary>
        private void FailPendingSaves()
        {
            while (_saveRequesters.Count > 0)
                SaveCompleted?.Invoke(this, new SaveResultEventArgs(_saveRequesters.Dequeue(), false, new[] { new LocalizedText(_notConfirmedKey) }, Array.Empty<LocalizedText>()));
        }
        private void ApplyConnection(bool isConnected)
        {
            if (!isConnected)
            {
                FailPendingSaves();
                _status = null;
                _serviceVersion = string.Empty;
                _canChange = true;
            }
            _incompatible = false;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
        private void OnMessageReceived(object sender, IpcMessageEventArgs e) => _dispatcher.BeginInvoke(new Action(() => Apply(e.Message)));
        private void OnConnectionChanged(object sender, EventArgs e)
        {
            var isConnected = _client.IsConnected;
            _dispatcher.BeginInvoke(new Action(() => ApplyConnection(isConnected)));
        }

        public void Start() => _client.Start();
        public bool Send(IpcMessage message) => _client.Send(message);
        /// <summary>Sends settings to the service. <see cref="SaveCompleted"/> is raised once for each call that returns <see langword="true"/>.</summary>
        /// <param name="requester">The object that evaluates the result.</param>
        /// <param name="settings">The settings.</param>
        /// <returns><see langword="true"/> if the settings were sent; <see langword="false"/> if the service is not connected.</returns>
        public bool Save(object requester, PowerGuardSettings settings)
        {
            if (!_client.Send(IpcMessage.SaveSettings(settings)))
                return false;
            _saveRequesters.Enqueue(requester);
            return true;
        }
        /// <summary>Describes why settings could not be sent: the service is not connected, or they do not fit into a message.</summary>
        public string DescribeUnsent() => _translator[_client.IsConnected ? _tooLargeKey : _noServiceKey];
        /// <summary>Gets the address at which a configured device is reached now, which can differ from the saved one.</summary>
        public string GetCurrentAddress(PowerDevice device)
        {
            var status = FindStatus(device.Id, device.Address);
            return string.IsNullOrEmpty(status?.Address) ? device.Address : status.Address;
        }
        /// <summary>Finds the status of a device whose saved address is the given one.</summary>
        public DeviceStatus FindStatus(string deviceId, string address) => _settings.Devices.Any(x => string.Equals(x.Id, deviceId, StringComparison.Ordinal) && string.Equals(x.Address, address, StringComparison.OrdinalIgnoreCase)) ? _status?.Devices.FirstOrDefault(x => string.Equals(x.Id, deviceId, StringComparison.Ordinal)) : null;
        public void Dispose()
        {
            _client.MessageReceived -= OnMessageReceived;
            _client.ConnectionChanged -= OnConnectionChanged;
            _client.Dispose();
        }
    }
}