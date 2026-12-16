namespace TSN.PowerGuard.Configuration
{
    /// <summary>Specifies the timing preset for outage detection and the shutdown countdown.</summary>
    public enum TimingPreset
    {
        /// <summary>No preset is specified.</summary>
        None = 0,
        /// <summary>Fast response: 45 seconds outage threshold and 30 seconds warning.</summary>
        Fast = 1,
        /// <summary>Balanced response (default): 90 seconds outage threshold and 60 seconds warning.</summary>
        Balanced = 2,
        /// <summary>Cautious response: 150 seconds outage threshold and 60 seconds warning.</summary>
        Cautious = 3,
        /// <summary>Custom timings chosen manually by the user.</summary>
        Custom = 4
    }
}