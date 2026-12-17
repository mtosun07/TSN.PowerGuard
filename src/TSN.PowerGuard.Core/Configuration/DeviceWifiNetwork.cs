using System;
using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// A Wi-Fi network that a watched device broadcasts. A device with several radios broadcasts several of them.
    /// </summary>
    public sealed class DeviceWifiNetwork
    {
        /// <summary>Initializes a broadcast network.</summary>
        /// <param name="ssid">The Wi-Fi network name (SSID).</param>
        /// <param name="bssid">The BSSID of the access point when another device broadcasts the same name; otherwise <see langword="null"/> or empty.</param>
        public DeviceWifiNetwork(string ssid, string bssid)
        {
            _ssid = (ssid ?? string.Empty).Trim();
            _bssid = SettingsValidator.NormalizeBssid(bssid) ?? (bssid ?? string.Empty).Trim();
        }



        private const string _ssidKey = "Ssid";
        private const string _bssidKey = "Bssid";

        private readonly string _ssid;
        private readonly string _bssid;

        /// <summary>Gets the Wi-Fi network name (SSID).</summary>
        public string Ssid => _ssid;
        /// <summary>Gets the BSSID that tells the device apart from others with the same network name, or an empty string.</summary>
        public string Bssid => _bssid;



        /// <summary>Determines whether a visible or connected access point is this network.</summary>
        /// <param name="ssid">The name broadcast by the access point.</param>
        /// <param name="bssid">The BSSID of the access point.</param>
        /// <returns><see langword="true"/> if the name matches and, when a BSSID is recorded, the BSSID matches too; otherwise <see langword="false"/>.</returns>
        public bool Matches(string ssid, string bssid) => _ssid.Length > 0 && string.Equals(_ssid, ssid, StringComparison.OrdinalIgnoreCase) && (_bssid.Length == 0 || string.Equals(_bssid, bssid, StringComparison.OrdinalIgnoreCase));
        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_ssidKey, JsonValue.FromString(_ssid)),
            new KeyValuePair<string, JsonValue>(_bssidKey, JsonValue.FromString(_bssid))
        });

        internal static DeviceWifiNetwork FromJson(JsonValue json) => new DeviceWifiNetwork(json[_ssidKey]?.ToText(), json[_bssidKey]?.ToText());
    }
}