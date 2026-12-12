using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// A snapshot of what the watcher knows and of what it asks the signed-in users to be shown.
    /// </summary>
    public sealed class MonitorStatus
    {
        internal MonitorStatus(DateTime updated, MonitorState state, string stateArgument, bool armed, bool testMode, string wifiProfile, IReadOnlyList<DeviceStatus> devices, DateTime? downSince, DateTime? pausedUntil, DateTime? shutdownAt, AlertKind alert, int? secondsToShutdown)
        {
            _updated = updated;
            _state = state;
            _stateArgument = stateArgument ?? string.Empty;
            _armed = armed;
            _testMode = testMode;
            _wifiProfile = wifiProfile ?? string.Empty;
            _devices = devices ?? Array.Empty<DeviceStatus>();
            _downSince = downSince;
            _pausedUntil = pausedUntil;
            _shutdownAt = shutdownAt;
            _alert = alert;
            _secondsToShutdown = secondsToShutdown;
        }



        private const string _timeFormat = "o";
        private const string _updatedKey = "updated";
        private const string _stateKey = "state";
        private const string _stateArgumentKey = "stateArgument";
        private const string _armedKey = "armed";
        private const string _testModeKey = "testMode";
        private const string _wifiProfileKey = "wifiProfile";
        private const string _devicesKey = "devices";
        private const string _downSinceKey = "downSince";
        private const string _pausedUntilKey = "pausedUntil";
        private const string _shutdownAtKey = "shutdownAt";
        private const string _alertKey = "alert";
        private const string _secondsToShutdownKey = "secondsToShutdown";

        private readonly DateTime _updated;
        private readonly MonitorState _state;
        private readonly string _stateArgument;
        private readonly bool _armed;
        private readonly bool _testMode;
        private readonly string _wifiProfile;
        private readonly IReadOnlyList<DeviceStatus> _devices;
        private readonly DateTime? _downSince;
        private readonly DateTime? _pausedUntil;
        private readonly DateTime? _shutdownAt;
        private readonly AlertKind _alert;
        private readonly int? _secondsToShutdown;

        /// <summary>Gets the local time at which the snapshot was taken.</summary>
        public DateTime Updated => _updated;
        /// <summary>Gets the state of the watcher.</summary>
        public MonitorState State => _state;
        /// <summary>Gets the name of the connection point the state refers to, for <see cref="MonitorState.Switching"/> and <see cref="MonitorState.Switched"/>; otherwise, an empty string.</summary>
        public string StateArgument => _stateArgument;
        /// <summary>Gets a value indicating whether protection is active.</summary>
        public bool Armed => _armed;
        /// <summary>Gets a value indicating whether the watcher runs in test mode, in which the computer is never shut down.</summary>
        public bool TestMode => _testMode;
        /// <summary>Gets the name of the Wi-Fi profile the computer is connected with, or an empty string.</summary>
        public string WifiProfile => _wifiProfile;
        /// <summary>Gets the results of the last check of the monitored devices: the connection points in priority order, then the witnesses. The list is empty while the devices are not checked.</summary>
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



        private static JsonValue ToJson(DateTime? time) => time.HasValue ? JsonValue.FromString(time.Value.ToString(_timeFormat, CultureInfo.InvariantCulture)) : JsonValue.Null;
        private static DateTime? ToTime(JsonValue json) => DateTime.TryParseExact(json?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : (DateTime?)null;
        private static bool ToFlag(JsonValue json) => json != null && json.TryGetBoolean(out var value) && value;

        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_updatedKey, ToJson(_updated)),
            new KeyValuePair<string, JsonValue>(_stateKey, JsonValue.FromString(_state.ToCode())),
            new KeyValuePair<string, JsonValue>(_stateArgumentKey, JsonValue.FromString(_stateArgument)),
            new KeyValuePair<string, JsonValue>(_armedKey, JsonValue.FromBoolean(_armed)),
            new KeyValuePair<string, JsonValue>(_testModeKey, JsonValue.FromBoolean(_testMode)),
            new KeyValuePair<string, JsonValue>(_wifiProfileKey, JsonValue.FromString(_wifiProfile)),
            new KeyValuePair<string, JsonValue>(_devicesKey, JsonValue.FromArray(_devices.Select(x => x.ToJson()))),
            new KeyValuePair<string, JsonValue>(_downSinceKey, ToJson(_downSince)),
            new KeyValuePair<string, JsonValue>(_pausedUntilKey, ToJson(_pausedUntil)),
            new KeyValuePair<string, JsonValue>(_shutdownAtKey, ToJson(_shutdownAt)),
            new KeyValuePair<string, JsonValue>(_alertKey, JsonValue.FromString(EnumCode.ToCode(_alert))),
            new KeyValuePair<string, JsonValue>(_secondsToShutdownKey, _secondsToShutdown.HasValue ? JsonValue.FromNumber(_secondsToShutdown.Value) : JsonValue.Null)
        });

        internal static MonitorStatus FromJson(JsonValue json) => new MonitorStatus(ToTime(json[_updatedKey]) ?? default(DateTime), MonitorStateExtensions.ParseMonitorState(json[_stateKey]?.ToText()), json[_stateArgumentKey]?.ToText(), ToFlag(json[_armedKey]), ToFlag(json[_testModeKey]), json[_wifiProfileKey]?.ToText(), json[_devicesKey] == null ? null : json[_devicesKey].Items.Where(x => x.IsObject).Select(DeviceStatus.FromJson).ToArray(), ToTime(json[_downSinceKey]), ToTime(json[_pausedUntilKey]), ToTime(json[_shutdownAtKey]), EnumCode.Parse<AlertKind>(json[_alertKey]?.ToText()), json[_secondsToShutdownKey] != null && json[_secondsToShutdownKey].IsNumber && json[_secondsToShutdownKey].TryGetInt32(out var seconds) ? seconds : (int?)null);
    }
}