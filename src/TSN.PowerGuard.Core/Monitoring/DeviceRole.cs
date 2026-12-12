namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The roles of the monitored devices.
    /// </summary>
    public enum DeviceRole
    {
        /// <summary>No role.</summary>
        None = 0,
        /// <summary>A connection point.</summary>
        Uplink = 1,
        /// <summary>A witness device.</summary>
        Witness = 2
    }
}