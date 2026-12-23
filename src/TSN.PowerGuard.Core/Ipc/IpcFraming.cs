using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace TSN.PowerGuard.Ipc
{
    internal static class IpcFraming
    {
        private const int _headerLength = 4;

        private static readonly UTF8Encoding _encoding = new UTF8Encoding(false, true);
        private static readonly UTF8Encoding _tolerantEncoding = new UTF8Encoding(false, false);

        internal const int MaximumLength = 65536;



        private static async Task<int> FillAsync(Stream stream, byte[] buffer)
        {
            var total = 0;
            for (var read = -1; total < buffer.Length && read != 0; total += read)
                read = await stream.ReadAsync(buffer, total, buffer.Length - total).ConfigureAwait(false);
            return total;
        }

        internal static byte[] Encode(IpcMessage message)
        {
            var payload = _tolerantEncoding.GetBytes(message.ToString());
            if (payload.Length > MaximumLength)
                return null;
            var frame = new byte[_headerLength + payload.Length];
            BitConverter.GetBytes(payload.Length).CopyTo(frame, 0);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(frame, 0, _headerLength);
            payload.CopyTo(frame, _headerLength);
            return frame;
        }
        internal static async Task<IpcMessage> ReadAsync(Stream stream)
        {
            var header = new byte[_headerLength];
            var read = await FillAsync(stream, header).ConfigureAwait(false);
            if (read == 0)
                return null;
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(header);
            var length = BitConverter.ToInt32(header, 0);
            if (read < _headerLength || length <= 0 || length > MaximumLength)
                throw new InvalidDataException();
            var payload = new byte[length];
            if (await FillAsync(stream, payload).ConfigureAwait(false) < length)
                throw new InvalidDataException();
            try
            {
                return IpcMessage.TryParse(_encoding.GetString(payload), out var message) ? message : throw new InvalidDataException();
            }
            catch (DecoderFallbackException ex)
            {
                throw new InvalidDataException(ex.Message, ex);
            }
        }
    }
}