namespace TSN.PowerGuard
{
    /// <summary>
    /// How a device around this computer was found.
    /// </summary>
    internal enum DiscoveredDeviceKind
    {
        Router = 0,
        Transmitter = 1,
        NearbyTransmitter = 2,
        Cable = 3,
        Host = 4
    }
}