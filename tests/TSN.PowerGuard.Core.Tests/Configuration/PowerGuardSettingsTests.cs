using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Tests.Configuration
{
    [TestClass]
    public sealed class PowerGuardSettingsTests
    {
        [TestMethod]
        public void Constructor_NewSettings_HoldTheDocumentedDefaults()
        {
            var settings = new PowerGuardSettings();
            Assert.AreEqual(PowerGuardSettings.AutomaticLanguage, settings.Language);
            Assert.IsTrue(settings.Enabled);
            Assert.IsFalse(settings.TestMode);
            Assert.IsFalse(settings.ForceShutdownAtUpsLimit);
            Assert.AreEqual(60, settings.UpsLimitMarginSeconds);
            Assert.IsTrue(settings.ForceCloseApplications);
            Assert.AreEqual(120, settings.ManualReminderSeconds);
            Assert.AreEqual(0, settings.Uplinks.Count);
            Assert.AreEqual(0, settings.Witnesses.Count);
        }
        [TestMethod]
        public void Catalog_EveryScalarProperty_HasADefinitionWithItsDefaultInsideItsRange()
        {
            var properties = typeof(PowerGuardSettings).GetProperties().Where(x => x.PropertyType == typeof(int) || x.PropertyType == typeof(bool) || x.PropertyType == typeof(string)).Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(properties, SettingCatalog.All.Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            foreach (var definition in SettingCatalog.All.Where(x => x.Kind == SettingKind.Number))
                Assert.IsTrue(definition.Minimum <= definition.DefaultNumber && definition.DefaultNumber <= definition.Maximum, definition.Key);
        }
        [TestMethod]
        [DataRow(1, 2)]
        [DataRow(2, 2)]
        [DataRow(300, 300)]
        [DataRow(301, 300)]
        [DataRow(int.MinValue, 2)]
        [DataRow(int.MaxValue, 300)]
        public void PollSeconds_ValueOutsideTheRange_IsLimitedToTheNearestEnd(int assigned, int expected) => Assert.AreEqual(expected, new PowerGuardSettings { PollSeconds = assigned }.PollSeconds);
        [TestMethod]
        [DataRow(null, "auto")]
        [DataRow("", "auto")]
        [DataRow("  ", "auto")]
        [DataRow(" tr ", "tr")]
        public void Language_NullOrWhiteSpace_BecomesAutomatic(string assigned, string expected) => Assert.AreEqual(expected, new PowerGuardSettings { Language = assigned }.Language);
        [TestMethod]
        public void FromJson_MissingWrongTypedAndOutOfRangeValues_FallBackPerSetting()
        {
            var settings = PowerGuardSettings.FromJson(JsonValue.Parse("{\"PollSeconds\":\"15\",\"Enabled\":0,\"TestMode\":\"True\",\"OutageSeconds\":\"abc\",\"WarningSeconds\":5,\"UpsRuntimeSeconds\":99999,\"BeepEnabled\":\"maybe\",\"FailoverSeconds\":12.5,\"Language\":\"tr\",\"Unknown\":[1,2]}"));
            Assert.AreEqual(15, settings.PollSeconds);
            Assert.IsFalse(settings.Enabled);
            Assert.IsTrue(settings.TestMode);
            Assert.AreEqual(90, settings.OutageSeconds);
            Assert.AreEqual(10, settings.WarningSeconds);
            Assert.AreEqual(7200, settings.UpsRuntimeSeconds);
            Assert.IsTrue(settings.BeepEnabled);
            Assert.AreEqual(15, settings.FailoverSeconds);
            Assert.AreEqual("tr", settings.Language);
            Assert.AreEqual(1000, settings.PingTimeoutMs);
        }
        [TestMethod]
        public void FromJson_Uplinks_ReadsEachEntryAndDropsWhatIsNotAnObject()
        {
            var settings = PowerGuardSettings.FromJson(JsonValue.Parse("{\"Uplinks\":[null,5,{\"Name\":\"Modem\",\"Address\":\"192.168.0.1\",\"Connection\":\"WIFI\",\"WifiProfile\":\"Home\",\"Enabled\":true},{\"Name\":\"Repeater\",\"Address\":\"192.168.0.2\",\"Connection\":\"cable\"},{\"Address\":\"192.168.0.3\",\"Connection\":\"ethernet\",\"Enabled\":\"true\"}]}"));
            Assert.AreEqual(3, settings.Uplinks.Count);
            Assert.AreEqual("Modem", settings.Uplinks[0].Name);
            Assert.AreEqual("192.168.0.1", settings.Uplinks[0].Address);
            Assert.AreEqual(ConnectionKind.Wifi, settings.Uplinks[0].Connection);
            Assert.AreEqual("Home", settings.Uplinks[0].WifiProfile);
            Assert.IsTrue(settings.Uplinks[0].Enabled);
            Assert.AreEqual(ConnectionKind.Automatic, settings.Uplinks[1].Connection);
            Assert.IsFalse(settings.Uplinks[1].Enabled);
            Assert.AreEqual(string.Empty, settings.Uplinks[1].WifiProfile);
            Assert.AreEqual(string.Empty, settings.Uplinks[2].Name);
            Assert.AreEqual(ConnectionKind.Ethernet, settings.Uplinks[2].Connection);
            Assert.IsTrue(settings.Uplinks[2].Enabled);
        }
        [TestMethod]
        public void FromJson_SingleDeviceWrittenAsAnObject_IsReadAsAListOfOne()
        {
            var settings = PowerGuardSettings.FromJson(JsonValue.Parse("{\"Uplinks\":{\"Name\":\"Modem\",\"Address\":\"192.168.0.1\",\"Enabled\":true},\"Witnesses\":{\"Name\":\"Camera\",\"Address\":\"192.168.0.9\",\"Enabled\":true}}"));
            Assert.AreEqual("Modem", settings.Uplinks.Single().Name);
            Assert.AreEqual("192.168.0.9", settings.Witnesses.Single().Address);
        }
        [TestMethod]
        public void FromJson_EarlierFormatWithGatewayOnly_BecomesTheFirstConnectionPoint()
        {
            var uplink = PowerGuardSettings.FromJson(JsonValue.Parse("{\"Gateway\":\" 192.168.0.1 \"}")).Uplinks.Single();
            Assert.AreEqual("192.168.0.1", uplink.Address);
            Assert.AreEqual(ConnectionKind.Automatic, uplink.Connection);
            Assert.IsTrue(uplink.IsMonitored);
        }
        [TestMethod] public void FromJson_GatewayTogetherWithUplinks_IsIgnored() => Assert.AreEqual("10.0.0.1", PowerGuardSettings.FromJson(JsonValue.Parse("{\"Gateway\":\"192.168.0.1\",\"Uplinks\":[{\"Address\":\"10.0.0.1\"}]}")).Uplinks.Single().Address);
        [TestMethod] public void FromJson_EmptyGateway_AddsNoConnectionPoint() => Assert.AreEqual(0, PowerGuardSettings.FromJson(JsonValue.Parse("{\"Gateway\":\"  \"}")).Uplinks.Count);
        [TestMethod] public void FromJson_Null_ThrowsArgumentNullException() => Assert.ThrowsException<ArgumentNullException>(() => PowerGuardSettings.FromJson(null));
        [TestMethod]
        [DataRow("[]")]
        [DataRow("\"text\"")]
        [DataRow("null")]
        public void FromJson_NotAnObject_ThrowsFormatException(string json) => Assert.ThrowsException<FormatException>(() => PowerGuardSettings.FromJson(JsonValue.Parse(json)));
        [TestMethod]
        public void ToJson_NonDefaultValues_RoundTripThroughFromJson()
        {
            var original = new PowerGuardSettings { Language = "tr", Uplinks = new[] { new Uplink("Modem", "192.168.0.1", ConnectionKind.Wifi, "Ev Ağı", true), new Uplink("Kablo", "192.168.0.2", ConnectionKind.Ethernet, null, false) }, Witnesses = new[] { new Witness("Kamera", "192.168.0.9", true) } };
            foreach (var definition in SettingCatalog.All)
                if (definition.Kind == SettingKind.Number)
                    original.SetNumber(definition, definition.Maximum);
                else if (definition.Kind == SettingKind.Toggle)
                    original.SetToggle(definition, !definition.DefaultToggle);
            var copy = PowerGuardSettings.FromJson(JsonValue.Parse(original.ToJson().ToString(true)));
            Assert.AreEqual(original.ToJson().ToString(), copy.ToJson().ToString());
            Assert.AreEqual("tr", copy.Language);
            Assert.AreEqual(300, copy.PollSeconds);
            Assert.IsFalse(copy.Enabled);
            Assert.IsTrue(copy.ForceShutdownAtUpsLimit);
            Assert.AreEqual("Ev Ağı", copy.Uplinks[0].WifiProfile);
            Assert.AreEqual(ConnectionKind.Ethernet, copy.Uplinks[1].Connection);
            Assert.IsFalse(copy.Uplinks[1].Enabled);
            Assert.AreEqual("Kamera", copy.Witnesses[0].Name);
        }
        [TestMethod]
        public void ToJson_Members_AreWrittenInCatalogOrderFollowedByTheDeviceLists()
        {
            var keys = new PowerGuardSettings().ToJson().Members.Select(x => x.Key).ToArray();
            CollectionAssert.AreEqual(SettingCatalog.All.Select(x => x.Key).Concat(new[] { "Uplinks", "Witnesses" }).ToArray(), keys);
            Assert.AreEqual("Language", keys[0]);
        }
        [TestMethod]
        public void ToJson_Uplink_UsesTheStoredConnectionCodes()
        {
            var json = new PowerGuardSettings { Uplinks = new[] { new Uplink("a", "1.1.1.1", ConnectionKind.Automatic, null, true), new Uplink("b", "1.1.1.2", ConnectionKind.Wifi, "p", true), new Uplink("c", "1.1.1.3", ConnectionKind.Ethernet, null, true), new Uplink("d", "1.1.1.4", ConnectionKind.None, null, true) } }.ToJson();
            CollectionAssert.AreEqual(new[] { "auto", "wifi", "ethernet", "auto" }, json["Uplinks"].Items.Select(x => x["Connection"].ToText()).ToArray());
        }
        [TestMethod]
        public void GetMonitoredUplinks_DisabledOrWithoutAddress_AreLeftOutAndOrderIsKept()
        {
            var settings = new PowerGuardSettings { Uplinks = new[] { new Uplink("off", "192.168.0.1", ConnectionKind.Automatic, null, false), new Uplink("second", "192.168.0.2", ConnectionKind.Automatic, null, true), null, new Uplink("empty", "", ConnectionKind.Automatic, null, true), new Uplink("fourth", "192.168.0.4", ConnectionKind.Automatic, null, true) }, Witnesses = new[] { new Witness("w1", null, true), new Witness("w2", "192.168.0.8", false), new Witness("w3", "192.168.0.9", true) } };
            CollectionAssert.AreEqual(new[] { "second", "fourth" }, settings.GetMonitoredUplinks().Select(x => x.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "w3" }, settings.GetMonitoredWitnesses().Select(x => x.Name).ToArray());
            Assert.AreEqual(4, settings.Uplinks.Count);
        }
        [TestMethod]
        public void Uplinks_SourceArrayChangedAfterwards_DoesNotChangeTheSettings()
        {
            var source = new[] { new Uplink("a", "192.168.0.1", ConnectionKind.Automatic, null, true) };
            var settings = new PowerGuardSettings { Uplinks = source };
            source[0] = new Uplink("b", "192.168.0.2", ConnectionKind.Automatic, null, true);
            Assert.AreEqual("a", settings.Uplinks[0].Name);
        }
        [TestMethod]
        public void ResetToDefaults_ChangedSettings_RestoresScalarsAndKeepsDevices()
        {
            var settings = new PowerGuardSettings { Language = "tr", Enabled = false, OutageSeconds = 30, Uplinks = new[] { new Uplink("a", "192.168.0.1", ConnectionKind.Automatic, null, true) }, Witnesses = new[] { new Witness("w", "192.168.0.9", true) } };
            settings.ResetToDefaults();
            Assert.AreEqual("auto", settings.Language);
            Assert.IsTrue(settings.Enabled);
            Assert.AreEqual(90, settings.OutageSeconds);
            Assert.AreEqual(1, settings.Uplinks.Count);
            Assert.AreEqual(1, settings.Witnesses.Count);
        }
        [TestMethod]
        public void GetNumber_DefinitionOfAnotherKindOrNotFromTheCatalog_ThrowsArgumentException()
        {
            var settings = new PowerGuardSettings();
            Assert.ThrowsException<ArgumentException>(() => settings.GetNumber(SettingCatalog.Find("Enabled")));
            Assert.ThrowsException<ArgumentException>(() => settings.GetToggle(SettingCatalog.Find("PollSeconds")));
            Assert.ThrowsException<ArgumentException>(() => settings.SetNumber(SettingCatalog.Find("Language"), 1));
            Assert.ThrowsException<ArgumentException>(() => settings.SetNumber(new SettingDefinition("PollSeconds", SettingKind.Number, 0, 100000, 1, false), 5000));
            Assert.ThrowsException<ArgumentNullException>(() => settings.SetToggle(null, true));
        }
        [TestMethod]
        public void SetNumber_ThroughTheCatalog_ChangesTheTypedPropertyAndIsLimited()
        {
            var settings = new PowerGuardSettings();
            settings.SetNumber(SettingCatalog.Find("WarningSeconds"), 100000);
            settings.SetToggle(SettingCatalog.Find("TestMode"), true);
            Assert.AreEqual(600, settings.WarningSeconds);
            Assert.AreEqual(600, settings.GetNumber(SettingCatalog.Find("WarningSeconds")));
            Assert.IsTrue(settings.TestMode);
        }
        [TestMethod]
        public void Find_UnknownOrDifferentlyCasedKey_ReturnsNull()
        {
            Assert.IsNull(SettingCatalog.Find("pollseconds"));
            Assert.IsNull(SettingCatalog.Find("POLLSECONDS"));
            Assert.IsNotNull(SettingCatalog.Find("PollSeconds"));
        }
        [TestMethod]
        [DataRow("wifi", ConnectionKind.Wifi)]
        [DataRow("WiFi", ConnectionKind.Wifi)]
        [DataRow("ETHERNET", ConnectionKind.Ethernet)]
        [DataRow("auto", ConnectionKind.Automatic)]
        [DataRow("wıfı", ConnectionKind.Automatic)]
        [DataRow("", ConnectionKind.Automatic)]
        [DataRow(null, ConnectionKind.Automatic)]
        public void ParseConnectionKind_Code_IsComparedOrdinallyIgnoringCase(string code, ConnectionKind expected) => Assert.AreEqual(expected, ConnectionKindExtensions.ParseConnectionKind(code));
        [TestMethod]
        public void IsSwitchable_OnlyWifiWithAProfile_IsTrue()
        {
            Assert.IsTrue(new Uplink("a", "1.1.1.1", ConnectionKind.Wifi, "p", true).IsSwitchable);
            Assert.IsFalse(new Uplink("a", "1.1.1.1", ConnectionKind.Wifi, "", true).IsSwitchable);
            Assert.IsFalse(new Uplink("a", "1.1.1.1", ConnectionKind.Ethernet, "p", true).IsSwitchable);
            Assert.IsFalse(new Uplink("a", "1.1.1.1", ConnectionKind.Automatic, "p", true).IsSwitchable);
        }
    }
}