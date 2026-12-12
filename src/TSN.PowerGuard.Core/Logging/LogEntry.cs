using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TSN.PowerGuard.Json;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Logging
{
    /// <summary>
    /// One line of the event log.
    /// </summary>
    /// <remarks>
    /// A line holds four fields separated by tabs: the local time (<c>yyyy-MM-dd HH:mm:ss</c>), the event identifier,
    /// the values as a JSON array of strings, and the description in the language that was selected when the line
    /// was written.
    /// </remarks>
    public sealed class LogEntry
    {
        private LogEntry(string time, string id, IReadOnlyList<string> values, string text)
        {
            _time = time;
            _id = id;
            _values = values;
            _text = text;
        }



        private const char _separator = '\t';
        private const string _timeFormat = "yyyy-MM-dd HH:mm:ss";
        private const string _idPrefix = "PG";
        private const int _idLength = 6;

        private readonly string _time;
        private readonly string _id;
        private readonly IReadOnlyList<string> _values;
        private readonly string _text;

        /// <summary>Gets the local time at which the event was written, as stored in the line; empty for a line that is not an event.</summary>
        public string Time => _time;
        /// <summary>Gets the event identifier; empty for a line that is not an event.</summary>
        public string Id => _id;
        /// <summary>Gets the values of the event.</summary>
        public IReadOnlyList<string> Values => _values;
        /// <summary>Gets the description stored in the line; the whole line when it is not an event.</summary>
        public string Text => _text;
        /// <summary>Gets a value indicating whether the line follows the event format.</summary>
        public bool IsEvent => _id.Length > 0;



        private static bool IsEventId(string text) => text.Length == _idLength && text.StartsWith(_idPrefix, StringComparison.Ordinal) && text.Skip(_idPrefix.Length).All(x => x >= '0' && x <= '9');
        private static string ToSingleLine(string text)
        {
            var builder = new StringBuilder(text.Length);
            var inBreak = false;
            foreach (var character in text)
            {
                var isBreak = character == '\t' || character == '\r' || character == '\n';
                if (!isBreak)
                    builder.Append(character);
                else if (!inBreak)
                    builder.Append(' ');
                inBreak = isBreak;
            }
            return builder.ToString();
        }

        /// <summary>Returns the description of the event in the language of a translator.</summary>
        /// <param name="translator">The translator.</param>
        /// <returns>The description rebuilt from the identifier and the values; the stored description when the translator has no text for the identifier or the line is not an event.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="translator"/> is <see langword="null"/>.</exception>
        public string Describe(Translator translator) => translator == null ? throw new ArgumentNullException(nameof(translator)) : IsEvent && translator.TryFormatEvent(_id, _values, out var text) ? text : _text;

        /// <summary>Parses a line of the event log.</summary>
        /// <param name="line">The line, without its line break.</param>
        /// <returns>The entry. A line that does not follow the event format is returned as text only.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="line"/> is <see langword="null"/>.</exception>
        public static LogEntry Parse(string line)
        {
            if (line == null)
                throw new ArgumentNullException(nameof(line));
            var parts = line.Split(new[] { _separator }, 4);
            return parts.Length >= 3 && IsEventId(parts[1]) ? new LogEntry(parts[0], parts[1], JsonValue.TryParse(parts[2], out var json) ? json.Items.Select(x => x.ToText() ?? string.Empty).ToArray() : Array.Empty<string>(), parts.Length == 4 ? parts[3] : string.Empty) : new LogEntry(string.Empty, string.Empty, Array.Empty<string>(), line);
        }
        /// <summary>Builds a line of the event log.</summary>
        /// <param name="time">The local time of the event.</param>
        /// <param name="eventId">The event identifier.</param>
        /// <param name="values">The values of the event. They are stored in their invariant text form.</param>
        /// <param name="translator">The translator that supplies the description, or <see langword="null"/> to store the identifier as the description.</param>
        /// <returns>The line, without a line break.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="eventId"/> or <paramref name="values"/> is <see langword="null"/>.</exception>
        public static string Format(DateTime time, string eventId, IReadOnlyList<object> values, Translator translator)
        {
            if (eventId == null)
                throw new ArgumentNullException(nameof(eventId));
            if (values == null)
                throw new ArgumentNullException(nameof(values));
            return string.Join(_separator.ToString(), time.ToString(_timeFormat, CultureInfo.InvariantCulture), eventId, JsonValue.FromArray(values.Select(x => JsonValue.FromString(Convert.ToString(x, CultureInfo.InvariantCulture) ?? string.Empty))).ToString(), ToSingleLine(translator != null && translator.TryFormatEvent(eventId, values, out var description) ? description : eventId));
        }
    }
}