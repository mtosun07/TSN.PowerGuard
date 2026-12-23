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
    /// Persists pause deadlines (cleared on computer restart) and temporarily woken adapter records (kept across
    /// restarts until restored) in <c>state.json</c>.
    /// </summary>
    public static class WatcherStateFile
    {
        private const string _timeFormat = "o";
        private const string _legacyPausedUntilKey = "PausedUntil";
        private const string _powerPausedUntilKey = "PowerPausedUntil";
        private const string _internetPausedUntilKey = "InternetPausedUntil";
        private const string _bootTimeKey = "BootTime";
        private const string _powerPauseEndsWithPowerKey = "PowerPauseEndsWithPower";
        private const string _wokenAdaptersKey = "WokenAdapters";
        private const string _metricOverrideKey = "MetricOverride";
        private const string _metricOverridesKey = "MetricOverrides";

        private static readonly TimeSpan _bootTolerance = TimeSpan.FromMinutes(5);
        private static readonly object _gate = new object();



        private static DateTime? ToTime(JsonValue json) => DateTime.TryParseExact(json?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time.ToUniversalTime() : (DateTime?)null;
        private static string FormatTime(DateTime time) => time.ToUniversalTime().ToString(_timeFormat, CultureInfo.InvariantCulture);
        private static JsonValue ReadObject(string path)
        {
            if (!File.Exists(path) || !DataFolder.IsFileTrusted(path))
                return null;
            return JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out var json) && json.IsObject ? json : null;
        }
        private static TimeSpan? ExtractPause(JsonValue json, string key, string fallbackKey, DateTime now, DateTime bootTime)
        {
            if (json == null)
                return null;
            var pausedUntil = ToTime(json[key]) ?? (fallbackKey != null ? ToTime(json[fallbackKey]) : (DateTime?)null);
            var savedBootTime = ToTime(json[_bootTimeKey]);
            return pausedUntil.HasValue && savedBootTime.HasValue && (savedBootTime.Value - bootTime.ToUniversalTime()).Duration() <= _bootTolerance && pausedUntil.Value > now.ToUniversalTime() ? pausedUntil.Value - now.ToUniversalTime() : (TimeSpan?)null;
        }
        private static bool EndsWithPower(JsonValue json) => json != null && json[_powerPauseEndsWithPowerKey] != null && json[_powerPauseEndsWithPowerKey].TryGetBoolean(out var value) && value;
        private static WokenAdapterRecord[] ExtractWoken(JsonValue json)
        {
            if (json == null || json[_wokenAdaptersKey] == null || !json[_wokenAdaptersKey].IsArray)
                return Array.Empty<WokenAdapterRecord>();
            return json[_wokenAdaptersKey].Items.Where(x => x.IsObject).Select(WokenAdapterRecord.FromJson).Where(x => x != null).Distinct().ToArray();
        }
        /// <summary>Reads the records of changed priorities. Versions before 2.6.0 kept a single one.</summary>
        private static MetricOverrideRecord[] ExtractMetrics(JsonValue json) => json == null ? Array.Empty<MetricOverrideRecord>() : (json[_metricOverridesKey]?.Items ?? Array.Empty<JsonValue>()).Concat(new[] { json[_metricOverrideKey] }).Select(MetricOverrideRecord.FromJson).Where(x => x != null).GroupBy(x => x.AdapterId, StringComparer.OrdinalIgnoreCase).Select(x => x.First()).ToArray();
        private static void WriteAtomic(string path, DateTime? powerPausedUntil, bool powerPauseEndsWithPower, DateTime? internetPausedUntil, DateTime? bootTime, IReadOnlyList<WokenAdapterRecord> wokenAdapters, IReadOnlyList<MetricOverrideRecord> metricOverrides)
        {
            var hasPauses = (powerPausedUntil.HasValue || internetPausedUntil.HasValue) && bootTime.HasValue;
            var hasWoken = wokenAdapters != null && wokenAdapters.Count > 0;
            var hasMetrics = metricOverrides != null && metricOverrides.Count > 0;
            if (!hasPauses && !hasWoken && !hasMetrics)
            {
                if (File.Exists(path) && DataFolder.IsFileTrusted(path))
                    File.Delete(path);
                return;
            }
            var members = new List<KeyValuePair<string, JsonValue>>();
            if (powerPausedUntil.HasValue)
                members.Add(new KeyValuePair<string, JsonValue>(_powerPausedUntilKey, JsonValue.FromString(FormatTime(powerPausedUntil.Value))));
            if (powerPausedUntil.HasValue && powerPauseEndsWithPower)
                members.Add(new KeyValuePair<string, JsonValue>(_powerPauseEndsWithPowerKey, JsonValue.FromBoolean(true)));
            if (internetPausedUntil.HasValue)
                members.Add(new KeyValuePair<string, JsonValue>(_internetPausedUntilKey, JsonValue.FromString(FormatTime(internetPausedUntil.Value))));
            if (bootTime.HasValue && hasPauses)
                members.Add(new KeyValuePair<string, JsonValue>(_bootTimeKey, JsonValue.FromString(FormatTime(bootTime.Value))));
            if (hasWoken)
                members.Add(new KeyValuePair<string, JsonValue>(_wokenAdaptersKey, JsonValue.FromArray(wokenAdapters.Select(x => x.ToJson()))));
            if (hasMetrics)
                members.Add(new KeyValuePair<string, JsonValue>(_metricOverridesKey, JsonValue.FromArray(metricOverrides.Select(x => x.ToJson()))));
            DurableFile.Write(path, JsonValue.FromObject(members).ToString(), new UTF8Encoding(false));
        }

        /// <summary>Reads the remaining duration of the power watcher pause.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="now">The current time.</param>
        /// <param name="bootTime">The time at which the computer started.</param>
        /// <returns>The remaining pause duration, or <see langword="null"/> if not paused or if the computer restarted.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static TimeSpan? LoadPowerPause(string path, DateTime now, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    return ExtractPause(ReadObject(path), _powerPausedUntilKey, _legacyPausedUntilKey, now, bootTime);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return null;
                }
        }
        /// <summary>Reads whether the saved power watcher pause was given for a false alarm and therefore ends when mains power is confirmed again.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <returns><see langword="true"/> if the saved pause ends when mains power is confirmed; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool LoadPowerPauseEndsWithPower(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    return EndsWithPower(ReadObject(path));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
        }
        /// <summary>Reads the remaining duration of the internet watcher pause.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="now">The current time.</param>
        /// <param name="bootTime">The time at which the computer started.</param>
        /// <returns>The remaining pause duration, or <see langword="null"/> if not paused or if the computer restarted.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static TimeSpan? LoadInternetPause(string path, DateTime now, DateTime bootTime)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    return ExtractPause(ReadObject(path), _internetPausedUntilKey, null, now, bootTime);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return null;
                }
        }
        /// <summary>Saves the active pause deadlines while preserving any persisted woken adapter records.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="powerPausedUntil">The power watcher pause end time, or <see langword="null"/>.</param>
        /// <param name="internetPausedUntil">The internet watcher pause end time, or <see langword="null"/>.</param>
        /// <param name="bootTime">The time at which the computer started.</param>
        /// <param name="powerPauseEndsWithPower"><see langword="true"/> if the power watcher pause was given for a false alarm and ends when mains power is confirmed again.</param>
        /// <returns><see langword="true"/> if the file was written; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool SavePauses(string path, DateTime? powerPausedUntil, DateTime? internetPausedUntil, DateTime bootTime, bool powerPauseEndsWithPower = false)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    var existing = ReadObject(path);
                    var woken = ExtractWoken(existing);
                    WriteAtomic(path, powerPausedUntil, powerPauseEndsWithPower, internetPausedUntil, bootTime, woken, ExtractMetrics(existing));
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
        }
        /// <summary>Loads any woken adapter records persisted in the state file.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <returns>The persisted woken adapter records.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static IReadOnlyList<WokenAdapterRecord> LoadWokenAdapters(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    return ExtractWoken(ReadObject(path));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return Array.Empty<WokenAdapterRecord>();
                }
        }
        /// <summary>Saves woken adapter records while preserving active pause deadlines.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="adapters">The woken adapter records.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static void SaveWokenAdapters(string path, IReadOnlyList<WokenAdapterRecord> adapters)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            lock (_gate)
                try
                {
                    var existing = ReadObject(path);
                    var powerPause = existing != null ? ToTime(existing[_powerPausedUntilKey]) ?? ToTime(existing[_legacyPausedUntilKey]) : (DateTime?)null;
                    var internetPause = existing != null ? ToTime(existing[_internetPausedUntilKey]) : (DateTime?)null;
                    var bootTime = existing != null ? ToTime(existing[_bootTimeKey]) : (DateTime?)null;
                    WriteAtomic(path, powerPause, EndsWithPower(existing), internetPause, bootTime, adapters, ExtractMetrics(existing));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
        }
        /// <summary>Reads the original priorities of the adapters whose priority is changed temporarily.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="records">When the method returns <see langword="true"/>, the persisted records.</param>
        /// <returns><see langword="false"/> if the file exists but could not be opened, or its folder is not used; otherwise <see langword="true"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static bool TryLoadMetricOverrides(string path, out IReadOnlyList<MetricOverrideRecord> records)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            records = Array.Empty<MetricOverrideRecord>();
            if (!DataFolder.IsFileTrusted(path))
                return false;
            lock (_gate)
                try
                {
                    records = ExtractMetrics(ReadObject(path));
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
        }
        /// <summary>Saves the original priorities of the adapters whose priority is changed temporarily while preserving pause deadlines and woken adapter records.</summary>
        /// <param name="path">The path of the state file.</param>
        /// <param name="records">The records to persist; none to clear them.</param>
        /// <returns><see langword="true"/> if the file was written; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="records"/> is <see langword="null"/>.</exception>
        public static bool TrySaveMetricOverrides(string path, IReadOnlyList<MetricOverrideRecord> records)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (records == null)
                throw new ArgumentNullException(nameof(records));
            lock (_gate)
                try
                {
                    var existing = ReadObject(path);
                    var powerPause = existing != null ? ToTime(existing[_powerPausedUntilKey]) ?? ToTime(existing[_legacyPausedUntilKey]) : (DateTime?)null;
                    var internetPause = existing != null ? ToTime(existing[_internetPausedUntilKey]) : (DateTime?)null;
                    var bootTime = existing != null ? ToTime(existing[_bootTimeKey]) : (DateTime?)null;
                    WriteAtomic(path, powerPause, EndsWithPower(existing), internetPause, bootTime, ExtractWoken(existing), records);
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return false;
                }
        }
    }

    /// <summary>File-backed <see cref="IAdapterStateStore"/> using <see cref="WatcherStateFile"/>.</summary>
    public sealed class FileAdapterStateStore : IAdapterStateStore
    {
        /// <summary>Initializes a file-backed adapter state store.</summary>
        /// <param name="path">The path of <c>state.json</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public FileAdapterStateStore(string path) => _path = path ?? throw new ArgumentNullException(nameof(path));



        private readonly string _path;



        /// <inheritdoc/>
        public IReadOnlyList<WokenAdapterRecord> LoadWokenAdapters() => WatcherStateFile.LoadWokenAdapters(_path);
        /// <inheritdoc/>
        public void SaveWokenAdapters(IReadOnlyList<WokenAdapterRecord> adapters) => WatcherStateFile.SaveWokenAdapters(_path, adapters);
    }

    /// <summary>File-backed <see cref="IMetricStateStore"/> using <see cref="WatcherStateFile"/>.</summary>
    public sealed class FileMetricStateStore : IMetricStateStore
    {
        /// <summary>Initializes a file-backed metric state store.</summary>
        /// <param name="path">The path of <c>state.json</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public FileMetricStateStore(string path) => _path = path ?? throw new ArgumentNullException(nameof(path));



        private readonly string _path;



        /// <inheritdoc/>
        public bool TryLoadMetricOverrides(out IReadOnlyList<MetricOverrideRecord> records) => WatcherStateFile.TryLoadMetricOverrides(_path, out records);
        /// <inheritdoc/>
        public bool TrySaveMetricOverrides(IReadOnlyList<MetricOverrideRecord> records) => WatcherStateFile.TrySaveMetricOverrides(_path, records);
    }
}