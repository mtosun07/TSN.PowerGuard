namespace TSN.PowerGuard.Monitoring
{
    /// <summary>Specifies the kind of a physical network adapter.</summary>
    public enum PhysicalAdapterKind
    {
        /// <summary>No kind is specified.</summary>
        None = 0,
        /// <summary>A wired Ethernet adapter.</summary>
        Ethernet = 1,
        /// <summary>A wireless Wi-Fi adapter.</summary>
        Wifi = 2
    }

    /// <summary>Describes one physical Ethernet or Wi-Fi network adapter on this computer.</summary>
    public sealed class PhysicalAdapterInfo
    {
        /// <summary>Initializes physical adapter information.</summary>
        /// <param name="adapterId">The adapter identifier (<c>NetCfgInstanceId</c>).</param>
        /// <param name="name">The friendly connection name.</param>
        /// <param name="kind">Whether the adapter is Ethernet or Wi-Fi.</param>
        /// <param name="isEnabled"><see langword="true"/> if the device is enabled in Windows.</param>
        /// <param name="isMediaConnected"><see langword="true"/> if the link is up (cable connected or Wi-Fi associated).</param>
        public PhysicalAdapterInfo(string adapterId, string name, PhysicalAdapterKind kind, bool isEnabled, bool isMediaConnected)
        {
            _adapterId = adapterId ?? string.Empty;
            _name = name ?? string.Empty;
            _kind = kind;
            _isEnabled = isEnabled;
            _isMediaConnected = isMediaConnected;
        }



        private readonly string _adapterId;
        private readonly string _name;
        private readonly PhysicalAdapterKind _kind;
        private readonly bool _isEnabled;
        private readonly bool _isMediaConnected;

        /// <summary>Gets the adapter identifier.</summary>
        public string AdapterId => _adapterId;
        /// <summary>Gets the friendly display name.</summary>
        public string Name => _name;
        /// <summary>Gets the adapter kind.</summary>
        public PhysicalAdapterKind Kind => _kind;
        /// <summary>Gets a value indicating whether the adapter is enabled.</summary>
        public bool IsEnabled => _isEnabled;
        /// <summary>Gets a value indicating whether the adapter link is currently up.</summary>
        public bool IsMediaConnected => _isMediaConnected;
    }
}