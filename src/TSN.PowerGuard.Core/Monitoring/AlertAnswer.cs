namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The answers a user can give to a warning. Pausing is not an answer; it can be asked for at any time.
    /// </summary>
    public enum AlertAnswer
    {
        /// <summary>No answer.</summary>
        None = 0,
        /// <summary>The user will shut the computer down; the countdown stops.</summary>
        Manual = 1,
        /// <summary>The computer is to be shut down now.</summary>
        ShutdownNow = 2,
        /// <summary>The shutdown at the UPS limit is not to be carried out during this outage.</summary>
        StopFinal = 3
    }
}