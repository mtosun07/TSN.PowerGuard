using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Updates
{
    /// <summary>
    /// What the application of one user remembers about the automatic update check: when it last succeeded and which
    /// version was last announced, so that every new version is announced once.
    /// </summary>
    public sealed class UpdateNoticeState
    {
        private UpdateNoticeState(DateTime? lastCheckUtc, string announcedVersion)
        {
            LastCheckUtc = lastCheckUtc;
            AnnouncedVersion = announcedVersion ?? string.Empty;
        }



        private const string _lastCheckKey = "LastCheck";
        private const string _announcedVersionKey = "AnnouncedVersion";
        private const string _timeFormat = "o";

        private static readonly TimeSpan _weeklyInterval = TimeSpan.FromDays(7);

        /// <summary>Gets the time, in UTC, of the last successful check, or <see langword="null"/> if there was none.</summary>
        public DateTime? LastCheckUtc { get; private set; }
        /// <summary>Gets the version that was last announced, as <c>major.minor.build</c>, or an empty string.</summary>
        public string AnnouncedVersion { get; private set; }



        /// <summary>Reads the state from a file. A missing or damaged file gives an empty state.</summary>
        /// <param name="path">The path of the file.</param>
        /// <returns>The state.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static UpdateNoticeState Load(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            try
            {
                if (File.Exists(path) && JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out var json) && json.IsObject)
                {
                    var lastCheck = DateTime.TryParseExact(json[_lastCheckKey]?.ToText(), _timeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time.ToUniversalTime() : (DateTime?)null;
                    return new UpdateNoticeState(lastCheck, json[_announcedVersionKey]?.ToText());
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return new UpdateNoticeState(null, null);
        }

        /// <summary>Determines whether the automatic check is due.</summary>
        /// <param name="mode">When the user wants the check to run.</param>
        /// <param name="checkedSinceStart"><see langword="true"/> if a check succeeded since the application started.</param>
        /// <param name="nowUtc">The current time in UTC.</param>
        /// <returns><see langword="true"/> if the check is to run now; otherwise <see langword="false"/>.</returns>
        public bool IsDue(UpdateCheck mode, bool checkedSinceStart, DateTime nowUtc)
        {
            switch (mode)
            {
                case UpdateCheck.EveryStart:
                    return !checkedSinceStart;
                case UpdateCheck.Weekly:
                    return !LastCheckUtc.HasValue || nowUtc - LastCheckUtc.Value >= _weeklyInterval || LastCheckUtc.Value > nowUtc;
                default:
                    return false;
            }
        }
        /// <summary>Records a successful check and returns whether the version found is to be announced.</summary>
        /// <param name="nowUtc">The current time in UTC.</param>
        /// <param name="availableVersion">The newer version that was found, as <c>major.minor.build</c>, or <see langword="null"/> when the program is up to date.</param>
        /// <returns><see langword="true"/> if <paramref name="availableVersion"/> has not been announced before; otherwise <see langword="false"/>.</returns>
        public bool RecordCheck(DateTime nowUtc, string availableVersion)
        {
            LastCheckUtc = nowUtc;
            if (string.IsNullOrEmpty(availableVersion) || string.Equals(availableVersion, AnnouncedVersion, StringComparison.Ordinal))
                return false;
            AnnouncedVersion = availableVersion;
            return true;
        }
        /// <summary>Writes the state to a file. Errors are ignored: at worst a check runs or a version is announced again.</summary>
        /// <param name="path">The path of the file.</param>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public void Save(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            var members = new List<KeyValuePair<string, JsonValue>>();
            if (LastCheckUtc.HasValue)
                members.Add(new KeyValuePair<string, JsonValue>(_lastCheckKey, JsonValue.FromString(LastCheckUtc.Value.ToString(_timeFormat, CultureInfo.InvariantCulture))));
            if (AnnouncedVersion.Length > 0)
                members.Add(new KeyValuePair<string, JsonValue>(_announcedVersionKey, JsonValue.FromString(AnnouncedVersion)));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                File.WriteAllText(path, JsonValue.FromObject(members).ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }
    }
}