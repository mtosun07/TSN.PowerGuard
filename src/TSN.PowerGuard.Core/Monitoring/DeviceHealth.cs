namespace TSN.PowerGuard.Monitoring
{
    /// <summary>Specifies the observed state of one watched device.</summary>
    public enum DeviceHealth
    {
        /// <summary>No state is known.</summary>
        None = 0,
        /// <summary>At least one positive power signal was received from the device.</summary>
        Working = 1,
        /// <summary>Active checks failed to detect the device.</summary>
        NoResponse = 2,
        /// <summary>The device could not be checked right now (for example, while on another network).</summary>
        Unknown = 3
    }
}