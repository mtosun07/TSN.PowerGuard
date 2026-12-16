using System.Collections.Generic;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The result of the last check of one watched device.
    /// </summary>
    public sealed class DeviceStatus
    {
        /// <summary>Initializes the status of a watched device.</summary>
        /// <param name="id">The stable device identifier.</param>
        /// <param name="name">The display name.</param>
        /// <param name="health">The observed health of the device.</param>
        /// <param name="signal">The signal that confirmed the device is running, or <see cref="DeviceSignalKind.None"/>.</param>
        /// <param name="detail">Optional detail such as an address or SSID.</param>
        public DeviceStatus(string id, string name, DeviceHealth health, DeviceSignalKind signal, string detail)
        {
            _id = id ?? string.Empty;
            _name = name ?? string.Empty;
            _health = health;
            _signal = signal;
            _detail = detail ?? string.Empty;
        }



        private const string _idKey = "id";
        private const string _nameKey = "name";
        private const string _healthKey = "health";
        private const string _signalKey = "signal";
        private const string _detailKey = "detail";

        private readonly string _id;
        private readonly string _name;
        private readonly DeviceHealth _health;
        private readonly DeviceSignalKind _signal;
        private readonly string _detail;

        /// <summary>Gets the stable device identifier.</summary>
        public string Id => _id;
        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets the observed health of the device.</summary>
        public DeviceHealth Health => _health;
        /// <summary>Gets the positive signal that confirmed the device is running.</summary>
        public DeviceSignalKind Signal => _signal;
        /// <summary>Gets optional detail text (such as the address or network name).</summary>
        public string Detail => _detail;
        /// <summary>Gets a value indicating whether the device is confirmed working.</summary>
        public bool IsUp => _health == DeviceHealth.Working;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_idKey, JsonValue.FromString(_id)),
            new KeyValuePair<string, JsonValue>(_nameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(_healthKey, JsonValue.FromString(EnumCode.ToCode(_health))),
            new KeyValuePair<string, JsonValue>(_signalKey, JsonValue.FromString(EnumCode.ToCode(_signal))),
            new KeyValuePair<string, JsonValue>(_detailKey, JsonValue.FromString(_detail))
        });

        internal static DeviceStatus FromJson(JsonValue json) => new DeviceStatus(json[_idKey]?.ToText(), json[_nameKey]?.ToText(), EnumCode.Parse<DeviceHealth>(json[_healthKey]?.ToText()), EnumCode.Parse<DeviceSignalKind>(json[_signalKey]?.ToText()), json[_detailKey]?.ToText());
    }
}