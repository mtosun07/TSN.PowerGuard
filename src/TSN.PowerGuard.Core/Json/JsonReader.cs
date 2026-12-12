using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TSN.PowerGuard.Json
{
    internal sealed class JsonReader
    {
        private JsonReader(string text)
        {
            _text = text;
            _position = text.Length > 0 && text[0] == _byteOrderMark ? 1 : 0;
        }



        /// <summary>
        /// The deepest nesting of arrays and objects that is accepted. Text is also read from the named pipe, so the
        /// limit keeps a hostile document from exhausting the stack.
        /// </summary>
        private const int _maxDepth = 64;
        private const char _byteOrderMark = (char)0xFEFF;

        private readonly string _text;
        private int _position;
        private int _depth;



        private FormatException Error(string message) => new FormatException(string.Format(CultureInfo.InvariantCulture, "{0} (position {1}).", message, _position));
        private void SkipWhiteSpace()
        {
            while (_position < _text.Length && (_text[_position] == ' ' || _text[_position] == '\t' || _text[_position] == '\n' || _text[_position] == '\r'))
                _position++;
        }
        private bool TryConsume(char character)
        {
            SkipWhiteSpace();
            if (_position >= _text.Length || _text[_position] != character)
                return false;
            _position++;
            return true;
        }
        private void Enter()
        {
            if (++_depth > _maxDepth)
                throw Error("The document is nested too deeply");
            _position++;
        }
        private JsonValue ReadValue()
        {
            SkipWhiteSpace();
            if (_position >= _text.Length)
                throw Error("A value was expected");
            switch (_text[_position])
            {
                case '{':
                    return ReadObject();
                case '[':
                    return ReadArray();
                case '"':
                    return JsonValue.FromString(ReadString());
                case 't':
                    return ReadLiteral("true", JsonValue.FromBoolean(true));
                case 'f':
                    return ReadLiteral("false", JsonValue.FromBoolean(false));
                case 'n':
                    return ReadLiteral("null", JsonValue.Null);
                default:
                    return ReadNumber();
            }
        }
        private JsonValue ReadObject()
        {
            var members = new List<KeyValuePair<string, JsonValue>>();
            Enter();
            if (!TryConsume('}'))
                do
                {
                    SkipWhiteSpace();
                    if (_position >= _text.Length || _text[_position] != '"')
                        throw Error("A member name was expected");
                    var name = ReadString();
                    if (!TryConsume(':'))
                        throw Error("':' was expected");
                    members.Add(new KeyValuePair<string, JsonValue>(name, ReadValue()));
                }
                while (TryConsume(',') || (TryConsume('}') ? false : throw Error("',' or '}' was expected")));
            _depth--;
            return JsonValue.FromObject(members);
        }
        private JsonValue ReadArray()
        {
            var items = new List<JsonValue>();
            Enter();
            if (!TryConsume(']'))
                do
                    items.Add(ReadValue());
                while (TryConsume(',') || (TryConsume(']') ? false : throw Error("',' or ']' was expected")));
            _depth--;
            return JsonValue.FromArray(items);
        }
        private string ReadString()
        {
            var builder = new StringBuilder();
            _position++;
            while (true)
            {
                if (_position >= _text.Length)
                    throw Error("The string is not terminated");
                var character = _text[_position++];
                if (character == '"')
                    return builder.ToString();
                if (character < ' ')
                    throw Error("A control character must be escaped");
                builder.Append(character == '\\' ? ReadEscape() : character);
            }
        }
        private char ReadEscape()
        {
            if (_position >= _text.Length)
                throw Error("The string is not terminated");
            switch (_text[_position++])
            {
                case '"':
                    return '"';
                case '\\':
                    return '\\';
                case '/':
                    return '/';
                case 'b':
                    return '\b';
                case 'f':
                    return '\f';
                case 'n':
                    return '\n';
                case 'r':
                    return '\r';
                case 't':
                    return '\t';
                case 'u':
                    if (_position + 4 > _text.Length || !ushort.TryParse(_text.Substring(_position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                        throw Error("Four hexadecimal digits were expected");
                    _position += 4;
                    return (char)code;
                default:
                    _position--;
                    throw Error("The escape sequence is not valid");
            }
        }
        private JsonValue ReadLiteral(string literal, JsonValue value)
        {
            if (string.CompareOrdinal(_text, _position, literal, 0, literal.Length) != 0)
                throw Error("The value is not valid");
            _position += literal.Length;
            return value;
        }
        private JsonValue ReadNumber()
        {
            var start = _position;
            if (_position < _text.Length && _text[_position] == '-')
                _position++;
            var integerStart = _position;
            var integerDigits = SkipDigits();
            if (integerDigits == 0 || (integerDigits > 1 && _text[integerStart] == '0'))
            {
                _position = start;
                throw Error("The value is not valid");
            }
            if (_position < _text.Length && _text[_position] == '.')
            {
                _position++;
                if (SkipDigits() == 0)
                    throw Error("A digit was expected");
            }
            if (_position < _text.Length && (_text[_position] == 'e' || _text[_position] == 'E'))
            {
                _position++;
                if (_position < _text.Length && (_text[_position] == '+' || _text[_position] == '-'))
                    _position++;
                if (SkipDigits() == 0)
                    throw Error("A digit was expected");
            }
            return double.TryParse(_text.Substring(start, _position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && !double.IsInfinity(number) ? JsonValue.FromNumber(number) : throw Error("The number is out of range");
        }
        private int SkipDigits()
        {
            var start = _position;
            while (_position < _text.Length && _text[_position] >= '0' && _text[_position] <= '9')
                _position++;
            return _position - start;
        }

        public static JsonValue Read(string text)
        {
            var reader = new JsonReader(text);
            var value = reader.ReadValue();
            reader.SkipWhiteSpace();
            return reader._position == text.Length ? value : throw reader.Error("Unexpected text after the value");
        }
    }
}