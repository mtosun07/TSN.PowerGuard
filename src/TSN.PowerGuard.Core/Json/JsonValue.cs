using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TSN.PowerGuard.Json
{
    /// <summary>
    /// An immutable JSON value: null, a Boolean, a number, a string, an array or an object.
    /// </summary>
    /// <remarks>
    /// The members of an object keep the order in which they were supplied. When a member name occurs more than
    /// once, a lookup by name returns the last occurrence.
    /// </remarks>
    public sealed class JsonValue
    {
        private JsonValue(ValueKind kind, bool flag, double number, string text, IReadOnlyList<JsonValue> items, IReadOnlyList<KeyValuePair<string, JsonValue>> members)
        {
            _kind = kind;
            _flag = flag;
            _number = number;
            _text = text;
            _items = items;
            _members = members;
            if (members.Count == 0)
                return;
            _lookup = new Dictionary<string, JsonValue>(members.Count, StringComparer.Ordinal);
            foreach (var member in members)
                _lookup[member.Key] = member.Value;
        }



        private static readonly JsonValue[] _noItems = Array.Empty<JsonValue>();
        private static readonly KeyValuePair<string, JsonValue>[] _noMembers = Array.Empty<KeyValuePair<string, JsonValue>>();
        private static readonly JsonValue _null = new JsonValue(ValueKind.Null, false, 0D, null, _noItems, _noMembers);
        private static readonly JsonValue _true = new JsonValue(ValueKind.Flag, true, 0D, null, _noItems, _noMembers);
        private static readonly JsonValue _false = new JsonValue(ValueKind.Flag, false, 0D, null, _noItems, _noMembers);

        private readonly ValueKind _kind;
        private readonly bool _flag;
        private readonly double _number;
        private readonly string _text;
        private readonly IReadOnlyList<JsonValue> _items;
        private readonly IReadOnlyList<KeyValuePair<string, JsonValue>> _members;
        private readonly Dictionary<string, JsonValue> _lookup;

        /// <summary>Gets the JSON <c>null</c> value.</summary>
        public static JsonValue Null => _null;
        /// <summary>Gets a value indicating whether this is the JSON <c>null</c> value.</summary>
        public bool IsNull => _kind == ValueKind.Null;
        /// <summary>Gets a value indicating whether this is <c>true</c> or <c>false</c>.</summary>
        public bool IsBoolean => _kind == ValueKind.Flag;
        /// <summary>Gets a value indicating whether this is a number.</summary>
        public bool IsNumber => _kind == ValueKind.Number;
        /// <summary>Gets a value indicating whether this is a string.</summary>
        public bool IsString => _kind == ValueKind.Text;
        /// <summary>Gets a value indicating whether this is an array.</summary>
        public bool IsArray => _kind == ValueKind.List;
        /// <summary>Gets a value indicating whether this is an object.</summary>
        public bool IsObject => _kind == ValueKind.Map;
        /// <summary>Gets the elements of an array. The list is empty for every other kind of value.</summary>
        public IReadOnlyList<JsonValue> Items => _items;
        /// <summary>Gets the members of an object in their original order. The list is empty for every other kind of value.</summary>
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Members => _members;
        /// <summary>Gets the member of an object that has the specified name.</summary>
        /// <param name="name">The member name. Names are compared ordinally.</param>
        /// <returns>The member value, or <see langword="null"/> when this is not an object or it has no such member.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
        public JsonValue this[string name] => name == null ? throw new ArgumentNullException(nameof(name)) : _lookup != null && _lookup.TryGetValue(name, out var value) ? value : null;



        /// <summary>Gets the Boolean that this value represents.</summary>
        /// <param name="value">The Boolean, when the method returns <see langword="true"/>.</param>
        /// <returns><see langword="true"/> for a Boolean, a number (non-zero is <see langword="true"/>) or the strings <c>true</c> and <c>false</c> in any casing; otherwise <see langword="false"/>.</returns>
        public bool TryGetBoolean(out bool value)
        {
            switch (_kind)
            {
                case ValueKind.Flag:
                    value = _flag;
                    return true;
                case ValueKind.Number:
                    value = _number != 0D;
                    return true;
                case ValueKind.Text:
                    return bool.TryParse(_text, out value);
                default:
                    value = false;
                    return false;
            }
        }
        /// <summary>Gets the 32-bit integer that this value represents.</summary>
        /// <param name="value">The integer, when the method returns <see langword="true"/>.</param>
        /// <returns><see langword="true"/> for a number without a fractional part, or a string holding such a number, within the range of <see cref="int"/>; otherwise <see langword="false"/>.</returns>
        public bool TryGetInt32(out int value)
        {
            if (_kind == ValueKind.Number && _number >= int.MinValue && _number <= int.MaxValue && Math.Floor(_number) == _number)
            {
                value = (int)_number;
                return true;
            }
            if (_kind == ValueKind.Text)
                return int.TryParse(_text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
            value = 0;
            return false;
        }
        /// <summary>Gets the number that this value holds.</summary>
        /// <param name="value">The number, when the method returns <see langword="true"/>.</param>
        /// <returns><see langword="true"/> if this is a number; otherwise <see langword="false"/>.</returns>
        public bool TryGetNumber(out double value)
        {
            value = _number;
            return _kind == ValueKind.Number;
        }
        /// <summary>Gets the text of a scalar value.</summary>
        /// <returns>The string itself, the invariant text of a number, <c>true</c> or <c>false</c> for a Boolean; <see langword="null"/> for null, arrays and objects.</returns>
        public string ToText()
        {
            switch (_kind)
            {
                case ValueKind.Text:
                    return _text;
                case ValueKind.Number:
                    return JsonWriter.FormatNumber(_number);
                case ValueKind.Flag:
                    return _flag ? "true" : "false";
                default:
                    return null;
            }
        }
        /// <summary>Returns the JSON text of this value.</summary>
        /// <param name="indented"><see langword="true"/> to write every member and element on its own indented line; <see langword="false"/> for the most compact form.</param>
        /// <returns>The JSON text.</returns>
        public string ToString(bool indented) => JsonWriter.Write(this, indented);

        /// <summary>Returns the compact JSON text of this value.</summary>
        /// <returns>The JSON text.</returns>
        public override string ToString() => JsonWriter.Write(this, false);

        /// <summary>Creates a Boolean value.</summary>
        /// <param name="value">The Boolean.</param>
        /// <returns>The JSON value.</returns>
        public static JsonValue FromBoolean(bool value) => value ? _true : _false;
        /// <summary>Creates a number value.</summary>
        /// <param name="value">The number.</param>
        /// <returns>The JSON value.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not a finite number.</exception>
        public static JsonValue FromNumber(double value) => double.IsNaN(value) || double.IsInfinity(value) ? throw new ArgumentOutOfRangeException(nameof(value)) : new JsonValue(ValueKind.Number, false, value, null, _noItems, _noMembers);
        /// <summary>Creates a string value.</summary>
        /// <param name="value">The string, or <see langword="null"/> for the JSON <c>null</c> value.</param>
        /// <returns>The JSON value.</returns>
        public static JsonValue FromString(string value) => value == null ? _null : new JsonValue(ValueKind.Text, false, 0D, value, _noItems, _noMembers);
        /// <summary>Creates an array.</summary>
        /// <param name="items">The elements. A <see langword="null"/> element becomes the JSON <c>null</c> value.</param>
        /// <returns>The JSON value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        public static JsonValue FromArray(IEnumerable<JsonValue> items) => items == null ? throw new ArgumentNullException(nameof(items)) : new JsonValue(ValueKind.List, false, 0D, null, items.Select(x => x ?? _null).ToArray(), _noMembers);
        /// <summary>Creates an object.</summary>
        /// <param name="members">The members, in the order in which they are written. A <see langword="null"/> value becomes the JSON <c>null</c> value.</param>
        /// <returns>The JSON value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="members"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">A member name is <see langword="null"/>.</exception>
        public static JsonValue FromObject(IEnumerable<KeyValuePair<string, JsonValue>> members)
        {
            if (members == null)
                throw new ArgumentNullException(nameof(members));
            var list = members.Select(x => new KeyValuePair<string, JsonValue>(x.Key, x.Value ?? _null)).ToArray();
            return list.Any(x => x.Key == null) ? throw new ArgumentException("A member name is null.", nameof(members)) : new JsonValue(ValueKind.Map, false, 0D, null, _noItems, list);
        }
        /// <summary>Parses JSON text.</summary>
        /// <param name="text">The JSON text. A leading byte order mark is ignored.</param>
        /// <returns>The parsed value.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
        /// <exception cref="FormatException"><paramref name="text"/> is not valid JSON, or it is nested too deeply.</exception>
        public static JsonValue Parse(string text) => text == null ? throw new ArgumentNullException(nameof(text)) : JsonReader.Read(text);
        /// <summary>Attempts to parse JSON text.</summary>
        /// <param name="text">The JSON text. A leading byte order mark is ignored.</param>
        /// <param name="value">The parsed value, or <see langword="null"/> when parsing fails.</param>
        /// <returns><see langword="true"/> if <paramref name="text"/> is valid JSON; otherwise <see langword="false"/>.</returns>
        public static bool TryParse(string text, out JsonValue value)
        {
            if (text != null)
                try
                {
                    value = JsonReader.Read(text);
                    return true;
                }
                catch (FormatException)
                {
                }
            value = null;
            return false;
        }



        private enum ValueKind
        {
            Null = 0,
            Flag = 1,
            Number = 2,
            Text = 3,
            List = 4,
            Map = 5
        }
    }
}