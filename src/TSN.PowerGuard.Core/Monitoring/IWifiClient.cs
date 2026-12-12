namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The Wi-Fi operations the watcher needs. Saved Wi-Fi profiles are only used to connect; they are never changed.
    /// </summary>
    /// <remarks>
    /// The members do not throw: a failure is reported as "not available", "not connected" or "not in range".
    /// </remarks>
    public interface IWifiClient
    {
        /// <summary>Gets a value indicating whether the computer has a Wi-Fi adapter whose radio is turned on.</summary>
        bool IsAvailable { get; }
        /// <summary>Gets the name of the Wi-Fi profile the computer is connected with, or <see langword="null"/> when it is not connected over Wi-Fi.</summary>
        string CurrentProfile { get; }

        /// <summary>Asks the Wi-Fi adapter to look for networks. The results become available a few seconds later.</summary>
        void Scan();
        /// <summary>Determines whether the network of a saved profile was seen by the Wi-Fi adapter.</summary>
        /// <param name="profile">The name of the saved Wi-Fi profile.</param>
        /// <returns><see langword="true"/> if the network of the profile is in range; otherwise, <see langword="false"/>.</returns>
        bool IsProfileInRange(string profile);
        /// <summary>Asks Windows to connect with a saved profile. The connection is established afterwards.</summary>
        /// <param name="profile">The name of the saved Wi-Fi profile.</param>
        /// <returns><see langword="true"/> if the request was accepted; otherwise, <see langword="false"/>.</returns>
        bool Connect(string profile);
    }
}