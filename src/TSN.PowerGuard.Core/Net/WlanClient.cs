using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Wi-Fi operations over the Native Wifi API, which is available on every supported Windows version and usable
    /// from the LocalSystem account as well as from a user session.
    /// </summary>
    /// <remarks>
    /// Saved Wi-Fi profiles are only listed and used to connect; they are never created, changed or deleted.
    /// </remarks>
    public sealed class WlanClient : IWifiClient
    {
        private const uint _clientVersion = 2;
        private const int _errorAccessDenied = 5;
        private const int _radioStateOperation = 4;
        private const int _interfaceStateOperation = 6;
        private const int _currentConnectionOperation = 7;
        private const int _connectedState = 1;
        private const int _radioOn = 1;
        private const int _profileConnectionMode = 0;
        private const int _infrastructureBssType = 1;
        private const int _listHeaderSize = 8;
        private const int _interfaceInfoSize = 532;
        private const int _profileInfoSize = 516;
        private const int _connectedProfileOffset = 8;
        private const int _connectedSsidLengthOffset = 520;
        private const int _connectedSsidOffset = 524;
        private const int _connectedBssidOffset = 560;
        private const int _radioHeaderSize = 4;
        private const int _radioEntrySize = 12;
        private const int _softwareRadioOffset = 4;
        private const int _hardwareRadioOffset = 8;
        private const int _maximumRadioCount = 64;
        private const int _maximumSsidLength = 32;
        private const int _bssidLength = 6;
        private const long _connectScanHoldMilliseconds = 6000;
        private const long _maximumScanHoldMilliseconds = 15000;

        private readonly object _wlanSync = new object();
        private string _connectingProfile;
        private long _connectingUntilTick;
        private long _firstDeferredTick;



        private static WlanClientHandle Open()
        {
            try
            {
                if (NativeMethods.WlanOpenHandle(_clientVersion, IntPtr.Zero, out _, out var client) == 0)
                    return client;
                client.Dispose();
            }
            catch (DllNotFoundException)
            {
            }
            catch (EntryPointNotFoundException)
            {
            }
            return null;
        }
        private static Guid[] GetInterfaces(WlanClientHandle client)
        {
            var result = NativeMethods.WlanEnumInterfaces(client, IntPtr.Zero, out var list);
            using (list)
                return result != 0 ? Array.Empty<Guid>() : Enumerable.Range(0, list.ReadInt32(0)).Select(x => list.ReadGuid(_listHeaderSize + x * _interfaceInfoSize)).ToArray();
        }
        private static void ReadRadioState(WlanClientHandle client, Guid id, out bool softwareOn, out bool hardwareOn)
        {
            softwareOn = false;
            hardwareOn = false;
            var result = NativeMethods.WlanQueryInterface(client, ref id, _radioStateOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
            using (data)
            {
                if (result != 0)
                    return;
                var count = Math.Min(data.ReadInt32(0), _maximumRadioCount);
                for (var i = 0; i < count; i++)
                {
                    var offset = _radioHeaderSize + i * _radioEntrySize;
                    if (data.ReadInt32(offset + _softwareRadioOffset) == _radioOn)
                        softwareOn = true;
                    if (data.ReadInt32(offset + _hardwareRadioOffset) == _radioOn)
                        hardwareOn = true;
                }
            }
        }
        private static string FormatBssid(byte[] bytes) => bytes == null || bytes.Length < _bssidLength ? string.Empty : string.Join(":", bytes.Take(_bssidLength).Select(x => x.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));
        private static string DecodeSsid(byte[] bytes, uint length) => bytes == null || length == 0 || length > _maximumSsidLength ? string.Empty : Encoding.UTF8.GetString(bytes, 0, (int)length);
        /// <summary>Reads only whether an adapter is connected. Without location access Windows 11 refuses to name the network but still tells this.</summary>
        private static bool IsInterfaceConnected(WlanClientHandle client, Guid id)
        {
            var result = NativeMethods.WlanQueryInterface(client, ref id, _interfaceStateOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
            using (data)
                return result == 0 && data.ReadInt32(0) == _connectedState;
        }
        private static WifiAdapterState ReadAdapterState(WlanClientHandle client, Guid id)
        {
            ReadRadioState(client, id, out var softwareOn, out var hardwareOn);
            var isConnected = false;
            var profile = string.Empty;
            var ssid = string.Empty;
            var bssid = string.Empty;
            if (softwareOn && hardwareOn)
            {
                var result = NativeMethods.WlanQueryInterface(client, ref id, _currentConnectionOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
                using (data)
                    if (result == 0 && data.ReadInt32(0) == _connectedState)
                    {
                        isConnected = true;
                        profile = data.ReadString(_connectedProfileOffset) ?? string.Empty;
                        var ssidLength = (uint)Math.Max(0, data.ReadInt32(_connectedSsidLengthOffset));
                        if (ssidLength > 0 && ssidLength <= _maximumSsidLength)
                            ssid = DecodeSsid(data.ReadBytes(_connectedSsidOffset, (int)ssidLength), ssidLength);
                        bssid = FormatBssid(data.ReadBytes(_connectedBssidOffset, _bssidLength));
                    }
                    else if (result == _errorAccessDenied)
                        isConnected = IsInterfaceConnected(client, id);
            }
            return new WifiAdapterState(id, softwareOn, hardwareOn, isConnected, profile, ssid, bssid);
        }
        private static string[] GetProfiles(WlanClientHandle client, Guid id)
        {
            var result = NativeMethods.WlanGetProfileList(client, ref id, IntPtr.Zero, out var list);
            using (list)
                return result != 0 ? Array.Empty<string>() : Enumerable.Range(0, list.ReadInt32(0)).Select(x => list.ReadString(_listHeaderSize + x * _profileInfoSize)).ToArray();
        }
        private static DateTime ToUtcTime(ulong hostTimestamp)
        {
            if (hostTimestamp == 0 || hostTimestamp > long.MaxValue)
                return DateTime.MinValue;
            try
            {
                return DateTime.FromFileTimeUtc((long)hostTimestamp);
            }
            catch (ArgumentOutOfRangeException)
            {
                return DateTime.MinValue;
            }
        }
        private static string ExtractSsidFromProfileXml(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml))
                return string.Empty;
            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
                using (var reader = XmlReader.Create(new StringReader(xml), settings))
                    while (reader.Read())
                        if (reader.NodeType == XmlNodeType.Element && string.Equals(reader.LocalName, "SSID", StringComparison.Ordinal))
                            while (reader.Read())
                            {
                                if (reader.NodeType == XmlNodeType.EndElement && string.Equals(reader.LocalName, "SSID", StringComparison.Ordinal))
                                    break;
                                if (reader.NodeType == XmlNodeType.Element && string.Equals(reader.LocalName, "name", StringComparison.Ordinal))
                                    return reader.ReadElementContentAsString().Trim();
                            }
            }
            catch (XmlException)
            {
            }
            return string.Empty;
        }
        private static bool Connect(WlanClientHandle client, Guid id, string profile)
        {
            var parameters = new NativeMethods.WlanConnectionParameters { ConnectionMode = _profileConnectionMode, Profile = profile, BssType = _infrastructureBssType };
            return NativeMethods.WlanConnect(client, ref id, ref parameters, IntPtr.Zero) == 0;
        }

        private bool IsConnecting(WlanClientHandle client)
        {
            lock (_wlanSync)
            {
                var now = (long)NativeMethods.GetTickCount64();
                if (now >= _connectingUntilTick || GetInterfaces(client).Any(x => string.Equals(ReadAdapterState(client, x).ConnectedProfile, _connectingProfile, StringComparison.OrdinalIgnoreCase)))
                {
                    _connectingUntilTick = 0;
                    _firstDeferredTick = 0;
                    return false;
                }
                if (_firstDeferredTick == 0)
                    _firstDeferredTick = now;
                if (now - _firstDeferredTick < _maximumScanHoldMilliseconds)
                    return true;
                _firstDeferredTick = 0;
                return false;
            }
        }

        internal static bool IsRadioOff(Guid interfaceId)
        {
            using (var client = Open())
            {
                if (client == null)
                    return false;
                ReadRadioState(client, interfaceId, out var softwareOn, out var hardwareOn);
                return !softwareOn || !hardwareOn;
            }
        }

        /// <inheritdoc/>
        public IReadOnlyList<WifiAdapterState> GetAdapters()
        {
            using (var client = Open())
                return client == null ? Array.Empty<WifiAdapterState>() : GetInterfaces(client).Select(x => ReadAdapterState(client, x)).ToArray();
        }
        /// <inheritdoc/>
        public WifiScanOutcome StartScan()
        {
            using (var client = Open())
            {
                if (client == null)
                    return WifiScanOutcome.NoUsableAdapter;
                if (IsConnecting(client))
                    return WifiScanOutcome.Deferred;
                var usable = GetInterfaces(client).Where(x =>
                {
                    ReadRadioState(client, x, out var softwareOn, out var hardwareOn);
                    return softwareOn && hardwareOn;
                }).ToArray();
                if (usable.Length == 0)
                    return WifiScanOutcome.NoUsableAdapter;
                var started = false;
                var denied = false;
                foreach (var id in usable)
                {
                    var interfaceId = id;
                    var code = NativeMethods.WlanScan(client, ref interfaceId, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (code == 0)
                        started = true;
                    else if (code == _errorAccessDenied)
                        denied = true;
                }
                return started ? WifiScanOutcome.Started : denied ? WifiScanOutcome.AccessDenied : WifiScanOutcome.NoUsableAdapter;
            }
        }
        /// <inheritdoc/>
        public WifiBssResult GetVisibleNetworks()
        {
            using (var client = Open())
            {
                if (client == null)
                    return new WifiBssResult(Array.Empty<WifiBssEntry>(), false);
                var entries = new List<WifiBssEntry>();
                var accessDenied = false;
                var entrySize = Marshal.SizeOf<NativeMethods.WlanBssEntry>();
                foreach (var id in GetInterfaces(client))
                {
                    var interfaceId = id;
                    ReadRadioState(client, interfaceId, out var softwareOn, out var hardwareOn);
                    if (!softwareOn || !hardwareOn)
                        continue;
                    var result = NativeMethods.WlanGetNetworkBssList(client, ref interfaceId, IntPtr.Zero, _infrastructureBssType, false, IntPtr.Zero, out var list);
                    using (list)
                    {
                        if (result == _errorAccessDenied)
                        {
                            accessDenied = true;
                            continue;
                        }
                        if (result != 0)
                            continue;
                        var totalSize = list.ReadInt32(0);
                        var count = Math.Max(0, list.ReadInt32(4));
                        for (var i = 0; i < count; i++)
                        {
                            var offset = _listHeaderSize + i * entrySize;
                            if (offset + entrySize > totalSize)
                                break;
                            var raw = list.ReadStructure<NativeMethods.WlanBssEntry>(offset);
                            var ssid = DecodeSsid(raw.Ssid, raw.SsidLength);
                            if (ssid.Length == 0)
                                continue;
                            entries.Add(new WifiBssEntry(id, ssid, FormatBssid(raw.Bssid), raw.Rssi, (int)raw.ChCenterFrequency, ToUtcTime(raw.HostTimestamp)));
                        }
                    }
                }
                return new WifiBssResult(entries, accessDenied && entries.Count == 0);
            }
        }
        /// <inheritdoc/>
        public bool SetSoftwareRadio(Guid interfaceId, bool turnOn)
        {
            using (var client = Open())
                return WlanRadioController.SetSoftwareRadio(client, interfaceId, turnOn);
        }
        /// <inheritdoc/>
        public bool Connect(string profile)
        {
            if (string.IsNullOrEmpty(profile))
                return false;
            lock (_wlanSync)
            {
                _connectingProfile = profile;
                _connectingUntilTick = (long)NativeMethods.GetTickCount64() + _connectScanHoldMilliseconds;
            }
            using (var client = Open())
            {
                if (client == null)
                    return false;
                foreach (var id in GetInterfaces(client))
                {
                    ReadRadioState(client, id, out var softwareOn, out var hardwareOn);
                    if (softwareOn && hardwareOn && GetProfiles(client, id).Any(x => string.Equals(x, profile, StringComparison.OrdinalIgnoreCase)) && Connect(client, id, profile))
                        return true;
                }
                return false;
            }
        }

        /// <inheritdoc/>
        public string GetProfileSsid(string profile)
        {
            if (string.IsNullOrWhiteSpace(profile))
                return string.Empty;
            using (var client = Open())
            {
                if (client == null)
                    return profile;
                foreach (var id in GetInterfaces(client))
                {
                    var interfaceId = id;
                    var code = NativeMethods.WlanGetProfile(client, ref interfaceId, profile, IntPtr.Zero, out var profileXml, IntPtr.Zero, IntPtr.Zero);
                    using (profileXml)
                        if (code == 0)
                        {
                            var ssid = ExtractSsidFromProfileXml(profileXml.ReadString(0));
                            if (!string.IsNullOrEmpty(ssid))
                                return ssid;
                        }
                }
                return profile;
            }
        }

        /// <summary>Lists the Wi-Fi profiles saved in Windows on all Wi-Fi adapters.</summary>
        /// <returns>The profile names, without duplicates, in the order Windows reports them. The list is empty when the computer has no Wi-Fi adapter.</returns>
        public static IReadOnlyList<string> GetProfiles()
        {
            using (var client = Open())
                return client == null ? Array.Empty<string>() : GetInterfaces(client).SelectMany(x => GetProfiles(client, x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}