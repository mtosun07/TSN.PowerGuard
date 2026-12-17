using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard
{
    /// <summary>
    /// A device around this computer that can be added to the watched devices.
    /// </summary>
    internal sealed class DiscoveredDevice
    {
        private DiscoveredDevice(DiscoveredDeviceKind kind, string key, string name, string detail, string hint, string address, IReadOnlyList<DeviceWifiNetwork> networks, string cableAdapterId)
        {
            Kind = kind;
            Key = key;
            Name = name;
            Detail = detail;
            Hint = hint;
            Address = address;
            Networks = networks;
            CableAdapterId = cableAdapterId;
        }



        private static readonly DeviceWifiNetwork[] _noNetworks = Array.Empty<DeviceWifiNetwork>();

        public DiscoveredDeviceKind Kind { get; }
        /// <summary>Gets the value that identifies the device in repeated searches.</summary>
        public string Key { get; }
        public string Name { get; }
        public string Detail { get; }
        public string Hint { get; }
        public string Address { get; }
        public IReadOnlyList<DeviceWifiNetwork> Networks { get; }
        public string CableAdapterId { get; }



        private static string Describe(Translator translator, string address, DeviceWifiNetwork[] networks) => string.Join("   ", new[] { networks.Length > 0 ? translator.Format("picker.detailWifi", string.Join(", ", networks.Select(x => x.Ssid))) : null, address.Length > 0 ? translator.Format("picker.detailAddress", address) : null }.Where(x => x != null));

        /// <summary>Lists the devices of a survey. A device that is found in several ways is listed once.</summary>
        public static IReadOnlyList<DiscoveredDevice> FindAll(NetworkSurvey survey, Translator translator)
        {
            var devices = new List<DiscoveredDevice>();
            var routerHardware = survey.Neighbors.FirstOrDefault(x => string.Equals(x.IpAddress, survey.Gateway, StringComparison.OrdinalIgnoreCase))?.MacAddress;
            var listedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { survey.Gateway };
            var routerNetworks = _noNetworks;
            foreach (var group in survey.GroupByDevice())
            {
                var networks = group.Select(x => x.Ssid).Distinct(StringComparer.OrdinalIgnoreCase).Select(x => new DeviceWifiNetwork(x, null)).ToArray();
                if (group.Any(x => MacAddress.AreSameDevice(x.Bssid, routerHardware)))
                {
                    routerNetworks = networks;
                    continue;
                }
                var isKnown = group.Any(x => survey.IsSaved(x.Ssid) || string.Equals(x.Ssid, survey.ConnectedSsid, StringComparison.OrdinalIgnoreCase));
                var host = survey.Neighbors.FirstOrDefault(x => !listedHosts.Contains(x.IpAddress) && group.Any(y => MacAddress.AreSameDevice(x.MacAddress, y.Bssid)));
                var address = host?.IpAddress ?? string.Empty;
                listedHosts.Add(address);
                var hint = !isKnown && host == null ? translator["picker.hintNeighbor"] : group.All(survey.MayBePhone) ? translator["picker.hintPhoneNetwork"] : string.Empty;
                devices.Add(new DiscoveredDevice(isKnown || host != null ? DiscoveredDeviceKind.Transmitter : DiscoveredDeviceKind.NearbyTransmitter, "wifi:" + networks[0].Ssid, translator.Format("picker.transmitterName", networks[0].Ssid), Describe(translator, address, networks), hint, address, networks, string.Empty));
            }
            if (survey.Gateway.Length > 0)
                devices.Insert(0, new DiscoveredDevice(DiscoveredDeviceKind.Router, "router", translator["picker.routerName"], Describe(translator, survey.Gateway, routerNetworks), string.Empty, survey.Gateway, routerNetworks, string.Empty));
            foreach (var adapter in survey.WiredAdapters.Where(x => x.IsEnabled && x.IsMediaConnected))
                devices.Add(new DiscoveredDevice(DiscoveredDeviceKind.Cable, "cable:" + adapter.AdapterId, translator["picker.cableName"], translator.Format("picker.detailCable", adapter.Name), translator["picker.hintCable"], string.Empty, _noNetworks, adapter.AdapterId));
            foreach (var host in survey.Neighbors.Where(x => !listedHosts.Contains(x.IpAddress)).OrderBy(x => survey.GetHostName(x.IpAddress).Length > 0 ? 0 : 1))
            {
                var name = survey.GetHostName(host.IpAddress);
                devices.Add(new DiscoveredDevice(DiscoveredDeviceKind.Host, "host:" + host.IpAddress, name.Length > 0 ? name : translator.Format("picker.hostName", host.IpAddress), Describe(translator, host.IpAddress, _noNetworks) + "   " + translator.Format("picker.detailHardware", host.MacAddress), MacAddress.IsLocallyAdministered(host.MacAddress) ? translator["picker.hintBattery"] : string.Empty, host.IpAddress, _noNetworks, string.Empty));
            }
            return devices;
        }
        /// <summary>Finds the configured device that this device already stands for.</summary>
        /// <returns>The configured device, or <see langword="null"/>.</returns>
        public PowerDevice FindExisting(IReadOnlyList<PowerDevice> devices, MonitorStatus status)
        {
            var currentId = Address.Length == 0 ? null : status?.Devices.FirstOrDefault(x => string.Equals(x.Address, Address, StringComparison.OrdinalIgnoreCase))?.Id;
            return devices.FirstOrDefault(x => Address.Length > 0 && x.CheckPing && (string.Equals(x.Address, Address, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, currentId, StringComparison.Ordinal)))
                ?? devices.FirstOrDefault(x => Kind != DiscoveredDeviceKind.Router && x.HasWifi && x.WifiNetworks.Any(y => Networks.Any(z => string.Equals(y.Ssid, z.Ssid, StringComparison.OrdinalIgnoreCase))))
                ?? devices.FirstOrDefault(x => CableAdapterId.Length > 0 && x.HasDirectCable && string.Equals(x.DirectCableAdapterId, CableAdapterId, StringComparison.OrdinalIgnoreCase));
        }
        /// <summary>Creates the settings of this device.</summary>
        /// <param name="routerId">The identifier of the router through which a plain network device is reached.</param>
        /// <returns>The device with a new identifier.</returns>
        public PowerDevice CreateDevice(string routerId) => new PowerDevice(null, Name, true, Address.Length > 0, Address, Kind == DiscoveredDeviceKind.Host ? routerId : null, Networks.Count > 0, Networks, CableAdapterId.Length > 0, CableAdapterId);
    }
}