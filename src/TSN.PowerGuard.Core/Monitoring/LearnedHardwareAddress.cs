using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The hardware address with which a device answers when the computer is connected in a particular way.
    /// </summary>
    /// <remarks>
    /// Some repeaters replace the hardware addresses of the devices behind them, so the same device can have another
    /// address when the computer is connected to another access point.
    /// </remarks>
    public sealed class LearnedHardwareAddress
    {
        /// <summary>Initializes an observed hardware address.</summary>
        /// <param name="connectionId">The BSSID of the access point, or the adapter identifier of a wired connection.</param>
        /// <param name="networkName">The name of the Wi-Fi network, or an empty string for a wired connection.</param>
        /// <param name="address">The normalized hardware address.</param>
        public LearnedHardwareAddress(string connectionId, string networkName, string address)
        {
            _connectionId = connectionId ?? string.Empty;
            _networkName = networkName ?? string.Empty;
            _address = address ?? string.Empty;
        }



        private const string _connectionIdKey = "ConnectionId";
        private const string _networkNameKey = "NetworkName";
        private const string _addressKey = "Address";

        private readonly string _connectionId;
        private readonly string _networkName;
        private readonly string _address;

        /// <summary>Gets the BSSID of the access point, or the adapter identifier of a wired connection.</summary>
        public string ConnectionId => _connectionId;
        /// <summary>Gets the name of the Wi-Fi network, or an empty string for a wired connection.</summary>
        public string NetworkName => _networkName;
        /// <summary>Gets the normalized hardware address.</summary>
        public string Address => _address;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_connectionIdKey, JsonValue.FromString(_connectionId)),
            new KeyValuePair<string, JsonValue>(_networkNameKey, JsonValue.FromString(_networkName)),
            new KeyValuePair<string, JsonValue>(_addressKey, JsonValue.FromString(_address))
        });

        internal static LearnedHardwareAddress FromJson(JsonValue json) => new LearnedHardwareAddress(json[_connectionIdKey]?.ToText(), json[_networkNameKey]?.ToText(), json[_addressKey]?.ToText());
    }
}