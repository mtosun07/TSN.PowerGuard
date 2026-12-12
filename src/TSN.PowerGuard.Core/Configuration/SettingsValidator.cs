using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Checks settings before they are saved.</summary>
    public static class SettingsValidator
    {
        /// <summary>The seconds a Wi-Fi scan takes before the connection points are tried. Used only to estimate how long a switch-over can last.</summary>
        internal const int ScanSeconds = 5;
        /// <summary>The seconds allowed for Windows to finish shutting down. Used only to check that the timings fit within the UPS runtime.</summary>
        internal const int ShutdownSeconds = 60;



        private static bool TryParseAddress(string address, out IPAddress parsed)
        {
            parsed = null;
            return !string.IsNullOrWhiteSpace(address) && IPAddress.TryParse(address, out parsed);
        }
        private static int GetSwitchOverSeconds(PowerGuardSettings settings)
        {
            var switchable = settings.Uplinks.Count(x => x.Enabled && x.Connection == ConnectionKind.Wifi);
            return switchable == 0 ? 0 : settings.FailoverSeconds + ScanSeconds + switchable * settings.ConnectTimeoutSeconds;
        }

        /// <summary>Determines whether a text is an IP address that can be pinged.</summary>
        /// <param name="address">The text to check.</param>
        /// <returns><see langword="true"/> if <paramref name="address"/> is an IPv4 or IPv6 address; otherwise <see langword="false"/>.</returns>
        public static bool IsValidAddress(string address) => TryParseAddress(address, out _);
        /// <summary>Returns the longest time, in seconds, that passes between the start of an outage and the start of the warning.</summary>
        /// <param name="settings">The settings.</param>
        /// <returns>The outage threshold, or the time needed to try every Wi-Fi connection point when that takes at least as long.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public static int GetDetectionSeconds(PowerGuardSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));
            return Math.Max(settings.OutageSeconds, GetSwitchOverSeconds(settings));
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
            for (var i = 0; i < settings.Uplinks.Count; i++)
            {
                var uplink = settings.Uplinks[i];
                if (!TryParseAddress(uplink.Address, out var address))
                    errors.Add(new LocalizedText("validation.uplinkAddress", i + 1, uplink.Name));
                else if (!addresses.Add(address))
                    errors.Add(new LocalizedText("validation.duplicateAddress", uplink.Address));
                if (uplink.Connection == ConnectionKind.Wifi && uplink.WifiProfile.Length == 0)
                    errors.Add(new LocalizedText("validation.uplinkProfile", i + 1, uplink.Name));
            }
            for (var i = 0; i < settings.Witnesses.Count; i++)
            {
                var witness = settings.Witnesses[i];
                if (!TryParseAddress(witness.Address, out var address))
                    errors.Add(new LocalizedText("validation.witnessAddress", i + 1, witness.Name));
                else if (!addresses.Add(address))
                    errors.Add(new LocalizedText("validation.duplicateAddress", witness.Address));
            }
            var enabledUplinks = settings.Uplinks.Count(x => x.Enabled);
            if (enabledUplinks == 0)
                errors.Add(new LocalizedText("validation.noUplink"));
            if (settings.ForceShutdownAtUpsLimit && settings.UpsLimitMarginSeconds >= settings.UpsRuntimeSeconds)
                errors.Add(new LocalizedText("validation.upsLimitMargin", settings.UpsLimitMarginSeconds, settings.UpsRuntimeSeconds));
            if (errors.Count > 0)
                return new SettingsValidation(errors, notes);
            if (enabledUplinks == 1)
                notes.Add(new LocalizedText("notice.singleUplink"));
            var switchOver = GetSwitchOverSeconds(settings);
            if (switchOver >= settings.OutageSeconds)
                notes.Add(new LocalizedText("save.failoverWarning", switchOver, settings.OutageSeconds));
            var total = Math.Max(settings.OutageSeconds, switchOver) + settings.WarningSeconds + ShutdownSeconds;
            if (total > settings.UpsRuntimeSeconds)
                notes.Add(new LocalizedText("save.upsWarning", total, settings.UpsRuntimeSeconds));
            return new SettingsValidation(errors, notes);
        }
    }
}