using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// One address that is pinged for a device: the address at which it is expected, or another one at which its
    /// hardware address was seen.
    /// </summary>
    internal sealed class AddressProbe
    {
        public AddressProbe(PowerDevice device, string address, string adapterId, bool isElsewhere)
        {
            _device = device;
            _address = address;
            _adapterId = adapterId;
            _isElsewhere = isElsewhere;
        }



        private readonly PowerDevice _device;
        private readonly string _address;
        private readonly string _adapterId;
        private readonly bool _isElsewhere;

        public PowerDevice Device => _device;
        public string Address => _address;
        public string AdapterId => _adapterId;
        public bool IsElsewhere => _isElsewhere;
        public bool Answered { get; set; }
        public string HardwareAddress { get; set; }
    }
}