using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TSN.PowerGuard.Service
{
    internal static class NativeMethods
    {
        private const string _terminalServices = "wtsapi32.dll";
        private const string _userEnvironment = "userenv.dll";
        private const string _advanced = "advapi32.dll";
        private const string _kernel = "kernel32.dll";
        private const string _powerProfile = "powrprof.dll";

        internal const int ActiveSessionState = 0;
        internal const int DisconnectedSessionState = 4;
        internal const uint UnicodeEnvironment = 0x00000400;



        [DllImport(_terminalServices, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool WTSEnumerateSessionsW(IntPtr server, int reserved, int version, out IntPtr sessions, out int count);
        [DllImport(_terminalServices, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern void WTSFreeMemory(IntPtr memory);
        [DllImport(_terminalServices, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool WTSQueryUserToken(uint sessionId, out SafeAccessTokenHandle token);
        [DllImport(_userEnvironment, ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CreateEnvironmentBlock(out IntPtr environment, SafeAccessTokenHandle token, [MarshalAs(UnmanagedType.Bool)] bool inherit);
        [DllImport(_userEnvironment, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DestroyEnvironmentBlock(IntPtr environment);
        [DllImport(_advanced, ExactSpelling = true, SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CreateProcessAsUserW(SafeAccessTokenHandle token, string applicationName, IntPtr commandLine, IntPtr processAttributes, IntPtr threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInformation startup, out ProcessInformation process);
        [DllImport(_kernel, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr handle);



        [StructLayout(LayoutKind.Sequential)]
        internal struct SessionInformation
        {
            internal int SessionId;
            internal IntPtr StationName;
            internal int State;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct StartupInformation
        {
            internal int Size;
            [MarshalAs(UnmanagedType.LPWStr)]
            internal string Reserved;
            [MarshalAs(UnmanagedType.LPWStr)]
            internal string Desktop;
            [MarshalAs(UnmanagedType.LPWStr)]
            internal string Title;
            internal int X;
            internal int Y;
            internal int Width;
            internal int Height;
            internal int ColumnCount;
            internal int RowCount;
            internal int FillAttribute;
            internal int Flags;
            internal short ShowWindow;
            internal short ReservedSize;
            internal IntPtr ReservedData;
            internal IntPtr StandardInput;
            internal IntPtr StandardOutput;
            internal IntPtr StandardError;
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct ProcessInformation
        {
            internal IntPtr Process;
            internal IntPtr Thread;
            internal int ProcessId;
            internal int ThreadId;
        }
        [DllImport(_powerProfile, ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.U1)]
        internal static extern bool GetPwrCapabilities(byte[] capabilities);
    }
}