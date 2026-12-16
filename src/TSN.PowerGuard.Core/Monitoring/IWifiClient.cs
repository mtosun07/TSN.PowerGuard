using System;
using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The Wi-Fi operations the watchers need. Saved Wi-Fi profiles are never created, modified or deleted.
    /// </summary>
    public interface IWifiClient
    {
        /// <summary>Returns all Wi-Fi adapters and their radio and connection state.</summary>
        /// <returns>The list of Wi-Fi adapters.</returns>
        IReadOnlyList<WifiAdapterState> GetAdapters();
        /// <summary>Requests a Wi-Fi scan across all active Wi-Fi adapters.</summary>
        /// <returns>The outcome of the scan request.</returns>
        WifiScanOutcome StartScan();
        /// <summary>Reads the currently visible Wi-Fi access points across all active Wi-Fi adapters.</summary>
        /// <returns>The visible BSS entries and whether access was denied.</returns>
        WifiBssResult GetVisibleNetworks();
        /// <summary>Turns the software Wi-Fi radio of an adapter on or off without disabling airplane mode.</summary>
        /// <param name="interfaceId">The adapter interface identifier.</param>
        /// <param name="turnOn"><see langword="true"/> to turn the software radio on; <see langword="false"/> to turn it off.</param>
        /// <returns><see langword="true"/> if the radio state was updated or already matched; otherwise <see langword="false"/>.</returns>
        bool SetSoftwareRadio(Guid interfaceId, bool turnOn);
        /// <summary>Asks Windows to connect with a saved profile.</summary>
        /// <param name="profile">The name of the saved Wi-Fi profile.</param>
        /// <returns><see langword="true"/> if the request was accepted; otherwise <see langword="false"/>.</returns>
        bool Connect(string profile);
        /// <summary>Resolves the broadcast SSID associated with a saved Wi-Fi profile.</summary>
        /// <param name="profile">The saved profile name.</param>
        /// <returns>The SSID broadcast by that profile, or <paramref name="profile"/> when it cannot be queried separately.</returns>
        string GetProfileSsid(string profile);
    }
}