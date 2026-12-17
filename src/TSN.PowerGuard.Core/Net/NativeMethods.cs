using System;
using System.Runtime.InteropServices;

namespace TSN.PowerGuard.Net
{
    internal static class NativeMethods
    {
        private const string _wlan = "wlanapi.dll";
        private const string _ipHelper = "iphlpapi.dll";
        private const string _kernel = "kernel32.dll";
        private const string _setupApi = "setupapi.dll";
        private const string _cfgMgr = "cfgmgr32.dll";



        internal const uint DigcfPresent = 0x00000002;
        internal const uint DicsFlagGlobal = 0x00000001;
        internal const uint DiregDrv = 0x00000002;
        internal const uint KeyRead = 0x00020019;
        internal const uint DifPropertyChange = 0x00000012;
        internal const uint DicsEnable = 0x00000001;
        internal const uint DicsDisable = 0x00000002;
        internal const uint DnHasProblem = 0x00000400;
        internal const uint CmProbDisabled = 22;

        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out WlanClientHandle clientHandle);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern void WlanFreeMemory(IntPtr memory);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanEnumInterfaces(WlanClientHandle clientHandle, IntPtr reserved, out WlanMemoryHandle interfaceList);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanQueryInterface(WlanClientHandle clientHandle, ref Guid interfaceId, int operationCode, IntPtr reserved, out int dataSize, out WlanMemoryHandle data, IntPtr valueType);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanSetInterface(WlanClientHandle clientHandle, ref Guid interfaceId, int operationCode, int dataSize, IntPtr data, IntPtr reserved);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanGetProfileList(WlanClientHandle clientHandle, ref Guid interfaceId, IntPtr reserved, out WlanMemoryHandle profileList);
        [DllImport(_wlan, ExactSpelling = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanGetProfile(WlanClientHandle clientHandle, ref Guid interfaceId, [MarshalAs(UnmanagedType.LPWStr)] string profileName, IntPtr reserved, out WlanMemoryHandle profileXml, IntPtr flags, IntPtr grantedAccess);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanGetNetworkBssList(WlanClientHandle clientHandle, ref Guid interfaceId, IntPtr dot11Ssid, int dot11BssType, bool securityEnabled, IntPtr reserved, out WlanMemoryHandle bssList);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanScan(WlanClientHandle clientHandle, ref Guid interfaceId, IntPtr ssid, IntPtr informationElements, IntPtr reserved);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanConnect(WlanClientHandle clientHandle, ref Guid interfaceId, ref WlanConnectionParameters parameters, IntPtr reserved);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int GetBestInterfaceEx(byte[] destination, out uint interfaceIndex);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern void InitializeIpInterfaceEntry(ref MibIpInterfaceRow row);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int GetIpInterfaceEntry(ref MibIpInterfaceRow row);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int SetIpInterfaceEntry(ref MibIpInterfaceRow row);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int GetIpNetTable(IntPtr ipNetTable, ref int size, bool order);
        [DllImport(_kernel, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern ulong GetTickCount64();
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SpDevInfoData deviceInfoData);
        [DllImport(_setupApi, ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern bool SetupDiGetDeviceInstanceIdW(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, [Out] char[] deviceInstanceId, int deviceInstanceIdSize, out int requiredSize);
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr SetupDiOpenDevRegKey(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, uint scope, uint hwProfile, uint keyType, uint samDesired);
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern bool SetupDiSetClassInstallParamsW(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, ref SpPropChangeParams classInstallParams, int classInstallParamsSize);
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern bool SetupDiCallClassInstaller(uint installFunction, IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData);
        [DllImport(_setupApi, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
        [DllImport(_cfgMgr, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern uint CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);



        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct WlanConnectionParameters
        {
            internal int ConnectionMode;
            [MarshalAs(UnmanagedType.LPWStr)]
            internal string Profile;
            internal IntPtr Ssid;
            internal IntPtr DesiredBssidList;
            internal int BssType;
            internal uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WlanBssEntry
        {
            internal uint SsidLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            internal byte[] Ssid;
            internal uint PhyId;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
            internal byte[] Bssid;
            internal int BssType;
            internal int BssPhyType;
            internal int Rssi;
            internal uint LinkQuality;
            internal byte InRegDomain;
            internal ushort BeaconPeriod;
            internal ulong Timestamp;
            internal ulong HostTimestamp;
            internal ushort CapabilityInformation;
            internal uint ChCenterFrequency;
            internal uint RateSetLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 126)]
            internal ushort[] RateSet;
            internal uint IeOffset;
            internal uint IeSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WlanPhyRadioState
        {
            internal int PhyIndex;
            internal int SoftwareRadioState;
            internal int HardwareRadioState;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SpDevInfoData
        {
            internal uint Size;
            internal Guid ClassGuid;
            internal uint DevInst;
            internal IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SpClassInstallHeader
        {
            internal uint Size;
            internal uint InstallFunction;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SpPropChangeParams
        {
            internal SpClassInstallHeader ClassInstallHeader;
            internal uint StateChange;
            internal uint Scope;
            internal uint HwProfile;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        internal struct MibIpInterfaceRow
        {
            internal ushort Family;
            internal ulong InterfaceLuid;
            internal uint InterfaceIndex;
            internal uint MaxReassemblySize;
            internal ulong InterfaceIdentifier;
            internal uint MinRouterAdvertisementInterval;
            internal uint MaxRouterAdvertisementInterval;
            internal byte AdvertisingEnabled;
            internal byte ForwardingEnabled;
            internal byte WeakHostSend;
            internal byte WeakHostReceive;
            internal byte UseAutomaticMetric;
            internal byte UseNeighborUnreachabilityDetection;
            internal byte ManagedAddressConfigurationSupported;
            internal byte OtherStatefulConfigurationSupported;
            internal byte AdvertiseDefaultRoute;
            internal int RouterDiscoveryBehavior;
            internal uint DadTransmits;
            internal uint BaseReachableTime;
            internal uint RetransmitTime;
            internal uint PathMtuDiscoveryTimeout;
            internal int LinkLocalAddressBehavior;
            internal uint LinkLocalAddressTimeout;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            internal uint[] ZoneIndices;
            internal uint SitePrefixLength;
            internal uint Metric;
            internal uint NlMtu;
            internal byte Connected;
            internal byte SupportsWakeUpPatterns;
            internal byte SupportsNeighborDiscovery;
            internal byte SupportsRouterDiscovery;
            internal uint ReachableTime;
            internal byte TransmitOffload;
            internal byte ReceiveOffload;
            internal byte DisableDefaultRoutes;
        }
    }
}