using System;
using System.Runtime.InteropServices;

namespace TSN.PowerGuard.Net
{
    internal static class NativeMethods
    {
        private const string _wlan = "wlanapi.dll";
        private const string _ipHelper = "iphlpapi.dll";
        private const string _kernel = "kernel32.dll";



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
        internal static extern int WlanGetProfileList(WlanClientHandle clientHandle, ref Guid interfaceId, IntPtr reserved, out WlanMemoryHandle profileList);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanGetAvailableNetworkList(WlanClientHandle clientHandle, ref Guid interfaceId, uint flags, IntPtr reserved, out WlanMemoryHandle networkList);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanScan(WlanClientHandle clientHandle, ref Guid interfaceId, IntPtr ssid, IntPtr informationElements, IntPtr reserved);
        [DllImport(_wlan, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int WlanConnect(WlanClientHandle clientHandle, ref Guid interfaceId, ref WlanConnectionParameters parameters, IntPtr reserved);
        [DllImport(_ipHelper, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int GetBestInterfaceEx(byte[] destination, out uint interfaceIndex);
        [DllImport(_kernel, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern ulong GetTickCount64();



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
    }
}