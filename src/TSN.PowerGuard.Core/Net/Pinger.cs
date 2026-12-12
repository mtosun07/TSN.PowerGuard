using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Pings devices with ICMP echo requests. The addresses are pinged at the same time, so a check takes as long as
    /// its slowest device, not as long as all of them together.
    /// </summary>
    public sealed class Pinger : IPinger
    {
        private static async Task<bool> PingAsync(string address, int timeoutMilliseconds, int attempts)
        {
            if (!IPAddress.TryParse(address, out var target))
                return false;
            using (var ping = new Ping())
                for (var i = 0; i < attempts; i++)
                    try
                    {
                        if ((await ping.SendPingAsync(target, timeoutMilliseconds).ConfigureAwait(false)).Status == IPStatus.Success)
                            return true;
                    }
                    catch (PingException)
                    {
                    }
            return false;
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="addresses"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeoutMilliseconds"/> is negative.</exception>
        public IReadOnlyList<bool> Ping(IReadOnlyList<string> addresses, int timeoutMilliseconds, int attempts)
        {
            if (addresses == null)
                throw new ArgumentNullException(nameof(addresses));
            if (timeoutMilliseconds < 0)
                throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));
            return Task.WhenAll(addresses.Select(x => PingAsync(x, timeoutMilliseconds, attempts))).GetAwaiter().GetResult();
        }
    }
}