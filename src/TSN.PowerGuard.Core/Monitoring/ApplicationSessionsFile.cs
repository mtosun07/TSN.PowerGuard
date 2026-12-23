using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Keeps, while the service is stopped, the Windows sessions in which the application was running, so that it can
    /// be started there again after an update.
    /// </summary>
    public static class ApplicationSessionsFile
    {
        private const string _timeFormat = "o";
        private const string _bootTimeKey = "BootTime";
        private const string _sessionsKey = "Sessions";

        private static readonly TimeSpan _bootTolerance = TimeSpan.FromMinutes(5);



        /// <summary>Saves the sessions. Nothing is reported when the file cannot be written.</summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="sessions">The Windows sessions in which the application is running.</param>
        /// <param name="bootTime">The time at which the computer started.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="sessions"/> is <see langword="null"/>.</exception>
        public static void Save(string path, IReadOnlyList<int> sessions, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (sessions == null)
                throw new ArgumentNullException(nameof(sessions));
            try
            {
                DurableFile.Write(path, JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(_bootTimeKey, JsonValue.FromString(bootTime.ToUniversalTime().ToString(_timeFormat, CultureInfo.InvariantCulture))), new KeyValuePair<string, JsonValue>(_sessionsKey, JsonValue.FromArray(sessions.Select(x => JsonValue.FromNumber(x)))) }).ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
        /// <summary>Reads the sessions and deletes the file, because they are valid only once.</summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="bootTime">The time at which the computer started.</param>
        /// <returns>The sessions; none when the file does not exist, cannot be read or was written before the computer started, because Windows then uses the numbers for other sessions.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static IReadOnlyList<int> Take(string path, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            try
            {
                if (!File.Exists(path) || !DataFolder.IsFileTrusted(path))
                    return Array.Empty<int>();
                var text = File.ReadAllText(path, Encoding.UTF8);
                File.Delete(path);
                if (!JsonValue.TryParse(text, out var json) || !json.IsObject || json[_sessionsKey] == null || !json[_sessionsKey].IsArray)
                    return Array.Empty<int>();
                if (!DateTime.TryParseExact(json[_bootTimeKey]?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var savedBootTime) || (savedBootTime.ToUniversalTime() - bootTime.ToUniversalTime()).Duration() > _bootTolerance)
                    return Array.Empty<int>();
                return json[_sessionsKey].Items.Where(x => x.IsNumber).Select(x => x.TryGetInt32(out var id) ? id : -1).Where(x => x >= 0).ToArray();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<int>();
            }
        }
    }
}