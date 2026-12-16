using System;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// The radio and connection state of one physical Wi-Fi adapter.
    /// </summary>
    public sealed class WifiAdapterState
    {
        /// <summary>Initializes the state of a Wi-Fi adapter.</summary>
        /// <param name="interfaceId">The interface identifier.</param>
        /// <param name="softwareRadioOn"><see langword="true"/> if the software Wi-Fi radio is on.</param>
        /// <param name="hardwareRadioOn"><see langword="true"/> if the hardware Wi-Fi switch is on.</param>
        /// <param name="isConnected"><see langword="true"/> if currently connected to a Wi-Fi network.</param>
        /// <param name="connectedProfile">The connected saved profile name.</param>
        /// <param name="connectedSsid">The connected SSID.</param>
        /// <param name="connectedBssid">The connected BSSID.</param>
        public WifiAdapterState(Guid interfaceId, bool softwareRadioOn, bool hardwareRadioOn, bool isConnected, string connectedProfile, string connectedSsid, string connectedBssid)
        {
            _interfaceId = interfaceId;
            _softwareRadioOn = softwareRadioOn;
            _hardwareRadioOn = hardwareRadioOn;
            _isConnected = isConnected;
            _connectedProfile = connectedProfile ?? string.Empty;
            _connectedSsid = connectedSsid ?? string.Empty;
            _connectedBssid = connectedBssid ?? string.Empty;
        }



        private readonly Guid _interfaceId;
        private readonly bool _softwareRadioOn;
        private readonly bool _hardwareRadioOn;
        private readonly bool _isConnected;
        private readonly string _connectedProfile;
        private readonly string _connectedSsid;
        private readonly string _connectedBssid;

        /// <summary>Gets the interface identifier.</summary>
        public Guid InterfaceId => _interfaceId;
        /// <summary>Gets a value indicating whether the software radio is turned on.</summary>
        public bool SoftwareRadioOn => _softwareRadioOn;
        /// <summary>Gets a value indicating whether the hardware radio switch is turned on.</summary>
        public bool HardwareRadioOn => _hardwareRadioOn;
        /// <summary>Gets a value indicating whether both software and hardware radios are on.</summary>
        public bool IsRadioOn => _softwareRadioOn && _hardwareRadioOn;
        /// <summary>Gets a value indicating whether the adapter is connected to a Wi-Fi network.</summary>
        public bool IsConnected => _isConnected;
        /// <summary>Gets the connected saved Wi-Fi profile name, or an empty string.</summary>
        public string ConnectedProfile => _connectedProfile;
        /// <summary>Gets the connected SSID, or an empty string.</summary>
        public string ConnectedSsid => _connectedSsid;
        /// <summary>Gets the connected BSSID, or an empty string.</summary>
        public string ConnectedBssid => _connectedBssid;
    }
}