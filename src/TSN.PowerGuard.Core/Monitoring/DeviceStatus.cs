using System.Collections.Generic;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The result of the last check of a monitored device.
    /// </summary>
    public sealed class DeviceStatus
    {
        /// <summary>Initializes the status of a device.</summary>
        /// <param name="name">The display name. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="address">The IP address. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="role">The role of the device.</param>
        /// <param name="index">The zero-based priority of a connection point among the monitored connection points; -1 for a witness.</param>
        /// <param name="isUp"><see langword="true"/> if the device responded.</param>
        public DeviceStatus(string name, string address, DeviceRole role, int index, bool isUp)
        {
            _name = name ?? string.Empty;
            _address = address ?? string.Empty;
            _role = role;
            _index = index;
            _isUp = isUp;
        }



        private const string _nameKey = "name";
        private const string _addressKey = "address";
        private const string _roleKey = "role";
        private const string _indexKey = "index";
        private const string _upKey = "up";

        private readonly string _name;
        private readonly string _address;
        private readonly DeviceRole _role;
        private readonly int _index;
        private readonly bool _isUp;

        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets the IP address.</summary>
        public string Address => _address;
        /// <summary>Gets the role of the device.</summary>
        public DeviceRole Role => _role;
        /// <summary>Gets the zero-based priority of a connection point among the monitored connection points; -1 for a witness.</summary>
        public int Index => _index;
        /// <summary>Gets a value indicating whether the device responded to the last check.</summary>
        public bool IsUp => _isUp;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_nameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(_addressKey, JsonValue.FromString(_address)),
            new KeyValuePair<string, JsonValue>(_roleKey, JsonValue.FromString(EnumCode.ToCode(_role))),
            new KeyValuePair<string, JsonValue>(_indexKey, JsonValue.FromNumber(_index)),
            new KeyValuePair<string, JsonValue>(_upKey, JsonValue.FromBoolean(_isUp))
        });

        internal static DeviceStatus FromJson(JsonValue json) => new DeviceStatus(json[_nameKey]?.ToText(), json[_addressKey]?.ToText(), EnumCode.Parse<DeviceRole>(json[_roleKey]?.ToText()), json[_indexKey] != null && json[_indexKey].TryGetInt32(out var index) ? index : -1, json[_upKey] != null && json[_upKey].TryGetBoolean(out var isUp) && isUp);
    }
}