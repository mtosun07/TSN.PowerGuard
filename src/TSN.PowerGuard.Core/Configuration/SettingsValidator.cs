using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Checks settings before they are saved.</summary>
    public static class SettingsValidator
    {
        /// <summary>The seconds a Wi-Fi scan takes when needed. Used only to estimate the length of a full check.</summary>
        internal const int ScanSeconds = 5;
        /// <summary>The seconds needed to wake closed adapters and wait for link/scan when enabled.</summary>
        internal const int WakeSeconds = 15;
        /// <summary>The seconds allowed for Windows to finish shutting down. Used only to check that the timings fit within the UPS runtime.</summary>
        internal const int ShutdownSeconds = 60;
        /// <summary>The bytes of a message to the application that remain for everything except the settings.</summary>
        private const int _messageReserve = 1024;
        private const int _firstMulticastByte = 224;



        /// <summary>Reads the address of another host. Windows also accepts short forms such as <c>192.168.1</c>, which it completes to <c>192.168.0.1</c>, so an IPv4 address must be written in full; an address that means this computer or many hosts says nothing about a device.</summary>
        private static bool TryParseAddress(string address, out IPAddress parsed)
        {
            parsed = null;
            var text = address?.Trim();
            if (string.IsNullOrEmpty(text) || !IPAddress.TryParse(text, out var value) || IPAddress.IsLoopback(value))
                return false;
            var isHost = value.AddressFamily == AddressFamily.InterNetwork ? string.Equals(value.ToString(), text, StringComparison.Ordinal) && value.GetAddressBytes()[0] > 0 && value.GetAddressBytes()[0] < _firstMulticastByte : !value.Equals(IPAddress.IPv6Any) && !value.IsIPv6Multicast && !value.IsIPv4MappedToIPv6;
            if (isHost)
                parsed = value;
            return isHost;
        }
        private static bool HasValidParent(PowerDevice device, Dictionary<string, PowerDevice> byId)
        {
            if (string.IsNullOrEmpty(device.ConnectedToDeviceId))
                return true;
            var seen = new HashSet<string>(StringComparer.Ordinal) { device.Id };
            var currentId = device.ConnectedToDeviceId;
            while (!string.IsNullOrEmpty(currentId))
            {
                if (!seen.Add(currentId) || !byId.TryGetValue(currentId, out var parent))
                    return false;
                currentId = parent.ConnectedToDeviceId;
            }
            return true;
        }
        private static bool IsIndependentEnabled(PowerDevice device, Dictionary<string, PowerDevice> byId)
        {
            var currentId = device.ConnectedToDeviceId;
            var seen = new HashSet<string>(StringComparer.Ordinal) { device.Id };
            while (!string.IsNullOrEmpty(currentId) && seen.Add(currentId) && byId.TryGetValue(currentId, out var parent))
            {
                if (parent.IsMonitored)
                    return false;
                currentId = parent.ConnectedToDeviceId;
            }
            return true;
        }
        private static int CountIndependentEnabledDevices(IReadOnlyList<PowerDevice> devices, Dictionary<string, PowerDevice> byId) => devices.Count(x => x.IsMonitored && IsIndependentEnabled(x, byId));

        /// <summary>Determines whether a text is the full IP address of a single other host.</summary>
        /// <param name="address">The text to check.</param>
        /// <returns><see langword="true"/> if <paramref name="address"/> is an IPv4 address with four parts or an IPv6 address, and does not stand for this computer or for several hosts; otherwise <see langword="false"/>.</returns>
        public static bool IsValidAddress(string address) => TryParseAddress(address, out _);
        /// <summary>Normalizes a 6-byte BSSID MAC address into uppercase colon-separated form.</summary>
        /// <param name="bssid">The BSSID text.</param>
        /// <returns>The normalized BSSID, or <see langword="null"/> if the input is not a valid 6-byte MAC address.</returns>
        public static string NormalizeBssid(string bssid)
        {
            if (string.IsNullOrWhiteSpace(bssid))
                return null;
            var hex = bssid.Trim().Replace(":", string.Empty).Replace("-", string.Empty);
            if (hex.Length != 12)
                return null;
            for (var i = 0; i < hex.Length; i++)
                if (!((hex[i] >= '0' && hex[i] <= '9') || (hex[i] >= 'a' && hex[i] <= 'f') || (hex[i] >= 'A' && hex[i] <= 'F')))
                    return null;
            var upper = hex.ToUpperInvariant();
            return string.Join(":", Enumerable.Range(0, 6).Select(x => upper.Substring(x * 2, 2)));
        }
        /// <summary>Determines whether a text is a valid 6-byte BSSID MAC address.</summary>
        /// <param name="bssid">The text to check.</param>
        /// <returns><see langword="true"/> if valid; otherwise <see langword="false"/>.</returns>
        public static bool IsValidBssid(string bssid) => NormalizeBssid(bssid) != null;
        /// <summary>Returns the estimated duration, in seconds, of one full power check cycle.</summary>
        /// <param name="settings">The settings.</param>
        /// <returns>The estimated seconds needed for one full check.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public static int GetFullCheckSeconds(PowerGuardSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            var pingSeconds = Math.Max(2, (int)Math.Ceiling(2D * settings.PingTimeoutMs / 1000D));
            var wifiSeconds = settings.Devices.Any(x => x.Enabled && x.HasWifi) ? ScanSeconds : 0;
            var wakeSeconds = settings.WakeClosedAdapters ? WakeSeconds : 0;
            return Math.Max(settings.PollSeconds, pingSeconds + wifiSeconds + wakeSeconds);
        }
        /// <summary>Checks settings.</summary>
        /// <param name="settings">The settings to check.</param>
        /// <returns>The problems that prevent saving and the remarks that do not.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public static SettingsValidation Validate(PowerGuardSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            var errors = new List<LocalizedText>();
            var notes = new List<LocalizedText>();
            var addresses = new HashSet<IPAddress>();
            var byId = new Dictionary<string, PowerDevice>(StringComparer.Ordinal);
            foreach (var device in settings.Devices)
                if (!byId.ContainsKey(device.Id))
                    byId.Add(device.Id, device);
            for (var i = 0; i < settings.Devices.Count; i++)
            {
                var device = settings.Devices[i];
                if (device.Enabled && !device.CheckPing && !device.CheckWifi && !device.CheckDirectCable)
                    errors.Add(new LocalizedText("validation.deviceNoMethod", i + 1, device.Name));
                if (device.CheckPing)
                {
                    if (!TryParseAddress(device.Address, out var address))
                        errors.Add(new LocalizedText("validation.deviceAddress", i + 1, device.Name));
                    else if (!addresses.Add(address))
                        errors.Add(new LocalizedText("validation.duplicateAddress", device.Address));
                }
                if (device.CheckWifi)
                {
                    if (device.WifiNetworks.Count == 0)
                        errors.Add(new LocalizedText("validation.deviceWifiSsid", i + 1, device.Name));
                    if (device.WifiNetworks.Any(x => x.Bssid.Length > 0 && !IsValidBssid(x.Bssid)))
                        errors.Add(new LocalizedText("validation.deviceWifiBssid", i + 1, device.Name));
                }
                if (device.CheckDirectCable && string.IsNullOrWhiteSpace(device.DirectCableAdapterId))
                    errors.Add(new LocalizedText("validation.deviceCableAdapter", i + 1, device.Name));
                if (!HasValidParent(device, byId))
                    errors.Add(new LocalizedText("validation.deviceParent", i + 1, device.Name));
            }
            var monitoredDevices = settings.Devices.Count(x => x.IsMonitored);
            if (settings.PowerWatcherEnabled && monitoredDevices == 0)
                errors.Add(new LocalizedText("validation.noDevice"));
            for (var i = 0; i < settings.Networks.Count; i++)
            {
                var network = settings.Networks[i];
                if (network.Kind == NetworkTargetKind.Wifi && string.IsNullOrWhiteSpace(network.WifiProfile))
                    errors.Add(new LocalizedText("validation.networkProfile", i + 1, network.Name));
                else if (network.Kind == NetworkTargetKind.Ethernet && string.IsNullOrWhiteSpace(network.AdapterId))
                    errors.Add(new LocalizedText("validation.networkAdapter", i + 1, network.Name));
            }
            var validProbeCount = 0;
            foreach (var probe in settings.InternetProbeAddresses)
                if (!TryParseAddress(probe, out _))
                    errors.Add(new LocalizedText("validation.probeAddress", probe));
                else
                    validProbeCount++;
            if (settings.InternetWatcherEnabled && validProbeCount == 0)
                errors.Add(new LocalizedText("validation.noProbeAddress"));
            if (settings.ForceShutdownAtUpsLimit && settings.UpsLimitMarginSeconds >= settings.UpsRuntimeSeconds)
                errors.Add(new LocalizedText("validation.upsLimitMargin", settings.UpsLimitMarginSeconds, settings.UpsRuntimeSeconds));
            if (Encoding.UTF8.GetByteCount(settings.ToJson().ToString()) > IpcFraming.MaximumLength - _messageReserve)
                errors.Add(new LocalizedText("validation.tooLarge"));
            if (errors.Count > 0)
                return new SettingsValidation(errors, notes);
            if (settings.PowerWatcherEnabled && CountIndependentEnabledDevices(settings.Devices, byId) == 1)
                notes.Add(new LocalizedText("notice.singleDevice"));
            var fullCheck = GetFullCheckSeconds(settings);
            if (settings.PowerWatcherEnabled && settings.OutageSeconds < fullCheck)
                notes.Add(new LocalizedText("save.fullCheckNotice", fullCheck, settings.OutageSeconds));
            var total = (settings.PowerWatcherEnabled ? Math.Max(settings.OutageSeconds, fullCheck) : settings.OutageSeconds) + settings.WarningSeconds + ShutdownSeconds;
            if (settings.PowerWatcherEnabled && total > settings.UpsRuntimeSeconds)
                notes.Add(new LocalizedText("save.upsWarning", total, settings.UpsRuntimeSeconds));
            return new SettingsValidation(errors, notes);
        }
    }
}