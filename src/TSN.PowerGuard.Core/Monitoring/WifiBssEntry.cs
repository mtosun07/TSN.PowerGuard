using System;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// One visible Wi-Fi access point entry returned by a scan.
    /// </summary>
    public sealed class WifiBssEntry : IEquatable<WifiBssEntry>
    {
        /// <summary>Initializes a visible Wi-Fi BSS entry.</summary>
        /// <param name="interfaceId">The Wi-Fi adapter interface identifier.</param>
        /// <param name="ssid">The broadcast network name (SSID).</param>
        /// <param name="bssid">The access point BSSID (MAC address).</param>
        /// <param name="rssi">The signal strength in dBm.</param>
        /// <param name="frequencyKilohertz">The center frequency in kHz.</param>
        /// <param name="lastSeenUtc">The UTC time at which the beacon or probe response was last received.</param>
        public WifiBssEntry(Guid interfaceId, string ssid, string bssid, int rssi, int frequencyKilohertz, DateTime lastSeenUtc)
        {
            _interfaceId = interfaceId;
            _ssid = ssid ?? string.Empty;
            _bssid = bssid ?? string.Empty;
            _rssi = rssi;
            _frequencyKilohertz = frequencyKilohertz;
            _lastSeenUtc = lastSeenUtc;
        }



        private readonly Guid _interfaceId;
        private readonly string _ssid;
        private readonly string _bssid;
        private readonly int _rssi;
        private readonly int _frequencyKilohertz;
        private readonly DateTime _lastSeenUtc;

        /// <summary>Gets the Wi-Fi adapter interface identifier.</summary>
        public Guid InterfaceId => _interfaceId;
        /// <summary>Gets the broadcast SSID.</summary>
        public string Ssid => _ssid;
        /// <summary>Gets the BSSID (MAC address) in uppercase colon-separated form.</summary>
        public string Bssid => _bssid;
        /// <summary>Gets the signal strength in dBm.</summary>
        public int Rssi => _rssi;
        /// <summary>Gets the center frequency in kHz.</summary>
        public int FrequencyKilohertz => _frequencyKilohertz;
        /// <summary>Gets the UTC time at which the network was last seen by the driver.</summary>
        public DateTime LastSeenUtc => _lastSeenUtc;



        /// <inheritdoc/>
        public bool Equals(WifiBssEntry other) => other != null && _interfaceId == other._interfaceId && string.Equals(_ssid, other._ssid, StringComparison.Ordinal) && string.Equals(_bssid, other._bssid, StringComparison.OrdinalIgnoreCase) && _rssi == other._rssi && _frequencyKilohertz == other._frequencyKilohertz && _lastSeenUtc == other._lastSeenUtc;
        /// <inheritdoc/>
        public override bool Equals(object obj) => Equals(obj as WifiBssEntry);
        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = _interfaceId.GetHashCode();
                hash = hash * 397 ^ StringComparer.Ordinal.GetHashCode(_ssid);
                hash = hash * 397 ^ StringComparer.OrdinalIgnoreCase.GetHashCode(_bssid);
                hash = hash * 397 ^ _rssi;
                hash = hash * 397 ^ _frequencyKilohertz;
                hash = hash * 397 ^ _lastSeenUtc.GetHashCode();
                return hash;
            }
        }

        /// <summary>Compares two entries for equality.</summary>
        public static bool operator ==(WifiBssEntry left, WifiBssEntry right) => Equals(left, right);
        /// <summary>Compares two entries for inequality.</summary>
        public static bool operator !=(WifiBssEntry left, WifiBssEntry right) => !Equals(left, right);
    }
}