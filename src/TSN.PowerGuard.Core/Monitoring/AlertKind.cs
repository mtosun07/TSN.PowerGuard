namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The warnings the watcher asks the signed-in users to be shown.
    /// </summary>
    public enum AlertKind
    {
        /// <summary>Nothing is to be shown.</summary>
        None = 0,
        /// <summary>The full-screen warning that counts down to the shutdown.</summary>
        Warning = 1,
        /// <summary>The small window shown after the user chose to shut the computer down.</summary>
        Manual = 2,
        /// <summary>The full-screen final warning that counts down to the shutdown at the UPS limit.</summary>
        FinalWarning = 3
    }
}