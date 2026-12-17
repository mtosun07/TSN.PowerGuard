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

        private static string _dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), _dataFolderName);
        private static string _pipeName = IpcServer.DefaultPipeName;

        /// <summary>Gets the folder that holds the settings, the state and the event log; shared by all users of the computer.</summary>
        public static string DataDirectory => _dataDirectory;
        /// <summary>Gets the name of the named pipe used between the service and the application.</summary>
        public static string PipeName => _pipeName;
        /// <summary>Gets a value indicating whether a non-default named pipe is configured.</summary>
        public static bool IsCustomPipe => !string.Equals(_pipeName, IpcServer.DefaultPipeName, StringComparison.OrdinalIgnoreCase);
        /// <summary>Gets the path of the settings file.</summary>
        public static string ConfigFile => Path.Combine(DataDirectory, "config.json");
        /// <summary>Gets the path of the backup created when version 1.0 settings are migrated to 2.0.</summary>
        public static string LegacyConfigBackupFile => Path.Combine(DataDirectory, "config.v1.bak.json");
        /// <summary>Gets the path of the file in which the watcher keeps the state that must survive its own restart.</summary>
        public static string StateFile => Path.Combine(DataDirectory, "state.json");
        /// <summary>Gets the path of the file in which the watcher keeps the network identity it learned for the devices.</summary>
        public static string LearnedDevicesFile => Path.Combine(DataDirectory, "devices.json");
        /// <summary>Gets the path of the event log.</summary>
        public static string LogFile => Path.Combine(DataDirectory, "log.txt");
        /// <summary>Gets the path under which the event log is kept after it exceeded its size limit.</summary>
        public static string OldLogFile => Path.Combine(DataDirectory, "log.old.txt");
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
            var defaultData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), _dataFolderName);
            if (!string.Equals(_dataDirectory, defaultData, StringComparison.OrdinalIgnoreCase))
                parts.Add(_dataArgument + " " + Quote(_dataDirectory));
            return string.Join(" ", parts);
        }
    }
}