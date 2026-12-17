using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Physical network adapter queries and state operations. Virtual and VPN adapters are excluded.
    /// </summary>
    public interface INetworkAdapters
    {
        /// <summary>Finds the network adapter through which an address is reached.</summary>
        /// <param name="address">The IP address.</param>
        /// <returns>The identifier of the adapter, or <see langword="null"/> when it cannot be determined.</returns>
        string FindAdapter(string address);
        /// <summary>Determines whether a network adapter can carry traffic as far as this computer is concerned.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns><see langword="false"/> if disabled or removed, or a Wi-Fi adapter whose radio is off; otherwise <see langword="true"/>.</returns>
        bool IsUsable(string adapterId);
        /// <summary>Determines whether an IP address lies on an active local subnet of the specified adapter.</summary>
        /// <param name="address">The IP address.</param>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns><see langword="true"/> if the adapter is up and the address belongs to one of its connected subnets; otherwise <see langword="false"/>.</returns>
        bool IsAddressOnAdapterSubnet(string address, string adapterId);
        /// <summary>Returns all physical Ethernet and Wi-Fi adapters on the computer.</summary>
        /// <returns>The list of physical adapters, including disabled ones.</returns>
        IReadOnlyList<PhysicalAdapterInfo> GetPhysicalAdapters();
        /// <summary>Enables or disables a physical network adapter.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <param name="enabled"><see langword="true"/> to enable; <see langword="false"/> to disable.</param>
        /// <returns><see langword="true"/> if the operation succeeded; otherwise <see langword="false"/>.</returns>
        bool SetAdapterEnabled(string adapterId, bool enabled);
        /// <summary>Temporarily gives a physical adapter the highest IPv4 route priority without altering automatic settings permanently.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <param name="previousState">When the method returns <see langword="true"/>, the previous metric state to restore later.</param>
        /// <returns><see langword="true"/> if the metric was read and lowered; otherwise <see langword="false"/>.</returns>
        bool TryApplyLowMetric(string adapterId, out MetricOverrideRecord previousState);
        /// <summary>Restores a previously saved IPv4 adapter metric state.</summary>
        /// <param name="state">The state captured before the temporary override.</param>
        /// <returns><see langword="true"/> if restored; otherwise <see langword="false"/>.</returns>
        bool TryRestoreMetric(MetricOverrideRecord state);
        /// <summary>Returns the IPv4 hosts that Windows currently has a hardware address for.</summary>
        /// <returns>The hosts seen on physical adapters. Hosts contacted a while ago can still be listed.</returns>
        IReadOnlyList<ArpNeighborInfo> GetLanNeighbors();
        /// <summary>Returns the IPv4 gateway of an adapter.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns>The address of the gateway, or <see langword="null"/> when the adapter has none.</returns>
        string GetGatewayAddress(string adapterId);
    }
}