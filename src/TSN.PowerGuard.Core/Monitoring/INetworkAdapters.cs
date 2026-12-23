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
        /// <summary>Reads the current IPv4 route priority of an adapter.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <param name="record">When the method returns <see langword="true"/>, the priority, with which it can be restored later.</param>
        /// <returns><see langword="true"/> if the priority was read; otherwise <see langword="false"/>.</returns>
        bool TryReadMetric(string adapterId, out MetricOverrideRecord record);
        /// <summary>Gives an adapter the highest IPv4 route priority. Windows keeps the change until it is undone, so the caller reads and persists the original priority first.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns><see langword="true"/> if the priority was changed; otherwise <see langword="false"/>.</returns>
        bool TryApplyLowMetric(string adapterId);
        /// <summary>Restores a previously read IPv4 route priority. The adapter is found by its identifier, because Windows can give its index to another adapter after a restart.</summary>
        /// <param name="record">The priority read before the change.</param>
        /// <returns><see langword="true"/> if restored; <see langword="false"/> if the adapter is not present or refuses the change.</returns>
        bool TryRestoreMetric(MetricOverrideRecord record);
        /// <summary>Returns the IPv4 hosts that Windows currently has a hardware address for.</summary>
        /// <returns>The hosts seen on physical adapters. Hosts contacted a while ago can still be listed.</returns>
        IReadOnlyList<ArpNeighborInfo> GetLanNeighbors();
        /// <summary>Returns the IPv4 gateway of an adapter.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns>The address of the gateway, or <see langword="null"/> when the adapter has none.</returns>
        string GetGatewayAddress(string adapterId);
    }
}