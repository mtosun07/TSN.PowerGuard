using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Json;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// A message exchanged between the service and the application: a JSON object that carries the version of the
    /// protocol, the type of the message and the values that belong to the type.
    /// </summary>
    public sealed class IpcMessage
    {
        private IpcMessage(int version, string type, JsonValue json)
        {
            _version = version;
            _type = type;
            _json = json;
        }



        private const string _versionKey = "v";
        private const string _typeKey = "type";
        private const string _minutesKey = "minutes";
        private const string _answerKey = "answer";
        private const string _deviceIdKey = "deviceId";
        private const string _settingsKey = "settings";
        private const string _serviceVersionKey = "serviceVersion";
        private const string _statusKey = "status";
        private const string _savedKey = "saved";
        private const string _errorsKey = "errors";
        private const string _notesKey = "notes";
        private const string _textKey = "key";
        private const string _argumentsKey = "args";
        private const string _saveFailedKey = "save.failed";
        private const string _administratorsOnlyKey = "save.administratorsOnly";
        private const string _canChangeKey = "canChange";

        private readonly int _version;
        private readonly string _type;
        private readonly JsonValue _json;

        /// <summary>The version of the protocol.</summary>
        public const int ProtocolVersion = 2;

        /// <summary>Gets the version of the protocol the sender uses.</summary>
        public int Version => _version;
        /// <summary>Gets the type of the message; see <see cref="IpcMessageTypes"/>.</summary>
        public string Type => _type;
        /// <summary>Gets the identifier of the device the message is about, or an empty string.</summary>
        public string DeviceId => _json[_deviceIdKey]?.ToText() ?? string.Empty;
        /// <summary>Gets a value indicating whether the settings were saved, for a message of the type <see cref="IpcMessageTypes.SaveResult"/>.</summary>
        public bool IsSaved => _json[_savedKey] != null && _json[_savedKey].TryGetBoolean(out var saved) && saved;
        /// <summary>Gets the reasons why the settings were not saved, for a message of the type <see cref="IpcMessageTypes.SaveResult"/>.</summary>
        public IReadOnlyList<LocalizedText> Errors => ToTexts(_json[_errorsKey]);
        /// <summary>Gets the remarks about the saved settings, for a message of the type <see cref="IpcMessageTypes.SaveResult"/>.</summary>
        public IReadOnlyList<LocalizedText> Notes => ToTexts(_json[_notesKey]);
        /// <summary>Gets the version of the service, for a message of the type <see cref="IpcMessageTypes.Settings"/>, or an empty string if the service did not send it.</summary>
        public string ServiceVersion => _json[_serviceVersionKey] != null && _json[_serviceVersionKey].IsString ? _json[_serviceVersionKey].ToText() : string.Empty;
        /// <summary>Gets a value indicating whether the user may change the settings and pause the watchers, for a message of the type <see cref="IpcMessageTypes.Access"/>.</summary>
        public bool CanChange => _json[_canChangeKey] != null && _json[_canChangeKey].TryGetBoolean(out var canChange) && canChange;



        private static IpcMessage Create(string type, params KeyValuePair<string, JsonValue>[] members) => new IpcMessage(ProtocolVersion, type, JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(_versionKey, JsonValue.FromNumber(ProtocolVersion)), new KeyValuePair<string, JsonValue>(_typeKey, JsonValue.FromString(type)) }.Concat(members)));
        private static JsonValue ToJson(object argument) => argument is int || argument is long || argument is double ? JsonValue.FromNumber(Convert.ToDouble(argument, CultureInfo.InvariantCulture)) : JsonValue.FromString(Convert.ToString(argument, CultureInfo.InvariantCulture) ?? string.Empty);
        private static JsonValue ToJson(IEnumerable<LocalizedText> texts) => JsonValue.FromArray(texts.Select(x => JsonValue.FromObject(new[] { new KeyValuePair<string, JsonValue>(_textKey, JsonValue.FromString(x.Key)), new KeyValuePair<string, JsonValue>(_argumentsKey, JsonValue.FromArray(x.Arguments.Select(ToJson))) })));
        private static object ToArgument(JsonValue json) => !json.IsNumber ? json.ToText() ?? string.Empty : json.TryGetInt32(out var whole) ? whole : json.TryGetNumber(out var number) ? number : (object)string.Empty;
        private static LocalizedText[] ToTexts(JsonValue json) => json == null ? Array.Empty<LocalizedText>() : json.Items.Where(x => x[_textKey] != null && x[_textKey].IsString).Select(x => new LocalizedText(x[_textKey].ToText(), x[_argumentsKey] == null ? Array.Empty<object>() : x[_argumentsKey].Items.Select(ToArgument).ToArray())).ToArray();

        /// <summary>Reads the length of the pause from a message of the type <see cref="IpcMessageTypes.Pause"/>.</summary>
        /// <param name="minutes">When the method returns <see langword="true"/>, the length of the pause in minutes.</param>
        /// <returns><see langword="true"/> if the message carries a positive number of minutes; otherwise, <see langword="false"/>.</returns>
        public bool TryGetMinutes(out int minutes)
        {
            minutes = 0;
            return _json[_minutesKey] != null && _json[_minutesKey].IsNumber && _json[_minutesKey].TryGetInt32(out minutes) && minutes > 0;
        }
        /// <summary>Reads the answer from a message of the type <see cref="IpcMessageTypes.Answer"/>.</summary>
        /// <param name="answer">When the method returns <see langword="true"/>, the answer.</param>
        /// <returns><see langword="true"/> if the message carries a known answer; otherwise, <see langword="false"/>.</returns>
        public bool TryGetAnswer(out AlertAnswer answer)
        {
            answer = EnumCode.Parse<AlertAnswer>(_json[_answerKey]?.ToText());
            return answer != AlertAnswer.None;
        }
        /// <summary>Reads the settings from a message of the type <see cref="IpcMessageTypes.Settings"/> or <see cref="IpcMessageTypes.SaveSettings"/>.</summary>
        /// <param name="settings">When the method returns <see langword="true"/>, the settings; values that are missing or out of range are replaced as when a settings file is read.</param>
        /// <returns><see langword="true"/> if the message carries settings; otherwise, <see langword="false"/>.</returns>
        public bool TryGetSettings(out PowerGuardSettings settings)
        {
            settings = _json[_settingsKey] != null && _json[_settingsKey].IsObject ? PowerGuardSettings.FromJson(_json[_settingsKey]) : null;
            return settings != null;
        }
        /// <summary>Reads the status from a message of the type <see cref="IpcMessageTypes.Status"/>.</summary>
        /// <param name="status">When the method returns <see langword="true"/>, the status.</param>
        /// <returns><see langword="true"/> if the message carries a status; otherwise, <see langword="false"/>.</returns>
        public bool TryGetStatus(out MonitorStatus status)
        {
            status = _json[_statusKey] != null && _json[_statusKey].IsObject ? MonitorStatus.FromJson(_json[_statusKey]) : null;
            return status != null;
        }
        /// <summary>Returns the JSON text of the message.</summary>
        /// <returns>The message as compact JSON.</returns>
        public override string ToString() => _json.ToString();

        /// <summary>Creates the message with which the application introduces itself.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage Hello() => Create(IpcMessageTypes.Hello);
        /// <summary>Creates a request to pause the warning and the shutdown.</summary>
        /// <param name="minutes">The length of the pause in minutes.</param>
        /// <returns>The message.</returns>
        public static IpcMessage Pause(int minutes) => Create(IpcMessageTypes.Pause, new KeyValuePair<string, JsonValue>(_minutesKey, JsonValue.FromNumber(minutes)));
        /// <summary>Creates a request to end the pause.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage Resume() => Create(IpcMessageTypes.Resume);
        /// <summary>Creates a request to pause the internet watcher.</summary>
        /// <param name="minutes">The length of the pause in minutes.</param>
        /// <returns>The message.</returns>
        public static IpcMessage PauseInternet(int minutes) => Create(IpcMessageTypes.PauseInternet, new KeyValuePair<string, JsonValue>(_minutesKey, JsonValue.FromNumber(minutes)));
        /// <summary>Creates a request to resume the internet watcher.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage ResumeInternet() => Create(IpcMessageTypes.ResumeInternet);
        /// <summary>Creates a request to pause both watchers.</summary>
        /// <param name="minutes">The length of the pause in minutes.</param>
        /// <returns>The message.</returns>
        public static IpcMessage PauseBoth(int minutes) => Create(IpcMessageTypes.PauseBoth, new KeyValuePair<string, JsonValue>(_minutesKey, JsonValue.FromNumber(minutes)));
        /// <summary>Creates a request to resume both watchers.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage ResumeBoth() => Create(IpcMessageTypes.ResumeBoth);
        /// <summary>Creates the message that carries the answer a user gave to a warning.</summary>
        /// <param name="answer">The answer.</param>
        /// <returns>The message.</returns>
        public static IpcMessage Answer(AlertAnswer answer) => Create(IpcMessageTypes.Answer, new KeyValuePair<string, JsonValue>(_answerKey, JsonValue.FromString(EnumCode.ToCode(answer))));
        /// <summary>Creates the message that reports that a user closed the small warning window.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage SmallWindowClosed() => Create(IpcMessageTypes.SmallWindowClosed);
        /// <summary>Creates a message that accepts whatever answers at the address of a device as that device.</summary>
        /// <param name="deviceId">The identifier of the device.</param>
        /// <returns>The message.</returns>
        public static IpcMessage TrustDevice(string deviceId) => Create(IpcMessageTypes.TrustDevice, new KeyValuePair<string, JsonValue>(_deviceIdKey, JsonValue.FromString(deviceId ?? string.Empty)));
        /// <summary>Creates a request to validate and save settings.</summary>
        /// <param name="settings">The settings.</param>
        /// <returns>The message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> is <see langword="null"/>.</exception>
        public static IpcMessage SaveSettings(PowerGuardSettings settings) => Create(IpcMessageTypes.SaveSettings, new KeyValuePair<string, JsonValue>(_settingsKey, (settings ?? throw new ArgumentNullException(nameof(settings))).ToJson()));
        /// <summary>Creates the message that carries the settings in effect and the version of the service.</summary>
        /// <param name="settings">The settings.</param>
        /// <param name="serviceVersion">The version of the service, such as <c>2.1.0</c>.</param>
        /// <returns>The message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="settings"/> or <paramref name="serviceVersion"/> is <see langword="null"/>.</exception>
        public static IpcMessage Settings(PowerGuardSettings settings, string serviceVersion) => Create(IpcMessageTypes.Settings, new KeyValuePair<string, JsonValue>(_settingsKey, (settings ?? throw new ArgumentNullException(nameof(settings))).ToJson()), new KeyValuePair<string, JsonValue>(_serviceVersionKey, JsonValue.FromString(serviceVersion ?? throw new ArgumentNullException(nameof(serviceVersion)))));
        /// <summary>Creates the message that carries the status of the watcher.</summary>
        /// <param name="status">The status.</param>
        /// <returns>The message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="status"/> is <see langword="null"/>.</exception>
        public static IpcMessage Status(MonitorStatus status) => Create(IpcMessageTypes.Status, new KeyValuePair<string, JsonValue>(_statusKey, (status ?? throw new ArgumentNullException(nameof(status))).ToJson()));
        /// <summary>Creates the message that carries the result of saving settings.</summary>
        /// <param name="validation">The result of the validation. The settings were saved if it has no errors.</param>
        /// <returns>The message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="validation"/> is <see langword="null"/>.</exception>
        public static IpcMessage SaveResult(SettingsValidation validation) => validation == null ? throw new ArgumentNullException(nameof(validation)) : Create(IpcMessageTypes.SaveResult, new KeyValuePair<string, JsonValue>(_savedKey, JsonValue.FromBoolean(validation.IsValid)), new KeyValuePair<string, JsonValue>(_errorsKey, ToJson(validation.Errors)), new KeyValuePair<string, JsonValue>(_notesKey, ToJson(validation.Notes)));
        /// <summary>Creates the message that reports that valid settings could not be written.</summary>
        /// <param name="reason">The reason, as reported by the system.</param>
        /// <returns>The message.</returns>
        public static IpcMessage SaveFailed(string reason) => Create(IpcMessageTypes.SaveResult, new KeyValuePair<string, JsonValue>(_savedKey, JsonValue.FromBoolean(false)), new KeyValuePair<string, JsonValue>(_errorsKey, ToJson(new[] { new LocalizedText(_saveFailedKey, reason ?? string.Empty) })), new KeyValuePair<string, JsonValue>(_notesKey, ToJson(Array.Empty<LocalizedText>())));
        /// <summary>Creates the message that tells the application that it uses another version of the protocol.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage Incompatible() => Create(IpcMessageTypes.Incompatible);
        /// <summary>Creates the message that tells the application whether its user may change the settings and pause the watchers.</summary>
        /// <param name="canChange"><see langword="true"/> if the user is a member of the Administrators group.</param>
        /// <returns>The message.</returns>
        public static IpcMessage Access(bool canChange) => Create(IpcMessageTypes.Access, new KeyValuePair<string, JsonValue>(_canChangeKey, JsonValue.FromBoolean(canChange)));
        /// <summary>Creates the answer to <see cref="IpcMessageTypes.SaveSettings"/> sent by a user who may not change the settings.</summary>
        /// <returns>The message.</returns>
        public static IpcMessage SaveRefused() => Create(IpcMessageTypes.SaveResult, new KeyValuePair<string, JsonValue>(_savedKey, JsonValue.FromBoolean(false)), new KeyValuePair<string, JsonValue>(_errorsKey, ToJson(new[] { new LocalizedText(_administratorsOnlyKey) })), new KeyValuePair<string, JsonValue>(_notesKey, ToJson(Array.Empty<LocalizedText>())));
        /// <summary>Reads a message from its JSON text.</summary>
        /// <param name="text">The JSON text.</param>
        /// <param name="message">When the method returns <see langword="true"/>, the message; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the text is a JSON object with a whole-number version and a type; otherwise, <see langword="false"/>.</returns>
        public static bool TryParse(string text, out IpcMessage message)
        {
            message = JsonValue.TryParse(text, out var json) && json.IsObject && json[_versionKey] != null && json[_versionKey].IsNumber && json[_versionKey].TryGetInt32(out var version) && json[_typeKey] != null && json[_typeKey].IsString ? new IpcMessage(version, json[_typeKey].ToText(), json) : null;
            return message != null;
        }
    }
}