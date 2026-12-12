namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The network adapter queries the watcher needs to tell a power outage from a local network that was turned off
    /// on this computer.
    /// </summary>
    /// <remarks>
    /// The members do not throw: a failure is reported as "unknown" or "not usable".
    /// </remarks>
    public interface INetworkAdapters
    {
        /// <summary>Finds the network adapter through which an address is reached.</summary>
        /// <param name="address">The IP address.</param>
        /// <returns>The identifier of the adapter, or <see langword="null"/> when it cannot be determined.</returns>
        string FindAdapter(string address);
        /// <summary>Determines whether a network adapter can carry traffic as far as this computer is concerned.</summary>
        /// <param name="adapterId">The identifier returned by <see cref="FindAdapter(string)"/>.</param>
        /// <returns><see langword="false"/> if the adapter is disabled or removed, or is a Wi-Fi adapter whose radio is turned off; otherwise, <see langword="true"/>, even when no cable or network is connected.</returns>
        bool IsUsable(string adapterId);
    }
}