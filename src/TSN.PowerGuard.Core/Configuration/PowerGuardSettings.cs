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
    /// range is replaced by the nearest end of the range when it is assigned or read from a file.
    /// </remarks>
    public sealed class PowerGuardSettings
    {
        /// <summary>Initializes settings that hold the default values and no devices.</summary>
        public PowerGuardSettings()
        {
            _numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            _toggles = new Dictionary<string, bool>(StringComparer.Ordinal);
            _uplinks = Array.Empty<Uplink>();
            _witnesses = Array.Empty<Witness>();
            ResetToDefaults();
        }



        private const string _uplinksKey = "Uplinks";
        private const string _witnessesKey = "Witnesses";
        private const string _legacyGatewayKey = "Gateway";
        private const string _legacyGatewayName = "Modem";

        private readonly Dictionary<string, int> _numbers;
        private readonly Dictionary<string, bool> _toggles;
        private string _language;
        private Uplink[] _uplinks;
        private Witness[] _witnesses;

        /// <summary>The language code that selects the language automatically from the system language.</summary>
        public const string AutomaticLanguage = "auto";

        /// <summary>Gets or sets the language code of the interface and the event log, or <see cref="AutomaticLanguage"/>. <see langword="null"/> and white space are stored as <see cref="AutomaticLanguage"/>.</summary>
        public string Language
        {
            get => _language;
            set => _language = string.IsNullOrWhiteSpace(value) ? AutomaticLanguage : value.Trim();
        }
        /// <summary>Gets or sets a value indicating whether the devices are checked at all.</summary>
        public bool Enabled
        {
            get => _toggles[nameof(Enabled)];
            set => _toggles[nameof(Enabled)] = value;
        }
        /// <summary>Gets or sets a value indicating whether the whole flow runs without shutting the computer down. The local network check is skipped in this mode.</summary>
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
        /// <summary>Gets or sets the number of seconds without any response after which the warning starts.</summary>
        public int OutageSeconds
        {
            get => _numbers[nameof(OutageSeconds)];
            set => SetNumber(nameof(OutageSeconds), value);
        }
        /// <summary>Gets or sets the number of seconds between the warning and the shutdown.</summary>
        public int WarningSeconds
        {
            get => _numbers[nameof(WarningSeconds)];
            set => SetNumber(nameof(WarningSeconds), value);
        }
        /// <summary>Gets or sets a value indicating whether programs that block the shutdown are closed by force.</summary>
        public bool ForceCloseApplications
        {
            get => _toggles[nameof(ForceCloseApplications)];
            set => _toggles[nameof(ForceCloseApplications)] = value;
        }
        /// <summary>Gets or sets the number of seconds after which the full warning returns when the small warning window has been closed and the outage continues.</summary>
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
        /// <summary>Gets or sets the number of seconds without any response after which the Wi-Fi connection points are tried in order.</summary>
        public int FailoverSeconds
        {
            get => _numbers[nameof(FailoverSeconds)];
            set => SetNumber(nameof(FailoverSeconds), value);
        }
        /// <summary>Gets or sets the longest wait, in seconds, for a Wi-Fi connection point to connect and respond.</summary>
        public int ConnectTimeoutSeconds
        {
            get => _numbers[nameof(ConnectTimeoutSeconds)];
            set => SetNumber(nameof(ConnectTimeoutSeconds), value);
        }
        /// <summary>Gets or sets a value indicating whether the computer returns to the primary Wi-Fi connection point when it is back in range.</summary>
        public bool FailbackEnabled
        {
            get => _toggles[nameof(FailbackEnabled)];
            set => _toggles[nameof(FailbackEnabled)] = value;
        }
        /// <summary>Gets or sets the number of seconds the primary connection point must stay in range before the computer returns to it.</summary>
        public int FailbackStableSeconds
        {
            get => _numbers[nameof(FailbackStableSeconds)];
            set => SetNumber(nameof(FailbackStableSeconds), value);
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
        /// <summary>Gets or sets the size, in kilobytes, above which the event log is rotated.</summary>
        public int LogMaxKB
        {
            get => _numbers[nameof(LogMaxKB)];
            set => SetNumber(nameof(LogMaxKB), value);
        }
        /// <summary>Gets or sets the connection points in priority order; the first monitored one is the primary. <see langword="null"/> is stored as an empty list and <see langword="null"/> elements are dropped.</summary>
        public IReadOnlyList<Uplink> Uplinks
        {
            get => _uplinks;
            set => _uplinks = value == null ? Array.Empty<Uplink>() : value.Where(x => x != null).ToArray();
        }
        /// <summary>Gets or sets the witness devices. <see langword="null"/> is stored as an empty list and <see langword="null"/> elements are dropped.</summary>
        public IReadOnlyList<Witness> Witnesses
        {
            get => _witnesses;
            set => _witnesses = value == null ? Array.Empty<Witness>() : value.Where(x => x != null).ToArray();
        }



        private void SetNumber(string key, int value) => _numbers[key] = SettingCatalog.Find(key).Clamp(value);
        private static SettingDefinition Require(SettingDefinition definition, SettingKind kind) => definition == null ? throw new ArgumentNullException(nameof(definition)) : definition.Kind != kind || !ReferenceEquals(SettingCatalog.Find(definition.Key), definition) ? throw new ArgumentException("The setting does not hold a value of this kind.", nameof(definition)) : definition;
        private static IEnumerable<JsonValue> ReadDevices(JsonValue json) => json == null ? Enumerable.Empty<JsonValue>() : json.IsObject ? new[] { json } : json.Items.Where(x => x.IsObject);

        /// <summary>Returns the connection points that are monitored, in priority order.</summary>
        /// <returns>The connection points that are turned on and have an address.</returns>
        public IReadOnlyList<Uplink> GetMonitoredUplinks() => _uplinks.Where(x => x.IsMonitored).ToArray();
        /// <summary>Returns the witness devices that are monitored.</summary>
        /// <returns>The witnesses that are turned on and have an address.</returns>
        public IReadOnlyList<Witness> GetMonitoredWitnesses() => _witnesses.Where(x => x.IsMonitored).ToArray();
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
        public void SetNumber(SettingDefinition definition, int value)
        {
            var number = Require(definition, SettingKind.Number);
            _numbers[number.Key] = number.Clamp(value);
        }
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
        /// <summary>Restores the default value of every scalar setting. The connection points and the witnesses are kept.</summary>
        public void ResetToDefaults()
        {
            _language = AutomaticLanguage;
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
            var members = new List<KeyValuePair<string, JsonValue>>();
            foreach (var definition in SettingCatalog.All)
                members.Add(new KeyValuePair<string, JsonValue>(definition.Key, definition.Kind == SettingKind.Number ? JsonValue.FromNumber(_numbers[definition.Key]) : definition.Kind == SettingKind.Toggle ? JsonValue.FromBoolean(_toggles[definition.Key]) : JsonValue.FromString(_language)));
            members.Add(new KeyValuePair<string, JsonValue>(_uplinksKey, JsonValue.FromArray(_uplinks.Select(x => x.ToJson()))));
            members.Add(new KeyValuePair<string, JsonValue>(_witnessesKey, JsonValue.FromArray(_witnesses.Select(x => x.ToJson()))));
            return JsonValue.FromObject(members);
        }

        /// <summary>Reads settings from a JSON object.</summary>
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
            {
                var value = json[definition.Key];
                if (value == null)
                    continue;
                if (definition.Kind == SettingKind.Number && value.TryGetInt32(out var number))
                    settings._numbers[definition.Key] = definition.Clamp(number);
                else if (definition.Kind == SettingKind.Toggle && value.TryGetBoolean(out var toggle))
                    settings._toggles[definition.Key] = toggle;
                else if (definition.Kind == SettingKind.Language)
                    settings.Language = value.ToText();
            }
            settings._uplinks = ReadDevices(json[_uplinksKey]).Select(Uplink.FromJson).ToArray();
            settings._witnesses = ReadDevices(json[_witnessesKey]).Select(Witness.FromJson).ToArray();
            var gateway = json[_legacyGatewayKey]?.ToText();
            if (settings._uplinks.Length == 0 && !string.IsNullOrWhiteSpace(gateway))
                settings._uplinks = new[] { new Uplink(_legacyGatewayName, gateway.Trim(), ConnectionKind.Automatic, null, true) };
            return settings;
        }
    }
}