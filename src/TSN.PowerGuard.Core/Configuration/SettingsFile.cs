using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Reads, migrates and writes the settings file.</summary>
    public static class SettingsFile
    {
        private static FileSecurity CreateCopySecurity()
        {
            var security = new FileSecurity();
            security.SetAccessRuleProtection(true, false);
            using (var identity = WindowsIdentity.GetCurrent())
                security.AddAccessRule(new FileSystemAccessRule(identity.User, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, AccessControlType.Allow));
            return security;
        }

        /// <summary>Reads the settings file.</summary>
        /// <param name="path">The path of the settings file.</param>
        /// <param name="settings">The settings that were read; the default settings when the file does not exist; <see langword="null"/> when the method returns <see langword="false"/>.</param>
        /// <returns><see langword="false"/> if the file exists but cannot be read or does not hold a JSON object, so that the caller can keep the settings it already has; otherwise <see langword="true"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool TryLoad(string path, out PowerGuardSettings settings) => TryLoad(path, out settings, out _);
        /// <summary>Reads the settings file and reports whether it was migrated from version 1.0.</summary>
        /// <param name="path">The path of the settings file.</param>
        /// <param name="settings">The settings that were read; the default settings when the file does not exist; <see langword="null"/> when the method returns <see langword="false"/>.</param>
        /// <param name="migratedFromLegacy">When the method returns <see langword="true"/>, <see langword="true"/> if the file was in version 1.0 format and migrated.</param>
        /// <returns><see langword="false"/> if the file exists but cannot be read or does not hold a JSON object; otherwise <see langword="true"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool TryLoad(string path, out PowerGuardSettings settings, out bool migratedFromLegacy)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            settings = null;
            migratedFromLegacy = false;
            try
            {
                if (DataFolder.IsFileTrusted(path) && JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out var json) && json.IsObject)
                {
                    migratedFromLegacy = PowerGuardSettings.IsLegacyJson(json);
                    settings = PowerGuardSettings.FromJson(json);
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                settings = new PowerGuardSettings();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return settings != null;
        }
        /// <summary>Determines whether a file exists but cannot be opened now, so that its content is unknown.</summary>
        /// <param name="path">The path of the file.</param>
        /// <returns><see langword="true"/> if the file exists and cannot be opened for reading; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool IsLocked(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            try
            {
                using (File.OpenRead(path))
                    return false;
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return true;
            }
        }
        /// <summary>Creates a backup copy of a legacy settings file if no backup exists yet.</summary>
        /// <param name="sourcePath">The path of the existing settings file.</param>
        /// <param name="backupPath">The path of the backup file.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sourcePath"/> or <paramref name="backupPath"/> is <see langword="null"/>.</exception>
        public static void BackupLegacyIfNeeded(string sourcePath, string backupPath)
        {
            if (sourcePath == null)
                throw new ArgumentNullException(nameof(sourcePath));
            if (backupPath == null)
                throw new ArgumentNullException(nameof(backupPath));
            if (File.Exists(sourcePath) && !File.Exists(backupPath))
                File.Copy(sourcePath, backupPath, false);
        }
        /// <summary>Writes the settings file. The new content is on the disk before it replaces the old file in a single step, so neither a reader nor a power failure leaves a partly written file.</summary>
        /// <param name="path">The path of the settings file. Its folder is created when it does not exist.</param>
        /// <param name="settings">The settings to write.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="settings"/> is <see langword="null"/>.</exception>
        /// <exception cref="IOException">The file cannot be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The caller is not allowed to write the file.</exception>
        public static void Save(string path, PowerGuardSettings settings)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            DurableFile.Write(path, settings.ToJson().ToString(true), new UTF8Encoding(true));
        }
        /// <summary>
        /// Writes a copy of the settings that only administrators and the account that writes it can open. Every user can read the
        /// settings file, and with it keep the file locked; the copy cannot be locked by them.
        /// </summary>
        /// <param name="path">The path of the copy. Its folder is created when it does not exist.</param>
        /// <param name="settings">The settings to write.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="settings"/> is <see langword="null"/>.</exception>
        /// <exception cref="IOException">The file cannot be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The caller is not allowed to write the file.</exception>
        public static void SaveCopy(string path, PowerGuardSettings settings)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            DurableFile.Write(path, settings.ToJson().ToString(true), new UTF8Encoding(true), CreateCopySecurity());
        }
    }
}