using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TSN.PowerGuard.Net
{
    internal static class WlanRadioController
    {
        private const string _radioManagementKey = @"SYSTEM\CurrentControlSet\Control\RadioManagement";
        private const string _wlanRadioManagerValue = "WlanRadioManager";
        private const int _radioStateOperation = 4;
        private const int _radioOn = 1;
        private const int _radioOff = 2;
        private const int _radioHeaderSize = 4;
        private const int _radioEntrySize = 12;
        private const int _maximumRadioCount = 64;
        private const int _drsRadioOn = 0;
        private const int _drsSoftwareRadioOff = 1;
        private const uint _radioChangeTimeoutSeconds = 5;

        private static readonly Guid _defaultWlanRadioManagerClsid = new Guid("833A69FB-5E17-4893-85A5-1EF469217372");



        private static Guid FindWlanRadioManagerClsid()
        {
            try
            {
                using (var root = Registry.LocalMachine.OpenSubKey(_radioManagementKey))
                {
                    if (root != null)
                        foreach (var name in root.GetSubKeyNames())
                            if (Guid.TryParse(name, out var clsid))
                                using (var subKey = root.OpenSubKey(name))
                                    if (subKey?.GetValue(_wlanRadioManagerValue) != null)
                                        return clsid;
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException)
            {
            }
            return _defaultWlanRadioManagerClsid;
        }
        private static bool? TrySetViaRadioManager(Guid interfaceId, bool turnOn)
        {
            object managerObj = null;
            IRadioInstanceCollection collection = null;
            try
            {
                var type = Type.GetTypeFromCLSID(FindWlanRadioManagerClsid(), false);
                if (type == null)
                    return null;
                managerObj = Activator.CreateInstance(type);
                var manager = managerObj as IMediaRadioManager;
                if (manager == null || manager.GetRadioInstances(out collection) != 0 || collection == null)
                    return null;
                if (collection.GetCount(out var count) != 0)
                    return null;
                for (uint i = 0; i < count; i++)
                {
                    IRadioInstance instance = null;
                    try
                    {
                        if (collection.GetAt(i, out instance) != 0 || instance == null)
                            continue;
                        if (instance.GetInstanceSignature(out var id) != 0 || !Guid.TryParse(id, out var parsed) || parsed != interfaceId)
                            continue;
                        if (instance.GetRadioState(out var currentState) != 0)
                            return false;
                        if (currentState != _drsRadioOn && currentState != _drsSoftwareRadioOff)
                            return false;
                        var targetState = turnOn ? _drsRadioOn : _drsSoftwareRadioOff;
                        return currentState == targetState || instance.SetRadioState(targetState, _radioChangeTimeoutSeconds) == 0;
                    }
                    finally
                    {
                        if (instance != null)
                            Marshal.ReleaseComObject(instance);
                    }
                }
                return null;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                return null;
            }
            finally
            {
                if (collection != null)
                    Marshal.ReleaseComObject(collection);
                if (managerObj != null)
                    Marshal.ReleaseComObject(managerObj);
            }
        }
        private static bool TrySetViaWlanApi(WlanClientHandle client, Guid interfaceId, bool turnOn)
        {
            var queryResult = NativeMethods.WlanQueryInterface(client, ref interfaceId, _radioStateOperation, IntPtr.Zero, out _, out var data, IntPtr.Zero);
            using (data)
            {
                if (queryResult != 0)
                    return false;
                var count = Math.Min(data.ReadInt32(0), _maximumRadioCount);
                if (count <= 0)
                    return false;
                var updatedAny = false;
                var buffer = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.WlanPhyRadioState>());
                try
                {
                    for (var i = 0; i < count; i++)
                    {
                        var current = data.ReadStructure<NativeMethods.WlanPhyRadioState>(_radioHeaderSize + i * _radioEntrySize);
                        if (current.HardwareRadioState != _radioOn)
                            return false;
                        var target = turnOn ? _radioOn : _radioOff;
                        if (current.SoftwareRadioState == target)
                        {
                            updatedAny = true;
                            continue;
                        }
                        var next = new NativeMethods.WlanPhyRadioState { PhyIndex = current.PhyIndex, SoftwareRadioState = target, HardwareRadioState = 0 };
                        Marshal.StructureToPtr(next, buffer, false);
                        if (NativeMethods.WlanSetInterface(client, ref interfaceId, _radioStateOperation, Marshal.SizeOf<NativeMethods.WlanPhyRadioState>(), buffer, IntPtr.Zero) == 0)
                            updatedAny = true;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
                return updatedAny;
            }
        }

        internal static bool SetSoftwareRadio(WlanClientHandle client, Guid interfaceId, bool turnOn)
        {
            var comResult = TrySetViaRadioManager(interfaceId, turnOn);
            if (comResult.HasValue)
                return comResult.Value;
            return client != null && TrySetViaWlanApi(client, interfaceId, turnOn);
        }



        [ComImport]
        [Guid("6CFDCAB5-FC47-42A5-9241-074B58830E73")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMediaRadioManager
        {
            [PreserveSig]
            int GetRadioInstances(out IRadioInstanceCollection collection);
            [PreserveSig]
            int OnSystemRadioStateChange(int sysRadioState, uint timeoutSec);
        }

        [ComImport]
        [Guid("E5791FAE-5665-4E0C-95BE-5FDE31644185")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IRadioInstanceCollection
        {
            [PreserveSig]
            int GetCount(out uint count);
            [PreserveSig]
            int GetAt(uint index, out IRadioInstance radio);
        }

        [ComImport]
        [Guid("70AA1C9E-F2B4-4C61-86D3-6B9FB75FD1A2")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IRadioInstance
        {
            [PreserveSig]
            int GetRadioManagerSignature(out Guid signature);
            [PreserveSig]
            int GetInstanceSignature([MarshalAs(UnmanagedType.BStr)] out string id);
            [PreserveSig]
            int GetFriendlyName(uint lcid, [MarshalAs(UnmanagedType.BStr)] out string name);
            [PreserveSig]
            int GetRadioState(out int state);
            [PreserveSig]
            int SetRadioState(int state, uint timeoutSec);
            [PreserveSig]
            bool IsMultiComm();
            [PreserveSig]
            bool IsAssociatingDevice();
        }
    }
}