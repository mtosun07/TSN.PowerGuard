using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Net
{
    /// <summary>
    /// Sweeps a local network with short pings. A host that ignores pings is still found, because Windows resolves its
    /// hardware address before it sends the ping.
    /// </summary>
    public sealed class LanSweeper : ILanSweeper
    {
        private const int _parallelism = 64;
        private const int _timeoutMilliseconds = 500;

        private static readonly TimeSpan _limit = TimeSpan.FromSeconds(10);

        private int _running;



        private static async Task PingAsync(IPAddress address)
        {
            using (var ping = new Ping())
                try
                {
                    await ping.SendPingAsync(address, _timeoutMilliseconds).ConfigureAwait(false);
                }
                catch (PingException)
                {
                }
        }
        private static async Task SweepAsync(string adapterId)
        {
            var hosts = NetworkAdapters.GetSubnetHosts(adapterId);
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < hosts.Count && watch.Elapsed < _limit; i += _parallelism)
                await Task.WhenAll(hosts.Skip(i).Take(_parallelism).Select(PingAsync)).ConfigureAwait(false);
        }
        private async Task RunAsync(string adapterId)
        {
            try
            {
                await SweepAsync(adapterId).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref _running, 0);
            }
        }

        /// <inheritdoc/>
        public bool TryStart(string adapterId)
        {
            if (string.IsNullOrWhiteSpace(adapterId) || Interlocked.CompareExchange(ref _running, 1, 0) != 0)
                return false;
            Task.Run(() => RunAsync(adapterId));
            return true;
        }
        /// <summary>Sweeps a local network and waits until the sweep has finished.</summary>
        /// <param name="adapterId">The adapter whose local network is swept.</param>
        /// <returns>The task that completes when the sweep has finished.</returns>
        public static Task RunOnceAsync(string adapterId) => SweepAsync(adapterId);
    }
}