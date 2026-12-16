using System;
using System.Collections.Generic;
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
                return target.IsIPv6LinkLocal || properties.UnicastAddresses.Any(x => x.Address.AddressFamily == AddressFamily.InterNetworkV6 && x.Address.Equals(target)) || properties.GatewayAddresses.Any(x => x.Address.Equals(target));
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

        /// <inheritdoc/>
        public bool TryApplyLowMetric(string adapterId, out MetricOverrideRecord previousState)
        {
            previousState = null;
            if (string.IsNullOrWhiteSpace(adapterId) || !TryGetIpv4Index(adapterId, out var index))
                return false;
            var row = CreateInterfaceRow((uint)index);
            if (NativeMethods.GetIpInterfaceEntry(ref row) != 0)
                return false;
            previousState = new MetricOverrideRecord(adapterId, index, row.UseAutomaticMetric != 0, (int)row.Metric);
            row.UseAutomaticMetric = 0;
            row.Metric = _preferredBackupMetric;
            row.SitePrefixLength = 0;
            return NativeMethods.SetIpInterfaceEntry(ref row) == 0;
        }
        /// <inheritdoc/>
        public bool TryRestoreMetric(MetricOverrideRecord state)
        {
            if (state == null || state.InterfaceIndex <= 0)
                return false;
            var row = CreateInterfaceRow((uint)state.InterfaceIndex);
            if (NativeMethods.GetIpInterfaceEntry(ref row) != 0)
                return false;
            row.UseAutomaticMetric = state.OriginalAutomaticMetric ? (byte)1 : (byte)0;
            row.Metric = state.OriginalAutomaticMetric ? 0U : (uint)Math.Max(0, state.OriginalMetric);
            row.SitePrefixLength = 0;
            return NativeMethods.SetIpInterfaceEntry(ref row) == 0;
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