namespace TSN.PowerGuard.Monitoring
{
    /// <summary>Specifies which signal confirmed that a device is running.</summary>
    public enum DeviceSignalKind
    {
        /// <summary>No positive signal was observed.</summary>
        None = 0,
        /// <summary>The device responded to a network probe (ICMP ping).</summary>
        Ping = 1,
        /// <summary>The device's Wi-Fi broadcast was seen in a fresh scan.</summary>
        Wifi = 2,
        /// <summary>The directly connected Ethernet cable reported an active link.</summary>
        DirectCable = 3
    }
}