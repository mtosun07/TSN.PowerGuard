using System;
using System.Collections.Generic;
using System.Linq;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// Lists every scalar setting in the order in which the settings are shown and written to the settings file.
    /// </summary>
    public static class SettingCatalog
    {
        private static readonly SettingDefinition[] _all =
        {
            new SettingDefinition(nameof(PowerGuardSettings.Language), SettingKind.Language, 0, 0, 0, false),
            Toggle(nameof(PowerGuardSettings.WizardCompleted), false),
            Toggle(nameof(PowerGuardSettings.PowerWatcherEnabled), true),
            Toggle(nameof(PowerGuardSettings.InternetWatcherEnabled), true),
            Toggle(nameof(PowerGuardSettings.InternetSwitchEnabled), false),
            Toggle(nameof(PowerGuardSettings.TestMode), false),
            Number(nameof(PowerGuardSettings.PollSeconds), 2, 300, 10),
            Number(nameof(PowerGuardSettings.PingTimeoutMs), 200, 5000, 1000),
            Number(nameof(PowerGuardSettings.CustomOutageSeconds), 10, 3600, 90),
            Number(nameof(PowerGuardSettings.CustomWarningSeconds), 10, 600, 60),
            Number(nameof(PowerGuardSettings.OutageSeconds), 10, 3600, 90),
            Number(nameof(PowerGuardSettings.WarningSeconds), 10, 600, 60),
            Toggle(nameof(PowerGuardSettings.ForceCloseApplications), true),
            Toggle(nameof(PowerGuardSettings.HibernateInsteadOfShutdown), false),
            Number(nameof(PowerGuardSettings.ManualReminderSeconds), 30, 3600, 120),
            Toggle(nameof(PowerGuardSettings.ForceShutdownAtUpsLimit), false),
            Number(nameof(PowerGuardSettings.UpsLimitMarginSeconds), 10, 600, 60),
            Toggle(nameof(PowerGuardSettings.WakeClosedAdapters), false),
            Toggle(nameof(PowerGuardSettings.RestoreWokenAdapters), true),
            Number(nameof(PowerGuardSettings.WakeCheckIntervalSeconds), 15, 3600, 60),
            Number(nameof(PowerGuardSettings.ConnectTimeoutSeconds), 5, 120, 20),
            Number(nameof(PowerGuardSettings.ArmAfterSeconds), 0, 3600, 120),
            Number(nameof(PowerGuardSettings.UpsRuntimeSeconds), 30, 7200, 300),
            Number(nameof(PowerGuardSettings.DefaultSuppressMinutes), 1, 10080, 60),
            Toggle(nameof(PowerGuardSettings.BeepEnabled), true),
            Number(nameof(PowerGuardSettings.BeepIntervalSeconds), 1, 60, 5),
            Number(nameof(PowerGuardSettings.LogMaxKB), 64, 10240, 1024),
            Number(nameof(PowerGuardSettings.UpdateCheck), (int)UpdateCheck.Off, (int)UpdateCheck.Weekly, (int)UpdateCheck.EveryStart)
        };
        private static readonly Dictionary<string, SettingDefinition> _byKey = _all.ToDictionary(x => x.Key, StringComparer.Ordinal);

        /// <summary>Gets every scalar setting, in display order.</summary>
        public static IReadOnlyList<SettingDefinition> All => _all;



        private static SettingDefinition Toggle(string key, bool defaultValue) => new SettingDefinition(key, SettingKind.Toggle, 0, 0, 0, defaultValue);
        private static SettingDefinition Number(string key, int minimum, int maximum, int defaultValue) => new SettingDefinition(key, SettingKind.Number, minimum, maximum, defaultValue, false);

        /// <summary>Finds a setting by its key.</summary>
        /// <param name="key">The key of the setting. Keys are compared ordinally.</param>
        /// <returns>The setting, or <see langword="null"/> when no setting has this key.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
        public static SettingDefinition Find(string key) => key == null ? throw new ArgumentNullException(nameof(key)) : _byKey.TryGetValue(key, out var definition) ? definition : null;
    }
}