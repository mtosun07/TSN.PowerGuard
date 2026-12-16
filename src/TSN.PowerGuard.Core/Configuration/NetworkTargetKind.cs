namespace TSN.PowerGuard.Configuration
{
    /// <summary>Specifies how the computer connects to a network in the internet watcher list.</summary>
    public enum NetworkTargetKind
    {
        /// <summary>No connection kind is specified.</summary>
        None = 0,
        /// <summary>A saved Wi-Fi profile.</summary>
        Wifi = 1,
        /// <summary>A physical wired Ethernet adapter.</summary>
        Ethernet = 2
    }
}