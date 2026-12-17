using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// A mains-powered device watched by the power watcher to tell whether mains power is on.
    /// </summary>
    public sealed class PowerDevice
    {
        /// <summary>Initializes a watched device.</summary>
        /// <param name="id">The stable identifier of the device. A new identifier is assigned when <see langword="null"/> or white space.</param>
        /// <param name="name">The display name.</param>
        /// <param name="enabled"><see langword="true"/> if the device is watched.</param>
        /// <param name="checkPing"><see langword="true"/> to probe the device over the network.</param>
        /// <param name="address">The IP address used for network probing.</param>
        /// <param name="connectedToDeviceId">The identifier of the device through which this device reaches the network, or empty if independent.</param>
        /// <param name="checkWifi"><see langword="true"/> to watch for the device's Wi-Fi broadcast.</param>
        /// <param name="wifiSsid">The Wi-Fi network name (SSID) broadcast by the device.</param>
        /// <param name="wifiBssid">Optional BSSID (MAC address) to distinguish devices sharing the same SSID.</param>
        /// <param name="checkDirectCable"><see langword="true"/> to treat link signal on a directly connected Ethernet cable as proof of power.</param>
        /// <param name="directCableAdapterId">The physical Ethernet adapter identifier for direct cable detection.</param>
        public PowerDevice(string id, string name, bool enabled, bool checkPing, string address, string connectedToDeviceId, bool checkWifi, string wifiSsid, string wifiBssid, bool checkDirectCable, string directCableAdapterId)
            : this(id, name, enabled, checkPing, address, connectedToDeviceId, checkWifi, new[] { new DeviceWifiNetwork(wifiSsid, wifiBssid) }, checkDirectCable, directCableAdapterId)
        {
        }
        /// <summary>Initializes a watched device that can broadcast several Wi-Fi networks.</summary>
        /// <param name="id">The stable identifier of the device. A new identifier is assigned when <see langword="null"/> or white space.</param>
        /// <param name="name">The display name.</param>
        /// <param name="enabled"><see langword="true"/> if the device is watched.</param>
        /// <param name="checkPing"><see langword="true"/> to probe the device over the network.</param>
        /// <param name="address">The IP address used for network probing.</param>
        /// <param name="connectedToDeviceId">The identifier of the device through which this device reaches the network, or empty if independent.</param>
        /// <param name="checkWifi"><see langword="true"/> to watch for the device's Wi-Fi broadcasts.</param>
        /// <param name="wifiNetworks">The Wi-Fi networks the device broadcasts. Entries without a name are dropped.</param>
        /// <param name="checkDirectCable"><see langword="true"/> to treat link signal on a directly connected Ethernet cable as proof of power.</param>
        /// <param name="directCableAdapterId">The physical Ethernet adapter identifier for direct cable detection.</param>
        public PowerDevice(string id, string name, bool enabled, bool checkPing, string address, string connectedToDeviceId, bool checkWifi, IEnumerable<DeviceWifiNetwork> wifiNetworks, bool checkDirectCable, string directCableAdapterId)
        {
            _id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id.Trim();
            _name = name ?? string.Empty;
            _enabled = enabled;
            _checkPing = checkPing;
            _address = (address ?? string.Empty).Trim();
            _connectedToDeviceId = (connectedToDeviceId ?? string.Empty).Trim();
            _checkWifi = checkWifi;
            _wifiNetworks = wifiNetworks == null ? Array.Empty<DeviceWifiNetwork>() : wifiNetworks.Where(x => x != null && x.Ssid.Length > 0).ToArray();
            _checkDirectCable = checkDirectCable;
            _directCableAdapterId = (directCableAdapterId ?? string.Empty).Trim();
        }



        private const string _idKey = "Id";
        private const string _nameKey = "Name";
        private const string _enabledKey = "Enabled";
        private const string _checkPingKey = "CheckPing";
        private const string _addressKey = "Address";
        private const string _connectedToKey = "ConnectedToDeviceId";
        private const string _checkWifiKey = "CheckWifi";
        private const string _wifiSsidKey = "WifiSsid";
        private const string _wifiBssidKey = "WifiBssid";
        private const string _checkDirectCableKey = "CheckDirectCable";
        private const string _directCableAdapterKey = "DirectCableAdapterId";
        private const string _wifiNetworksKey = "WifiNetworks";

        private readonly string _id;
        private readonly string _name;
        private readonly bool _enabled;
        private readonly bool _checkPing;
        private readonly string _address;
        private readonly string _connectedToDeviceId;
        private readonly bool _checkWifi;
        private readonly DeviceWifiNetwork[] _wifiNetworks;
        private readonly bool _checkDirectCable;
        private readonly string _directCableAdapterId;

        /// <summary>Gets the stable identifier of the device.</summary>
        public string Id => _id;
        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets a value indicating whether the device is turned on in the settings.</summary>
        public bool Enabled => _enabled;
        /// <summary>Gets a value indicating whether network probing is enabled for this device.</summary>
        public bool CheckPing => _checkPing;
        /// <summary>Gets the IP address used for network probing.</summary>
        public string Address => _address;
        /// <summary>Gets the identifier of the upstream device this device connects through, or an empty string.</summary>
        public string ConnectedToDeviceId => _connectedToDeviceId;
        /// <summary>Gets a value indicating whether Wi-Fi signal detection is enabled for this device.</summary>
        public bool CheckWifi => _checkWifi;
        /// <summary>Gets the Wi-Fi networks the device broadcasts.</summary>
        public IReadOnlyList<DeviceWifiNetwork> WifiNetworks => _wifiNetworks;
        /// <summary>Gets the name (SSID) of the first Wi-Fi network broadcast by the device, or an empty string.</summary>
        public string WifiSsid => _wifiNetworks.Length > 0 ? _wifiNetworks[0].Ssid : string.Empty;
        /// <summary>Gets the optional BSSID of the first Wi-Fi network broadcast by the device, or an empty string.</summary>
        public string WifiBssid => _wifiNetworks.Length > 0 ? _wifiNetworks[0].Bssid : string.Empty;
        /// <summary>Gets a value indicating whether direct Ethernet cable signal detection is enabled for this device.</summary>
        public bool CheckDirectCable => _checkDirectCable;
        /// <summary>Gets the identifier of the directly connected physical Ethernet adapter.</summary>
        public string DirectCableAdapterId => _directCableAdapterId;
        /// <summary>Gets a value indicating whether network probing has both its toggle and an IP address.</summary>
        public bool HasPing => _checkPing && _address.Length > 0;
        /// <summary>Gets a value indicating whether Wi-Fi detection has both its toggle and at least one network.</summary>
        public bool HasWifi => _checkWifi && _wifiNetworks.Length > 0;
        /// <summary>Gets a value indicating whether direct cable detection has both its toggle and an adapter identifier.</summary>
        public bool HasDirectCable => _checkDirectCable && _directCableAdapterId.Length > 0;
        /// <summary>Gets a value indicating whether the device is actively watched by the power watcher.</summary>
        public bool IsMonitored => _enabled && (HasPing || HasWifi || HasDirectCable);



        private static bool ReadFlag(JsonValue json, string key) => json[key] != null && json[key].TryGetBoolean(out var value) && value;
        private static DeviceWifiNetwork[] ReadWifiNetworks(JsonValue json)
        {
            var networks = json[_wifiNetworksKey] == null ? Array.Empty<DeviceWifiNetwork>() : json[_wifiNetworksKey].Items.Where(x => x.IsObject).Select(DeviceWifiNetwork.FromJson).ToArray();
            return networks.Length > 0 ? networks : new[] { new DeviceWifiNetwork(json[_wifiSsidKey]?.ToText(), json[_wifiBssidKey]?.ToText()) };
        }

        /// <summary>Determines whether the device broadcasts a visible or connected access point.</summary>
        /// <param name="ssid">The name broadcast by the access point.</param>
        /// <param name="bssid">The BSSID of the access point.</param>
        /// <returns><see langword="true"/> if the access point is one of <see cref="WifiNetworks"/>; otherwise <see langword="false"/>.</returns>
        public bool Broadcasts(string ssid, string bssid) => _wifiNetworks.Any(x => x.Matches(ssid, bssid));
        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_idKey, JsonValue.FromString(_id)),
            new KeyValuePair<string, JsonValue>(_nameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(_enabledKey, JsonValue.FromBoolean(_enabled)),
            new KeyValuePair<string, JsonValue>(_checkPingKey, JsonValue.FromBoolean(_checkPing)),
            new KeyValuePair<string, JsonValue>(_addressKey, JsonValue.FromString(_address)),
            new KeyValuePair<string, JsonValue>(_connectedToKey, JsonValue.FromString(_connectedToDeviceId)),
            new KeyValuePair<string, JsonValue>(_checkWifiKey, JsonValue.FromBoolean(_checkWifi)),
            new KeyValuePair<string, JsonValue>(_wifiSsidKey, JsonValue.FromString(WifiSsid)),
            new KeyValuePair<string, JsonValue>(_wifiBssidKey, JsonValue.FromString(WifiBssid)),
            new KeyValuePair<string, JsonValue>(_checkDirectCableKey, JsonValue.FromBoolean(_checkDirectCable)),
            new KeyValuePair<string, JsonValue>(_directCableAdapterKey, JsonValue.FromString(_directCableAdapterId)),
            new KeyValuePair<string, JsonValue>(_wifiNetworksKey, JsonValue.FromArray(_wifiNetworks.Select(x => x.ToJson())))
        });

        internal static PowerDevice FromJson(JsonValue json) => new PowerDevice(json[_idKey]?.ToText(), json[_nameKey]?.ToText(), ReadFlag(json, _enabledKey), ReadFlag(json, _checkPingKey), json[_addressKey]?.ToText(), json[_connectedToKey]?.ToText(), ReadFlag(json, _checkWifiKey), ReadWifiNetworks(json), ReadFlag(json, _checkDirectCableKey), json[_directCableAdapterKey]?.ToText());
    }
}