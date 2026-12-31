using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Service
{
    /// <summary>
    /// Makes sure that the warning can be shown: the application of every signed-in user shows it as soon as it
    /// receives the status, so the application is started in each active session in which it is not connected.
    /// </summary>
    /// <remarks>
    /// The application is started with the token of the signed-in user, so it has the rights of that user and not
    /// those of the service. This needs the rights of the local system account.
    /// </remarks>
    internal sealed class SessionLauncher : IAlertPresenter
    {
        public SessionLauncher(IpcServer server, string applicationPath)
        {
            _server = server;
            _applicationPath = applicationPath;
        }



        private const string _arguments = "--tray";
        private const string _desktop = @"winsta0\default";
        private const string _noSession = "no active session";
        private const int _servicesSession = 0;

        private readonly IpcServer _server;
        private readonly string _applicationPath;



        private bool TryStart(int sessionId, out string reason)
        {
            var environment = IntPtr.Zero;
            var commandLine = IntPtr.Zero;
            try
            {
                if (!NativeMethods.WTSQueryUserToken((uint)sessionId, out var token))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                using (token)
                {
                    if (!NativeMethods.CreateEnvironmentBlock(out environment, token, false))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    var extra = AppPaths.GetIsolationArguments();
                    var arguments = string.IsNullOrEmpty(extra) ? _arguments : _arguments + " " + extra;
                    commandLine = Marshal.StringToHGlobalUni("\"" + _applicationPath + "\" " + arguments);
                    var startup = new NativeMethods.StartupInformation { Size = Marshal.SizeOf<NativeMethods.StartupInformation>(), Desktop = _desktop };
                    if (!NativeMethods.CreateProcessAsUserW(token, _applicationPath, commandLine, IntPtr.Zero, IntPtr.Zero, false, NativeMethods.UnicodeEnvironment, environment, Path.GetDirectoryName(_applicationPath), ref startup, out var process))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    NativeMethods.CloseHandle(process.Thread);
                    NativeMethods.CloseHandle(process.Process);
                }
                reason = null;
                return true;
            }
            catch (Win32Exception ex)
            {
                reason = ex.Message;
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(commandLine);
                if (environment != IntPtr.Zero)
                    NativeMethods.DestroyEnvironmentBlock(environment);
            }
        }

        private static int[] GetSessions(params int[] states)
        {
            if (!NativeMethods.WTSEnumerateSessionsW(IntPtr.Zero, 0, 1, out var sessions, out var count))
                return Array.Empty<int>();
            try
            {
                var size = Marshal.SizeOf<NativeMethods.SessionInformation>();
                return Enumerable.Range(0, count).Select(x => Marshal.PtrToStructure<NativeMethods.SessionInformation>(sessions + x * size)).Where(x => states.Contains(x.State)).Select(x => x.SessionId).ToArray();
            }
            finally
            {
                NativeMethods.WTSFreeMemory(sessions);
            }
        }

        /// <summary>Starts the application in those of the given sessions that still exist and have no connected application, as after an update that closed it. A session is disconnected while its user stays signed in behind another one.</summary>
        public void Reopen(IReadOnlyList<int> sessions)
        {
            var connected = _server.Sessions;
            foreach (var session in GetSessions(NativeMethods.ActiveSessionState, NativeMethods.DisconnectedSessionState).Where(x => x != _servicesSession && sessions.Contains(x) && !connected.Contains(x)))
                TryStart(session, out _);
        }
        public bool TryPresent(out string reason)
        {
            reason = _noSession;
            var connected = _server.Sessions;
            var presented = false;
            foreach (var session in GetSessions(NativeMethods.ActiveSessionState))
                presented |= connected.Contains(session) || TryStart(session, out reason);
            if (presented)
                reason = null;
            return presented;
        }
    }
}