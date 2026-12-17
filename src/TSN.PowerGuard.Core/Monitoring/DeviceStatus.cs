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
        public DeviceStatus(string id, string name, DeviceHealth health, DeviceSignalKind signal, string detail) : this(id, name, health, signal, detail, null, false)
        {
        }
        /// <summary>Initializes the status of a watched device including the state of its address.</summary>
        /// <param name="id">The stable device identifier.</param>
        /// <param name="name">The display name.</param>
        /// <param name="health">The observed health of the device.</param>
        /// <param name="signal">The signal that confirmed the device is running, or <see cref="DeviceSignalKind.None"/>.</param>
        /// <param name="detail">Optional detail such as an address or SSID.</param>
        /// <param name="address">The address at which the device is currently expected, or <see langword="null"/>.</param>
        /// <param name="otherDeviceAnswers"><see langword="true"/> if another device answers at that address.</param>
        public DeviceStatus(string id, string name, DeviceHealth health, DeviceSignalKind signal, string detail, string address, bool otherDeviceAnswers)
        {
            _id = id ?? string.Empty;
            _name = name ?? string.Empty;
            _health = health;
            _signal = signal;
            _detail = detail ?? string.Empty;
            _address = address ?? string.Empty;
            _otherDeviceAnswers = otherDeviceAnswers;
        }



        private const string _idKey = "id";
        private const string _nameKey = "name";
        private const string _healthKey = "health";
        private const string _signalKey = "signal";
        private const string _detailKey = "detail";
        private const string _addressKey = "address";
        private const string _otherDeviceAnswersKey = "otherDeviceAnswers";

        private readonly string _id;
        private readonly string _name;
        private readonly DeviceHealth _health;
        private readonly DeviceSignalKind _signal;
        private readonly string _detail;
        private readonly string _address;
        private readonly bool _otherDeviceAnswers;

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
        /// <summary>Gets the address at which the device is currently expected, or an empty string. It differs from the saved address after the device was found at a new one.</summary>
        public string Address => _address;
        /// <summary>Gets a value indicating whether another device answers at <see cref="Address"/>.</summary>
        public bool OtherDeviceAnswers => _otherDeviceAnswers;
        /// <summary>Gets a value indicating whether the device is confirmed working.</summary>
        public bool IsUp => _health == DeviceHealth.Working;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_idKey, JsonValue.FromString(_id)),
            new KeyValuePair<string, JsonValue>(_nameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(_healthKey, JsonValue.FromString(EnumCode.ToCode(_health))),
            new KeyValuePair<string, JsonValue>(_signalKey, JsonValue.FromString(EnumCode.ToCode(_signal))),
            new KeyValuePair<string, JsonValue>(_detailKey, JsonValue.FromString(_detail)),
            new KeyValuePair<string, JsonValue>(_addressKey, JsonValue.FromString(_address)),
            new KeyValuePair<string, JsonValue>(_otherDeviceAnswersKey, JsonValue.FromBoolean(_otherDeviceAnswers))
        });

        internal static DeviceStatus FromJson(JsonValue json) => new DeviceStatus(json[_idKey]?.ToText(), json[_nameKey]?.ToText(), EnumCode.Parse<DeviceHealth>(json[_healthKey]?.ToText()), EnumCode.Parse<DeviceSignalKind>(json[_signalKey]?.ToText()), json[_detailKey]?.ToText(), json[_addressKey]?.ToText(), json[_otherDeviceAnswersKey] != null && json[_otherDeviceAnswersKey].TryGetBoolean(out var otherDevice) && otherDevice);
    }
}