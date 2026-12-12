using System;
using System.IO;

namespace TSN.PowerGuard
{
    /// <summary>The folders and files used by TSN PowerGuard.</summary>
    public static class AppPaths
    {
        private const string _dataFolderName = "TSN.PowerGuard";
        private const string _languageFolderName = "lang";

        /// <summary>Gets the folder that holds the settings, the state and the event log; shared by all users of the computer.</summary>
        public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), _dataFolderName);
        /// <summary>Gets the path of the settings file.</summary>
        public static string ConfigFile => Path.Combine(DataDirectory, "config.json");
        /// <summary>Gets the path of the file in which the watcher keeps the state that must survive its own restart.</summary>
        public static string StateFile => Path.Combine(DataDirectory, "state.json");
        /// <summary>Gets the path of the event log.</summary>
        public static string LogFile => Path.Combine(DataDirectory, "log.txt");
        /// <summary>Gets the path under which the event log is kept after it exceeded its size limit.</summary>
        public static string OldLogFile => Path.Combine(DataDirectory, "log.old.txt");
        /// <summary>Gets the folder that holds the language files; it lies next to the program files.</summary>
        public static string LanguageDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, _languageFolderName);
    }
}