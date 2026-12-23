using System;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// A snapshot of the internet watcher.
    /// </summary>
    public sealed class InternetStatus
    {
        internal InternetStatus(InternetState state, string stateArgument, bool enabled, bool switchEnabled, string activeNetworkName, bool onBackupNetwork, DateTime? pausedUntil, string activeNetworkId = null)
        {
            _state = state;
            _stateArgument = stateArgument ?? string.Empty;
            _enabled = enabled;
            _switchEnabled = switchEnabled;
            _activeNetworkName = activeNetworkName ?? string.Empty;
            _onBackupNetwork = onBackupNetwork;
            _pausedUntil = pausedUntil;
            _activeNetworkId = activeNetworkId ?? string.Empty;
        }



        private readonly InternetState _state;
        private readonly string _stateArgument;
        private readonly bool _enabled;
        private readonly bool _switchEnabled;
        private readonly string _activeNetworkName;
        private readonly bool _onBackupNetwork;
        private readonly DateTime? _pausedUntil;
        private readonly string _activeNetworkId;

        /// <summary>Gets the state of the internet watcher.</summary>
        public InternetState State => _state;
        /// <summary>Gets optional text for the state, or an empty string.</summary>
        public string StateArgument => _stateArgument;
        /// <summary>Gets a value indicating whether the internet watcher is turned on.</summary>
        public bool Enabled => _enabled;
        /// <summary>Gets a value indicating whether switching on internet loss is turned on.</summary>
        public bool SwitchEnabled => _switchEnabled;
        /// <summary>Gets the active network display name, or an empty string.</summary>
        public string ActiveNetworkName => _activeNetworkName;
        /// <summary>Gets the identifier of the active network in the configured list, or an empty string when it is not in the list.</summary>
        public string ActiveNetworkId => _activeNetworkId;
        /// <summary>Gets a value indicating whether the active network is a backup network from the configured list.</summary>
        public bool OnBackupNetwork => _onBackupNetwork;
        /// <summary>Gets the local time at which the internet watcher pause ends, or <see langword="null"/> when not paused.</summary>
        public DateTime? PausedUntil => _pausedUntil;
    }
}