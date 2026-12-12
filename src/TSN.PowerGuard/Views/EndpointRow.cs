using System.ComponentModel;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// A connection point or a witness while it is edited on the settings tab. A witness uses neither the connection
    /// nor the Wi-Fi profile.
    /// </summary>
    internal sealed class EndpointRow : INotifyPropertyChanged
    {
        public EndpointRow(bool enabled, string name, string address, ConnectionKind connection, string wifiProfile)
        {
            Enabled = enabled;
            Name = name;
            Address = address;
            Connection = connection;
            _wifiProfile = wifiProfile ?? string.Empty;
            _lastCheck = string.Empty;
        }



        private string _wifiProfile;
        private string _lastCheck;

        public event PropertyChangedEventHandler PropertyChanged;

        public bool Enabled { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public ConnectionKind Connection { get; set; }
        public string WifiProfile
        {
            get => _wifiProfile;
            set => _wifiProfile = value ?? string.Empty;
        }
        public string LastCheck
        {
            get => _lastCheck;
            set
            {
                _lastCheck = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastCheck)));
            }
        }
    }
}