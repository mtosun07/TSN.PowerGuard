using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Network adapter queries over <see cref="NetworkInterface"/>, the IP Helper API and the Native Wifi API, all of
    /// which are available on every supported Windows version.
    /// </summary>
    /// <remarks>
    /// Windows does not list a disabled adapter at all, so an adapter that is not listed is not usable. An adapter
    /// that is enabled but has no cable or network connected is usable: the device at the other end may simply have
    /// lost power.
    /// </remarks>
    public sealed class NetworkAdapters : INetworkAdapters
    {
        private static NetworkInterface[] GetInterfaces()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (NetworkInformationException)
            {
                return Array.Empty<NetworkInterface>();
            }
        }
        private static bool HasIndex(NetworkInterface adapter, AddressFamily family, uint index)
        {
            try
            {
                var properties = adapter.GetIPProperties();
                return (family == AddressFamily.InterNetworkV6 ? properties.GetIPv6Properties()?.Index : properties.GetIPv4Properties()?.Index) == index;
            }
            catch (NetworkInformationException)
            {
                return false;
            }
        }

        /// <inheritdoc/>
        public string FindAdapter(string address)
        {
            if (!IPAddress.TryParse(address, out var target))
                return null;
            var socketAddress = new IPEndPoint(target, 0).Serialize();
            var destination = Enumerable.Range(0, socketAddress.Size).Select(x => socketAddress[x]).ToArray();
            return NativeMethods.GetBestInterfaceEx(destination, out var index) != 0 ? null : GetInterfaces().FirstOrDefault(x => HasIndex(x, target.AddressFamily, index))?.Id;
        }
        /// <inheritdoc/>
        public bool IsUsable(string adapterId)
        {
            var adapter = GetInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase));
            return adapter != null && !(adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && Guid.TryParse(adapter.Id, out var id) && WlanClient.IsRadioOff(id));
        }

        /// <summary>Finds the IPv4 address of the default gateway, which is the usual first connection point.</summary>
        /// <returns>The address of the gateway of the first connected adapter that has one; <see langword="null"/> if there is none.</returns>
        public static string GetDefaultGateway()
        {
            try
            {
                return GetInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback).SelectMany(x => x.GetIPProperties().GatewayAddresses).Select(x => x.Address).FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork && !x.Equals(IPAddress.Any))?.ToString();
            }
            catch (NetworkInformationException)
            {
                return null;
            }
        }
    }
}