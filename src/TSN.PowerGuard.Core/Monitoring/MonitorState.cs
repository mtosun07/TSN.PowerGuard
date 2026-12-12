namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The states of the watcher.
    /// </summary>
    public enum MonitorState
    {
        /// <summary>No state is known.</summary>
        None = 0,
        /// <summary>Protection is turned off in the settings.</summary>
        Disabled = 1,
        /// <summary>No connection point is configured.</summary>
        NotConfigured = 2,
        /// <summary>The local network was turned off on this computer; this is not treated as an outage.</summary>
        LocalNetworkOff = 3,
        /// <summary>Protection is not active yet after startup or after the local network came back.</summary>
        Arming = 4,
        /// <summary>The primary connection point responds.</summary>
        Normal = 5,
        /// <summary>The primary connection point does not respond, but another one does.</summary>
        OnBackup = 6,
        /// <summary>No connection point responds, but a witness does.</summary>
        WitnessOnly = 7,
        /// <summary>No device responds.</summary>
        AllDown = 8,
        /// <summary>The computer is being connected to a connection point.</summary>
        Switching = 9,
        /// <summary>The computer was connected to another connection point.</summary>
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
        FinalWarning = 15
    }
}