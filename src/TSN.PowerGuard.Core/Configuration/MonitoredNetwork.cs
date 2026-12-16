using System;
using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// A network in the priority-ordered internet watcher list.
    /// </summary>
    public sealed class MonitoredNetwork
    {
        /// <summary>Initializes a monitored network entry.</summary>
        /// <param name="id">The stable identifier of the entry. A new identifier is assigned when <see langword="null"/> or white space.</param>
        /// <param name="name">The display name.</param>
        /// <param name="kind">Whether the network is reached over Wi-Fi or wired Ethernet.</param>
        /// <param name="wifiProfile">The saved Wi-Fi profile name for Wi-Fi networks.</param>
        /// <param name="adapterId">The physical adapter identifier for wired Ethernet networks.</param>
        /// <param name="enabled"><see langword="true"/> if the network is enabled for internet failover.</param>
        public MonitoredNetwork(string id, string name, NetworkTargetKind kind, string wifiProfile, string adapterId, bool enabled)
        {
            _id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id.Trim();
            _name = name ?? string.Empty;
            _kind = kind == NetworkTargetKind.Ethernet ? NetworkTargetKind.Ethernet : NetworkTargetKind.Wifi;
            _wifiProfile = (wifiProfile ?? string.Empty).Trim();
            _adapterId = (adapterId ?? string.Empty).Trim();
            _enabled = enabled;
        }



        private const string _idKey = "Id";
        private const string _nameKey = "Name";
        private const string _kindKey = "Kind";
        private const string _wifiProfileKey = "WifiProfile";
        private const string _adapterIdKey = "AdapterId";
        private const string _enabledKey = "Enabled";
        private const string _wifiCode = "wifi";
        private const string _ethernetCode = "ethernet";

        private readonly string _id;
        private readonly string _name;
        private readonly NetworkTargetKind _kind;
        private readonly string _wifiProfile;
        private readonly string _adapterId;
        private readonly bool _enabled;

        /// <summary>Gets the stable identifier.</summary>
        public string Id => _id;
        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets the connection kind.</summary>
        public NetworkTargetKind Kind => _kind;
        /// <summary>Gets the saved Wi-Fi profile name, or an empty string.</summary>
        public string WifiProfile => _wifiProfile;
        /// <summary>Gets the physical Ethernet adapter identifier, or an empty string.</summary>
        public string AdapterId => _adapterId;
        /// <summary>Gets a value indicating whether the network is enabled.</summary>
        public bool Enabled => _enabled;
        /// <summary>Gets a value indicating whether the network has a valid target and is enabled.</summary>
        public bool IsMonitored => _enabled && (_kind == NetworkTargetKind.Wifi ? _wifiProfile.Length > 0 : _adapterId.Length > 0);



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_idKey, JsonValue.FromString(_id)),
            new KeyValuePair<string, JsonValue>(_nameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(_kindKey, JsonValue.FromString(_kind == NetworkTargetKind.Ethernet ? _ethernetCode : _wifiCode)),
            new KeyValuePair<string, JsonValue>(_wifiProfileKey, JsonValue.FromString(_wifiProfile)),
            new KeyValuePair<string, JsonValue>(_adapterIdKey, JsonValue.FromString(_adapterId)),
            new KeyValuePair<string, JsonValue>(_enabledKey, JsonValue.FromBoolean(_enabled))
        });

        internal static MonitoredNetwork FromJson(JsonValue json)
        {
            var kindText = json[_kindKey]?.ToText();
            var kind = string.Equals(kindText, _ethernetCode, StringComparison.OrdinalIgnoreCase) ? NetworkTargetKind.Ethernet : NetworkTargetKind.Wifi;
            var enabled = json[_enabledKey] != null && json[_enabledKey].TryGetBoolean(out var value) && value;
            return new MonitoredNetwork(json[_idKey]?.ToText(), json[_nameKey]?.ToText(), kind, json[_wifiProfileKey]?.ToText(), json[_adapterIdKey]?.ToText(), enabled);
        }
    }
}