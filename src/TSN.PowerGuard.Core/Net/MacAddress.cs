using System;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Net
{
    /// <summary>Compares hardware addresses.</summary>
    public static class MacAddress
    {
        private const int _length = 6;
        private const int _locallyAdministeredBit = 0x02;
        private const int _maximumSiblingDistance = 15;



        private static byte[] Parse(string address)
        {
            var normalized = SettingsValidator.NormalizeBssid(address);
            return normalized?.Split(':').Select(x => byte.Parse(x, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        }

        /// <summary>Determines whether two hardware addresses appear to belong to radios or ports of the same device.</summary>
        /// <param name="first">The first address.</param>
        /// <param name="second">The second address.</param>
        /// <returns><see langword="true"/> if the addresses are equal or differ only in the way manufacturers number the ports of one device; otherwise <see langword="false"/>.</returns>
        /// <remarks>
        /// Manufacturers number the ports of a device consecutively, and some derive a further address by setting the
        /// locally administered bit, which can change the rest of the first byte as well.
        /// </remarks>
        public static bool AreSameDevice(string first, string second)
        {
            var left = Parse(first);
            var right = Parse(second);
            if (left == null || right == null)
                return false;
            if (left[0] != right[0] && ((left[0] | right[0]) & _locallyAdministeredBit) == 0)
                return false;
            for (var i = 1; i < _length - 1; i++)
                if (left[i] != right[i])
                    return false;
            return Math.Abs(left[_length - 1] - right[_length - 1]) <= _maximumSiblingDistance;
        }
        /// <summary>Determines whether an address was assigned by software. Phones sharing their connection usually use such an address, and so do some repeaters.</summary>
        /// <param name="address">The address.</param>
        /// <returns><see langword="true"/> if the address is valid and its locally administered bit is set; otherwise <see langword="false"/>.</returns>
        public static bool IsLocallyAdministered(string address)
        {
            var bytes = Parse(address);
            return bytes != null && (bytes[0] & _locallyAdministeredBit) != 0;
        }
    }
}