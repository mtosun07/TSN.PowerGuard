using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// Tells who is at the other end of the pipe: whether the user of an application is an administrator, and whether
    /// the pipe an application reached was created by the service rather than by another user.
    /// </summary>
    internal static class PipeIdentity
    {
        private const int _tokenGroups = 2;

        private static readonly SecurityIdentifier _administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier _localSystem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);



        private static bool HasGroup(IntPtr token, SecurityIdentifier group)
        {
            NativeMethods.GetTokenInformation(token, _tokenGroups, IntPtr.Zero, 0, out var length);
            if (length <= 0)
                return false;
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                if (!NativeMethods.GetTokenInformation(token, _tokenGroups, buffer, length, out length))
                    return false;
                var count = Marshal.ReadInt32(buffer);
                var entrySize = IntPtr.Size * 2;
                for (var i = 0; i < count; i++)
                    if (new SecurityIdentifier(Marshal.ReadIntPtr(buffer, IntPtr.Size + (i * entrySize))) == group)
                        return true;
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>Determines whether the user of the application at the other end is a member of the Administrators group.</summary>
        /// <param name="stream">The service end of a connection from which at least one message was read.</param>
        /// <returns><see langword="true"/> if the user's account belongs to the Administrators group, whether or not the application runs elevated; <see langword="false"/> if it does not or the user cannot be determined.</returns>
        /// <remarks>
        /// With User Account Control, an administrator's applications run with the Administrators group present only
        /// for denying access. The group counts either way: the question is who the user is, not how the application
        /// was started, so that administrators can change the settings without a consent dialog.
        /// </remarks>
        internal static bool IsClientAdministrator(NamedPipeServerStream stream)
        {
            var result = false;
            try
            {
                stream.RunAsClient(() =>
                {
                    using (var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query))
                        result = HasGroup(identity.Token, _administrators);
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException || ex is InvalidOperationException || ex is ObjectDisposedException)
            {
                result = false;
            }
            return result;
        }
        /// <summary>Determines whether the pipe was created by the service.</summary>
        /// <param name="stream">The application end of a connection, or an instance of the pipe that the service has just opened.</param>
        /// <returns><see langword="true"/> if the owner of the pipe is the system, the Administrators group or the current user; otherwise, <see langword="false"/>.</returns>
        /// <remarks>
        /// While the service is not running, another signed-in user could create a pipe of the same name and show
        /// false states and warnings to everyone else. A pipe created by the service is owned by the system or the
        /// Administrators group, which a standard user cannot claim. The current user is accepted as well: a pipe of
        /// one's own can deceive nobody else, and a service run for development in a console is owned that way.
        /// </remarks>
        internal static bool IsServerTrusted(PipeStream stream)
        {
            try
            {
                var owner = stream.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
                if (owner == null)
                    return false;
                using (var current = WindowsIdentity.GetCurrent())
                    return owner == _localSystem || owner == _administrators || owner == current.User;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is SecurityException || ex is ObjectDisposedException)
            {
                return false;
            }
        }
    }
}