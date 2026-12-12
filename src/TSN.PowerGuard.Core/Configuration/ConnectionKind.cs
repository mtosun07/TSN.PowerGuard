namespace TSN.PowerGuard.Configuration
{
    /// <summary>Specifies how the computer reaches a connection point.</summary>
    public enum ConnectionKind
    {
        /// <summary>No connection kind is specified.</summary>
        None = 0,
        /// <summary>Windows manages the connection; the connection point is only pinged.</summary>
        Automatic = 1,
        /// <summary>The connection point is reached over Wi-Fi and can be connected to with a saved Wi-Fi profile.</summary>
        Wifi = 2,
        /// <summary>The connection point is reached over a cable; it is only pinged.</summary>
        Ethernet = 3
    }
}