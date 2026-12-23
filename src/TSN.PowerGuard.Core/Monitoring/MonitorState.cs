namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The states of the power watcher.
    /// </summary>
    public enum MonitorState
    {
        /// <summary>No state is known.</summary>
        None = 0,
        /// <summary>The power watcher is turned off in the settings.</summary>
        Disabled = 1,
        /// <summary>No watched device is configured.</summary>
        NotConfigured = 2,
        /// <summary>All physical local network connections were turned off on this computer and waking them is disabled.</summary>
        LocalNetworkOff = 3,
        /// <summary>Protection is not active yet after startup or after the local network came back.</summary>
        Arming = 4,
        /// <summary>At least one watched device is confirmed running.</summary>
        Normal = 5,
        /// <summary>A backup watched device is confirmed running while others are not.</summary>
        OnBackup = 6,
        /// <summary>Only a secondary/dependent device responded.</summary>
        WitnessOnly = 7,
        /// <summary>No watched device is responding after a full check.</summary>
        AllDown = 8,
        /// <summary>Reserved for network switching state.</summary>
        Switching = 9,
        /// <summary>Reserved for backup network state.</summary>
        Switched = 10,
        /// <summary>The warning is shown and counts down to the shutdown.</summary>
        Warning = 11,
        /// <summary>The computer is being shut down.</summary>
        ShuttingDown = 12,
        /// <summary>The warning and the shutdown are paused by the user.</summary>
        Paused = 13,
        /// <summary>The user chose to shut the computer down.</summary>
        Manual = 14,
        /// <summary>The final warning before the shutdown at the UPS limit is shown.</summary>
        FinalWarning = 15,
        /// <summary>A full check (including Wi-Fi scan or adapter wake) is in progress before deciding.</summary>
        Checking = 16,
        /// <summary>Protection waits because the computer is connected to a network that is not recognized as the home network.</summary>
        UnknownNetwork = 17,
        /// <summary>No device can be tested for a known reason that is not an outage: Windows does not allow Wi-Fi scanning, or the computer is on another network while the home network is still on the air. Protection stays active.</summary>
        NotTestable = 18
    }
}