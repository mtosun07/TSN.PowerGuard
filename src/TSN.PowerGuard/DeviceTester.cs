using System;
using System.Linq;
using System.Threading.Tasks;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard
{
    /// <summary>
    /// Checks once, at the request of the user, whether a device gives a sign of life.
    /// </summary>
    internal static class DeviceTester
    {
        private const int _attempts = 2;

        private static readonly TimeSpan _scanWait = TimeSpan.FromSeconds(3);



        /// <summary>Tries the detection methods of a device.</summary>
        /// <param name="device">The device.</param>
        /// <param name="address">The address at which the device is expected now.</param>
        /// <param name="timeoutMilliseconds">The longest wait for one network reply.</param>
        /// <returns>What responded, or <see langword="null"/>.</returns>
        public static async Task<string> TestAsync(PowerDevice device, string address, int timeoutMilliseconds)
        {
            if (device.HasDirectCable)
            {
                var adapter = new NetworkAdapters().GetPhysicalAdapters().FirstOrDefault(x => string.Equals(x.AdapterId, device.DirectCableAdapterId, StringComparison.OrdinalIgnoreCase));
                if (adapter != null && adapter.IsEnabled && adapter.IsMediaConnected)
                    return adapter.Name;
            }
            if (device.HasPing && SettingsValidator.IsValidAddress(address) && new Pinger().Ping(new[] { address }, timeoutMilliseconds, _attempts)[0])
                return address;
            if (!device.HasWifi)
                return null;
            var wlan = new WlanClient();
            var connected = wlan.GetAdapters().FirstOrDefault(x => x.IsConnected && device.Broadcasts(x.ConnectedSsid, x.ConnectedBssid));
            if (connected != null)
                return connected.ConnectedSsid;
            var started = DateTime.UtcNow;
            if (wlan.StartScan() != WifiScanOutcome.Started)
                return null;
            await Task.Delay(_scanWait).ConfigureAwait(false);
            return wlan.GetVisibleNetworks().Entries.FirstOrDefault(x => x.LastSeenUtc >= started.AddSeconds(-1D) && device.Broadcasts(x.Ssid, x.Bssid))?.Ssid;
        }
    }
}