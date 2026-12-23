using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Creates and checks the data folder of the service. Every user may create folders under ProgramData, so a folder that was
    /// deleted or renamed could be replaced by one that belongs to another user.
    /// </summary>
    /// <remarks>
    /// Only the folder named with <see cref="Protect"/> is checked, because a folder chosen for a trial belongs to the user who
    /// runs it. A folder that fails the check is neither read nor written.
    /// </remarks>
    public static class DataFolder
    {
        private const string _security = "O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)";
        private const string _notTrusted = "The folder does not belong to the system or to an administrator, is a link, or can be changed by other users: ";
        private const uint _genericWriteOrAll = 0x50000000;
        private const uint _changeRights = _genericWriteOrAll | (uint)(FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteAttributes | FileSystemRights.WriteExtendedAttributes | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership);

        private static readonly IdentityReference[] _trusted = { new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) };
        private static volatile string _protectedPath;



        private static bool IsProtected(string path) => _protectedPath != null && string.Equals(Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar), _protectedPath, StringComparison.OrdinalIgnoreCase);
        private static bool CanChange(FileSystemAccessRule rule) => rule.AccessControlType == AccessControlType.Allow && ((uint)rule.FileSystemRights & _changeRights) != 0 && !_trusted.Contains(rule.IdentityReference);

        /// <summary>Determines whether a folder belongs to the system or to an administrator, is not a link, and cannot be changed by other users.</summary>
        /// <param name="path">The path of the folder.</param>
        /// <returns><see langword="true"/> if the folder exists and is safe; otherwise <see langword="false"/>.</returns>
        internal static bool IsSafe(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.Directory) == 0 || (attributes & FileAttributes.ReparsePoint) != 0)
                    return false;
                var security = Directory.GetAccessControl(path, AccessControlSections.Owner | AccessControlSections.Access);
                return _trusted.Contains(security.GetOwner(typeof(SecurityIdentifier))) && !security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(CanChange);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                return false;
            }
        }
        /// <summary>Creates a folder if it does not exist. The protected folder gets its final access rights at once and is checked each time.</summary>
        /// <param name="path">The path of the folder.</param>
        /// <exception cref="UnauthorizedAccessException">The folder is the protected one and is not safe.</exception>
        internal static void Prepare(string path)
        {
            if (!IsProtected(path))
            {
                Directory.CreateDirectory(path);
                return;
            }
            if (!Directory.Exists(path))
            {
                var security = new DirectorySecurity();
                security.SetSecurityDescriptorSddlForm(_security);
                Directory.CreateDirectory(path, security);
            }
            if (!IsSafe(path))
                throw new UnauthorizedAccessException(_notTrusted + path);
        }

        /// <summary>Names the folder that must belong to the system or to an administrator. Without a call no folder is checked.</summary>
        /// <param name="path">The path of the folder.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static void Protect(string path) => _protectedPath = Path.GetFullPath(path ?? throw new ArgumentNullException(nameof(path))).TrimEnd(Path.DirectorySeparatorChar);
        /// <summary>Determines whether the files of a folder can be read.</summary>
        /// <param name="path">The path of the folder.</param>
        /// <returns><see langword="false"/> if the folder is the protected one, exists and is not safe; otherwise <see langword="true"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool IsTrusted(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            return !IsProtected(path) || (!Directory.Exists(path) && !File.Exists(path)) || IsSafe(path);
        }
        internal static bool IsFileTrusted(string path) => IsTrusted(Path.GetDirectoryName(Path.GetFullPath(path)));
    }
}