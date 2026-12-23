using System;
using System.Globalization;
using System.Text;

namespace TSN.PowerGuard.Json
{
    internal static class JsonWriter
    {
        private const string _newLine = "\r\n";
        private const string _indent = "  ";
        /// <summary>Every integer up to this magnitude is represented exactly by a double, so it is written without an exponent or a fraction.</summary>
        private const double _maxExactInteger = 9007199254740992D;



        private static void WriteLineStart(StringBuilder builder, bool indented, int level)
        {
            if (!indented)
                return;
            builder.Append(_newLine);
            for (var i = 0; i < level; i++)
                builder.Append(_indent);
        }
        /// <summary>Writes a string. Half of a surrogate pair cannot be encoded as UTF-8, so it is written as an escape sequence.</summary>
        private static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');
            for (var i = 0; i < text.Length; i++)
            {
                var character = text[i];
                switch (character)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\b':
                        builder.Append("\\b");
                        break;
                    case '\f':
                        builder.Append("\\f");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (char.IsHighSurrogate(character) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                            builder.Append(character).Append(text[++i]);
                        else if (character < ' ' || char.IsSurrogate(character))
                            builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(character);
                        break;
                }
            }
            builder.Append('"');
        }
        private static void WriteValue(StringBuilder builder, JsonValue value, bool indented, int level)
        {
            if (value.IsObject)
            {
                builder.Append('{');
                for (var i = 0; i < value.Members.Count; i++)
                {
                    if (i > 0)
                        builder.Append(',');
                    WriteLineStart(builder, indented, level + 1);
                    WriteString(builder, value.Members[i].Key);
                    builder.Append(indented ? ": " : ":");
                    WriteValue(builder, value.Members[i].Value, indented, level + 1);
                }
                if (value.Members.Count > 0)
                    WriteLineStart(builder, indented, level);
                builder.Append('}');
            }
            else if (value.IsArray)
            {
                builder.Append('[');
                for (var i = 0; i < value.Items.Count; i++)
                {
                    if (i > 0)
                        builder.Append(',');
                    WriteLineStart(builder, indented, level + 1);
                    WriteValue(builder, value.Items[i], indented, level + 1);
                }
                if (value.Items.Count > 0)
                    WriteLineStart(builder, indented, level);
                builder.Append(']');
            }
            else if (value.IsString)
                WriteString(builder, value.ToText());
            else
                builder.Append(value.IsNull ? "null" : value.ToText());
        }

        public static string FormatNumber(double number) => Math.Floor(number) == number && Math.Abs(number) < _maxExactInteger ? ((long)number).ToString(CultureInfo.InvariantCulture) : number.ToString("R", CultureInfo.InvariantCulture);
        public static string Write(JsonValue value, bool indented)
        {
            var builder = new StringBuilder();
            WriteValue(builder, value, indented, 0);
            return builder.ToString();
        }
    }
}