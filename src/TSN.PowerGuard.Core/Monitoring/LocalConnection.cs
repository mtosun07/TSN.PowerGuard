namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// How the computer is connected to a local network through one adapter.
    /// </summary>
    internal sealed class LocalConnection
    {
        public LocalConnection(string adapterId, string networkName, string bssid, string gatewayAddress, string gatewayHardwareAddress)
        {
            _adapterId = adapterId ?? string.Empty;
            _networkName = networkName ?? string.Empty;
            _bssid = bssid ?? string.Empty;
            _gatewayAddress = gatewayAddress ?? string.Empty;
            _gatewayHardwareAddress = gatewayHardwareAddress ?? string.Empty;
        }



        private readonly string _adapterId;
        private readonly string _networkName;
        private readonly string _bssid;
        private readonly string _gatewayAddress;
        private readonly string _gatewayHardwareAddress;

        /// <summary>Gets the BSSID of the connected access point, or the adapter identifier when there is none.</summary>
        public string Id => _bssid.Length > 0 ? _bssid : _adapterId;
        /// <summary>Gets the name of the connected Wi-Fi network, or an empty string for a wired connection.</summary>
        public string NetworkName => _networkName;
        public string Bssid => _bssid;
        public string GatewayAddress => _gatewayAddress;
        public string GatewayHardwareAddress => _gatewayHardwareAddress;
    }
}