using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>A witness: another mains-powered device on the local network that is only pinged.</summary>
    public sealed class Witness
    {
        /// <summary>Initializes a witness.</summary>
        /// <param name="name">The display name. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="address">The IP address that is pinged. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="enabled"><see langword="true"/> if the witness is monitored.</param>
        public Witness(string name, string address, bool enabled)
        {
            _name = name ?? string.Empty;
            _address = address ?? string.Empty;
            _enabled = enabled;
        }



        private readonly string _name;
        private readonly string _address;
        private readonly bool _enabled;

        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets the IP address that is pinged.</summary>
        public string Address => _address;
        /// <summary>Gets a value indicating whether the witness is turned on in the settings.</summary>
        public bool Enabled => _enabled;
        /// <summary>Gets a value indicating whether the witness is monitored: it is turned on and has an address.</summary>
        public bool IsMonitored => _enabled && _address.Length > 0;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(Uplink.NameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(Uplink.AddressKey, JsonValue.FromString(_address)),
            new KeyValuePair<string, JsonValue>(Uplink.EnabledKey, JsonValue.FromBoolean(_enabled))
        });

        internal static Witness FromJson(JsonValue json) => new Witness(json[Uplink.NameKey]?.ToText(), json[Uplink.AddressKey]?.ToText(), json[Uplink.EnabledKey] != null && json[Uplink.EnabledKey].TryGetBoolean(out var enabled) && enabled);
    }
}