using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Decides whether an answer at the address of a device really comes from the home network and from that device,
    /// and follows a device to a new address.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The hardware address of a device is learned separately for every access point and wired adapter, because some
    /// repeaters replace the hardware addresses of the devices behind them.
    /// </para>
    /// <para>
    /// An unexplained hardware address only rejects an answer where another one was learned under the same connection.
    /// </para>
    /// </remarks>
    internal sealed class DeviceIdentities
    {
        public DeviceIdentities(ILearnedDeviceStore store, PowerGuardSettings settings)
        {
            _store = store;
            _learned = new Dictionary<string, LearnedDevice>(StringComparer.Ordinal);
            _sightings = new Dictionary<string, Sighting>(StringComparer.Ordinal);
            _moves = new Dictionary<string, Sighting>(StringComparer.Ordinal);
            _trusted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in store.LoadLearnedDevices())
                _learned[item.DeviceId] = item;
            ApplySettings(settings);
        }



        private const int _sightingsToLearn = 3;
        private const int _sightingsToMove = 2;
        private const int _maximumConnections = 16;
        private const int _answersThatIdentifyHome = 2;

        private readonly ILearnedDeviceStore _store;
        private readonly Dictionary<string, LearnedDevice> _learned;
        private readonly Dictionary<string, Sighting> _sightings;
        private readonly Dictionary<string, Sighting> _moves;
        private readonly HashSet<string> _trusted;
        private string _homeNetwork = string.Empty;

        private bool HasAny => _learned.Values.Any(x => x.HardwareAddresses.Count > 0);



        private IEnumerable<string> GetHomeNetworks(PowerGuardSettings settings) => _learned.Values.SelectMany(x => x.HardwareAddresses).Select(x => x.NetworkName).Concat(settings.HomeWifiNames).Concat(new[] { _homeNetwork }).Where(x => !string.IsNullOrEmpty(x) && !settings.OtherWifiNames.Contains(x, StringComparer.OrdinalIgnoreCase));
        private void Save() => _store.SaveLearnedDevices(_learned.Values.ToArray());
        private void Learn(PowerDevice device, string hardwareAddress, LocalConnection connection, bool forgetOthers)
        {
            _learned.TryGetValue(device.Id, out var known);
            var kept = known == null || forgetOthers ? Enumerable.Empty<LearnedHardwareAddress>() : known.HardwareAddresses.Where(x => !IsSame(x.ConnectionId, connection.Id));
            var all = kept.Concat(new[] { new LearnedHardwareAddress(connection.Id, connection.NetworkName, hardwareAddress) }).ToArray();
            _learned[device.Id] = new LearnedDevice(device.Id, device.Address, known == null ? device.Address : known.CurrentAddress, all.Skip(Math.Max(0, all.Length - _maximumConnections)));
            _sightings.Remove(device.Id);
            Save();
        }
        private void Observe(PowerDevice device, string hardwareAddress, LocalConnection connection)
        {
            if (Count(_sightings, device.Id, connection.Id + hardwareAddress) >= _sightingsToLearn)
                Learn(device, hardwareAddress, connection, false);
        }
        private bool BelongsToAnother(PowerDevice device, string hardwareAddress) => _learned.Values.Any(x => !string.Equals(x.DeviceId, device.Id, StringComparison.Ordinal) && x.HardwareAddresses.Any(y => IsSame(y.Address, hardwareAddress)));

        private static bool IsSame(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        private static int Count(Dictionary<string, Sighting> sightings, string deviceId, string key)
        {
            if (!sightings.TryGetValue(deviceId, out var sighting) || !IsSame(sighting.Key, key))
                sightings[deviceId] = sighting = new Sighting(key);
            return ++sighting.Count;
        }

        /// <summary>Drops what was learned about devices that were removed or given another address, and about networks that are not the home network.</summary>
        public void ApplySettings(PowerGuardSettings settings)
        {
            var devices = settings.Devices.GroupBy(x => x.Id, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            var changed = false;
            foreach (var item in _learned.Values.ToArray())
            {
                var isRecorded = devices.TryGetValue(item.DeviceId, out var device) && IsSame(device.Address, item.RecordedAddress);
                if (device == null || (!isRecorded && !IsSame(device.Address, item.CurrentAddress)))
                {
                    _learned.Remove(item.DeviceId);
                    changed = true;
                    continue;
                }
                var kept = item.HardwareAddresses.Where(x => !settings.OtherWifiNames.Contains(x.NetworkName, StringComparer.OrdinalIgnoreCase)).ToArray();
                if (isRecorded && kept.Length == item.HardwareAddresses.Count)
                    continue;
                _learned[item.DeviceId] = new LearnedDevice(item.DeviceId, device.Address, item.CurrentAddress, kept);
                changed = true;
            }
            _sightings.Clear();
            _moves.Clear();
            if (changed)
                Save();
        }
        /// <summary>Accepts whatever answers at the address of a device as that device.</summary>
        public void Trust(string deviceId) => _trusted.Add(deviceId);
        public string GetAddress(PowerDevice device) => _learned.TryGetValue(device.Id, out var known) && known.CurrentAddress.Length > 0 ? known.CurrentAddress : device.Address;
        public bool HasLearned(PowerDevice device) => _learned.TryGetValue(device.Id, out var known) && known.HardwareAddresses.Count > 0;
        public bool IsKnown(PowerDevice device, string hardwareAddress) => !string.IsNullOrEmpty(hardwareAddress) && _learned.TryGetValue(device.Id, out var known) && known.HardwareAddresses.Any(x => IsSame(x.Address, hardwareAddress));
        /// <summary>Finds the hosts at other addresses that have the hardware address of a device. Hardware addresses that may stand for several hosts are left out.</summary>
        public IReadOnlyList<ArpNeighborInfo> FindElsewhere(PowerDevice device, IReadOnlyList<ArpNeighborInfo> neighbors, Func<string, LocalConnection> getConnection)
        {
            if (!HasLearned(device))
                return Array.Empty<ArpNeighborInfo>();
            var address = GetAddress(device);
            return neighbors.Where(x =>
            {
                if (IsSame(x.IpAddress, address) || !IsKnown(device, x.MacAddress) || BelongsToAnother(device, x.MacAddress) || neighbors.Any(y => IsSame(y.MacAddress, x.MacAddress) && !IsSame(y.IpAddress, x.IpAddress) && !IsSame(y.IpAddress, address)))
                    return false;
                var connection = getConnection(x.AdapterId);
                return !MacAddress.AreSameDevice(x.MacAddress, connection.Bssid) && (!IsSame(x.MacAddress, connection.GatewayHardwareAddress) || IsSame(x.IpAddress, connection.GatewayAddress));
            }).ToArray();
        }
        /// <summary>Determines whether the name or the access point of a connection belongs to the home network.</summary>
        public bool IsRecognized(LocalConnection connection, PowerGuardSettings settings)
        {
            if (settings.OtherWifiNames.Contains(connection.NetworkName, StringComparer.OrdinalIgnoreCase))
                return false;
            if (settings.HomeWifiNames.Contains(connection.NetworkName, StringComparer.OrdinalIgnoreCase) || settings.Devices.Any(x => x.Broadcasts(connection.NetworkName, connection.Bssid) || x.WifiNetworks.Any(y => MacAddress.AreSameDevice(y.Bssid, connection.Bssid))))
                return true;
            return _learned.Values.SelectMany(x => x.HardwareAddresses).Any(x => IsSame(x.ConnectionId, connection.Id) || (connection.NetworkName.Length > 0 && IsSame(x.NetworkName, connection.NetworkName)) || MacAddress.AreSameDevice(x.Address, connection.Bssid));
        }
        /// <summary>Notes the network on which the devices answer now.</summary>
        public void RememberHomeNetwork(string networkName) => _homeNetwork = networkName;
        /// <summary>Determines whether the name of any home network is known.</summary>
        public bool HasHomeNetwork(PowerGuardSettings settings) => GetHomeNetworks(settings).Any();
        /// <summary>Determines whether the devices were reached through the network with the name before, or the user said that it is at home.</summary>
        public bool IsHomeNetwork(string networkName, PowerGuardSettings settings) => GetHomeNetworks(settings).Contains(networkName, StringComparer.OrdinalIgnoreCase);
        /// <summary>Determines whether answers received through a connection come from the home network.</summary>
        /// <remarks>
        /// A portable router often uses the same addresses as a home modem, but it answers at one of them at most.
        /// An unknown Wi-Fi network is therefore accepted only when several watched devices answer there. The first
        /// network on which anything is learned is taken for the home network.
        /// </remarks>
        public bool IsHome(LocalConnection connection, PowerGuardSettings settings, IReadOnlyList<AddressProbe> answers)
        {
            if (connection.NetworkName.Length == 0 || answers.Any(x => IsKnown(x.Device, x.HardwareAddress)))
                return true;
            if (settings.OtherWifiNames.Contains(connection.NetworkName, StringComparer.OrdinalIgnoreCase))
                return false;
            return !HasAny || IsRecognized(connection, settings) || answers.Select(x => x.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count() >= _answersThatIdentifyHome;
        }
        /// <summary>Determines whether an answer received on the home network counts for the device that is expected at the address, and learns its hardware address.</summary>
        public bool Accept(AddressProbe answer, LocalConnection connection, IReadOnlyList<AddressProbe> answers)
        {
            var device = answer.Device;
            var hardwareAddress = answer.HardwareAddress;
            if (string.IsNullOrEmpty(hardwareAddress))
                return true;
            if (IsKnown(device, hardwareAddress))
            {
                _moves.Remove(device.Id);
                _trusted.Remove(device.Id);
            }
            var isShared = answers.Any(x => IsSame(x.HardwareAddress, hardwareAddress) && !IsSame(x.Address, answer.Address)) || (IsSame(connection.GatewayHardwareAddress, hardwareAddress) && !IsSame(connection.GatewayAddress, answer.Address)) || BelongsToAnother(device, hardwareAddress);
            if (!_learned.TryGetValue(device.Id, out var known) || !known.HardwareAddresses.Any(x => IsSame(x.ConnectionId, connection.Id)))
            {
                if (!isShared)
                    Observe(device, hardwareAddress, connection);
                return true;
            }
            if (IsKnown(device, hardwareAddress))
            {
                _sightings.Remove(device.Id);
                return true;
            }
            if (_trusted.Remove(device.Id))
            {
                Learn(device, hardwareAddress, connection, true);
                return true;
            }
            if (isShared || MacAddress.AreSameDevice(hardwareAddress, connection.Bssid))
                return true;
            if (!IsSame(answer.Address, connection.GatewayAddress))
                return false;
            Observe(device, hardwareAddress, connection);
            return true;
        }
        /// <summary>Forgets an interrupted series of observations of a device that did not answer.</summary>
        public void Miss(PowerDevice device) => _sightings.Remove(device.Id);
        /// <summary>Records that a device was confirmed at another address.</summary>
        /// <returns><see langword="true"/> if the device is expected at that address from now on.</returns>
        public bool ConfirmMove(AddressProbe answer, PowerGuardSettings settings)
        {
            var device = answer.Device;
            if (settings.Devices.Any(x => !string.Equals(x.Id, device.Id, StringComparison.Ordinal) && IsSame(GetAddress(x), answer.Address)) || Count(_moves, device.Id, answer.Address) < _sightingsToMove)
                return false;
            _moves.Remove(device.Id);
            _learned[device.Id] = new LearnedDevice(device.Id, device.Address, answer.Address, _learned[device.Id].HardwareAddresses);
            Save();
            return true;
        }
        /// <summary>Finds the device that appears to own an access point.</summary>
        /// <returns>The identifier of the device, or <see langword="null"/>.</returns>
        public string FindOwner(string bssid, PowerGuardSettings settings) => settings.Devices.FirstOrDefault(x => x.WifiNetworks.Any(y => MacAddress.AreSameDevice(y.Bssid, bssid)) || (_learned.TryGetValue(x.Id, out var known) && known.HardwareAddresses.Any(y => MacAddress.AreSameDevice(y.Address, bssid))))?.Id;



        private sealed class Sighting
        {
            public Sighting(string key) => Key = key;



            public string Key { get; }
            public int Count { get; set; }
        }
    }
}