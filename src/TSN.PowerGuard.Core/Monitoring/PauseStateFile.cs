using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Keeps a pause across a restart of the service. A pause ends when the computer restarts, so the file also
    /// records when the computer was started.
    /// </summary>
    public static class PauseStateFile
    {
        private const string _timeFormat = "o";
        private const string _pausedUntilKey = "PausedUntil";
        private const string _bootTimeKey = "BootTime";

        private static readonly TimeSpan _bootTolerance = TimeSpan.FromMinutes(5);



        private static DateTime? ToTime(JsonValue json) => DateTime.TryParseExact(json?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time.ToUniversalTime() : (DateTime?)null;

        /// <summary>Reads how much of a pause is left.</summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="now">The current time.</param>
        /// <param name="bootTime">The time at which the computer was started.</param>
        /// <returns>The rest of the pause; <see langword="null"/> if there is no file, it cannot be read, the pause has ended or the computer was restarted since the file was written.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static TimeSpan? Load(string path, DateTime now, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            try
            {
                if (!JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out var json) || !json.IsObject)
                    return null;
                var pausedUntil = ToTime(json[_pausedUntilKey]);
                var savedBootTime = ToTime(json[_bootTimeKey]);
                return pausedUntil.HasValue && savedBootTime.HasValue && (savedBootTime.Value - bootTime.ToUniversalTime()).Duration() <= _bootTolerance && pausedUntil.Value > now.ToUniversalTime() ? pausedUntil.Value - now.ToUniversalTime() : (TimeSpan?)null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
        /// <summary>Writes the end of a pause, or removes the file when there is no pause. A failure is ignored: the pause then ends with the service.</summary>
        /// <param name="path">The path of the file.</param>
        /// <param name="pausedUntil">The time at which the pause ends; <see langword="null"/> if there is no pause.</param>
        /// <param name="bootTime">The time at which the computer was started.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static void Save(string path, DateTime? pausedUntil, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            try
            {
                if (!pausedUntil.HasValue)
                    File.Delete(path);
                else
                    File.WriteAllText(path, JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(_pausedUntilKey, JsonValue.FromString(pausedUntil.Value.ToUniversalTime().ToString(_timeFormat, CultureInfo.InvariantCulture))), new KeyValuePair<string, JsonValue>(_bootTimeKey, JsonValue.FromString(bootTime.ToUniversalTime().ToString(_timeFormat, CultureInfo.InvariantCulture))) }).ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
    }
}