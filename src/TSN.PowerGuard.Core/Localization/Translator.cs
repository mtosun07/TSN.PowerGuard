using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Localization
{
    /// <summary>
    /// Supplies the texts of one language from the language files.
    /// </summary>
    /// <remarks>
    /// A language file is a flat JSON object that maps keys to texts; its name without the extension is the language
    /// code. English is always loaded first, so a key that is missing in the selected language falls back to English.
    /// Keys and language codes are compared ordinally, so the casing rules of a culture never affect them.
    /// </remarks>
    public sealed class Translator
    {
        private Translator(string languageCode, Dictionary<string, string> texts)
        {
            _languageCode = languageCode;
            _texts = texts;
        }



        private const string _fallbackCode = "en";
        private const string _fileExtension = ".json";
        private const string _languageNameKey = "_language";
        private const string _eventKeyPrefix = "event.";

        private readonly string _languageCode;
        private readonly Dictionary<string, string> _texts;

        /// <summary>Gets the code of the language whose texts are supplied.</summary>
        public string LanguageCode => _languageCode;
        /// <summary>Gets the text stored under a key.</summary>
        /// <param name="key">The key of the text.</param>
        /// <returns>The text, or <paramref name="key"/> itself when no text is stored under it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
        public string this[string key] => key == null ? throw new ArgumentNullException(nameof(key)) : _texts.TryGetValue(key, out var text) ? text : key;



        private static string Insert(string text, IReadOnlyList<object> values)
        {
            if (values == null || values.Count == 0)
                return text;
            try
            {
                return string.Format(CultureInfo.CurrentCulture, text, values.ToArray());
            }
            catch (FormatException)
            {
                return text;
            }
        }
        private static bool TryReadFile(string path, out JsonValue json)
        {
            json = null;
            try
            {
                return JsonValue.TryParse(File.ReadAllText(path, Encoding.UTF8), out json) && json.IsObject;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }
        private static string FindCode(IReadOnlyList<string> available, string code) => string.IsNullOrEmpty(code) ? null : available.FirstOrDefault(x => string.Equals(x, code, StringComparison.OrdinalIgnoreCase));

        /// <summary>Determines whether a text is stored under a key.</summary>
        /// <param name="key">The key of the text.</param>
        /// <returns><see langword="true"/> if the selected language or English has a text for <paramref name="key"/>; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
        public bool Contains(string key) => key == null ? throw new ArgumentNullException(nameof(key)) : _texts.ContainsKey(key);
        /// <summary>Gets the text stored under a key and inserts values into its placeholders.</summary>
        /// <param name="key">The key of the text.</param>
        /// <param name="values">The values for the placeholders (<c>{0}</c>, <c>{1}</c>, ...), formatted with the current culture.</param>
        /// <returns>The formatted text; the text as it is stored when the values do not fit its placeholders; <paramref name="key"/> itself when no text is stored under it.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="key"/> is <see langword="null"/>.</exception>
        public string Format(string key, params object[] values) => Insert(this[key], values);
        /// <summary>Gets a localized text with its values inserted.</summary>
        /// <param name="text">The key and the values of the text.</param>
        /// <returns>The formatted text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
        public string Format(LocalizedText text) => text == null ? throw new ArgumentNullException(nameof(text)) : Insert(this[text.Key], text.Arguments);
        /// <summary>Builds the description of an event from its identifier and values.</summary>
        /// <param name="eventId">The event identifier, for example <c>PG1001</c>.</param>
        /// <param name="values">The values of the event.</param>
        /// <param name="description">The description, or <see langword="null"/> when the method returns <see langword="false"/>.</param>
        /// <returns><see langword="true"/> if a description is stored for <paramref name="eventId"/>; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="eventId"/> is <see langword="null"/>.</exception>
        public bool TryFormatEvent(string eventId, IReadOnlyList<object> values, out string description)
        {
            if (eventId == null)
                throw new ArgumentNullException(nameof(eventId));
            description = _texts.TryGetValue(_eventKeyPrefix + eventId, out var text) ? Insert(text, values) : null;
            return description != null;
        }

        /// <summary>Lists the languages for which a readable language file exists in a folder.</summary>
        /// <param name="directory">The folder that holds the language files.</param>
        /// <returns>The languages, ordered by code. The list is empty when the folder does not exist.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
        public static IReadOnlyList<LanguageInfo> GetAvailableLanguages(string directory)
        {
            if (directory == null)
                throw new ArgumentNullException(nameof(directory));
            var languages = new List<LanguageInfo>();
            if (!Directory.Exists(directory))
                return languages;
            foreach (var path in Directory.GetFiles(directory, "*" + _fileExtension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                if (TryReadFile(path, out var json))
                    languages.Add(new LanguageInfo(Path.GetFileNameWithoutExtension(path), json[_languageNameKey]?.ToText() ?? Path.GetFileNameWithoutExtension(path)));
            return languages;
        }
        /// <summary>Chooses the language to use.</summary>
        /// <param name="available">The codes of the languages for which a language file exists.</param>
        /// <param name="preferred">The language code from the settings; <c>auto</c>, <see langword="null"/> or an unknown code selects the language from <paramref name="uiCulture"/>.</param>
        /// <param name="uiCulture">The culture of the user interface.</param>
        /// <returns>The preferred code if it is available; otherwise the full name of <paramref name="uiCulture"/> (for example <c>pt-BR</c>), then its two-letter code, then <c>en</c>. A code is returned in the casing of <paramref name="available"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="available"/> or <paramref name="uiCulture"/> is <see langword="null"/>.</exception>
        public static string ResolveLanguageCode(IEnumerable<string> available, string preferred, CultureInfo uiCulture)
        {
            if (available == null)
                throw new ArgumentNullException(nameof(available));
            if (uiCulture == null)
                throw new ArgumentNullException(nameof(uiCulture));
            var codes = available.ToArray();
            return (string.Equals(preferred, Configuration.PowerGuardSettings.AutomaticLanguage, StringComparison.OrdinalIgnoreCase) ? null : FindCode(codes, preferred)) ?? FindCode(codes, uiCulture.Name) ?? FindCode(codes, uiCulture.TwoLetterISOLanguageName) ?? _fallbackCode;
        }
        /// <summary>Loads the texts of the language chosen by <see cref="ResolveLanguageCode"/>.</summary>
        /// <param name="directory">The folder that holds the language files.</param>
        /// <param name="preferred">The language code from the settings, or <c>auto</c>.</param>
        /// <param name="uiCulture">The culture of the user interface.</param>
        /// <returns>The translator. When no language file can be read, every key is returned as its own text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="directory"/> or <paramref name="uiCulture"/> is <see langword="null"/>.</exception>
        public static Translator Load(string directory, string preferred, CultureInfo uiCulture)
        {
            var code = ResolveLanguageCode(GetAvailableLanguages(directory).Select(x => x.Code), preferred, uiCulture);
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in new[] { _fallbackCode, code }.Distinct(StringComparer.Ordinal))
                if (TryReadFile(Path.Combine(directory, name + _fileExtension), out var json))
                    foreach (var member in json.Members)
                        texts[member.Key] = member.Value.ToText() ?? string.Empty;
            return new Translator(code, texts);
        }
        /// <summary>Loads the texts of the language chosen from the settings and the current user interface culture.</summary>
        /// <param name="directory">The folder that holds the language files.</param>
        /// <param name="preferred">The language code from the settings, or <c>auto</c>.</param>
        /// <returns>The translator.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="directory"/> is <see langword="null"/>.</exception>
        public static Translator Load(string directory, string preferred) => Load(directory, preferred, CultureInfo.CurrentUICulture);
    }
}