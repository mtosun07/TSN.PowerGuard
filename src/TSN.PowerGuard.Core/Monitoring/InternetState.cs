namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The state of the internet watcher.
    /// </summary>
    public enum InternetState
    {
        /// <summary>No snapshot has been received from the service yet.</summary>
        None = 0,
        /// <summary>The internet watcher is turned off.</summary>
        Disabled = 1,
        /// <summary>Checking and automatic network switching are paused for a chosen length of time.</summary>
        Paused = 2,
        /// <summary>Internet access is working on the primary or current user-chosen network.</summary>
        Online = 3,
        /// <summary>Internet access is working on a backup network.</summary>
        BackupOnline = 4,
        /// <summary>Trying the next available network after internet access failed.</summary>
        Switching = 5,
        /// <summary>Internet access is currently unavailable across the checked networks.</summary>
        Offline = 6,
        /// <summary>The computer's local network connections are turned off.</summary>
        LocalNetworkOff = 7,
        /// <summary>The last check failed and is being repeated before the connection is considered lost.</summary>
        Checking = 8
    }
}