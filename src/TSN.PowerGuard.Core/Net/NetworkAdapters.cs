using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Network adapter queries and state control over <see cref="NetworkInterface"/>, the IP Helper API, SetupAPI and
    /// the Native Wifi API, all of which are compatible with Windows 7 SP1 through Windows 11.
    /// </summary>
    public sealed class NetworkAdapters : INetworkAdapters
    {
        private const string _characteristicsValue = "Characteristics";
        private const string _ifTypeValue = "*IfType";
        private const string _netCfgInstanceIdValue = "NetCfgInstanceId";
        private const string _driverDescValue = "DriverDesc";
        private const string _bluetoothPrefix = @"BTH\";
        private const string _rootPrefix = @"ROOT\";
        private const string _connectionKeyFormat = @"SYSTEM\CurrentControlSet\Control\Network\{{4D36E972-E325-11CE-BFC1-08002BE10318}}\{0}\Connection";
        private const string _connectionNameValue = "Name";
        private const int _physicalCharacteristic = 0x04;
        private const int _ethernetIfType = 6;
        private const int _wifiIfType = 71;
        private const int _ipv4Bytes = 4;
        private const int _macBytes = 6;
        private const int _arpRowSize = 24;
        private const int _arpCountSize = 4;
        private const int _arpRowPhysLenOffset = 4;
        private const int _arpRowMacOffset = 8;
        private const int _arpRowAddrOffset = 16;
        private const int _arpRowTypeOffset = 20;
        private const int _arpTypeInvalid = 2;
        private const int _arpReadAttempts = 5;
        private const int _arpSpareRows = 64;
        private const int _errorInsufficientBuffer = 122;
        private const int _widestSweepPrefix = 24;
        private const int _narrowestSweepPrefix = 30;
        private const ushort _afInet = 2;
        private const uint _preferredBackupMetric = 5;
        private const int _zoneIndexCount = 16;

        private static readonly Guid _netClassGuid = new Guid("4d36e972-e325-11ce-bfc1-08002be10318");
        private static readonly IntPtr _invalidHandle = new IntPtr(-1);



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
        private static string FormatMac(byte[] bytes)
        {
            if (bytes == null || bytes.Length < _macBytes)
                return null;
            var allZero = true;
            var allFf = true;
            for (var i = 0; i < _macBytes; i++)
            {
                if (bytes[i] != 0)
                    allZero = false;
                if (bytes[i] != 0xFF)
                    allFf = false;
            }
            if (allZero || allFf || (bytes[0] & 0x01) != 0)
                return null;
            return string.Join(":", Enumerable.Range(0, _macBytes).Select(x => bytes[x].ToString("X2", CultureInfo.InvariantCulture)));
        }
        private static bool IsUsableNeighborIp(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.Broadcast))
                return false;
            var first = address.GetAddressBytes()[0];
            return first < 224;
        }
        private static uint ToHostUInt32(IPAddress address)
        {
            var bytes = address.GetAddressBytes();
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        }
        private static IPAddress FromHostUInt32(uint value) => new IPAddress(new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
        private static string ReadConnectionName(string adapterId, string fallback)
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(string.Format(System.Globalization.CultureInfo.InvariantCulture, _connectionKeyFormat, adapterId)))
                {
                    var name = key?.GetValue(_connectionNameValue) as string;
                    if (!string.IsNullOrWhiteSpace(name))
                        return name;
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException)
            {
            }
            return fallback ?? string.Empty;
        }
        private static bool IsSameSubnetV4(IPAddress target, IPAddress address, IPAddress mask)
        {
            if (target.AddressFamily != AddressFamily.InterNetwork || address.AddressFamily != AddressFamily.InterNetwork || mask == null || mask.AddressFamily != AddressFamily.InterNetwork)
                return false;
            var targetBytes = target.GetAddressBytes();
            var addressBytes = address.GetAddressBytes();
            var maskBytes = mask.GetAddressBytes();
            if (targetBytes.Length != _ipv4Bytes || addressBytes.Length != _ipv4Bytes || maskBytes.Length != _ipv4Bytes)
                return false;
            for (var i = 0; i < _ipv4Bytes; i++)
                if ((targetBytes[i] & maskBytes[i]) != (addressBytes[i] & maskBytes[i]))
                    return false;
            return true;
        }
        private static bool TryReadPhysicalAdapter(IntPtr set, ref NativeMethods.SpDevInfoData data, out PhysicalAdapterInfo info)
        {
            info = null;
            var instanceBuffer = new char[260];
            if (!NativeMethods.SetupDiGetDeviceInstanceIdW(set, ref data, instanceBuffer, instanceBuffer.Length, out var required))
                return false;
            var nullIndex = Array.IndexOf(instanceBuffer, '\0');
            var instanceLength = nullIndex >= 0 ? nullIndex : Math.Max(0, required - 1);
            var instanceId = new string(instanceBuffer, 0, instanceLength);
            if (instanceId.StartsWith(_bluetoothPrefix, StringComparison.OrdinalIgnoreCase) || instanceId.StartsWith(_rootPrefix, StringComparison.OrdinalIgnoreCase))
                return false;
            var regHandle = NativeMethods.SetupDiOpenDevRegKey(set, ref data, NativeMethods.DicsFlagGlobal, 0, NativeMethods.DiregDrv, NativeMethods.KeyRead);
            if (regHandle == _invalidHandle || regHandle == IntPtr.Zero)
                return false;
            using (var safe = new SafeRegistryHandle(regHandle, true))
            using (var key = RegistryKey.FromHandle(safe))
            {
                var characteristics = key.GetValue(_characteristicsValue) is int ch ? ch : 0;
                var ifType = key.GetValue(_ifTypeValue) is int type ? type : 0;
                if ((characteristics & _physicalCharacteristic) == 0 || (ifType != _ethernetIfType && ifType != _wifiIfType))
                    return false;
                var cfgId = key.GetValue(_netCfgInstanceIdValue) as string;
                if (string.IsNullOrWhiteSpace(cfgId))
                    return false;
                var kind = ifType == _wifiIfType ? PhysicalAdapterKind.Wifi : PhysicalAdapterKind.Ethernet;
                var isEnabled = NativeMethods.CM_Get_DevNode_Status(out var status, out var problem, data.DevInst, 0) != 0 || ((status & NativeMethods.DnHasProblem) == 0 || problem != NativeMethods.CmProbDisabled);
                var description = key.GetValue(_driverDescValue) as string;
                info = new PhysicalAdapterInfo(cfgId.Trim(), ReadConnectionName(cfgId.Trim(), description), kind, isEnabled, false);
                return true;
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
        /// <inheritdoc/>
        public bool IsAddressOnAdapterSubnet(string address, string adapterId)
        {
            if (string.IsNullOrWhiteSpace(adapterId) || !IPAddress.TryParse(address, out var target))
                return false;
            var adapter = GetInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase));
            if (adapter == null || adapter.OperationalStatus != OperationalStatus.Up)
                return false;
            try
            {
                var properties = adapter.GetIPProperties();
                if (target.AddressFamily == AddressFamily.InterNetwork)
                    return properties.UnicastAddresses.Any(x => IsSameSubnetV4(target, x.Address, x.IPv4Mask)) || properties.GatewayAddresses.Any(x => x.Address.Equals(target));
                if (target.IsIPv6LinkLocal)
                    return target.ScopeId == 0 ? string.Equals(FindAdapter(address), adapter.Id, StringComparison.OrdinalIgnoreCase) : HasIndex(adapter, AddressFamily.InterNetworkV6, (uint)target.ScopeId);
                return properties.UnicastAddresses.Any(x => x.Address.AddressFamily == AddressFamily.InterNetworkV6 && x.Address.Equals(target)) || properties.GatewayAddresses.Any(x => x.Address.Equals(target));
            }
            catch (NetworkInformationException)
            {
                return false;
            }
        }
        /// <inheritdoc/>
        public IReadOnlyList<PhysicalAdapterInfo> GetPhysicalAdapters()
        {
            var list = new List<PhysicalAdapterInfo>();
            var classGuid = _netClassGuid;
            var set = NativeMethods.SetupDiGetClassDevsW(ref classGuid, IntPtr.Zero, IntPtr.Zero, NativeMethods.DigcfPresent);
            if (set == _invalidHandle || set == IntPtr.Zero)
                return list;
            try
            {
                var interfaces = GetInterfaces().ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
                var data = new NativeMethods.SpDevInfoData { Size = (uint)Marshal.SizeOf<NativeMethods.SpDevInfoData>() };
                for (uint i = 0; NativeMethods.SetupDiEnumDeviceInfo(set, i, ref data); i++)
                    if (TryReadPhysicalAdapter(set, ref data, out var raw))
                    {
                        var hasNic = interfaces.TryGetValue(raw.AdapterId, out var nic);
                        list.Add(new PhysicalAdapterInfo(raw.AdapterId, hasNic && !string.IsNullOrWhiteSpace(nic.Name) ? nic.Name : raw.Name, raw.Kind, raw.IsEnabled, hasNic && nic.OperationalStatus == OperationalStatus.Up));
                    }
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
            return list;
        }
        /// <inheritdoc/>
        public bool SetAdapterEnabled(string adapterId, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(adapterId))
                return false;
            var classGuid = _netClassGuid;
            var set = NativeMethods.SetupDiGetClassDevsW(ref classGuid, IntPtr.Zero, IntPtr.Zero, NativeMethods.DigcfPresent);
            if (set == _invalidHandle || set == IntPtr.Zero)
                return false;
            try
            {
                var data = new NativeMethods.SpDevInfoData { Size = (uint)Marshal.SizeOf<NativeMethods.SpDevInfoData>() };
                for (uint i = 0; NativeMethods.SetupDiEnumDeviceInfo(set, i, ref data); i++)
                    if (TryReadPhysicalAdapter(set, ref data, out var raw) && string.Equals(raw.AdapterId, adapterId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (raw.IsEnabled == enabled)
                            return true;
                        var propChange = new NativeMethods.SpPropChangeParams
                        {
                            ClassInstallHeader = new NativeMethods.SpClassInstallHeader { Size = (uint)Marshal.SizeOf<NativeMethods.SpClassInstallHeader>(), InstallFunction = NativeMethods.DifPropertyChange },
                            StateChange = enabled ? NativeMethods.DicsEnable : NativeMethods.DicsDisable,
                            Scope = NativeMethods.DicsFlagGlobal,
                            HwProfile = 0
                        };
                        return NativeMethods.SetupDiSetClassInstallParamsW(set, ref data, ref propChange, Marshal.SizeOf<NativeMethods.SpPropChangeParams>()) && NativeMethods.SetupDiCallClassInstaller(NativeMethods.DifPropertyChange, set, ref data);
                    }
                return false;
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
        }

        private static NativeMethods.MibIpInterfaceRow CreateInterfaceRow(uint interfaceIndex)
        {
            var row = new NativeMethods.MibIpInterfaceRow { ZoneIndices = new uint[_zoneIndexCount] };
            NativeMethods.InitializeIpInterfaceEntry(ref row);
            row.Family = _afInet;
            row.InterfaceIndex = interfaceIndex;
            return row;
        }
        private static bool TryGetIpv4Index(string adapterId, out int index)
        {
            index = 0;
            var nic = GetInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase));
            if (nic == null)
                return false;
            try
            {
                var ipv4 = nic.GetIPProperties().GetIPv4Properties();
                if (ipv4 == null)
                    return false;
                index = ipv4.Index;
                return true;
            }
            catch (NetworkInformationException)
            {
                return false;
            }
        }

        private static bool TryReadInterfaceRow(string adapterId, out NativeMethods.MibIpInterfaceRow row)
        {
            row = default;
            if (string.IsNullOrWhiteSpace(adapterId) || !TryGetIpv4Index(adapterId, out var index))
                return false;
            row = CreateInterfaceRow((uint)index);
            return NativeMethods.GetIpInterfaceEntry(ref row) == 0;
        }
        private static bool TryWriteMetric(NativeMethods.MibIpInterfaceRow row, bool isAutomatic, uint metric)
        {
            row.UseAutomaticMetric = isAutomatic ? (byte)1 : (byte)0;
            row.Metric = metric;
            row.SitePrefixLength = 0;
            return NativeMethods.SetIpInterfaceEntry(ref row) == 0;
        }

        /// <inheritdoc/>
        public bool TryReadMetric(string adapterId, out MetricOverrideRecord record)
        {
            record = null;
            if (!TryReadInterfaceRow(adapterId, out var row))
                return false;
            record = new MetricOverrideRecord(adapterId, (int)row.InterfaceIndex, row.UseAutomaticMetric != 0, (int)row.Metric);
            return true;
        }
        /// <inheritdoc/>
        public bool TryApplyLowMetric(string adapterId) => TryReadInterfaceRow(adapterId, out var row) && TryWriteMetric(row, false, _preferredBackupMetric);
        /// <inheritdoc/>
        public bool TryRestoreMetric(MetricOverrideRecord record) => record != null && TryReadInterfaceRow(record.AdapterId, out var row) && TryWriteMetric(row, record.OriginalAutomaticMetric, record.OriginalAutomaticMetric ? 0U : (uint)Math.Max(0, record.OriginalMetric));
        /// <inheritdoc/>
        public string GetGatewayAddress(string adapterId)
        {
            try
            {
                return GetInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase))?.GetIPProperties().GatewayAddresses.Select(x => x.Address).FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork && !x.Equals(IPAddress.Any))?.ToString();
            }
            catch (NetworkInformationException)
            {
                return null;
            }
        }
        private Dictionary<uint, string> MapPhysicalAdapters()
        {
            var adapterByIndex = new Dictionary<uint, string>();
            var physicalIds = new HashSet<string>(GetPhysicalAdapters().Select(x => x.AdapterId), StringComparer.OrdinalIgnoreCase);
            foreach (var nic in GetInterfaces())
            {
                if (!physicalIds.Contains(nic.Id))
                    continue;
                try
                {
                    var ipv4 = nic.GetIPProperties().GetIPv4Properties();
                    if (ipv4 != null && !adapterByIndex.ContainsKey((uint)ipv4.Index))
                        adapterByIndex[(uint)ipv4.Index] = nic.Id;
                }
                catch (NetworkInformationException)
                {
                }
            }
            return adapterByIndex;
        }

        /// <summary>Reads the ARP table into unmanaged memory, which the caller frees. Windows tells the size it needs when the memory is too small; the table can grow in the meantime, so some room is added and the reading is repeated.</summary>
        private static IntPtr ReadArpTable(out int size)
        {
            size = 0;
            for (var i = 0; i < _arpReadAttempts; i++)
            {
                size += _arpSpareRows * _arpRowSize;
                var buffer = Marshal.AllocHGlobal(size);
                var result = NativeMethods.GetIpNetTable(buffer, ref size, false);
                if (result == 0)
                    return buffer;
                Marshal.FreeHGlobal(buffer);
                if (result != _errorInsufficientBuffer)
                    break;
            }
            return IntPtr.Zero;
        }

        /// <inheritdoc/>
        public IReadOnlyList<ArpNeighborInfo> GetLanNeighbors()
        {
            var result = new List<ArpNeighborInfo>();
            var buffer = ReadArpTable(out var size);
            if (buffer == IntPtr.Zero)
                return result;
            try
            {
                var adapterByIndex = MapPhysicalAdapters();
                var count = Math.Max(0, Marshal.ReadInt32(buffer, 0));
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var macBuffer = new byte[_macBytes];
                for (var i = 0; i < count; i++)
                {
                    var offset = _arpCountSize + i * _arpRowSize;
                    if (offset + _arpRowSize > size)
                        break;
                    var type = Marshal.ReadInt32(buffer, offset + _arpRowTypeOffset);
                    var physLen = Marshal.ReadInt32(buffer, offset + _arpRowPhysLenOffset);
                    if (type == _arpTypeInvalid || physLen != _macBytes)
                        continue;
                    var ifIndex = (uint)Marshal.ReadInt32(buffer, offset);
                    if (!adapterByIndex.TryGetValue(ifIndex, out var adapterId))
                        continue;
                    Marshal.Copy(IntPtr.Add(buffer, offset + _arpRowMacOffset), macBuffer, 0, _macBytes);
                    var mac = FormatMac(macBuffer);
                    if (mac == null)
                        continue;
                    var rawAddr = (uint)Marshal.ReadInt32(buffer, offset + _arpRowAddrOffset);
                    var ip = new IPAddress((long)rawAddr);
                    if (!IsUsableNeighborIp(ip))
                        continue;
                    var ipText = ip.ToString();
                    if (seen.Add(adapterId + ipText))
                        result.Add(new ArpNeighborInfo(ipText, mac, adapterId));
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return result;
        }

        /// <summary>Lists the other host addresses of the local IPv4 network of an adapter. At most the 254 addresses around the address of this computer are listed.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <returns>The addresses, or an empty list when the adapter is not connected.</returns>
        public static IReadOnlyList<IPAddress> GetSubnetHosts(string adapterId)
        {
            var hosts = new List<IPAddress>();
            var adapter = GetInterfaces().FirstOrDefault(x => string.Equals(x.Id, adapterId, StringComparison.OrdinalIgnoreCase));
            if (adapter == null || adapter.OperationalStatus != OperationalStatus.Up)
                return hosts;
            try
            {
                foreach (var own in adapter.GetIPProperties().UnicastAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(x.Address)))
                {
                    var prefix = Math.Min(Math.Max(own.PrefixLength, _widestSweepPrefix), _narrowestSweepPrefix);
                    var ownValue = ToHostUInt32(own.Address);
                    var mask = uint.MaxValue << (32 - prefix);
                    for (var value = (ownValue & mask) + 1; value < (ownValue | ~mask); value++)
                        if (value != ownValue)
                            hosts.Add(FromHostUInt32(value));
                }
            }
            catch (NetworkInformationException)
            {
            }
            return hosts;
        }
        /// <summary>Finds the IPv4 address of the default gateway, which is the usual first device to watch.</summary>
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