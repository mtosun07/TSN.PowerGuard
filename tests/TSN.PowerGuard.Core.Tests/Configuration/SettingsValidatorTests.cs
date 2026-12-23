using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Tests.Configuration
{
    [TestClass]
    public sealed class SettingsValidatorTests
    {
        private static PowerDevice PingDevice(string id, string name, string address, bool enabled = true, string parentId = null) => new PowerDevice(id, name, enabled, true, address, parentId, false, null, null, false, null);
        private static PowerDevice WifiDevice(string id, string name, string ssid, string bssid = null, bool enabled = true) => new PowerDevice(id, name, enabled, false, null, null, true, ssid, bssid, false, null);
        private static PowerGuardSettings TwoIndependentDevices() => new PowerGuardSettings { Devices = new[] { PingDevice("d1", "Modem", "192.168.0.1"), PingDevice("d2", "Repeater", "192.168.0.2") } };
        private static string Describe(LocalizedText text) => text.Key + "(" + string.Join(",", text.Arguments) + ")";

        [TestMethod]
        public void Validate_TwoIndependentValidDevices_HasNoErrorsAndNoNotes()
        {
            var result = SettingsValidator.Validate(TwoIndependentDevices());
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(0, result.Notes.Count);
        }
        [TestMethod]
        public void Validate_DeviceWithoutDetectionMethodOrInvalidFields_ReportsAllErrors()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    new PowerDevice("d1", "NoMethod", true, false, null, null, false, null, null, false, null),
                    PingDevice("d2", "BadIp", "modem.local"),
                    WifiDevice("d3", "BadWifi", "", null),
                    WifiDevice("d5", "BadTransmitter", "Home", "invalid-mac"),
                    new PowerDevice("d4", "BadCable", true, false, null, "missing", false, null, null, true, "")
                }
            };
            var keys = SettingsValidator.Validate(settings).Errors.Select(x => x.Key).ToArray();
            CollectionAssert.Contains(keys, "validation.deviceNoMethod");
            CollectionAssert.Contains(keys, "validation.deviceAddress");
            CollectionAssert.Contains(keys, "validation.deviceWifiSsid");
            CollectionAssert.Contains(keys, "validation.deviceWifiBssid");
            CollectionAssert.Contains(keys, "validation.deviceCableAdapter");
            CollectionAssert.Contains(keys, "validation.deviceParent");
            var noDeviceKeys = SettingsValidator.Validate(new PowerGuardSettings { Devices = new[] { PingDevice("d1", "Off", "192.168.0.1", false) } }).Errors.Select(x => x.Key).ToArray();
            CollectionAssert.Contains(noDeviceKeys, "validation.noDevice");
        }
        [TestMethod]
        public void Validate_ParentCycleOrDuplicateIp_IsRejected()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    PingDevice("d1", "A", "fe80::1", true, "d2"),
                    PingDevice("d2", "B", "FE80:0:0:0:0:0:0:1", true, "d1")
                }
            };
            var keys = SettingsValidator.Validate(settings).Errors.Select(x => x.Key).ToArray();
            CollectionAssert.Contains(keys, "validation.duplicateAddress");
            CollectionAssert.Contains(keys, "validation.deviceParent");
        }
        [TestMethod]
        public void Validate_PowerWatcherDisabledWithEmptyDeviceList_IsAllowed()
        {
            var settings = new PowerGuardSettings { PowerWatcherEnabled = false };
            var result = SettingsValidator.Validate(settings);
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(0, result.Notes.Count);
        }
        [TestMethod]
        public void Validate_DependentDeviceWithOneModem_StillProducesSingleDeviceNotice()
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    PingDevice("d1", "Modem", "192.168.0.1"),
                    PingDevice("d2", "Camera", "192.168.0.50", true, "d1")
                }
            };
            var result = SettingsValidator.Validate(settings);
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual("notice.singleDevice()", Describe(result.Notes.Single()));
        }
        [TestMethod]
        public void Validate_OutageShorterThanFullCheckAndExceedingUpsRuntime_DoesNotBlockSaveAndProducesNotes()
        {
            var settings = new PowerGuardSettings
            {
                OutageSeconds = 10,
                WarningSeconds = 60,
                UpsRuntimeSeconds = 100,
                WakeClosedAdapters = true,
                Devices = new[] { WifiDevice("d1", "Modem", "Home"), WifiDevice("d2", "Rep", "Rep") }
            };
            var fullCheck = SettingsValidator.GetFullCheckSeconds(settings);
            Assert.AreEqual(22, fullCheck);
            var result = SettingsValidator.Validate(settings);
            Assert.IsTrue(result.IsValid);
            CollectionAssert.AreEqual(new[] { "save.fullCheckNotice(22,10)", "save.upsWarning(142,100)" }, result.Notes.Select(Describe).ToArray());
        }
        [TestMethod]
        public void Validate_InvalidProbeAddressesOrNetworkTargets_AreRejected()
        {
            var settings = TwoIndependentDevices();
            settings.Networks = new[] { new MonitoredNetwork("n1", "W", NetworkTargetKind.Wifi, "", "", true), new MonitoredNetwork("n2", "E", NetworkTargetKind.Ethernet, "", "", true) };
            settings.InternetProbeAddresses = new[] { "not-an-ip" };
            var keys = SettingsValidator.Validate(settings).Errors.Select(x => x.Key).ToArray();
            CollectionAssert.Contains(keys, "validation.networkProfile");
            CollectionAssert.Contains(keys, "validation.networkAdapter");
            CollectionAssert.Contains(keys, "validation.probeAddress");
        }
        [DataTestMethod]
        [DataRow("192.168.0.1", true)]
        [DataRow(" 192.168.0.1 ", true)]
        [DataRow("fe80::1%4", true)]
        [DataRow("2001:DB8::1", true)]
        [DataRow("192.168.1", false)]
        [DataRow("192.168.010.1", false)]
        [DataRow("1", false)]
        [DataRow("127.0.0.1", false)]
        [DataRow("0.0.0.0", false)]
        [DataRow("255.255.255.255", false)]
        [DataRow("224.0.0.251", false)]
        [DataRow("::1", false)]
        [DataRow("::", false)]
        [DataRow("ff02::1", false)]
        [DataRow("::ffff:127.0.0.1", false)]
        [DataRow("::ffff:192.168.0.1", false)]
        public void IsValidAddress_OnlyAFullAddressOfASingleOtherHost_IsAccepted(string address, bool expected) => Assert.AreEqual(expected, SettingsValidator.IsValidAddress(address));
        [TestMethod]
        public void Validate_SettingsTooLongForTheChannel_AreRejectedAlthoughEachPartIsValid()
        {
            var settings = new PowerGuardSettings { PowerWatcherEnabled = false, Devices = Enumerable.Range(0, 250).Select(x => new PowerDevice("d" + x, new string('x', 100), false, false, null, null, false, null, null, false, null)).ToArray() };
            CollectionAssert.AreEqual(new[] { "validation.tooLarge" }, SettingsValidator.Validate(settings).Errors.Select(x => x.Key).ToArray());
        }
        [TestMethod]
        [DataRow("aa:bb:cc:dd:ee:ff", "AA:BB:CC:DD:EE:FF")]
        [DataRow("aa-bb-cc-dd-ee-ff", "AA:BB:CC:DD:EE:FF")]
        [DataRow("invalid", null)]
        [DataRow("AA:BB:CC:DD:EE", null)]
        public void NormalizeBssid_Input_NormalizesOrRejects(string input, string expected) => Assert.AreEqual(expected, SettingsValidator.NormalizeBssid(input));
    }
}