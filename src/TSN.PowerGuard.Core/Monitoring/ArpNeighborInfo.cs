namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// A host currently resolved in the local IPv4 ARP table.
    /// </summary>
    public sealed class ArpNeighborInfo
    {
        /// <summary>Initializes an ARP neighbor entry.</summary>
        /// <param name="ipAddress">The IPv4 address.</param>
        /// <param name="macAddress">The normalized hardware MAC address.</param>
        /// <param name="adapterId">The identifier of the adapter through which the host was observed.</param>
        public ArpNeighborInfo(string ipAddress, string macAddress, string adapterId)
        {
            _ipAddress = ipAddress ?? string.Empty;
            _macAddress = macAddress ?? string.Empty;
            _adapterId = adapterId ?? string.Empty;
        }



        private readonly string _ipAddress;
        private readonly string _macAddress;
        private readonly string _adapterId;

        /// <summary>Gets the IPv4 address.</summary>
        public string IpAddress => _ipAddress;
        /// <summary>Gets the normalized hardware MAC address.</summary>
        public string MacAddress => _macAddress;
        /// <summary>Gets the identifier of the adapter through which the host was observed.</summary>
        public string AdapterId => _adapterId;
    }
}