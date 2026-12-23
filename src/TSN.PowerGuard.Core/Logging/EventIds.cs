namespace TSN.PowerGuard.Logging
{
    /// <summary>
    /// The fixed identifiers of the events written to the event log. An identifier never changes its meaning; the
    /// description of each event is stored in the language files under <c>event.&lt;identifier&gt;</c>.
    /// </summary>
    public static class EventIds
    {
        /// <summary>The watcher started. Value: the version.</summary>
        public const string WatcherStarted = "PG1001";
        /// <summary>Protection became active because a device responded. Value: the names of the responding devices.</summary>
        public const string ArmedByResponse = "PG1002";
        /// <summary>Protection became active after the startup delay. Value: the seconds waited.</summary>
        public const string ArmedByDelay = "PG1003";
        /// <summary>No connection point is configured.</summary>
        public const string NotConfigured = "PG1004";
        /// <summary>Only one independent connection point or device is configured.</summary>
        public const string SingleUplink = "PG1005";
        /// <summary>Devices respond again after an outage. Values: the device names, the length of the outage in seconds.</summary>
        public const string OutageEnded = "PG1010";
        /// <summary>A connection to a Wi-Fi connection point is being made. Values: the connection point, the Wi-Fi profile.</summary>
        public const string Connecting = "PG1011";
        /// <summary>The computer is connected to a Wi-Fi connection point, which responds. Value: the connection point.</summary>
        public const string Connected = "PG1012";
        /// <summary>A Wi-Fi connection point could not be connected to or does not respond. Value: the connection point.</summary>
        public const string ConnectFailed = "PG1013";
        /// <summary>The primary connection point does not respond but a backup does. Values: the primary, the responding devices.</summary>
        public const string PrimaryDown = "PG1014";
        /// <summary>The primary connection point responds again. Value: the primary.</summary>
        public const string PrimaryUp = "PG1015";
        /// <summary>No connection point responds but a witness does. Value: the responding witnesses.</summary>
        public const string WitnessOnly = "PG1016";
        /// <summary>The computer is returning to the primary connection point. Value: the primary.</summary>
        public const string FailbackStarted = "PG1017";
        /// <summary>The computer returned to the primary connection point. Value: the primary.</summary>
        public const string FailbackSucceeded = "PG1018";
        /// <summary>The return to the primary connection point failed. Value: the primary.</summary>
        public const string FailbackFailed = "PG1019";
        /// <summary>The local network connection of the computer was turned off.</summary>
        public const string LocalNetworkOff = "PG1020";
        /// <summary>The local network connection of the computer is on again. Value: the startup delay in seconds.</summary>
        public const string LocalNetworkOn = "PG1021";
        /// <summary>A Wi-Fi connection point is not in range and was skipped. Values: the connection point, the Wi-Fi profile.</summary>
        public const string NotInRange = "PG1022";
        /// <summary>No device responds. Values: the number of connection points, the number of witnesses.</summary>
        public const string AllDown = "PG1030";
        /// <summary>The outage threshold was reached and the warning is shown. Value: the threshold in seconds.</summary>
        public const string WarningShown = "PG1031";
        /// <summary>The warning window could not be opened. Value: the reason.</summary>
        public const string WarningNotShown = "PG1032";
        /// <summary>The user reported a false alarm; warning and shutdown are paused.</summary>
        public const string Paused = "PG1033";
        /// <summary>Protection was turned off during the warning.</summary>
        public const string DisabledDuringWarning = "PG1034";
        /// <summary>A device responded during the warning and the shutdown was cancelled. Value: the device names.</summary>
        public const string RecoveredDuringWarning = "PG1035";
        /// <summary>Test mode: the computer would have been shut down.</summary>
        public const string TestModeShutdown = "PG1036";
        /// <summary>The computer is being shut down.</summary>
        public const string ShuttingDown = "PG1037";
        /// <summary>The user chose to shut the computer down personally; the countdown stopped.</summary>
        public const string ManualChosen = "PG1038";
        /// <summary>The time of the shutdown at the UPS limit. Value: the local time of day.</summary>
        public const string UpsLimitTime = "PG1039";
        /// <summary>The outage continues and the full warning is shown again.</summary>
        public const string WarningShownAgain = "PG1040";
        /// <summary>The UPS limit was reached while the user was to shut the computer down.</summary>
        public const string UpsLimitReached = "PG1041";
        /// <summary>The small warning window was closed. Value: the seconds until the full warning returns.</summary>
        public const string SmallWindowClosed = "PG1042";
        /// <summary>The final warning before the shutdown at the UPS limit is shown. Value: the seconds until the shutdown.</summary>
        public const string FinalWarningShown = "PG1043";
        /// <summary>The user stopped the final warning; there is no automatic shutdown during this outage.</summary>
        public const string FinalWarningStopped = "PG1044";
        /// <summary>The watcher stopped.</summary>
        public const string WatcherStopped = "PG1045";
        /// <summary>The settings were saved.</summary>
        public const string SettingsSaved = "PG1046";
        /// <summary>The computer resumed from sleep and protection is armed again. Value: the arming delay in seconds.</summary>
        public const string SystemResumed = "PG1047";
        /// <summary>The shutdown could not be started. Value: the reason.</summary>
        public const string ShutdownFailed = "PG1048";
        /// <summary>The user asked for the computer to be shut down now.</summary>
        public const string ShutdownRequested = "PG1049";
        /// <summary>The computer is still running after a shutdown or hibernation was requested and no watched device responds; the shutdown is requested again and programs are forced to close.</summary>
        public const string ShutdownRetried = "PG1050";
        /// <summary>A pause given for a false alarm ended because a watched device confirmed mains power again. Value: the device names.</summary>
        public const string PauseEndedByPower = "PG1051";
        /// <summary>An unexpected error occurred in a step of the power watcher; the step is repeated shortly. Value: the error.</summary>
        public const string PowerWatcherError = "PG1052";
        /// <summary>Mains power was confirmed via a Wi-Fi broadcast while network probing was unavailable. Value: the device names.</summary>
        public const string WifiSignalConfirmed = "PG2001";
        /// <summary>Wi-Fi scan access was denied by Windows location permissions.</summary>
        public const string WifiLocationDenied = "PG2002";
        /// <summary>No power signal was found; temporarily turning on closed connection(s).</summary>
        public const string WakingAdapters = "PG2003";
        /// <summary>Temporarily opened connection(s) returned to their previous off state.</summary>
        public const string AdaptersRestored = "PG2004";
        /// <summary>Keeping temporarily opened connection(s) open while the outage suspicion continues.</summary>
        public const string AdaptersKeptOpenForOutage = "PG2005";
        /// <summary>Connection(s) left open from a previous run were returned to their off state.</summary>
        public const string AdaptersRestoredOnStartup = "PG2006";
        /// <summary>No watched device is responding. Value: the number of watched devices.</summary>
        public const string AllDevicesDown = "PG2007";
        /// <summary>A device received a new IP address and was matched by its hardware MAC address. Values: the device name, the new IP address.</summary>
        public const string DeviceAddressUpdated = "PG2008";
        /// <summary>Another device answers at the address of a watched device, so the answer does not count. Values: the device name, the IP address.</summary>
        public const string OtherDeviceAtAddress = "PG2009";
        /// <summary>Protection waits because the computer is connected to a network that is not recognized as the home network. Value: the network name.</summary>
        public const string UnknownNetwork = "PG2010";
        /// <summary>A request that only administrators may make was refused. Values: the request, the Windows session of the application.</summary>
        public const string RequestRefused = "PG2011";
        /// <summary>The computer is being hibernated instead of shut down.</summary>
        public const string Hibernating = "PG2012";
        /// <summary>Hibernation was chosen but is not turned on in Windows; the computer is shut down instead.</summary>
        public const string HibernationUnavailable = "PG2013";
        /// <summary>Hibernation could not be started; the computer is shut down instead. Value: the reason.</summary>
        public const string HibernationFailed = "PG2014";
        /// <summary>No device can be tested for a known reason that is not an outage, so no warning is given; protection stays active.</summary>
        public const string DevicesNotTestable = "PG2015";
        /// <summary>Internet connectivity was lost.</summary>
        public const string InternetConnectionLost = "PG2101";
        /// <summary>Internet connectivity returned. Value: the active network name.</summary>
        public const string InternetConnectionRestored = "PG2102";
        /// <summary>Trying to switch to a network from the priority list. Value: the network name.</summary>
        public const string InternetSwitchingNetwork = "PG2103";
        /// <summary>Switched to a network that has internet access. Value: the network name.</summary>
        public const string InternetSwitchedNetwork = "PG2104";
        /// <summary>Connected to a network, but internet connectivity is unavailable there. Value: the network name.</summary>
        public const string InternetNetworkNoAccess = "PG2105";
        /// <summary>None of the tried networks had internet access; staying on the best available one and backing off. Values: the network name, backoff minutes.</summary>
        public const string InternetAllFailedBackoff = "PG2106";
        /// <summary>The internet watcher was paused by the user.</summary>
        public const string InternetPaused = "PG2107";
        /// <summary>Temporary wired network priority override was restored.</summary>
        public const string InternetMetricRestored = "PG2108";
        /// <summary>An unexpected error occurred in a step of the internet watcher; the step is repeated shortly. Value: the error.</summary>
        public const string InternetWatcherError = "PG2109";
        /// <summary>None of the tried networks had internet access and the computer is not connected to any network; backing off. Value: backoff minutes.</summary>
        public const string InternetAllFailedNoNetwork = "PG2110";
        /// <summary>The original priority of a network adapter could not be restored; it is tried again until it succeeds.</summary>
        public const string InternetMetricNotRestored = "PG2111";
        /// <summary>Settings from version 1.0 were backed up and migrated to version 2.0.</summary>
        public const string SettingsMigrated = "PG2201";
        /// <summary>The settings file exists but could not be read when the service started; it is tried again. Value: seconds between the attempts.</summary>
        public const string SettingsUnreadable = "PG2202";
        /// <summary>The settings file that could not be read when the service started was read and is used.</summary>
        public const string SettingsReadLater = "PG2203";
        /// <summary>The settings sent by the application could not be written, so the previous ones stay in effect. Value: the error.</summary>
        public const string SettingsSaveFailed = "PG2204";
        /// <summary>The settings file could not be read when the service started, so the service uses its own copy and tries the file again. Value: the seconds between two attempts.</summary>
        public const string SettingsCopyUsed = "PG2205";
        /// <summary>The settings file was missing, so it was written again from the copy the service keeps.</summary>
        public const string SettingsRestored = "PG2206";
        /// <summary>The data folder is not used, because it does not belong to the system or to an administrator, is a link, or can be changed by other users. Value: the path.</summary>
        public const string DataFolderRefused = "PG2207";
        /// <summary>The channel to the applications could not be opened, so no warning can be shown; it is tried again. Value: the reason.</summary>
        public const string ChannelBlocked = "PG2301";
        /// <summary>The channel to the applications was opened after all.</summary>
        public const string ChannelOpened = "PG2302";
        /// <summary>More requests that only administrators may make were refused after the one that was recorded. Values: their number, the Windows session of the application.</summary>
        public const string RequestsRefused = "PG2303";
        /// <summary>Events were lost because the event log could not be written for a long time. Value: their number.</summary>
        public const string EventsLost = "PG2304";
    }
}