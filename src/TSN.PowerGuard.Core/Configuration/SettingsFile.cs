using System;
using System.IO;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Reads and writes the settings file.</summary>
    public static class SettingsFile
    {
        private const string _temporarySuffix = ".tmp";



        /// <summary>Reads the settings file.</summary>
        /// <param name="path">The path of the settings file.</param>
        /// <param name="settings">The settings that were read; the default settings when the file does not exist; <see langword="null"/> when the method returns <see langword="false"/>.</param>
        /// <returns><see langword="false"/> if the file exists but cannot be read or does not hold a JSON object, so that the caller can keep the settings it already has; otherwise <see langword="true"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool TryLoad(string path, out PowerGuardSettings settings)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            settings = null;
            try
            {
                if (JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out var json) && json.IsObject)
                    settings = PowerGuardSettings.FromJson(json);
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
        /// <summary>Writes the settings file. The file is replaced in a single step, so a reader never sees a partly written file.</summary>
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
            var fullPath = Path.GetFullPath(path);
            var temporaryPath = fullPath + _temporarySuffix;
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllText(temporaryPath, settings.ToJson().ToString(true), new UTF8Encoding(true));
            if (File.Exists(fullPath))
                File.Replace(temporaryPath, fullPath, null);
            else
                File.Move(temporaryPath, fullPath);
        }
    }
}