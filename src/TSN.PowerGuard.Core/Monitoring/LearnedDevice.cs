using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// What the power watcher learned about the network identity of a watched device.
    /// </summary>
    public sealed class LearnedDevice
    {
        /// <summary>Initializes the learned identity of a device.</summary>
        /// <param name="deviceId">The identifier of the device.</param>
        /// <param name="recordedAddress">The address in the settings when the identity was learned.</param>
        /// <param name="currentAddress">The address at which the device was last confirmed.</param>
        /// <param name="hardwareAddresses">The hardware addresses observed for the device.</param>
        public LearnedDevice(string deviceId, string recordedAddress, string currentAddress, IEnumerable<LearnedHardwareAddress> hardwareAddresses)
        {
            _deviceId = deviceId ?? string.Empty;
            _recordedAddress = recordedAddress ?? string.Empty;
            _currentAddress = currentAddress ?? string.Empty;
            _hardwareAddresses = hardwareAddresses == null ? Array.Empty<LearnedHardwareAddress>() : hardwareAddresses.Where(x => x != null).ToArray();
        }



        private const string _deviceIdKey = "DeviceId";
        private const string _recordedAddressKey = "RecordedAddress";
        private const string _currentAddressKey = "CurrentAddress";
        private const string _hardwareAddressesKey = "HardwareAddresses";

        private readonly string _deviceId;
        private readonly string _recordedAddress;
        private readonly string _currentAddress;
        private readonly LearnedHardwareAddress[] _hardwareAddresses;

        /// <summary>Gets the identifier of the device.</summary>
        public string DeviceId => _deviceId;
        /// <summary>Gets the address in the settings when the identity was learned.</summary>
        public string RecordedAddress => _recordedAddress;
        /// <summary>Gets the address at which the device was last confirmed.</summary>
        public string CurrentAddress => _currentAddress;
        /// <summary>Gets the hardware addresses observed for the device, oldest first.</summary>
        public IReadOnlyList<LearnedHardwareAddress> HardwareAddresses => _hardwareAddresses;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_deviceIdKey, JsonValue.FromString(_deviceId)),
            new KeyValuePair<string, JsonValue>(_recordedAddressKey, JsonValue.FromString(_recordedAddress)),
            new KeyValuePair<string, JsonValue>(_currentAddressKey, JsonValue.FromString(_currentAddress)),
            new KeyValuePair<string, JsonValue>(_hardwareAddressesKey, JsonValue.FromArray(_hardwareAddresses.Select(x => x.ToJson())))
        });

        internal static LearnedDevice FromJson(JsonValue json) => new LearnedDevice(json[_deviceIdKey]?.ToText(), json[_recordedAddressKey]?.ToText(), json[_currentAddressKey]?.ToText(), json[_hardwareAddressesKey] == null ? null : json[_hardwareAddressesKey].Items.Where(x => x.IsObject).Select(LearnedHardwareAddress.FromJson));
    }
}