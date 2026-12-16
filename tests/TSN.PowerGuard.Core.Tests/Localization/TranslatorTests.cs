using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Json;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Logging;

namespace TSN.PowerGuard.Tests.Localization
{
    [TestClass]
    public sealed class TranslatorTests
    {
        private static readonly CultureInfo _english = CultureInfo.GetCultureInfo("en-US");
        private static readonly CultureInfo _turkish = CultureInfo.GetCultureInfo("tr-TR");



        private static TemporaryFolder CreateLanguages()
        {
            var folder = new TemporaryFolder();
            File.WriteAllText(folder.Combine("en.json"), "{\"_language\":\"English\",\"greeting\":\"Hello {0}\",\"only.english\":\"English only\",\"TITLE\":\"upper\",\"title\":\"lower\",\"event.PG1002\":\"Armed: {0}\",\"number\":\"{0:N1}\"}", new UTF8Encoding(false));
            File.WriteAllText(folder.Combine("tr.json"), "{\"_language\":\"Türkçe\",\"greeting\":\"Merhaba {0}\",\"broken\":\"{0} ve {1} ve {\",\"event.PG1002\":\"Etkin: {0}\",\"number\":\"{0:N1}\"}", new UTF8Encoding(true));
            File.WriteAllText(folder.Combine("pt-BR.json"), "{\"greeting\":\"Olá {0}\"}", new UTF8Encoding(false));
            File.WriteAllText(folder.Combine("xx.json"), "not json");
            File.WriteAllText(folder.Combine("notes.txt"), "{}");
            return folder;
        }
        private static Dictionary<string, string> ReadShippedLanguage(string code) => JsonValue.Parse(File.ReadAllText(Path.Combine(AppPaths.LanguageDirectory, code + ".json"), Encoding.UTF8)).Members.ToDictionary(x => x.Key, x => x.Value.ToText(), StringComparer.Ordinal);
        private static int[] GetPlaceholders(string text)
        {
            var indexes = new SortedSet<int>();
            for (var i = 0; i < text.Length - 2; i++)
                if (text[i] == '{' && char.IsDigit(text[i + 1]))
                    indexes.Add(text[i + 1] - '0');
            return indexes.ToArray();
        }

        [TestMethod]
        public void GetAvailableLanguages_Folder_ListsReadableJsonFilesOrderedByCode()
        {
            using (var folder = CreateLanguages())
            {
                var languages = Translator.GetAvailableLanguages(folder.Path);
                CollectionAssert.AreEqual(new[] { "en", "pt-BR", "tr" }, languages.Select(x => x.Code).ToArray());
                CollectionAssert.AreEqual(new[] { "English", "pt-BR", "Türkçe" }, languages.Select(x => x.Name).ToArray());
            }
        }
        [TestMethod]
        public void GetAvailableLanguages_MissingFolder_ReturnsAnEmptyList()
        {
            using (var folder = new TemporaryFolder())
                Assert.AreEqual(0, Translator.GetAvailableLanguages(folder.Combine("missing")).Count);
        }
        [TestMethod]
        [DataRow("tr", "en-US", "tr")]
        [DataRow("TR", "en-US", "tr")]
        [DataRow("PT-br", "en-US", "pt-BR")]
        [DataRow("auto", "tr-TR", "tr")]
        [DataRow("AUTO", "tr-TR", "tr")]
        [DataRow(null, "tr-TR", "tr")]
        [DataRow("", "tr-TR", "tr")]
        [DataRow("de", "tr-TR", "tr")]
        [DataRow("auto", "pt-BR", "pt-BR")]
        [DataRow("auto", "pt-PT", "en")]
        [DataRow("auto", "de-DE", "en")]
        [DataRow("auto", "en-GB", "en")]
        public void ResolveLanguageCode_PreferredThenCultureThenEnglish_IsChosen(string preferred, string culture, string expected) => Assert.AreEqual(expected, Translator.ResolveLanguageCode(new[] { "en", "pt-BR", "tr" }, preferred, CultureInfo.GetCultureInfo(culture)));
        [TestMethod]
        public void ResolveLanguageCode_UnderTheTurkishCulture_MatchesCodesWithDottedAndDotlessI()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = _turkish;
            try
            {
                Assert.AreEqual("it", Translator.ResolveLanguageCode(new[] { "en", "it" }, "IT", _english));
                Assert.AreEqual("fi-FI", Translator.ResolveLanguageCode(new[] { "en", "fi-FI" }, "FI-fi", _english));
                Assert.AreEqual("tr", Translator.ResolveLanguageCode(new[] { "en", "tr" }, "auto", _turkish));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }
        [TestMethod] public void ResolveLanguageCode_NoLanguageFiles_ReturnsEnglish() => Assert.AreEqual("en", Translator.ResolveLanguageCode(Array.Empty<string>(), "tr", _turkish));
        [TestMethod]
        public void Load_SelectedLanguage_FallsBackToEnglishPerKey()
        {
            using (var folder = CreateLanguages())
            {
                var translator = Translator.Load(folder.Path, "tr", _english);
                Assert.AreEqual("tr", translator.LanguageCode);
                Assert.AreEqual("Merhaba Dünya", translator.Format("greeting", "Dünya"));
                Assert.AreEqual("English only", translator["only.english"]);
                Assert.AreEqual("Türkçe", translator["_language"]);
            }
        }
        [TestMethod]
        public void Load_UnknownPreferredLanguage_FollowsTheUserInterfaceCulture()
        {
            using (var folder = CreateLanguages())
            {
                Assert.AreEqual("Merhaba x", Translator.Load(folder.Path, "de", _turkish).Format("greeting", "x"));
                Assert.AreEqual("Hello x", Translator.Load(folder.Path, "de", CultureInfo.GetCultureInfo("de-DE")).Format("greeting", "x"));
            }
        }
        [TestMethod]
        public void Load_MissingFolder_ReturnsKeysAsTexts()
        {
            using (var folder = new TemporaryFolder())
            {
                var translator = Translator.Load(folder.Combine("missing"), "tr", _turkish);
                Assert.AreEqual("en", translator.LanguageCode);
                Assert.AreEqual("some.key", translator.Format("some.key", 1, 2));
                Assert.IsFalse(translator.Contains("some.key"));
                Assert.IsFalse(translator.TryFormatEvent(EventIds.ArmedByResponse, new object[] { "x" }, out var description));
                Assert.IsNull(description);
            }
        }
        [TestMethod]
        public void Indexer_KeysDifferingOnlyInCase_AreDistinctUnderTheTurkishCulture()
        {
            using (var folder = CreateLanguages())
            {
                var previous = Thread.CurrentThread.CurrentCulture;
                Thread.CurrentThread.CurrentCulture = _turkish;
                try
                {
                    var translator = Translator.Load(folder.Path, "en", _english);
                    Assert.AreEqual("upper", translator["TITLE"]);
                    Assert.AreEqual("lower", translator["title"]);
                    Assert.AreEqual("TİTLE", translator["TİTLE"]);
                    Assert.AreEqual("Title", translator["Title"]);
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = previous;
                }
            }
        }
        [TestMethod]
        public void Format_ValuesThatDoNotFitThePlaceholders_ReturnsTheStoredText()
        {
            using (var folder = CreateLanguages())
            {
                var translator = Translator.Load(folder.Path, "tr", _english);
                Assert.AreEqual("{0} ve {1} ve {", translator.Format("broken", "a", "b"));
                Assert.AreEqual("Merhaba {0}", translator.Format("greeting"));
                Assert.AreEqual("Merhaba {0}", translator.Format(new LocalizedText("greeting")));
                Assert.AreEqual("Merhaba a", translator.Format(new LocalizedText("greeting", "a", "unused")));
            }
        }
        [TestMethod]
        public void Format_Numbers_UseTheCurrentCulture()
        {
            using (var folder = CreateLanguages())
            {
                var previous = Thread.CurrentThread.CurrentCulture;
                Thread.CurrentThread.CurrentCulture = _turkish;
                try
                {
                    Assert.AreEqual("1.234,5", Translator.Load(folder.Path, "en", _english).Format("number", 1234.5));
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = previous;
                }
            }
        }
        [TestMethod]
        public void TryFormatEvent_KnownAndUnknownIdentifier_UsesTheEventPrefix()
        {
            using (var folder = CreateLanguages())
            {
                var translator = Translator.Load(folder.Path, "tr", _english);
                Assert.IsTrue(translator.TryFormatEvent("PG1002", new[] { "Modem" }, out var known));
                Assert.AreEqual("Etkin: Modem", known);
                Assert.IsFalse(translator.TryFormatEvent("PG9999", new[] { "Modem" }, out var unknown));
                Assert.IsNull(unknown);
                Assert.IsFalse(translator.TryFormatEvent("greeting", new[] { "Modem" }, out _));
            }
        }
        [TestMethod]
        public void Members_NullArguments_ThrowArgumentNullException()
        {
            using (var folder = CreateLanguages())
            {
                var translator = Translator.Load(folder.Path, "en", _english);
                Assert.ThrowsException<ArgumentNullException>(() => translator[null]);
                Assert.ThrowsException<ArgumentNullException>(() => translator.Format((LocalizedText)null));
                Assert.ThrowsException<ArgumentNullException>(() => translator.TryFormatEvent(null, null, out _));
                Assert.ThrowsException<ArgumentNullException>(() => Translator.ResolveLanguageCode(null, "en", _english));
                Assert.ThrowsException<ArgumentNullException>(() => Translator.ResolveLanguageCode(new[] { "en" }, "en", null));
            }
        }
        [TestMethod]
        public void LocalizedText_ArgumentsArrayChangedAfterwards_DoesNotChangeTheText()
        {
            var arguments = new object[] { "a" };
            var text = new LocalizedText("key", arguments);
            arguments[0] = "b";
            Assert.AreEqual("a", text.Arguments[0]);
            Assert.AreEqual(0, new LocalizedText("key", null).Arguments.Count);
        }
        [TestMethod]
        public void ShippedLanguages_EnglishAndTurkish_HaveTheSameKeysAndPlaceholders()
        {
            var english = ReadShippedLanguage("en");
            var turkish = ReadShippedLanguage("tr");
            CollectionAssert.AreEqual(english.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray(), turkish.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray());
            foreach (var pair in english)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(turkish[pair.Key]), pair.Key);
                CollectionAssert.AreEqual(GetPlaceholders(pair.Value), GetPlaceholders(turkish[pair.Key]), pair.Key);
            }
        }
        [TestMethod]
        public void ShippedLanguages_EveryEventIdentifier_HasADescription()
        {
            var identifiers = typeof(EventIds).GetFields().Select(x => (string)x.GetRawConstantValue()).ToArray();
            Assert.AreEqual(identifiers.Length, identifiers.Distinct(StringComparer.Ordinal).Count());
            foreach (var code in new[] { "en", "tr" })
            {
                var texts = ReadShippedLanguage(code);
                foreach (var identifier in identifiers)
                    Assert.IsTrue(texts.ContainsKey("event." + identifier), code + " " + identifier);
                CollectionAssert.AreEqual(identifiers.OrderBy(x => x, StringComparer.Ordinal).ToArray(), texts.Keys.Where(x => x.StartsWith("event.", StringComparison.Ordinal)).Select(x => x.Substring(6)).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            }
        }
        [TestMethod]
        public void ShippedLanguages_EverySetting_HasALabelAndAHelpText()
        {
            foreach (var code in new[] { "en", "tr" })
            {
                var texts = ReadShippedLanguage(code);
                foreach (var definition in SettingCatalog.All)
                {
                    Assert.IsTrue(texts.ContainsKey("setting." + definition.Key + ".label"), code + " " + definition.Key);
                    Assert.IsTrue(texts.ContainsKey("setting." + definition.Key + ".help"), code + " " + definition.Key);
                }
            }
        }
        [TestMethod]
        public void ShippedLanguages_EveryValidationMessage_HasAText()
        {
            var settings = new PowerGuardSettings
            {
                ForceShutdownAtUpsLimit = true,
                UpsLimitMarginSeconds = 600,
                UpsRuntimeSeconds = 30,
                Devices = new[]
                {
                    new PowerDevice("d1", "a", true, false, null, null, false, null, null, false, null),
                    new PowerDevice("d2", "b", true, true, "x", "missing", true, "", "bad", true, ""),
                    new PowerDevice("d3", "c", false, true, "192.168.0.1", null, false, null, null, false, null),
                    new PowerDevice("d4", "d", false, true, "192.168.0.1", null, false, null, null, false, null)
                },
                Networks = new[]
                {
                    new MonitoredNetwork("n1", "w", NetworkTargetKind.Wifi, "", "", true),
                    new MonitoredNetwork("n2", "e", NetworkTargetKind.Ethernet, "", "", true)
                },
                InternetProbeAddresses = new[] { "bad" }
            };
            var notes = new PowerGuardSettings { OutageSeconds = 10, UpsRuntimeSeconds = 30, Devices = new[] { new PowerDevice("d1", "a", true, false, null, null, true, "p", null, false, null) } };
            var keys = SettingsValidator.Validate(settings).Errors.Concat(SettingsValidator.Validate(notes).Notes).Select(x => x.Key).Distinct(StringComparer.Ordinal).ToArray();
            Assert.IsTrue(keys.Length >= 13);
            foreach (var code in new[] { "en", "tr" })
                foreach (var key in keys)
                    Assert.IsTrue(ReadShippedLanguage(code).ContainsKey(key), code + " " + key);
        }
    }
}