using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Tests.Configuration
{
    [TestClass]
    public sealed class SettingsValidatorTests
    {
        private static Uplink Cable(string name, string address, bool enabled = true) => new Uplink(name, address, ConnectionKind.Ethernet, null, enabled);
        private static Uplink Wifi(string name, string address, string profile = "profile") => new Uplink(name, address, ConnectionKind.Wifi, profile, true);
        private static PowerGuardSettings TwoCables() => new PowerGuardSettings { Uplinks = new[] { Cable("Modem", "192.168.0.1"), Cable("Switch", "192.168.0.2") } };
        private static string Describe(LocalizedText text) => text.Key + "(" + string.Join(",", text.Arguments) + ")";

        [TestMethod]
        public void Validate_TwoValidConnectionPointsWithDefaultTimings_HasNoErrorsAndNoNotes()
        {
            var result = SettingsValidator.Validate(TwoCables());
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(0, result.Notes.Count);
        }
        [TestMethod]
        [DataRow("")]
        [DataRow("  ")]
        [DataRow("modem.local")]
        [DataRow("192.168.0.256")]
        [DataRow("192.168.0.1/24")]
        public void Validate_ConnectionPointAddressNotAnIpAddress_ReportsItsRowAndName(string address)
        {
            var result = SettingsValidator.Validate(new PowerGuardSettings { Uplinks = new[] { Cable("Modem", "192.168.0.1"), Cable("Repeater", address, false) } });
            Assert.IsFalse(result.IsValid);
            Assert.AreEqual("validation.uplinkAddress(2,Repeater)", Describe(result.Errors.Single()));
        }
        [TestMethod]
        public void Validate_WitnessAddressNotAnIpAddress_ReportsItsRowAndName()
        {
            var settings = TwoCables();
            settings.Witnesses = new[] { new Witness("Camera", "192.168.0.9", true), new Witness("Plug", "plug", false) };
            Assert.AreEqual("validation.witnessAddress(2,Plug)", Describe(SettingsValidator.Validate(settings).Errors.Single()));
        }
        [TestMethod]
        public void Validate_SameAddressOnAConnectionPointAndAWitness_ReportsTheDuplicate()
        {
            var settings = TwoCables();
            settings.Witnesses = new[] { new Witness("Camera", "192.168.0.2", false) };
            Assert.AreEqual("validation.duplicateAddress(192.168.0.2)", Describe(SettingsValidator.Validate(settings).Errors.Single()));
        }
        [TestMethod] public void Validate_SameAddressSpelledDifferently_IsStillADuplicate() => Assert.AreEqual("validation.duplicateAddress(FE80:0:0:0:0:0:0:1)", Describe(SettingsValidator.Validate(new PowerGuardSettings { Uplinks = new[] { Cable("a", "fe80::1"), Cable("b", "FE80:0:0:0:0:0:0:1") } }).Errors.Single()));
        [TestMethod]
        public void Validate_WifiConnectionWithoutAProfile_ReportsItsRowAndName()
        {
            var result = SettingsValidator.Validate(new PowerGuardSettings { Uplinks = new[] { Cable("Modem", "192.168.0.1"), Wifi("Repeater", "192.168.0.2", "") } });
            Assert.AreEqual("validation.uplinkProfile(2,Repeater)", Describe(result.Errors.Single()));
        }
        [TestMethod]
        public void Validate_NoConnectionPointTurnedOn_ReportsIt()
        {
            Assert.AreEqual("validation.noUplink()", Describe(SettingsValidator.Validate(new PowerGuardSettings()).Errors.Single()));
            Assert.AreEqual("validation.noUplink()", Describe(SettingsValidator.Validate(new PowerGuardSettings { Uplinks = new[] { Cable("Modem", "192.168.0.1", false) }, Witnesses = new[] { new Witness("Camera", "192.168.0.9", true) } }).Errors.Single()));
        }
        [TestMethod]
        [DataRow(true, 300, 300, true)]
        [DataRow(true, 301, 300, true)]
        [DataRow(true, 299, 300, false)]
        [DataRow(false, 300, 300, false)]
        public void Validate_UpsLimitMarginNotShorterThanTheRuntime_IsAnErrorOnlyWhenTheLimitIsUsed(bool forceAtLimit, int margin, int runtime, bool expectError)
        {
            var settings = TwoCables();
            settings.ForceShutdownAtUpsLimit = forceAtLimit;
            settings.UpsLimitMarginSeconds = margin;
            settings.UpsRuntimeSeconds = runtime;
            var result = SettingsValidator.Validate(settings);
            Assert.AreEqual(expectError, result.Errors.Any(x => x.Key == "validation.upsLimitMargin"));
            if (expectError)
                Assert.AreEqual("validation.upsLimitMargin(" + margin + "," + runtime + ")", Describe(result.Errors.Single()));
        }
        [TestMethod]
        public void Validate_SeveralProblems_ReportsAllOfThemAndNoNotes()
        {
            var result = SettingsValidator.Validate(new PowerGuardSettings { UpsRuntimeSeconds = 30, Uplinks = new[] { Cable("a", "x", false), Wifi("b", "192.168.0.2", null) } });
            CollectionAssert.AreEqual(new[] { "validation.uplinkAddress", "validation.uplinkProfile" }, result.Errors.Select(x => x.Key).ToArray());
            Assert.AreEqual(0, result.Notes.Count);
        }
        [TestMethod]
        public void Validate_SingleConnectionPointTurnedOn_AddsTheSingleUplinkNote()
        {
            var result = SettingsValidator.Validate(new PowerGuardSettings { Uplinks = new[] { Cable("Modem", "192.168.0.1"), Cable("Spare", "192.168.0.2", false) } });
            Assert.IsTrue(result.IsValid);
            Assert.AreEqual("notice.singleUplink()", Describe(result.Notes.Single()));
        }
        [TestMethod]
        [DataRow(41, false)]
        [DataRow(40, true)]
        [DataRow(39, true)]
        public void Validate_SwitchOverNotShorterThanTheOutageThreshold_AddsTheFailoverNote(int outageSeconds, bool expectNote)
        {
            var settings = new PowerGuardSettings { OutageSeconds = outageSeconds, FailoverSeconds = 15, ConnectTimeoutSeconds = 20, Uplinks = new[] { Wifi("Modem", "192.168.0.1"), Cable("Switch", "192.168.0.2") } };
            var notes = SettingsValidator.Validate(settings).Notes.Select(Describe).ToArray();
            CollectionAssert.AreEqual(expectNote ? new[] { "save.failoverWarning(40," + outageSeconds + ")" } : Array.Empty<string>(), notes);
        }
        [TestMethod]
        public void Validate_SwitchOverTime_CountsOnlyWifiConnectionPointsThatAreTurnedOn()
        {
            var settings = new PowerGuardSettings { OutageSeconds = 60, FailoverSeconds = 15, ConnectTimeoutSeconds = 20, Uplinks = new[] { Wifi("a", "192.168.0.1"), Wifi("b", "192.168.0.2"), new Uplink("c", "192.168.0.3", ConnectionKind.Wifi, "p", false), Cable("d", "192.168.0.4") } };
            Assert.AreEqual(60, SettingsValidator.GetDetectionSeconds(settings));
            settings.OutageSeconds = 59;
            Assert.AreEqual(60, SettingsValidator.GetDetectionSeconds(settings));
            settings.Uplinks = new[] { Cable("d", "192.168.0.4") };
            Assert.AreEqual(59, SettingsValidator.GetDetectionSeconds(settings));
        }
        [TestMethod]
        [DataRow(210, false)]
        [DataRow(209, true)]
        public void Validate_TimingsLongerThanTheUpsRuntime_AddsTheUpsNote(int upsRuntimeSeconds, bool expectNote)
        {
            var settings = TwoCables();
            settings.UpsRuntimeSeconds = upsRuntimeSeconds;
            var notes = SettingsValidator.Validate(settings).Notes.Select(Describe).ToArray();
            CollectionAssert.AreEqual(expectNote ? new[] { "save.upsWarning(210," + upsRuntimeSeconds + ")" } : Array.Empty<string>(), notes);
        }
        [TestMethod]
        public void Validate_SwitchOverLongerThanTheThreshold_UsesItForTheUpsCheck()
        {
            var settings = new PowerGuardSettings { OutageSeconds = 30, WarningSeconds = 60, FailoverSeconds = 15, ConnectTimeoutSeconds = 100, UpsRuntimeSeconds = 239, Uplinks = new[] { Wifi("a", "192.168.0.1"), Cable("b", "192.168.0.2") } };
            CollectionAssert.AreEqual(new[] { "save.failoverWarning(120,30)", "save.upsWarning(240,239)" }, SettingsValidator.Validate(settings).Notes.Select(Describe).ToArray());
        }
        [TestMethod]
        [DataRow("192.168.0.1", true)]
        [DataRow("::1", true)]
        [DataRow("", false)]
        [DataRow(null, false)]
        [DataRow("router", false)]
        public void IsValidAddress_Text_IsTrueOnlyForAnIpAddress(string address, bool expected) => Assert.AreEqual(expected, SettingsValidator.IsValidAddress(address));
        [TestMethod] public void Validate_Null_ThrowsArgumentNullException() => Assert.ThrowsException<ArgumentNullException>(() => SettingsValidator.Validate(null));
    }
}