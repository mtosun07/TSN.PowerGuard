using System;
using System.Collections.Generic;
using System.Linq;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>
    /// The settings of TSN PowerGuard, as stored in <c>config.json</c>.
    /// </summary>
    /// <remarks>
    /// Every number is kept within the range that <see cref="SettingCatalog"/> defines for it: a value outside the
    /// range is replaced by the nearest end of the range when it is assigned or read from a file. Version 1.0 settings
    /// files are migrated without data loss when loaded.
    /// </remarks>
    public sealed class PowerGuardSettings
    {
        /// <summary>Initializes settings that hold the default values and no devices or networks.</summary>
        public PowerGuardSettings()
        {
            _numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            _toggles = new Dictionary<string, bool>(StringComparer.Ordinal);
            _devices = Array.Empty<PowerDevice>();
            _networks = Array.Empty<MonitoredNetwork>();
            _homeWifiNames = Array.Empty<string>();
            _otherWifiNames = Array.Empty<string>();
            _internetProbeAddresses = _defaultProbeAddresses;
            ResetToDefaults();
        }



        private const string _schemaVersionKey = "SchemaVersion";
        private const string _timingPresetKey = "TimingPreset";
        private const string _devicesKey = "Devices";
        private const string _networksKey = "Networks";
        private const string _homeWifiNamesKey = "HomeWifiNames";
        private const string _otherWifiNamesKey = "OtherWifiNames";
        private const string _probeAddressesKey = "InternetProbeAddresses";
        private const string _legacyEnabledKey = "Enabled";
        private const string _legacyUplinksKey = "Uplinks";
        private const string _legacyWitnessesKey = "Witnesses";
        private const string _legacyGatewayKey = "Gateway";
        private const string _legacyGatewayName = "Modem";
        private const string _legacyNameKey = "Name";
        private const string _legacyAddressKey = "Address";
        private const string _legacyWifiProfileKey = "WifiProfile";
        private const string _legacyDevicePrefix = "legacy-dev-";
        private const string _legacyNetPrefix = "legacy-net-";

        private static readonly string[] _defaultProbeAddresses = { "1.1.1.1", "8.8.8.8", "9.9.9.9" };

        private readonly Dictionary<string, int> _numbers;
        private readonly Dictionary<string, bool> _toggles;
        private string _language;
        private TimingPreset _timingPreset;
        private PowerDevice[] _devices;
        private MonitoredNetwork[] _networks;
        private string[] _homeWifiNames;
        private string[] _otherWifiNames;
        private string[] _internetProbeAddresses;

        /// <summary>The current settings schema version.</summary>
        public const int CurrentSchemaVersion = 2;
        /// <summary>The language code that selects the language automatically from the system language.</summary>
        public const string AutomaticLanguage = "auto";

        /// <summary>Gets the default external IP addresses used to check internet connectivity.</summary>
        public static IReadOnlyList<string> DefaultInternetProbeAddresses => _defaultProbeAddresses;
        /// <summary>Gets or sets the language code of the interface and the event log, or <see cref="AutomaticLanguage"/>. <see langword="null"/> and white space are stored as <see cref="AutomaticLanguage"/>.</summary>
        public string Language
        {
            get => _language;
            set => _language = string.IsNullOrWhiteSpace(value) ? AutomaticLanguage : value.Trim();
        }
        /// <summary>Gets or sets a value indicating whether the first-run setup wizard has been completed.</summary>
        public bool WizardCompleted
        {
            get => _toggles[nameof(WizardCompleted)];
            set => _toggles[nameof(WizardCompleted)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the power watcher is turned on.</summary>
        public bool PowerWatcherEnabled
        {
            get => _toggles[nameof(PowerWatcherEnabled)];
            set => _toggles[nameof(PowerWatcherEnabled)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the internet watcher is turned on.</summary>
        public bool InternetWatcherEnabled
        {
            get => _toggles[nameof(InternetWatcherEnabled)];
            set => _toggles[nameof(InternetWatcherEnabled)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the internet watcher switches to the next available network when internet connectivity is lost.</summary>
        public bool InternetSwitchEnabled
        {
            get => _toggles[nameof(InternetSwitchEnabled)];
            set => _toggles[nameof(InternetSwitchEnabled)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the whole flow runs without shutting the computer down.</summary>
        public bool TestMode
        {
            get => _toggles[nameof(TestMode)];
            set => _toggles[nameof(TestMode)] = value;
        }
        /// <summary>Gets or sets the number of seconds between two checks of the devices.</summary>
        public int PollSeconds
        {
            get => _numbers[nameof(PollSeconds)];
            set => SetNumber(nameof(PollSeconds), value);
        }
        /// <summary>Gets or sets the longest wait for a single ping reply, in milliseconds.</summary>
        public int PingTimeoutMs
        {
            get => _numbers[nameof(PingTimeoutMs)];
            set => SetNumber(nameof(PingTimeoutMs), value);
        }
        /// <summary>Gets or sets the active timing preset. Selecting a built-in preset updates <see cref="OutageSeconds"/> and <see cref="WarningSeconds"/>; selecting <see cref="TimingPreset.Custom"/> restores <see cref="CustomOutageSeconds"/> and <see cref="CustomWarningSeconds"/>.</summary>
        public TimingPreset TimingPreset
        {
            get => _timingPreset;
            set => ApplyTimingPreset(value);
        }
        /// <summary>Gets or sets the number of seconds without any response after which the warning starts. Changing this from the active preset switches <see cref="TimingPreset"/> to <see cref="TimingPreset.Custom"/> and stores the custom value.</summary>
        public int OutageSeconds
        {
            get => _numbers[nameof(OutageSeconds)];
            set => SetNumber(nameof(OutageSeconds), value);
        }
        /// <summary>Gets or sets the number of seconds between the warning and the shutdown. Changing this from the active preset switches <see cref="TimingPreset"/> to <see cref="TimingPreset.Custom"/> and stores the custom value.</summary>
        public int WarningSeconds
        {
            get => _numbers[nameof(WarningSeconds)];
            set => SetNumber(nameof(WarningSeconds), value);
        }
        /// <summary>Gets or sets the saved custom outage threshold, in seconds.</summary>
        public int CustomOutageSeconds
        {
            get => _numbers[nameof(CustomOutageSeconds)];
            set => SetNumber(nameof(CustomOutageSeconds), value);
        }
        /// <summary>Gets or sets the saved custom warning duration, in seconds.</summary>
        public int CustomWarningSeconds
        {
            get => _numbers[nameof(CustomWarningSeconds)];
            set => SetNumber(nameof(CustomWarningSeconds), value);
        }
        /// <summary>Gets or sets a value indicating whether programs that block the shutdown are closed by force.</summary>
        public bool ForceCloseApplications
        {
            get => _toggles[nameof(ForceCloseApplications)];
            set => _toggles[nameof(ForceCloseApplications)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the computer is hibernated instead of shut down, so that open programs and unsaved documents are kept. When hibernation is not available or fails, the computer is shut down.</summary>
        public bool HibernateInsteadOfShutdown
        {
            get => _toggles[nameof(HibernateInsteadOfShutdown)];
            set => _toggles[nameof(HibernateInsteadOfShutdown)] = value;
        }
        /// <summary>Gets or sets the number of seconds after which the full warning returns, with its countdown, while the outage continues after the user chose to shut the computer down personally: counted from that choice, or from closing the small warning window.</summary>
        public int ManualReminderSeconds
        {
            get => _numbers[nameof(ManualReminderSeconds)];
            set => SetNumber(nameof(ManualReminderSeconds), value);
        }
        /// <summary>Gets or sets a value indicating whether the computer is shut down near the end of the UPS runtime even though the user chose to shut it down personally.</summary>
        public bool ForceShutdownAtUpsLimit
        {
            get => _toggles[nameof(ForceShutdownAtUpsLimit)];
            set => _toggles[nameof(ForceShutdownAtUpsLimit)] = value;
        }
        /// <summary>Gets or sets how many seconds before the end of the UPS runtime the shutdown at the UPS limit takes place.</summary>
        public int UpsLimitMarginSeconds
        {
            get => _numbers[nameof(UpsLimitMarginSeconds)];
            set => SetNumber(nameof(UpsLimitMarginSeconds), value);
        }
        /// <summary>Gets or sets a value indicating whether the watcher temporarily turns on a closed Wi-Fi radio or disabled physical adapter when no power signal is detected.</summary>
        public bool WakeClosedAdapters
        {
            get => _toggles[nameof(WakeClosedAdapters)];
            set => _toggles[nameof(WakeClosedAdapters)] = value;
        }
        /// <summary>Gets or sets a value indicating whether temporarily enabled adapters or Wi-Fi radios are returned to their previous off state after the check.</summary>
        public bool RestoreWokenAdapters
        {
            get => _toggles[nameof(RestoreWokenAdapters)];
            set => _toggles[nameof(RestoreWokenAdapters)] = value;
        }
        /// <summary>Gets or sets how often closed adapters or Wi-Fi radios are woken up to check for mains power when no signal is available, in seconds.</summary>
        public int WakeCheckIntervalSeconds
        {
            get => _numbers[nameof(WakeCheckIntervalSeconds)];
            set => SetNumber(nameof(WakeCheckIntervalSeconds), value);
        }
        /// <summary>Gets or sets the longest wait, in seconds, for a network connection attempt during internet failover.</summary>
        public int ConnectTimeoutSeconds
        {
            get => _numbers[nameof(ConnectTimeoutSeconds)];
            set => SetNumber(nameof(ConnectTimeoutSeconds), value);
        }
        /// <summary>Gets or sets the longest wait, in seconds, after startup or after the local network is turned on again before protection becomes active.</summary>
        public int ArmAfterSeconds
        {
            get => _numbers[nameof(ArmAfterSeconds)];
            set => SetNumber(nameof(ArmAfterSeconds), value);
        }
        /// <summary>Gets or sets the number of seconds the UPS keeps the computer running.</summary>
        public int UpsRuntimeSeconds
        {
            get => _numbers[nameof(UpsRuntimeSeconds)];
            set => SetNumber(nameof(UpsRuntimeSeconds), value);
        }
        /// <summary>Gets or sets the suggested length of a false-alarm pause, in minutes.</summary>
        public int DefaultSuppressMinutes
        {
            get => _numbers[nameof(DefaultSuppressMinutes)];
            set => SetNumber(nameof(DefaultSuppressMinutes), value);
        }
        /// <summary>Gets or sets a value indicating whether the warning beeps.</summary>
        public bool BeepEnabled
        {
            get => _toggles[nameof(BeepEnabled)];
            set => _toggles[nameof(BeepEnabled)] = value;
        }
        /// <summary>Gets or sets the number of seconds between two beeps.</summary>
        public int BeepIntervalSeconds
        {
            get => _numbers[nameof(BeepIntervalSeconds)];
            set => SetNumber(nameof(BeepIntervalSeconds), value);
        }
        /// <summary>Gets or sets when the application looks for a new version on its own. Values outside <see cref="Configuration.UpdateCheck"/> are limited to its range.</summary>
        public UpdateCheck UpdateCheck
        {
            get => (UpdateCheck)_numbers[nameof(UpdateCheck)];
            set => SetNumber(nameof(UpdateCheck), (int)value);
        }
        /// <summary>Gets or sets the size, in kilobytes, above which the event log is rotated.</summary>
        public int LogMaxKB
        {
            get => _numbers[nameof(LogMaxKB)];
            set => SetNumber(nameof(LogMaxKB), value);
        }
        /// <summary>Gets or sets the watched devices for the power watcher. <see langword="null"/> is stored as an empty list and <see langword="null"/> elements are dropped.</summary>
        public IReadOnlyList<PowerDevice> Devices
        {
            get => _devices;
            set => _devices = value == null ? Array.Empty<PowerDevice>() : value.Where(x => x != null).ToArray();
        }
        /// <summary>Gets or sets the networks in priority order for the internet watcher. <see langword="null"/> is stored as an empty list and <see langword="null"/> elements are dropped.</summary>
        public IReadOnlyList<MonitoredNetwork> Networks
        {
            get => _networks;
            set => _networks = value == null ? Array.Empty<MonitoredNetwork>() : value.Where(x => x != null).ToArray();
        }
        /// <summary>Gets or sets the names of Wi-Fi networks the user confirmed as reaching the home network although no watched device broadcasts them.</summary>
        public IReadOnlyList<string> HomeWifiNames
        {
            get => _homeWifiNames;
            set => _homeWifiNames = CleanNames(value);
        }
        /// <summary>Gets or sets the names of Wi-Fi networks the user declared as not belonging to the home network, such as a phone sharing its connection.</summary>
        public IReadOnlyList<string> OtherWifiNames
        {
            get => _otherWifiNames;
            set => _otherWifiNames = CleanNames(value);
        }
        /// <summary>Gets or sets the external IP addresses used to check internet connectivity. <see langword="null"/> or empty falls back to <see cref="DefaultInternetProbeAddresses"/>.</summary>
        public IReadOnlyList<string> InternetProbeAddresses
        {
            get => _internetProbeAddresses;
            set
            {
                var cleaned = value == null ? Array.Empty<string>() : value.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
                _internetProbeAddresses = cleaned.Length > 0 ? cleaned : _defaultProbeAddresses;
            }
        }



        private void ApplyTimingPreset(TimingPreset preset)
        {
            if (preset.TryGetTimings(out var outage, out var warning))
            {
                _timingPreset = preset;
                _numbers[nameof(OutageSeconds)] = SettingCatalog.Find(nameof(OutageSeconds)).Clamp(outage);
                _numbers[nameof(WarningSeconds)] = SettingCatalog.Find(nameof(WarningSeconds)).Clamp(warning);
                return;
            }
            _timingPreset = TimingPreset.Custom;
            _numbers[nameof(OutageSeconds)] = _numbers[nameof(CustomOutageSeconds)];
            _numbers[nameof(WarningSeconds)] = _numbers[nameof(CustomWarningSeconds)];
        }
        private void SetNumber(string key, int value)
        {
            _numbers[key] = SettingCatalog.Find(key).Clamp(value);
            if (!string.Equals(key, nameof(OutageSeconds), StringComparison.Ordinal) && !string.Equals(key, nameof(WarningSeconds), StringComparison.Ordinal))
                return;
            if (_timingPreset.TryGetTimings(out var presetOutage, out var presetWarning) && _numbers[nameof(OutageSeconds)] == presetOutage && _numbers[nameof(WarningSeconds)] == presetWarning)
                return;
            _timingPreset = TimingPreset.Custom;
            _numbers[nameof(CustomOutageSeconds)] = _numbers[nameof(OutageSeconds)];
            _numbers[nameof(CustomWarningSeconds)] = _numbers[nameof(WarningSeconds)];
        }
        private static string[] CleanNames(IReadOnlyList<string> names) => names == null ? Array.Empty<string>() : names.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        private static string[] ReadNames(JsonValue json) => json == null || !json.IsArray ? Array.Empty<string>() : json.Items.Select(x => x.ToText()).ToArray();
        private static SettingDefinition Require(SettingDefinition definition, SettingKind kind) => definition == null ? throw new ArgumentNullException(nameof(definition)) : definition.Kind != kind || !ReferenceEquals(SettingCatalog.Find(definition.Key), definition) ? throw new ArgumentException("The setting does not hold a value of this kind.", nameof(definition)) : definition;
        private static IEnumerable<JsonValue> ReadObjects(JsonValue json) => json == null ? Enumerable.Empty<JsonValue>() : json.IsObject ? new[] { json } : json.Items.Where(x => x.IsObject);
        private static void ReadScalar(PowerGuardSettings settings, SettingDefinition definition, JsonValue value)
        {
            if (value == null)
                return;
            if (definition.Kind == SettingKind.Number && value.TryGetInt32(out var number))
                settings._numbers[definition.Key] = definition.Clamp(number);
            else if (definition.Kind == SettingKind.Toggle && value.TryGetBoolean(out var toggle))
                settings._toggles[definition.Key] = toggle;
            else if (definition.Kind == SettingKind.Language)
                settings.Language = value.ToText();
        }
        private static void MigrateLegacyDevices(PowerGuardSettings settings, JsonValue json)
        {
            var devices = new List<PowerDevice>();
            var networks = new List<MonitoredNetwork>();
            var uplinks = ReadObjects(json[_legacyUplinksKey]).ToArray();
            if (uplinks.Length == 0)
            {
                var gateway = json[_legacyGatewayKey]?.ToText();
                if (!string.IsNullOrWhiteSpace(gateway))
                    devices.Add(new PowerDevice(_legacyDevicePrefix + "1", _legacyGatewayName, true, true, gateway.Trim(), string.Empty, false, string.Empty, string.Empty, false, string.Empty));
            }
            else
            {
                for (var i = 0; i < uplinks.Length; i++)
                {
                    var item = uplinks[i];
                    var name = item[_legacyNameKey]?.ToText() ?? string.Empty;
                    var address = (item[_legacyAddressKey]?.ToText() ?? string.Empty).Trim();
                    var profile = (item[_legacyWifiProfileKey]?.ToText() ?? string.Empty).Trim();
                    var enabled = item[_legacyEnabledKey] != null && item[_legacyEnabledKey].TryGetBoolean(out var flag) && flag;
                    devices.Add(new PowerDevice(_legacyDevicePrefix + (devices.Count + 1), name, enabled, address.Length > 0, address, string.Empty, profile.Length > 0, profile, string.Empty, false, string.Empty));
                    if (profile.Length > 0)
                        networks.Add(new MonitoredNetwork(_legacyNetPrefix + (networks.Count + 1), name.Length > 0 ? name : profile, NetworkTargetKind.Wifi, profile, string.Empty, enabled));
                }
            }
            foreach (var item in ReadObjects(json[_legacyWitnessesKey]))
            {
                var name = item[_legacyNameKey]?.ToText() ?? string.Empty;
                var address = (item[_legacyAddressKey]?.ToText() ?? string.Empty).Trim();
                var enabled = item[_legacyEnabledKey] != null && item[_legacyEnabledKey].TryGetBoolean(out var flag) && flag;
                devices.Add(new PowerDevice(_legacyDevicePrefix + (devices.Count + 1), name, enabled, address.Length > 0, address, string.Empty, false, string.Empty, string.Empty, false, string.Empty));
            }
            settings._devices = devices.ToArray();
            settings._networks = networks.ToArray();
            if (devices.Count > 0)
                settings.WizardCompleted = true;
            if (json[nameof(PowerWatcherEnabled)] == null && json[_legacyEnabledKey] != null && json[_legacyEnabledKey].TryGetBoolean(out var legacyEnabled))
                settings.PowerWatcherEnabled = legacyEnabled;
            settings._timingPreset = TimingPresetExtensions.FromTimings(settings.OutageSeconds, settings.WarningSeconds);
            if (settings._timingPreset == TimingPreset.Custom)
            {
                settings._numbers[nameof(CustomOutageSeconds)] = settings.OutageSeconds;
                settings._numbers[nameof(CustomWarningSeconds)] = settings.WarningSeconds;
            }
        }

        /// <summary>Returns the devices that are actively monitored by the power watcher.</summary>
        /// <returns>The devices that are turned on and have at least one valid detection method.</returns>
        public IReadOnlyList<PowerDevice> GetMonitoredDevices() => _devices.Where(x => x.IsMonitored).ToArray();
        /// <summary>Returns the networks that are enabled for the internet watcher, in priority order.</summary>
        /// <returns>The enabled networks that have a valid target.</returns>
        public IReadOnlyList<MonitoredNetwork> GetMonitoredNetworks() => _networks.Where(x => x.IsMonitored).ToArray();
        /// <summary>Gets the value of a number setting.</summary>
        /// <param name="definition">A setting from <see cref="SettingCatalog"/> whose kind is <see cref="SettingKind.Number"/>.</param>
        /// <returns>The value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="definition"/> is not a number setting.</exception>
        public int GetNumber(SettingDefinition definition) => _numbers[Require(definition, SettingKind.Number).Key];
        /// <summary>Sets the value of a number setting, limited to its range.</summary>
        /// <param name="definition">A setting from <see cref="SettingCatalog"/> whose kind is <see cref="SettingKind.Number"/>.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="definition"/> is not a number setting.</exception>
        public void SetNumber(SettingDefinition definition, int value) => SetNumber(Require(definition, SettingKind.Number).Key, value);
        /// <summary>Gets the value of a toggle setting.</summary>
        /// <param name="definition">A setting from <see cref="SettingCatalog"/> whose kind is <see cref="SettingKind.Toggle"/>.</param>
        /// <returns>The value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="definition"/> is not a toggle setting.</exception>
        public bool GetToggle(SettingDefinition definition) => _toggles[Require(definition, SettingKind.Toggle).Key];
        /// <summary>Sets the value of a toggle setting.</summary>
        /// <param name="definition">A setting from <see cref="SettingCatalog"/> whose kind is <see cref="SettingKind.Toggle"/>.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="definition"/> is not a toggle setting.</exception>
        public void SetToggle(SettingDefinition definition, bool value) => _toggles[Require(definition, SettingKind.Toggle).Key] = value;
        /// <summary>Restores the default value of every scalar setting, the timing preset and the probe addresses. The device and network lists are kept.</summary>
        public void ResetToDefaults()
        {
            _language = AutomaticLanguage;
            _timingPreset = TimingPreset.Balanced;
            _internetProbeAddresses = _defaultProbeAddresses;
            foreach (var definition in SettingCatalog.All)
                if (definition.Kind == SettingKind.Number)
                    _numbers[definition.Key] = definition.DefaultNumber;
                else if (definition.Kind == SettingKind.Toggle)
                    _toggles[definition.Key] = definition.DefaultToggle;
        }
        /// <summary>Converts the settings to the JSON object that is stored in the settings file.</summary>
        /// <returns>The JSON object.</returns>
        public JsonValue ToJson()
        {
            var members = new List<KeyValuePair<string, JsonValue>>
            {
                new KeyValuePair<string, JsonValue>(_schemaVersionKey, JsonValue.FromNumber(CurrentSchemaVersion)),
                new KeyValuePair<string, JsonValue>(_timingPresetKey, JsonValue.FromString(_timingPreset.ToCode()))
            };
            foreach (var definition in SettingCatalog.All)
                members.Add(new KeyValuePair<string, JsonValue>(definition.Key, definition.Kind == SettingKind.Number ? JsonValue.FromNumber(_numbers[definition.Key]) : definition.Kind == SettingKind.Toggle ? JsonValue.FromBoolean(_toggles[definition.Key]) : JsonValue.FromString(_language)));
            members.Add(new KeyValuePair<string, JsonValue>(_probeAddressesKey, JsonValue.FromArray(_internetProbeAddresses.Select(JsonValue.FromString))));
            members.Add(new KeyValuePair<string, JsonValue>(_devicesKey, JsonValue.FromArray(_devices.Select(x => x.ToJson()))));
            members.Add(new KeyValuePair<string, JsonValue>(_networksKey, JsonValue.FromArray(_networks.Select(x => x.ToJson()))));
            members.Add(new KeyValuePair<string, JsonValue>(_homeWifiNamesKey, JsonValue.FromArray(_homeWifiNames.Select(JsonValue.FromString))));
            members.Add(new KeyValuePair<string, JsonValue>(_otherWifiNamesKey, JsonValue.FromArray(_otherWifiNames.Select(JsonValue.FromString))));
            return JsonValue.FromObject(members);
        }

        /// <summary>Determines whether a parsed settings JSON object uses the version 1.0 format.</summary>
        /// <param name="json">The JSON object.</param>
        /// <returns><see langword="true"/> if the object has no schema version or a schema version below 2; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
        public static bool IsLegacyJson(JsonValue json)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));
            return json[_schemaVersionKey] == null || !json[_schemaVersionKey].TryGetInt32(out var version) || version < CurrentSchemaVersion;
        }
        /// <summary>Reads settings from a JSON object, migrating version 1.0 settings without data loss.</summary>
        /// <param name="json">The JSON object of a settings file.</param>
        /// <returns>The settings. A setting that is missing, or whose value cannot be converted, keeps its default value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
        /// <exception cref="FormatException"><paramref name="json"/> is not a JSON object.</exception>
        public static PowerGuardSettings FromJson(JsonValue json)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));
            if (!json.IsObject)
                throw new FormatException("The settings are not a JSON object.");
            var settings = new PowerGuardSettings();
            foreach (var definition in SettingCatalog.All)
                ReadScalar(settings, definition, json[definition.Key]);
            if (json[_probeAddressesKey] != null && json[_probeAddressesKey].IsArray)
                settings.InternetProbeAddresses = json[_probeAddressesKey].Items.Select(x => x.ToText()).ToArray();
            if (IsLegacyJson(json) && json[_devicesKey] == null)
            {
                MigrateLegacyDevices(settings, json);
                return settings;
            }
            settings._devices = ReadObjects(json[_devicesKey]).Select(PowerDevice.FromJson).ToArray();
            settings._networks = ReadObjects(json[_networksKey]).Select(MonitoredNetwork.FromJson).ToArray();
            settings.HomeWifiNames = ReadNames(json[_homeWifiNamesKey]);
            settings.OtherWifiNames = ReadNames(json[_otherWifiNamesKey]);
            var parsedPreset = TimingPresetExtensions.ParseTimingPreset(json[_timingPresetKey]?.ToText());
            if (parsedPreset.TryGetTimings(out var presetOutage, out var presetWarning))
                settings._timingPreset = settings.OutageSeconds == presetOutage && settings.WarningSeconds == presetWarning ? parsedPreset : TimingPreset.Custom;
            else if (parsedPreset == TimingPreset.Custom)
                settings._timingPreset = TimingPreset.Custom;
            else
                settings._timingPreset = TimingPresetExtensions.FromTimings(settings.OutageSeconds, settings.WarningSeconds);
            return settings;
        }
    }
}