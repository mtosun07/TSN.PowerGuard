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
            Assert.IsFalse(settings.WizardCompleted);
            Assert.IsTrue(settings.PowerWatcherEnabled);
            Assert.IsTrue(settings.InternetWatcherEnabled);
            Assert.IsFalse(settings.InternetSwitchEnabled);
            Assert.IsFalse(settings.TestMode);
            Assert.AreEqual(TimingPreset.Balanced, settings.TimingPreset);
            Assert.AreEqual(90, settings.OutageSeconds);
            Assert.AreEqual(60, settings.WarningSeconds);
            Assert.IsFalse(settings.WakeClosedAdapters);
            Assert.IsTrue(settings.RestoreWokenAdapters);
            Assert.AreEqual(60, settings.WakeCheckIntervalSeconds);
            Assert.IsFalse(settings.ForceShutdownAtUpsLimit);
            Assert.AreEqual(60, settings.UpsLimitMarginSeconds);
            Assert.IsTrue(settings.ForceCloseApplications);
            Assert.AreEqual(120, settings.ManualReminderSeconds);
            Assert.AreEqual(UpdateCheck.EveryStart, settings.UpdateCheck);
            Assert.AreEqual(0, settings.Devices.Count);
            Assert.AreEqual(0, settings.Networks.Count);
            CollectionAssert.AreEqual(new[] { "1.1.1.1", "8.8.8.8", "9.9.9.9" }, settings.InternetProbeAddresses.ToArray());
        }
        [TestMethod]
        public void Catalog_EveryScalarProperty_HasADefinitionWithItsDefaultInsideItsRange()
        {
            var properties = typeof(PowerGuardSettings).GetProperties().Where(x => x.PropertyType == typeof(int) || x.PropertyType == typeof(bool) || x.PropertyType == typeof(string) || x.PropertyType == typeof(UpdateCheck)).Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(properties, SettingCatalog.All.Select(x => x.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            foreach (var definition in SettingCatalog.All.Where(x => x.Kind == SettingKind.Number))
                Assert.IsTrue(definition.Minimum <= definition.DefaultNumber && definition.DefaultNumber <= definition.Maximum, definition.Key);
        }
        [TestMethod]
        [DataRow(TimingPreset.Fast, 45, 30)]
        [DataRow(TimingPreset.Balanced, 90, 60)]
        [DataRow(TimingPreset.Cautious, 150, 60)]
        public void TimingPreset_BuiltInSelection_AppliesExactTimingsAndKeepsCustomValues(TimingPreset preset, int expectedOutage, int expectedWarning)
        {
            var settings = new PowerGuardSettings { OutageSeconds = 75, WarningSeconds = 40 };
            Assert.AreEqual(TimingPreset.Custom, settings.TimingPreset);
            settings.TimingPreset = preset;
            Assert.AreEqual(preset, settings.TimingPreset);
            Assert.AreEqual(expectedOutage, settings.OutageSeconds);
            Assert.AreEqual(expectedWarning, settings.WarningSeconds);
            Assert.AreEqual(75, settings.CustomOutageSeconds);
            Assert.AreEqual(40, settings.CustomWarningSeconds);
            settings.TimingPreset = TimingPreset.Custom;
            Assert.AreEqual(75, settings.OutageSeconds);
            Assert.AreEqual(40, settings.WarningSeconds);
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
        public void FromJson_LegacyV1SettingsWithAutoWifiProfileAndCustomTimings_MigratesWithoutDataLoss()
        {
            var v1Json = "{\"Language\":\"tr\",\"Enabled\":true,\"TestMode\":false,\"PollSeconds\":10,\"OutageSeconds\":75,\"WarningSeconds\":45,\"FailoverSeconds\":15,\"FailbackEnabled\":true,\"FailbackStableSeconds\":60,\"Uplinks\":[{\"Name\":\"Modem\",\"Address\":\"192.168.1.1\",\"Connection\":\"auto\",\"WifiProfile\":\"Home5G\",\"Enabled\":true},{\"Name\":\"Repeater\",\"Address\":\"192.168.1.2\",\"Connection\":\"wifi\",\"WifiProfile\":\"Rep5G\",\"Enabled\":true}],\"Witnesses\":[{\"Name\":\"Camera\",\"Address\":\"192.168.1.50\",\"Enabled\":true}]}";
            var parsed = JsonValue.Parse(v1Json);
            Assert.IsTrue(PowerGuardSettings.IsLegacyJson(parsed));
            var migrated = PowerGuardSettings.FromJson(parsed);
            Assert.IsTrue(migrated.WizardCompleted);
            Assert.IsTrue(migrated.PowerWatcherEnabled);
            Assert.IsTrue(migrated.InternetWatcherEnabled);
            Assert.IsFalse(migrated.InternetSwitchEnabled);
            Assert.AreEqual(TimingPreset.Custom, migrated.TimingPreset);
            Assert.AreEqual(75, migrated.OutageSeconds);
            Assert.AreEqual(45, migrated.WarningSeconds);
            Assert.AreEqual(75, migrated.CustomOutageSeconds);
            Assert.AreEqual(45, migrated.CustomWarningSeconds);
            Assert.AreEqual(3, migrated.Devices.Count);
            Assert.AreEqual("Modem", migrated.Devices[0].Name);
            Assert.IsTrue(migrated.Devices[0].CheckPing);
            Assert.IsTrue(migrated.Devices[0].CheckWifi);
            Assert.AreEqual("Home5G", migrated.Devices[0].WifiSsid);
            Assert.IsFalse(migrated.Devices[0].CheckDirectCable);
            Assert.AreEqual("Camera", migrated.Devices[2].Name);
            Assert.IsTrue(migrated.Devices[2].CheckPing);
            Assert.IsFalse(migrated.Devices[2].CheckWifi);
            Assert.AreEqual(2, migrated.Networks.Count);
            Assert.AreEqual("Home5G", migrated.Networks[0].WifiProfile);
            Assert.AreEqual("Rep5G", migrated.Networks[1].WifiProfile);
        }
        [TestMethod]
        public void FromJson_LegacyV1PresetTimings_MapsToMatchingPresetAndRespectsDisabledFlag()
        {
            var migrated = PowerGuardSettings.FromJson(JsonValue.Parse("{\"Enabled\":false,\"OutageSeconds\":45,\"WarningSeconds\":30,\"Gateway\":\"192.168.0.1\"}"));
            Assert.IsFalse(migrated.PowerWatcherEnabled);
            Assert.AreEqual(TimingPreset.Fast, migrated.TimingPreset);
            Assert.AreEqual(1, migrated.Devices.Count);
            Assert.AreEqual("192.168.0.1", migrated.Devices[0].Address);
            Assert.IsTrue(migrated.WizardCompleted);
        }
        [TestMethod]
        public void FromJson_NullOrNotAnObject_ThrowsExpectedException()
        {
            Assert.ThrowsException<ArgumentNullException>(() => PowerGuardSettings.FromJson(null));
            Assert.ThrowsException<FormatException>(() => PowerGuardSettings.FromJson(JsonValue.Parse("[]")));
            Assert.ThrowsException<FormatException>(() => PowerGuardSettings.FromJson(JsonValue.Parse("\"text\"")));
        }
        [TestMethod]
        public void ToJson_NonDefaultV2Values_RoundTripThroughFromJson()
        {
            var original = new PowerGuardSettings
            {
                Language = "tr",
                WizardCompleted = true,
                PowerWatcherEnabled = false,
                InternetWatcherEnabled = false,
                InternetSwitchEnabled = true,
                WakeClosedAdapters = true,
                RestoreWokenAdapters = false,
                WakeCheckIntervalSeconds = 120,
                InternetProbeAddresses = new[] { "1.0.0.1", "8.8.4.4" },
                HomeWifiNames = new[] { "Salon" },
                OtherWifiNames = new[] { "Telefon", "Ofis" },
                Devices = new[]
                {
                    new PowerDevice("d1", "Modem", true, true, "192.168.0.1", null, true, new[] { new DeviceWifiNetwork("EvAğı", "aa-bb-cc-dd-ee-ff"), new DeviceWifiNetwork("EvAğı_5G", null) }, true, "{NIC-1}"),
                    new PowerDevice("d2", "Kamera", true, true, "192.168.0.50", "d1", false, null, null, false, null)
                },
                Networks = new[]
                {
                    new MonitoredNetwork("n1", "Ev", NetworkTargetKind.Wifi, "EvAğı", null, true),
                    new MonitoredNetwork("n2", "Kablo", NetworkTargetKind.Ethernet, null, "{NIC-1}", true)
                }
            };
            original.TimingPreset = TimingPreset.Cautious;
            var json = original.ToJson();
            Assert.IsFalse(PowerGuardSettings.IsLegacyJson(json));
            var copy = PowerGuardSettings.FromJson(JsonValue.Parse(json.ToString(true)));
            Assert.AreEqual(json.ToString(), copy.ToJson().ToString());
            Assert.AreEqual("AA:BB:CC:DD:EE:FF", copy.Devices[0].WifiBssid);
            CollectionAssert.AreEqual(new[] { "EvAğı", "EvAğı_5G" }, copy.Devices[0].WifiNetworks.Select(x => x.Ssid).ToArray());
            CollectionAssert.AreEqual(new[] { "Salon" }, copy.HomeWifiNames.ToArray());
            CollectionAssert.AreEqual(new[] { "Telefon", "Ofis" }, copy.OtherWifiNames.ToArray());
            Assert.AreEqual("d1", copy.Devices[1].ConnectedToDeviceId);
            Assert.AreEqual(NetworkTargetKind.Ethernet, copy.Networks[1].Kind);
            CollectionAssert.AreEqual(new[] { "1.0.0.1", "8.8.4.4" }, copy.InternetProbeAddresses.ToArray());
        }
        [TestMethod]
        public void FromJson_DeviceSavedByVersion20_KeepsItsSingleNetwork()
        {
            var settings = PowerGuardSettings.FromJson(JsonValue.Parse("{\"SchemaVersion\":2,\"Devices\":[{\"Id\":\"d1\",\"Name\":\"Modem\",\"Enabled\":true,\"CheckWifi\":true,\"WifiSsid\":\"Home\",\"WifiBssid\":\"AA:BB:CC:DD:EE:FF\"}]}"));
            var network = settings.Devices.Single().WifiNetworks.Single();
            Assert.AreEqual("Home", network.Ssid);
            Assert.AreEqual("AA:BB:CC:DD:EE:FF", network.Bssid);
        }
        [TestMethod]
        public void ResetToDefaults_ChangedSettings_RestoresScalarsAndKeepsDevicesAndNetworks()
        {
            var settings = new PowerGuardSettings
            {
                Language = "tr",
                PowerWatcherEnabled = false,
                OutageSeconds = 30,
                HomeWifiNames = new[] { "Salon" },
                Devices = new[] { new PowerDevice("d1", "Modem", true, true, "192.168.0.1", null, false, null, null, false, null) },
                Networks = new[] { new MonitoredNetwork("n1", "WiFi", NetworkTargetKind.Wifi, "P", null, true) }
            };
            settings.ResetToDefaults();
            Assert.AreEqual("auto", settings.Language);
            Assert.IsTrue(settings.PowerWatcherEnabled);
            Assert.AreEqual(TimingPreset.Balanced, settings.TimingPreset);
            Assert.AreEqual(90, settings.OutageSeconds);
            Assert.AreEqual(1, settings.Devices.Count);
            Assert.AreEqual(1, settings.Networks.Count);
            Assert.AreEqual(1, settings.HomeWifiNames.Count);
        }
        [TestMethod]
        public void GetNumber_And_Find_FollowCatalogContracts()
        {
            var settings = new PowerGuardSettings();
            Assert.ThrowsException<ArgumentException>(() => settings.GetNumber(SettingCatalog.Find("PowerWatcherEnabled")));
            Assert.ThrowsException<ArgumentException>(() => settings.GetToggle(SettingCatalog.Find("PollSeconds")));
            Assert.ThrowsException<ArgumentException>(() => settings.SetNumber(SettingCatalog.Find("Language"), 1));
            Assert.ThrowsException<ArgumentNullException>(() => settings.SetToggle(null, true));
            Assert.IsNull(SettingCatalog.Find("pollseconds"));
            Assert.IsNotNull(SettingCatalog.Find("PollSeconds"));
        }
    }
}