using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// A connection point: a modem, router, repeater or access point through which the computer reaches the network.
    /// </summary>
    public sealed class Uplink
    {
        /// <summary>Initializes a connection point.</summary>
        /// <param name="name">The display name. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="address">The IP address that is pinged. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="connection">How the computer reaches the connection point.</param>
        /// <param name="wifiProfile">The name of the saved Wi-Fi profile used to connect to it. <see langword="null"/> is stored as an empty string.</param>
        /// <param name="enabled"><see langword="true"/> if the connection point is monitored.</param>
        public Uplink(string name, string address, ConnectionKind connection, string wifiProfile, bool enabled)
        {
            _name = name ?? string.Empty;
            _address = address ?? string.Empty;
            _connection = connection == ConnectionKind.Wifi || connection == ConnectionKind.Ethernet ? connection : ConnectionKind.Automatic;
            _wifiProfile = wifiProfile ?? string.Empty;
            _enabled = enabled;
        }



        private const string _connectionKey = "Connection";
        private const string _wifiProfileKey = "WifiProfile";

        private readonly string _name;
        private readonly string _address;
        private readonly ConnectionKind _connection;
        private readonly string _wifiProfile;
        private readonly bool _enabled;

        internal const string NameKey = "Name";
        internal const string AddressKey = "Address";
        internal const string EnabledKey = "Enabled";

        /// <summary>Gets the display name.</summary>
        public string Name => _name;
        /// <summary>Gets the IP address that is pinged.</summary>
        public string Address => _address;
        /// <summary>Gets how the computer reaches the connection point.</summary>
        public ConnectionKind Connection => _connection;
        /// <summary>Gets the name of the saved Wi-Fi profile used to connect to the connection point, or an empty string.</summary>
        public string WifiProfile => _wifiProfile;
        /// <summary>Gets a value indicating whether the connection point is turned on in the settings.</summary>
        public bool Enabled => _enabled;
        /// <summary>Gets a value indicating whether the connection point is monitored: it is turned on and has an address.</summary>
        public bool IsMonitored => _enabled && _address.Length > 0;
        /// <summary>Gets a value indicating whether the computer can be connected to this connection point: its connection kind is Wi-Fi and a profile is selected.</summary>
        public bool IsSwitchable => _connection == ConnectionKind.Wifi && _wifiProfile.Length > 0;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(NameKey, JsonValue.FromString(_name)),
            new KeyValuePair<string, JsonValue>(AddressKey, JsonValue.FromString(_address)),
            new KeyValuePair<string, JsonValue>(_connectionKey, JsonValue.FromString(_connection.ToCode())),
            new KeyValuePair<string, JsonValue>(_wifiProfileKey, JsonValue.FromString(_wifiProfile)),
            new KeyValuePair<string, JsonValue>(EnabledKey, JsonValue.FromBoolean(_enabled))
        });

        internal static Uplink FromJson(JsonValue json) => new Uplink(json[NameKey]?.ToText(), json[AddressKey]?.ToText(), ConnectionKindExtensions.ParseConnectionKind(json[_connectionKey]?.ToText()), json[_wifiProfileKey]?.ToText(), json[EnabledKey] != null && json[EnabledKey].TryGetBoolean(out var enabled) && enabled);
    }
}