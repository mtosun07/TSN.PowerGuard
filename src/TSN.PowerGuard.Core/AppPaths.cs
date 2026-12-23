using System;
using System.Collections.Generic;
using System.IO;
using TSN.PowerGuard.Ipc;

namespace TSN.PowerGuard
{
    /// <summary>The folders, files and pipe name used by TSN PowerGuard.</summary>
    public static class AppPaths
    {
        private const string _dataFolderName = "TSN.PowerGuard";
        private const string _languageFolderName = "lang";
        private const string _dataArgument = "--data";
        private const string _pipeArgument = "--pipe";
        private const string _updateNoticeFileName = "update.json";

        private static readonly string _defaultDataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), _dataFolderName);
        private static string _dataDirectory = _defaultDataDirectory;
        private static string _pipeName = IpcServer.DefaultPipeName;

        /// <summary>Gets the folder that holds the settings, the state and the event log; shared by all users of the computer.</summary>
        public static string DataDirectory => _dataDirectory;
        /// <summary>Gets the name of the named pipe used between the service and the application.</summary>
        public static string PipeName => _pipeName;
        /// <summary>Gets a value indicating whether a non-default named pipe is configured.</summary>
        public static bool IsCustomPipe => !string.Equals(_pipeName, IpcServer.DefaultPipeName, StringComparison.OrdinalIgnoreCase);
        /// <summary>Gets a value indicating whether another data folder than that of the installed service is configured.</summary>
        public static bool IsCustomData => !string.Equals(_dataDirectory, _defaultDataDirectory, StringComparison.OrdinalIgnoreCase);
        /// <summary>Gets the path of the settings file.</summary>
        public static string ConfigFile => Path.Combine(DataDirectory, "config.json");
        /// <summary>Gets the path of the copy of the settings file that only the service and administrators can open. The service uses it when the settings file cannot be read.</summary>
        public static string ConfigCopyFile => Path.Combine(DataDirectory, "config.last.json");
        /// <summary>Gets the path of the backup created when version 1.0 settings are migrated to 2.0.</summary>
        public static string LegacyConfigBackupFile => Path.Combine(DataDirectory, "config.v1.bak.json");
        /// <summary>Gets the path of the file in which the watcher keeps the state that must survive its own restart.</summary>
        public static string StateFile => Path.Combine(DataDirectory, "state.json");
        /// <summary>Gets the path of the file in which the watcher keeps the network identity it learned for the devices.</summary>
        public static string LearnedDevicesFile => Path.Combine(DataDirectory, "devices.json");
        /// <summary>Gets the path of the file in which the service keeps, while it is stopped, the Windows sessions in which the application was running.</summary>
        public static string SessionsFile => Path.Combine(DataDirectory, "sessions.json");
        /// <summary>Gets the path of the event log.</summary>
        public static string LogFile => Path.Combine(DataDirectory, "log.txt");
        /// <summary>Gets the path under which the event log is kept after it exceeded its size limit.</summary>
        public static string OldLogFile => Path.Combine(DataDirectory, "log.old.txt");
        /// <summary>Gets the path of the file in which the application of the signed-in user keeps when it last looked for a new version and which version it last announced. It lies in the profile of the user, or in <see cref="DataDirectory"/> when that folder is overridden.</summary>
        public static string UpdateNoticeFile => IsCustomData ? Path.Combine(_dataDirectory, _updateNoticeFileName) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _dataFolderName, _updateNoticeFileName);
        /// <summary>Gets the folder that holds the language files; it lies next to the program files.</summary>
        public static string LanguageDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _languageFolderName);



        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

        /// <summary>Applies <c>--data</c> and <c>--pipe</c> overrides from command-line arguments.</summary>
        /// <param name="arguments">The command-line arguments.</param>
        /// <exception cref="ArgumentNullException"><paramref name="arguments"/> is <see langword="null"/>.</exception>
        public static void ConfigureFromArguments(IReadOnlyList<string> arguments)
        {
            if (arguments == null)
                throw new ArgumentNullException(nameof(arguments));
            for (var i = 0; i < arguments.Count - 1; i++)
                if (string.Equals(arguments[i], _dataArgument, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(arguments[i + 1]))
                    _dataDirectory = Path.GetFullPath(arguments[++i].Trim());
                else if (string.Equals(arguments[i], _pipeArgument, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(arguments[i + 1]))
                    _pipeName = arguments[++i].Trim();
        }
        /// <summary>Returns the command-line arguments needed to pass the active isolation overrides to a child process.</summary>
        /// <returns>The arguments string, or an empty string when using the defaults.</returns>
        public static string GetIsolationArguments()
        {
            var parts = new List<string>();
            if (IsCustomPipe)
                parts.Add(_pipeArgument + " " + Quote(_pipeName));
            if (IsCustomData)
                parts.Add(_dataArgument + " " + Quote(_dataDirectory));
            return string.Join(" ", parts);
        }
    }
}