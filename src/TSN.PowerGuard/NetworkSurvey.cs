using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard
{
    /// <summary>
    /// What this computer sees around it at one moment: the gateway, the visible and saved Wi-Fi networks, the wired
    /// adapters and the devices on the local network.
    /// </summary>
    internal sealed class NetworkSurvey
    {
        private NetworkSurvey(IReadOnlyDictionary<string, string> hostNames)
        {
            var wlan = new WlanClient();
            var adapters = new NetworkAdapters();
            var visible = wlan.GetVisibleNetworks();
            _hostNames = hostNames;
            _accessDenied = visible.AccessDenied;
            _networks = visible.Entries.Where(x => x.Ssid.Length > 0).OrderByDescending(x => x.Rssi).ToArray();
            _connected = wlan.GetAdapters().FirstOrDefault(x => x.IsConnected);
            _savedProfiles = WlanClient.GetProfiles().Select(x => new KeyValuePair<string, string>(x, wlan.GetProfileSsid(x))).ToArray();
            _wiredAdapters = adapters.GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet).ToArray();
            _gateway = NetworkAdapters.GetDefaultGateway() ?? string.Empty;
            _adapterId = _gateway.Length > 0 ? adapters.FindAdapter(_gateway) ?? string.Empty : string.Empty;
            _neighbors = adapters.GetLanNeighbors().Where(x => string.Equals(x.AdapterId, _adapterId, StringComparison.OrdinalIgnoreCase)).ToArray();
        }



        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(3);

        private readonly IReadOnlyDictionary<string, string> _hostNames;
        private readonly bool _accessDenied;
        private readonly WifiBssEntry[] _networks;
        private readonly WifiAdapterState _connected;
        private readonly KeyValuePair<string, string>[] _savedProfiles;
        private readonly PhysicalAdapterInfo[] _wiredAdapters;
        private readonly string _gateway;
        private readonly string _adapterId;
        private readonly ArpNeighborInfo[] _neighbors;

        /// <summary>Gets a value indicating whether Windows refused access to the visible Wi-Fi networks.</summary>
        public bool AccessDenied => _accessDenied;
        /// <summary>Gets the visible Wi-Fi transmitters, strongest first.</summary>
        public IReadOnlyList<WifiBssEntry> Networks => _networks;
        /// <summary>Gets the saved Wi-Fi profiles: the profile name and the network name.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> SavedProfiles => _savedProfiles;
        public IReadOnlyList<PhysicalAdapterInfo> WiredAdapters => _wiredAdapters;
        /// <summary>Gets the address of the gateway, or an empty string.</summary>
        public string Gateway => _gateway;
        /// <summary>Gets the devices on the local network of the gateway.</summary>
        public IReadOnlyList<ArpNeighborInfo> Neighbors => _neighbors;
        /// <summary>Gets the name of the connected Wi-Fi network, or an empty string.</summary>
        public string ConnectedSsid => _connected?.ConnectedSsid ?? string.Empty;



        /// <summary>Reads what is already known to Windows without waiting.</summary>
        public static NetworkSurvey TakeQuick() => new NetworkSurvey(new Dictionary<string, string>());
        /// <summary>Searches for Wi-Fi networks and for devices on the local network, which takes several seconds.</summary>
        public static async Task<NetworkSurvey> TakeFullAsync()
        {
            var scan = new WlanClient().StartScan() == WifiScanOutcome.Started ? Task.Delay(_scanWait) : Task.CompletedTask;
            var quick = TakeQuick();
            if (quick._adapterId.Length > 0)
                await LanSweeper.RunOnceAsync(quick._adapterId).ConfigureAwait(false);
            await scan.ConfigureAwait(false);
            return new NetworkSurvey(await HostNameFinder.FindAsync(quick._adapterId, quick._gateway, TakeQuick()._neighbors.Select(x => x.IpAddress)).ConfigureAwait(false));
        }
        /// <summary>Gets the name of a device on the local network, or an empty string when it has none.</summary>
        public string GetHostName(string address) => _hostNames.TryGetValue(address, out var name) ? name : string.Empty;
        public bool IsSaved(string ssid) => _savedProfiles.Any(x => string.Equals(x.Value, ssid, StringComparison.OrdinalIgnoreCase));
        /// <summary>Determines whether a transmitter may belong to a phone that shares its connection. Some repeaters look the same, so this is only a hint.</summary>
        public bool MayBePhone(WifiBssEntry entry) => MacAddress.IsLocallyAdministered(entry.Bssid) && !_neighbors.Any(x => MacAddress.AreSameDevice(x.MacAddress, entry.Bssid)) && !_networks.Any(x => !MacAddress.IsLocallyAdministered(x.Bssid) && MacAddress.AreSameDevice(x.Bssid, entry.Bssid));
        /// <summary>Groups transmitters that belong to one device or carry the same network name.</summary>
        public IReadOnlyList<IReadOnlyList<WifiBssEntry>> GroupByDevice()
        {
            var groups = new List<List<WifiBssEntry>>();
            foreach (var entry in _networks)
            {
                var related = groups.Where(x => x.Any(y => string.Equals(y.Ssid, entry.Ssid, StringComparison.OrdinalIgnoreCase) || MacAddress.AreSameDevice(y.Bssid, entry.Bssid))).ToArray();
                if (related.Length == 0)
                {
                    groups.Add(new List<WifiBssEntry> { entry });
                    continue;
                }
                related[0].Add(entry);
                foreach (var other in related.Skip(1))
                {
                    related[0].AddRange(other);
                    groups.Remove(other);
                }
            }
            return groups;
        }
        /// <summary>Gets one transmitter for every device that broadcasts a network name, strongest first.</summary>
        public IReadOnlyList<WifiBssEntry> GetTransmitters(string ssid)
        {
            var found = new List<WifiBssEntry>();
            foreach (var entry in _networks.Where(x => string.Equals(x.Ssid, ssid, StringComparison.OrdinalIgnoreCase)))
                if (!found.Any(x => string.Equals(x.Bssid, entry.Bssid, StringComparison.OrdinalIgnoreCase) || MacAddress.AreSameDevice(x.Bssid, entry.Bssid)))
                    found.Add(entry);
            return found;
        }
    }
}