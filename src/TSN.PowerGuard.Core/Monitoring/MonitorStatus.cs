using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// A snapshot of what the power watcher knows and of what it asks the signed-in users to be shown.
    /// </summary>
    public sealed class MonitorStatus
    {
        internal MonitorStatus(DateTime updated, MonitorState state, string stateArgument, bool armed, bool powerWatcherEnabled, bool testMode, string wifiProfile, bool wifiLocationDenied, bool wokenAdaptersActive, IReadOnlyList<DeviceStatus> devices, DateTime? downSince, DateTime? pausedUntil, DateTime? shutdownAt, AlertKind alert, int? secondsToShutdown, bool hibernates)
            : this(updated, state, stateArgument, armed, powerWatcherEnabled, testMode, wifiProfile, wifiLocationDenied, wokenAdaptersActive, devices, downSince, pausedUntil, shutdownAt, alert, secondsToShutdown, InternetState.None, string.Empty, true, false, string.Empty, false, null, null, null, hibernates)
        {
        }
        internal MonitorStatus(DateTime updated, MonitorState state, string stateArgument, bool armed, bool powerWatcherEnabled, bool testMode, string wifiProfile, bool wifiLocationDenied, bool wokenAdaptersActive, IReadOnlyList<DeviceStatus> devices, DateTime? downSince, DateTime? pausedUntil, DateTime? shutdownAt, AlertKind alert, int? secondsToShutdown, InternetState internetState, string internetStateArgument, bool internetWatcherEnabled, bool internetSwitchEnabled, string activeNetworkName, bool onBackupNetwork, DateTime? internetPausedUntil, string unassignedWifiName, string suggestedDeviceId, bool hibernates, string activeNetworkId = null)
        {
            _updated = updated;
            _state = state;
            _stateArgument = stateArgument ?? string.Empty;
            _armed = armed;
            _powerWatcherEnabled = powerWatcherEnabled;
            _testMode = testMode;
            _wifiProfile = wifiProfile ?? string.Empty;
            _wifiLocationDenied = wifiLocationDenied;
            _wokenAdaptersActive = wokenAdaptersActive;
            _devices = devices ?? Array.Empty<DeviceStatus>();
            _downSince = downSince;
            _pausedUntil = pausedUntil;
            _shutdownAt = shutdownAt;
            _alert = alert;
            _secondsToShutdown = secondsToShutdown;
            _internetState = internetState;
            _internetStateArgument = internetStateArgument ?? string.Empty;
            _internetWatcherEnabled = internetWatcherEnabled;
            _internetSwitchEnabled = internetSwitchEnabled;
            _activeNetworkName = activeNetworkName ?? string.Empty;
            _onBackupNetwork = onBackupNetwork;
            _internetPausedUntil = internetPausedUntil;
            _unassignedWifiName = unassignedWifiName ?? string.Empty;
            _suggestedDeviceId = suggestedDeviceId ?? string.Empty;
            _hibernates = hibernates;
            _activeNetworkId = activeNetworkId ?? string.Empty;
        }



        private const string _timeFormat = "o";
        private const string _updatedKey = "updated";
        private const string _stateKey = "state";
        private const string _stateArgumentKey = "stateArgument";
        private const string _armedKey = "armed";
        private const string _powerWatcherEnabledKey = "powerWatcherEnabled";
        private const string _testModeKey = "testMode";
        private const string _wifiProfileKey = "wifiProfile";
        private const string _wifiLocationDeniedKey = "wifiLocationDenied";
        private const string _wokenAdaptersActiveKey = "wokenAdaptersActive";
        private const string _devicesKey = "devices";
        private const string _downSinceKey = "downSince";
        private const string _pausedUntilKey = "pausedUntil";
        private const string _shutdownAtKey = "shutdownAt";
        private const string _alertKey = "alert";
        private const string _secondsToShutdownKey = "secondsToShutdown";
        private const string _internetStateKey = "internetState";
        private const string _internetStateArgumentKey = "internetStateArgument";
        private const string _internetWatcherEnabledKey = "internetWatcherEnabled";
        private const string _internetSwitchEnabledKey = "internetSwitchEnabled";
        private const string _activeNetworkNameKey = "activeNetworkName";
        private const string _activeNetworkIdKey = "activeNetworkId";
        private const string _onBackupNetworkKey = "onBackupNetwork";
        private const string _internetPausedUntilKey = "internetPausedUntil";
        private const string _unassignedWifiNameKey = "unassignedWifiName";
        private const string _suggestedDeviceIdKey = "suggestedDeviceId";
        private const string _hibernatesKey = "hibernates";

        private readonly DateTime _updated;
        private readonly MonitorState _state;
        private readonly string _stateArgument;
        private readonly bool _armed;
        private readonly bool _powerWatcherEnabled;
        private readonly bool _testMode;
        private readonly string _wifiProfile;
        private readonly bool _wifiLocationDenied;
        private readonly bool _wokenAdaptersActive;
        private readonly IReadOnlyList<DeviceStatus> _devices;
        private readonly DateTime? _downSince;
        private readonly DateTime? _pausedUntil;
        private readonly DateTime? _shutdownAt;
        private readonly AlertKind _alert;
        private readonly int? _secondsToShutdown;
        private readonly InternetState _internetState;
        private readonly string _internetStateArgument;
        private readonly bool _internetWatcherEnabled;
        private readonly bool _internetSwitchEnabled;
        private readonly string _activeNetworkName;
        private readonly string _activeNetworkId;
        private readonly bool _onBackupNetwork;
        private readonly DateTime? _internetPausedUntil;
        private readonly string _unassignedWifiName;
        private readonly string _suggestedDeviceId;
        private readonly bool _hibernates;

        /// <summary>Gets the local time at which the snapshot was taken.</summary>
        public DateTime Updated => _updated;
        /// <summary>Gets the state of the watcher.</summary>
        public MonitorState State => _state;
        /// <summary>Gets optional state argument text; otherwise, an empty string.</summary>
        public string StateArgument => _stateArgument;
        /// <summary>Gets a value indicating whether protection is active.</summary>
        public bool Armed => _armed;
        /// <summary>Gets a value indicating whether the power watcher is enabled.</summary>
        public bool PowerWatcherEnabled => _powerWatcherEnabled;
        /// <summary>Gets a value indicating whether the watcher runs in test mode, in which the computer is never shut down.</summary>
        public bool TestMode => _testMode;
        /// <summary>Gets the name of the Wi-Fi profile the computer is connected with, or an empty string.</summary>
        public string WifiProfile => _wifiProfile;
        /// <summary>Gets a value indicating whether Wi-Fi scanning was denied by Windows location permissions.</summary>
        public bool WifiLocationDenied => _wifiLocationDenied;
        /// <summary>Gets a value indicating whether one or more closed adapters are currently kept open by the watcher.</summary>
        public bool WokenAdaptersActive => _wokenAdaptersActive;
        /// <summary>Gets the results of the last check of the watched devices.</summary>
        public IReadOnlyList<DeviceStatus> Devices => _devices;
        /// <summary>Gets the local time since which no device has responded, or <see langword="null"/>.</summary>
        public DateTime? DownSince => _downSince;
        /// <summary>Gets the local time at which the pause of the warning and the shutdown ends, or <see langword="null"/> when they are not paused.</summary>
        public DateTime? PausedUntil => _pausedUntil;
        /// <summary>Gets the local time at which the computer will be shut down unless the user or a responding device prevents it, or <see langword="null"/> when no shutdown is pending.</summary>
        public DateTime? ShutdownAt => _shutdownAt;
        /// <summary>Gets the warning that is to be shown to the signed-in users.</summary>
        public AlertKind Alert => _alert;
        /// <summary>Gets the seconds left until <see cref="ShutdownAt"/>, measured independently of the system clock, or <see langword="null"/> when no shutdown is pending.</summary>
        public int? SecondsToShutdown => _secondsToShutdown;
        /// <summary>Gets the state of the internet watcher.</summary>
        public InternetState InternetState => _internetState;
        /// <summary>Gets optional state text for the internet watcher, or an empty string.</summary>
        public string InternetStateArgument => _internetStateArgument;
        /// <summary>Gets a value indicating whether the internet watcher is turned on.</summary>
        public bool InternetWatcherEnabled => _internetWatcherEnabled;
        /// <summary>Gets a value indicating whether automatic switching on internet loss is turned on.</summary>
        public bool InternetSwitchEnabled => _internetSwitchEnabled;
        /// <summary>Gets the name of the active network known to the internet watcher, or an empty string.</summary>
        public string ActiveNetworkName => _activeNetworkName;
        /// <summary>Gets the identifier of the active network in the internet list, or an empty string when it is not in the list. Two networks can have the same name.</summary>
        public string ActiveNetworkId => _activeNetworkId;
        /// <summary>Gets a value indicating whether the computer is currently using a backup network from the internet list.</summary>
        public bool OnBackupNetwork => _onBackupNetwork;
        /// <summary>Gets the local time at which the internet watcher pause ends, or <see langword="null"/> when not paused.</summary>
        public DateTime? InternetPausedUntil => _internetPausedUntil;
        /// <summary>Gets the name of the connected Wi-Fi network when neither a watched device nor an earlier answer of the user explains it; otherwise an empty string.</summary>
        public string UnassignedWifiName => _unassignedWifiName;
        /// <summary>Gets the identifier of the watched device that appears to broadcast <see cref="UnassignedWifiName"/>, or an empty string.</summary>
        public string SuggestedDeviceId => _suggestedDeviceId;
        /// <summary>Gets a value indicating whether the computer is hibernated instead of shut down: hibernation is chosen in the settings and Windows can hibernate.</summary>
        public bool Hibernates => _hibernates;



        private static JsonValue ToJson(DateTime? time) => time.HasValue ? JsonValue.FromString(time.Value.ToString(_timeFormat, CultureInfo.InvariantCulture)) : JsonValue.Null;
        private static DateTime? ToTime(JsonValue json) => DateTime.TryParseExact(json?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : (DateTime?)null;
        private static bool ToFlag(JsonValue json) => json != null && json.TryGetBoolean(out var value) && value;

        /// <summary>Returns a copy of this status merged with the latest internet watcher snapshot.</summary>
        /// <param name="internet">The internet watcher status snapshot, or <see langword="null"/>.</param>
        /// <returns>The combined status snapshot.</returns>
        public MonitorStatus WithInternet(InternetStatus internet) => internet == null ? this : new MonitorStatus(_updated, _state, _stateArgument, _armed, _powerWatcherEnabled, _testMode, _wifiProfile, _wifiLocationDenied, _wokenAdaptersActive, _devices, _downSince, _pausedUntil, _shutdownAt, _alert, _secondsToShutdown, internet.State, internet.StateArgument, internet.Enabled, internet.SwitchEnabled, internet.ActiveNetworkName, internet.OnBackupNetwork, internet.PausedUntil, _unassignedWifiName, _suggestedDeviceId, _hibernates, internet.ActiveNetworkId);
        /// <summary>Returns a copy of this status that asks which device broadcasts the connected Wi-Fi network.</summary>
        /// <param name="wifiName">The name of the connected network.</param>
        /// <param name="suggestedDeviceId">The device that appears to broadcast it, or <see langword="null"/>.</param>
        /// <returns>The status snapshot.</returns>
        internal MonitorStatus WithUnassignedWifi(string wifiName, string suggestedDeviceId) => new MonitorStatus(_updated, _state, _stateArgument, _armed, _powerWatcherEnabled, _testMode, _wifiProfile, _wifiLocationDenied, _wokenAdaptersActive, _devices, _downSince, _pausedUntil, _shutdownAt, _alert, _secondsToShutdown, _internetState, _internetStateArgument, _internetWatcherEnabled, _internetSwitchEnabled, _activeNetworkName, _onBackupNetwork, _internetPausedUntil, wifiName, suggestedDeviceId, _hibernates, _activeNetworkId);
        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_updatedKey, ToJson(_updated)),
            new KeyValuePair<string, JsonValue>(_stateKey, JsonValue.FromString(_state.ToCode())),
            new KeyValuePair<string, JsonValue>(_stateArgumentKey, JsonValue.FromString(_stateArgument)),
            new KeyValuePair<string, JsonValue>(_armedKey, JsonValue.FromBoolean(_armed)),
            new KeyValuePair<string, JsonValue>(_powerWatcherEnabledKey, JsonValue.FromBoolean(_powerWatcherEnabled)),
            new KeyValuePair<string, JsonValue>(_testModeKey, JsonValue.FromBoolean(_testMode)),
            new KeyValuePair<string, JsonValue>(_wifiProfileKey, JsonValue.FromString(_wifiProfile)),
            new KeyValuePair<string, JsonValue>(_wifiLocationDeniedKey, JsonValue.FromBoolean(_wifiLocationDenied)),
            new KeyValuePair<string, JsonValue>(_wokenAdaptersActiveKey, JsonValue.FromBoolean(_wokenAdaptersActive)),
            new KeyValuePair<string, JsonValue>(_devicesKey, JsonValue.FromArray(_devices.Select(x => x.ToJson()))),
            new KeyValuePair<string, JsonValue>(_downSinceKey, ToJson(_downSince)),
            new KeyValuePair<string, JsonValue>(_pausedUntilKey, ToJson(_pausedUntil)),
            new KeyValuePair<string, JsonValue>(_shutdownAtKey, ToJson(_shutdownAt)),
            new KeyValuePair<string, JsonValue>(_alertKey, JsonValue.FromString(EnumCode.ToCode(_alert))),
            new KeyValuePair<string, JsonValue>(_secondsToShutdownKey, _secondsToShutdown.HasValue ? JsonValue.FromNumber(_secondsToShutdown.Value) : JsonValue.Null),
            new KeyValuePair<string, JsonValue>(_internetStateKey, JsonValue.FromString(_internetState.ToCode())),
            new KeyValuePair<string, JsonValue>(_internetStateArgumentKey, JsonValue.FromString(_internetStateArgument)),
            new KeyValuePair<string, JsonValue>(_internetWatcherEnabledKey, JsonValue.FromBoolean(_internetWatcherEnabled)),
            new KeyValuePair<string, JsonValue>(_internetSwitchEnabledKey, JsonValue.FromBoolean(_internetSwitchEnabled)),
            new KeyValuePair<string, JsonValue>(_activeNetworkNameKey, JsonValue.FromString(_activeNetworkName)),
            new KeyValuePair<string, JsonValue>(_activeNetworkIdKey, JsonValue.FromString(_activeNetworkId)),
            new KeyValuePair<string, JsonValue>(_onBackupNetworkKey, JsonValue.FromBoolean(_onBackupNetwork)),
            new KeyValuePair<string, JsonValue>(_internetPausedUntilKey, ToJson(_internetPausedUntil)),
            new KeyValuePair<string, JsonValue>(_unassignedWifiNameKey, JsonValue.FromString(_unassignedWifiName)),
            new KeyValuePair<string, JsonValue>(_suggestedDeviceIdKey, JsonValue.FromString(_suggestedDeviceId)),
            new KeyValuePair<string, JsonValue>(_hibernatesKey, JsonValue.FromBoolean(_hibernates))
        });

        internal static MonitorStatus FromJson(JsonValue json) => new MonitorStatus(ToTime(json[_updatedKey]) ?? default(DateTime), MonitorStateExtensions.ParseMonitorState(json[_stateKey]?.ToText()), json[_stateArgumentKey]?.ToText(), ToFlag(json[_armedKey]), json[_powerWatcherEnabledKey] == null || ToFlag(json[_powerWatcherEnabledKey]), ToFlag(json[_testModeKey]), json[_wifiProfileKey]?.ToText(), ToFlag(json[_wifiLocationDeniedKey]), ToFlag(json[_wokenAdaptersActiveKey]), json[_devicesKey] == null ? null : json[_devicesKey].Items.Where(x => x.IsObject).Select(DeviceStatus.FromJson).ToArray(), ToTime(json[_downSinceKey]), ToTime(json[_pausedUntilKey]), ToTime(json[_shutdownAtKey]), EnumCode.Parse<AlertKind>(json[_alertKey]?.ToText()), json[_secondsToShutdownKey] != null && json[_secondsToShutdownKey].IsNumber && json[_secondsToShutdownKey].TryGetInt32(out var seconds) ? seconds : (int?)null, InternetStateExtensions.ParseInternetState(json[_internetStateKey]?.ToText()), json[_internetStateArgumentKey]?.ToText(), json[_internetWatcherEnabledKey] == null || ToFlag(json[_internetWatcherEnabledKey]), ToFlag(json[_internetSwitchEnabledKey]), json[_activeNetworkNameKey]?.ToText(), ToFlag(json[_onBackupNetworkKey]), ToTime(json[_internetPausedUntilKey]), json[_unassignedWifiNameKey]?.ToText(), json[_suggestedDeviceIdKey]?.ToText(), ToFlag(json[_hibernatesKey]), json[_activeNetworkIdKey]?.ToText());
    }
}