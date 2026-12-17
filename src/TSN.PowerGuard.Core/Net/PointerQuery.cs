using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TSN.PowerGuard.Net
{
    /// <summary>Creates the DNS question for the name of an IPv4 address and reads the answer.</summary>
    /// <remarks>The same message is understood by the DNS server of a router and, as multicast DNS, by many devices.</remarks>
    public static class PointerQuery
    {
        private const int _headerLength = 12;
        private const int _answerHeaderLength = 10;
        private const int _pointerType = 12;
        private const int _pointerMark = 0xC0;
        private const int _maximumLabels = 64;
        private const string _reverseZone = "in-addr.arpa";



        private static int ReadNumber(byte[] message, int offset) => (message[offset] << 8) | message[offset + 1];
        private static bool TryReadName(byte[] message, ref int offset, out string name)
        {
            var labels = new List<string>();
            var position = offset;
            var hasJumped = false;
            name = null;
            for (var i = 0; i < _maximumLabels && position < message.Length; i++)
            {
                var length = message[position];
                if (length == 0)
                {
                    if (!hasJumped)
                        offset = position + 1;
                    name = string.Join(".", labels);
                    return true;
                }
                if ((length & _pointerMark) == _pointerMark)
                {
                    if (position + 1 >= message.Length)
                        return false;
                    if (!hasJumped)
                        offset = position + 2;
                    hasJumped = true;
                    position = ReadNumber(message, position) & 0x3FFF;
                    continue;
                }
                if (position + 1 + length > message.Length)
                    return false;
                labels.Add(Encoding.UTF8.GetString(message, position + 1, length));
                position += 1 + length;
            }
            return false;
        }

        /// <summary>Creates the question.</summary>
        /// <param name="address">The IPv4 address whose name is wanted.</param>
        /// <param name="id">The number that the answer of a DNS server repeats.</param>
        /// <returns>The message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="address"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="address"/> is not an IPv4 address.</exception>
        public static byte[] Create(IPAddress address, int id)
        {
            if (address == null)
                throw new ArgumentNullException(nameof(address));
            if (address.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException(null, nameof(address));
            var message = new List<byte> { (byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var label in address.ToString().Split('.').Reverse().Concat(_reverseZone.Split('.')))
            {
                message.Add((byte)label.Length);
                message.AddRange(Encoding.ASCII.GetBytes(label));
            }
            message.AddRange(new byte[] { 0, 0, _pointerType, 0, 1 });
            return message.ToArray();
        }
        /// <summary>Reads the name from an answer.</summary>
        /// <param name="message">The received message, which may be anything.</param>
        /// <param name="name">The first name in the answer, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the message holds a name; otherwise <see langword="false"/>.</returns>
        public static bool TryReadAnswer(byte[] message, out string name)
        {
            name = null;
            if (message == null || message.Length < _headerLength)
                return false;
            var offset = _headerLength;
            for (var i = ReadNumber(message, 4); i > 0; i--)
            {
                if (!TryReadName(message, ref offset, out _))
                    return false;
                offset += 4;
            }
            for (var i = ReadNumber(message, 6); i > 0; i--)
            {
                if (!TryReadName(message, ref offset, out _) || offset + _answerHeaderLength > message.Length)
                    return false;
                var type = ReadNumber(message, offset);
                var length = ReadNumber(message, offset + 8);
                offset += _answerHeaderLength;
                if (type == _pointerType)
                    return TryReadName(message, ref offset, out name) && name.Length > 0;
                offset += length;
            }
            return false;
        }
    }
}