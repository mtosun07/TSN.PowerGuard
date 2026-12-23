using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Tests.Json
{
    [TestClass]
    public sealed class JsonValueTests
    {
        private static KeyValuePair<string, JsonValue> Member(string name, JsonValue value) => new KeyValuePair<string, JsonValue>(name, value);

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow("{")]
        [DataRow("[1,]")]
        [DataRow("{\"a\":1,}")]
        [DataRow("{\"a\" 1}")]
        [DataRow("{a:1}")]
        [DataRow("{\"a\":1 \"b\":2}")]
        [DataRow("[1 2]")]
        [DataRow("01")]
        [DataRow("-")]
        [DataRow("1.")]
        [DataRow(".5")]
        [DataRow("1e")]
        [DataRow("1e999")]
        [DataRow("+1")]
        [DataRow("tru")]
        [DataRow("True")]
        [DataRow("nulll")]
        [DataRow("\"abc")]
        [DataRow("\"a\\x\"")]
        [DataRow("\"a\\u12G4\"")]
        [DataRow("\"a\\u12\"")]
        [DataRow("\"line\nbreak\"")]
        [DataRow("'single'")]
        [DataRow("1 2")]
        [DataRow("{} x")]
        public void TryParse_InvalidText_ReturnsFalse(string text)
        {
            Assert.IsFalse(JsonValue.TryParse(text, out var value));
            Assert.IsNull(value);
        }
        [TestMethod] public void TryParse_Null_ReturnsFalse() => Assert.IsFalse(JsonValue.TryParse(null, out _));
        [TestMethod] public void Parse_Null_ThrowsArgumentNullException() => Assert.AreEqual("text", Assert.ThrowsException<ArgumentNullException>(() => JsonValue.Parse(null)).ParamName);
        [TestMethod] public void Parse_InvalidText_ReportsThePosition() => StringAssert.Contains(Assert.ThrowsException<FormatException>(() => JsonValue.Parse("[1, x]")).Message, "position 4", StringComparison.Ordinal);
        [TestMethod]
        public void Parse_NestingAtTheLimit_IsAccepted()
        {
            var value = JsonValue.Parse(new string('[', 64) + new string(']', 64));
            Assert.IsTrue(value.IsArray);
            Assert.AreEqual(1, value.Items.Count);
        }
        [TestMethod] public void Parse_NestingBeyondTheLimit_ThrowsFormatException() => Assert.ThrowsException<FormatException>(() => JsonValue.Parse(new string('[', 65) + new string(']', 65)));
        [TestMethod] public void Parse_SiblingContainers_DoNotAccumulateDepth() => Assert.AreEqual(200, JsonValue.Parse("[" + string.Join(",", Enumerable.Repeat("[[]]", 200)) + "]").Items.Count);
        [TestMethod]
        public void Parse_LeadingByteOrderMarkAndWhiteSpace_AreIgnored()
        {
            var value = JsonValue.Parse((char)0xFEFF + " \r\n\t{ \"a\" : [ true , false , null ] } \r\n");
            Assert.IsTrue(value.IsObject);
            Assert.AreEqual(3, value["a"].Items.Count);
            Assert.IsTrue(value["a"].Items[2].IsNull);
        }
        [TestMethod]
        public void Parse_EscapeSequences_AreDecoded()
        {
            var value = JsonValue.Parse("\"q\\\" b\\\\ s\\/ \\b\\f\\n\\r\\t \\u0041\\u00e7\\u003c\\u0027\"");
            Assert.AreEqual("q\" b\\ s/ \b\f\n\r\t Aç<'", value.ToText());
        }
        [TestMethod]
        [DataRow("0", 0D)]
        [DataRow("-0", 0D)]
        [DataRow("10", 10D)]
        [DataRow("-12.5", -12.5D)]
        [DataRow("1e3", 1000D)]
        [DataRow("1.5E-2", 0.015D)]
        [DataRow("2E+2", 200D)]
        public void Parse_Number_HasTheExpectedValue(string text, double expected)
        {
            Assert.IsTrue(JsonValue.Parse(text).TryGetNumber(out var number));
            Assert.AreEqual(expected, number);
        }
        [TestMethod]
        public void Parse_DuplicateMemberName_LookupReturnsTheLastAndOrderIsKept()
        {
            var value = JsonValue.Parse("{\"b\":1,\"a\":2,\"b\":3}");
            Assert.AreEqual("3", value["b"].ToText());
            CollectionAssert.AreEqual(new[] { "b", "a", "b" }, value.Members.Select(x => x.Key).ToArray());
        }
        [TestMethod]
        public void Indexer_MemberNamesDifferingOnlyInCase_AreDistinct()
        {
            var value = JsonValue.Parse("{\"title\":1,\"TITLE\":2,\"TİTLE\":3}");
            Assert.AreEqual("1", value["title"].ToText());
            Assert.AreEqual("2", value["TITLE"].ToText());
            Assert.IsNull(value["Title"]);
        }
        [TestMethod]
        public void Indexer_MissingMemberOrNotAnObject_ReturnsNull()
        {
            Assert.IsNull(JsonValue.Parse("{\"a\":1}")["b"]);
            Assert.IsNull(JsonValue.Parse("[1]")["a"]);
            Assert.IsNull(JsonValue.FromString("a")["a"]);
        }
        [TestMethod] public void Indexer_NullName_ThrowsArgumentNullException() => Assert.ThrowsException<ArgumentNullException>(() => JsonValue.Null[null]);
        [TestMethod]
        [DataRow("true", true, true)]
        [DataRow("false", true, false)]
        [DataRow("1", true, true)]
        [DataRow("0", true, false)]
        [DataRow("-2.5", true, true)]
        [DataRow("\"TRUE\"", true, true)]
        [DataRow("\"False\"", true, false)]
        [DataRow("\"yes\"", false, false)]
        [DataRow("\"\"", false, false)]
        [DataRow("null", false, false)]
        [DataRow("[]", false, false)]
        [DataRow("{}", false, false)]
        public void TryGetBoolean_ConvertsOnlyUnambiguousValues(string json, bool expectedResult, bool expectedValue)
        {
            Assert.AreEqual(expectedResult, JsonValue.Parse(json).TryGetBoolean(out var value));
            Assert.AreEqual(expectedValue, value);
        }
        [TestMethod]
        [DataRow("15", true, 15)]
        [DataRow("-7", true, -7)]
        [DataRow("15.0", true, 15)]
        [DataRow("1e2", true, 100)]
        [DataRow("2147483647", true, int.MaxValue)]
        [DataRow("-2147483648", true, int.MinValue)]
        [DataRow("2147483648", false, 0)]
        [DataRow("-2147483649", false, 0)]
        [DataRow("15.5", false, 0)]
        [DataRow("\"42\"", true, 42)]
        [DataRow("\" 42 \"", true, 42)]
        [DataRow("\"4.2\"", false, 0)]
        [DataRow("\"abc\"", false, 0)]
        [DataRow("true", false, 0)]
        [DataRow("null", false, 0)]
        public void TryGetInt32_AcceptsOnlyWholeNumbersInRange(string json, bool expectedResult, int expectedValue)
        {
            Assert.AreEqual(expectedResult, JsonValue.Parse(json).TryGetInt32(out var value));
            Assert.AreEqual(expectedValue, value);
        }
        [TestMethod]
        public void ToText_NonScalarValues_ReturnNull()
        {
            Assert.IsNull(JsonValue.Null.ToText());
            Assert.IsNull(JsonValue.Parse("[1]").ToText());
            Assert.IsNull(JsonValue.Parse("{\"a\":1}").ToText());
        }
        [TestMethod]
        [DataRow(0D, "0")]
        [DataRow(-3D, "-3")]
        [DataRow(1024D, "1024")]
        [DataRow(0.5D, "0.5")]
        [DataRow(1e21D, "1E+21")]
        [DataRow(9007199254740991D, "9007199254740991")]
        public void ToString_Number_IsWrittenInInvariantForm(double number, string expected) => Assert.AreEqual(expected, JsonValue.FromNumber(number).ToString());
        [TestMethod]
        public void ToString_NumberUnderACommaDecimalCulture_UsesADecimalPoint()
        {
            var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            try
            {
                Assert.AreEqual("[1.5]", JsonValue.Parse("[1.5]").ToString());
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
            }
        }
        [TestMethod]
        [DataRow(double.NaN)]
        [DataRow(double.PositiveInfinity)]
        [DataRow(double.NegativeInfinity)]
        public void FromNumber_NotFinite_ThrowsArgumentOutOfRangeException(double number) => Assert.ThrowsException<ArgumentOutOfRangeException>(() => JsonValue.FromNumber(number));
        [TestMethod]
        public void ToString_String_EscapesQuotesBackslashesAndControlCharactersOnly()
        {
            var text = JsonValue.FromString("a\"b\\c/\b\f\n\r\t\u0001\u001f çğ<>&'").ToString();
            Assert.AreEqual("\"a\\\"b\\\\c/\\b\\f\\n\\r\\t\\u0001\\u001f çğ<>&'\"", text);
        }
        [TestMethod]
        public void ToString_AnyString_RoundTripsThroughParse()
        {
            var original = string.Concat(Enumerable.Range(0, 0x250).Select(x => (char)x)) + char.ConvertFromUtf32(0x1F600) + (char)0x2028;
            Assert.AreEqual(original, JsonValue.Parse(JsonValue.FromString(original).ToString()).ToText());
        }
        [TestMethod]
        public void ToString_HalfOfASurrogatePair_IsEscapedSoThatTheTextCanBeEncoded()
        {
            var lone = "a" + (char)0xD83D + "b" + (char)0xDE00;
            var text = JsonValue.FromString(lone + char.ConvertFromUtf32(0x1F600)).ToString();
            Assert.AreEqual("\"a\\ud83db\\ude00" + char.ConvertFromUtf32(0x1F600) + "\"", text);
            Assert.AreEqual(lone + char.ConvertFromUtf32(0x1F600), JsonValue.Parse(text).ToText());
        }
        [TestMethod]
        public void ToString_Compact_HasNoWhiteSpace()
        {
            var value = JsonValue.FromObject(new[] { Member("a", JsonValue.FromArray(new[] { JsonValue.FromNumber(1), JsonValue.FromBoolean(true), null })), Member("b", JsonValue.FromString(null)), Member("c", JsonValue.FromObject(Array.Empty<KeyValuePair<string, JsonValue>>())) });
            Assert.AreEqual("{\"a\":[1,true,null],\"b\":null,\"c\":{}}", value.ToString());
        }
        [TestMethod]
        public void ToString_Indented_WritesEachMemberOnItsOwnLine()
        {
            var value = JsonValue.Parse("{\"a\":[1,{\"b\":false}],\"c\":[],\"d\":{}}");
            Assert.AreEqual("{\r\n  \"a\": [\r\n    1,\r\n    {\r\n      \"b\": false\r\n    }\r\n  ],\r\n  \"c\": [],\r\n  \"d\": {}\r\n}", value.ToString(true));
        }
        [TestMethod] public void FromObject_MemberWithoutName_ThrowsArgumentException() => Assert.ThrowsException<ArgumentException>(() => JsonValue.FromObject(new[] { Member(null, JsonValue.Null) }));
        [TestMethod]
        public void FromArray_SourceChangedAfterwards_DoesNotChangeTheValue()
        {
            var source = new List<JsonValue> { JsonValue.FromNumber(1) };
            var value = JsonValue.FromArray(source);
            source.Add(JsonValue.FromNumber(2));
            Assert.AreEqual(1, value.Items.Count);
        }
    }
}