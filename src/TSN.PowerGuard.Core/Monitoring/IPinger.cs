using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Checks whether devices respond to a ping.
    /// </summary>
    public interface IPinger
    {
        /// <summary>Pings the given addresses.</summary>
        /// <param name="addresses">The IP addresses to ping.</param>
        /// <param name="timeoutMilliseconds">The time to wait for each reply, in milliseconds.</param>
        /// <param name="attempts">The number of pings sent to an address before it is considered not responding.</param>
        /// <returns>For each address, in the same order, <see langword="true"/> if it responded. An address that cannot be pinged is reported as not responding.</returns>
        IReadOnlyList<bool> Ping(IReadOnlyList<string> addresses, int timeoutMilliseconds, int attempts);
    }
}