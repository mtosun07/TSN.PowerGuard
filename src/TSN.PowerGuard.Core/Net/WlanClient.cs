using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Wi-Fi operations over the Native Wifi API, which is available on every supported Windows version and usable
    /// from the LocalSystem account as well as from a user session.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Saved Wi-Fi profiles are only listed and used to connect; they are never created, changed or deleted.
    /// </para>
    /// <para>
    /// The operations use the first Wi-Fi adapter whose radio is turned on. Every operation opens its own client
    /// handle, so a restart of the WLAN service between two operations does no harm. The offsets used to read the
    /// lists follow the structure layouts of <c>wlanapi.h</c>, which are the same on 32-bit and 64-bit Windows.
    /// </para>
    /// </remarks>
    public sealed class WlanClient : IWifiClient
    {
        private const uint _clientVersion = 2;
        private const int _radioStateOperation = 4;
        private const int _currentConnectionOperation = 7;
        private const int _connectedState = 1;
        private const int _radioOn = 1;
        private const int _profileConnectionMode = 0;
        private const int _infrastructureBssType = 1;
        private const int _listHeaderSize = 8;
        private const int _interfaceInfoSize = 532;
        private const int _profileInfoSize = 516;
        private const int _availableNetworkSize = 628;
        private const int _connectableOffset = 556;
        private const int _connectedProfileOffset = 8;
        private const int _radioHeaderSize = 4;
        private const int _radioEntrySize = 12;
        private const int _softwareRadioOffset = 4;
        private const int _hardwareRadioOffset = 8;
        private const int _maximumRadioCount = 64;

        /// <inheritdoc/>
        public bool IsAvailable => Use((client, id) => true, false);
        /// <inheritdoc/>
        public string CurrentProfile => Use(GetCurrentProfile, null);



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
        private static bool? IsRadioOn(WlanClientHandle client, Guid id)
        {
            var result = NativeMethods.WlanQueryInterface(client, ref id, _radioStateOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
            using (data)
            {
                if (result != 0)
                    return null;
                var count = Math.Min(data.ReadInt32(0), _maximumRadioCount);
                if (count <= 0)
                    return null;
                return Enumerable.Range(0, count).Select(x => _radioHeaderSize + x * _radioEntrySize).Any(x => data.ReadInt32(x + _softwareRadioOffset) == _radioOn && data.ReadInt32(x + _hardwareRadioOffset) == _radioOn);
            }
        }
        private static string GetCurrentProfile(WlanClientHandle client, Guid id)
        {
            var result = NativeMethods.WlanQueryInterface(client, ref id, _currentConnectionOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
            using (data)
                return result == 0 && data.ReadInt32(0) == _connectedState ? data.ReadString(_connectedProfileOffset) : null;
        }
        private static string[] GetProfiles(WlanClientHandle client, Guid id)
        {
            var result = NativeMethods.WlanGetProfileList(client, ref id, IntPtr.Zero, out var list);
            using (list)
                return result != 0 ? Array.Empty<string>() : Enumerable.Range(0, list.ReadInt32(0)).Select(x => list.ReadString(_listHeaderSize + x * _profileInfoSize)).ToArray();
        }
        private static bool IsProfileInRange(WlanClientHandle client, Guid id, string profile)
        {
            var result = NativeMethods.WlanGetAvailableNetworkList(client, ref id, 0, IntPtr.Zero, out var list);
            using (list)
                return result == 0 && Enumerable.Range(0, list.ReadInt32(0)).Select(x => _listHeaderSize + x * _availableNetworkSize).Any(x => list.ReadInt32(x + _connectableOffset) != 0 && string.Equals(list.ReadString(x), profile, StringComparison.OrdinalIgnoreCase));
        }
        private static bool Connect(WlanClientHandle client, Guid id, string profile)
        {
            var parameters = new NativeMethods.WlanConnectionParameters { ConnectionMode = _profileConnectionMode, Profile = profile, BssType = _infrastructureBssType };
            return NativeMethods.WlanConnect(client, ref id, ref parameters, IntPtr.Zero) == 0;
        }
        private static T Use<T>(Func<WlanClientHandle, Guid, T> operation, T fallback)
        {
            using (var client = Open())
            {
                if (client == null)
                    return fallback;
                var ids = GetInterfaces(client).Where(x => IsRadioOn(client, x) == true).Take(1).ToArray();
                return ids.Length == 0 ? fallback : operation(client, ids[0]);
            }
        }

        internal static bool IsRadioOff(Guid interfaceId)
        {
            using (var client = Open())
                return client != null && IsRadioOn(client, interfaceId) == false;
        }

        /// <inheritdoc/>
        public void Scan() => Use((client, id) => NativeMethods.WlanScan(client, ref id, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == 0, false);
        /// <inheritdoc/>
        public bool IsProfileInRange(string profile) => !string.IsNullOrEmpty(profile) && Use((client, id) => IsProfileInRange(client, id, profile), false);
        /// <inheritdoc/>
        public bool Connect(string profile) => !string.IsNullOrEmpty(profile) && Use((client, id) => Connect(client, id, profile), false);

        /// <summary>Lists the Wi-Fi profiles saved in Windows on all Wi-Fi adapters.</summary>
        /// <returns>The profile names, without duplicates, in the order Windows reports them. The list is empty when the computer has no Wi-Fi adapter.</returns>
        public static IReadOnlyList<string> GetProfiles()
        {
            using (var client = Open())
                return client == null ? Array.Empty<string>() : GetInterfaces(client).SelectMany(x => GetProfiles(client, x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}