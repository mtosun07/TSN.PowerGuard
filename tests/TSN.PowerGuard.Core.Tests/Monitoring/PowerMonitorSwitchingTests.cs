using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class PowerMonitorSwitchingTests
    {
        private const string _modem = "192.168.0.1";
        private const string _repeater = "192.168.0.2";
        private const string _camera = "192.168.0.50";
        private const string _home = "Home";
        private const string _backup = "Rep";



        private static PowerGuardSettings CreateSettings() => new PowerGuardSettings { Uplinks = new[] { new Uplink("Modem", _modem, ConnectionKind.Wifi, _home, true), new Uplink("Repeater", _repeater, ConnectionKind.Wifi, _backup, true) }, Witnesses = new[] { new Witness("Camera", _camera, true) } };
        private static MonitorHarness Start(PowerGuardSettings settings, string profile)
        {
            var harness = new MonitorHarness(settings);
            harness.Networks[_modem] = _home;
            harness.Networks[_camera] = _home;
            harness.Networks[_repeater] = _backup;
            harness.Up.UnionWith(new[] { _modem, _repeater, _camera });
            harness.InRange.UnionWith(new[] { _home, _backup });
            harness.CurrentProfile = profile;
            harness.RunUntil(5);
            harness.TakeEvents();
            return harness;
        }
        private static void CutPower(MonitorHarness harness)
        {
            harness.Up.Clear();
            harness.Up.Add(_repeater);
            harness.InRange.Remove(_home);
            harness.CurrentProfile = null;
        }

        [TestMethod]
        public void Tick_OutageWithABackupNetworkInRange_ConnectsToItAndTheOutageEnds()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.RunUntil(28.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.ScanCount);
                Assert.AreEqual(0, harness.ConnectRequests.Count);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(29);
                CollectionAssert.AreEqual(new[] { "PG1022|Modem|Home", "PG1011|Repeater|Rep" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { _backup }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                Assert.AreEqual("Repeater", harness.Status.StateArgument);
                harness.RunUntil(31.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                harness.RunUntil(32);
                CollectionAssert.AreEqual(new[] { "PG1012|Repeater" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Switched, harness.Status.State);
                Assert.AreEqual("Repeater", harness.Status.StateArgument);
                harness.RunUntil(42);
                CollectionAssert.AreEqual(new[] { "PG1010|Repeater|32", "PG1014|Modem|Repeater" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.OnBackup, harness.Status.State);
                Assert.AreEqual(string.Empty, harness.Status.StateArgument);
                Assert.AreEqual(_backup, harness.Status.WifiProfile);
                Assert.AreEqual(0, harness.PresentCount);
            }
        }
        [TestMethod]
        public void Tick_NoBackupNetworkInRange_ReportsItOnTheFirstAttemptOnlyAndWarnsOnTime()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.Up.Clear();
                harness.InRange.Clear();
                harness.RunUntil(29);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1022|Modem|Home", "PG1022|Repeater|Rep" }, harness.TakeEvents());
                harness.RunUntil(99.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(2, harness.ScanCount);
                Assert.AreEqual(0, harness.ConnectRequests.Count);
                harness.RunUntil(100);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_BackupNetworkCannotBeJoined_GivesUpAfterTheConnectTimeoutAndWarnsWhenTheNextAttemptEnds()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.Unjoinable.Add(_backup);
                harness.RunUntil(48.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1022|Modem|Home", "PG1011|Repeater|Rep" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                harness.RunUntil(49);
                CollectionAssert.AreEqual(new[] { "PG1013|Repeater" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(108.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                CollectionAssert.AreEqual(new[] { _backup, _backup }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                Assert.AreEqual(0, harness.PresentCount);
                harness.RunUntil(109);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_ConnectRequestRejected_ReportsTheFailureAtOnce()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.AcceptConnect = false;
                harness.RunUntil(29);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1022|Modem|Home", "PG1011|Repeater|Rep", "PG1013|Repeater" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { _backup }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_BackupNetworkJoinedButTheDeviceDoesNotRespond_IsNotASuccessfulSwitch()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.Up.Clear();
                harness.RunUntil(48.9);
                Assert.AreEqual(_backup, harness.Status.WifiProfile);
                Assert.AreEqual(0, harness.Count("PG1012"));
                Assert.AreEqual(0, harness.Count("PG1013"));
                harness.RunUntil(49);
                Assert.AreEqual(1, harness.Count("PG1013"));
                Assert.AreEqual(0, harness.Count("PG1012"));
            }
        }
        [TestMethod]
        public void Tick_WifiNotAvailable_DoesNotScanOrConnectAndWarnsOnTime()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.IsAvailable = false;
                harness.RunUntil(100);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1031|90" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ScanCount);
                Assert.AreEqual(0, harness.ConnectRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_ProfileNamesDifferOnlyInCase_AreTreatedAsTheSameNetwork()
        {
            var settings = CreateSettings();
            settings.Uplinks = new[] { new Uplink("Modem", _modem, ConnectionKind.Wifi, "home", true), settings.Uplinks[1] };
            using (var harness = new MonitorHarness(settings, TimeSpan.FromSeconds(500)))
            {
                harness.InRange.Add("home");
                harness.CurrentProfile = "HOME";
                harness.RunUntil(19);
                CollectionAssert.AreEqual(new[] { "PG1003|500", "PG1030|2|1", "PG1022|Repeater|Rep" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ConnectRequests.Count);
            }
        }
        [TestMethod]
        public void Pause_DuringAnOutage_DoesNotStopTheSwitchToABackupNetwork()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.RunUntil(12);
                harness.Pause(TimeSpan.FromMinutes(60));
                harness.RunUntil(32);
                Assert.AreEqual(1, harness.Count("PG1012"));
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
            }
        }
        [TestMethod]
        public void ApplySettings_WhileConnecting_AbandonsTheSwitch()
        {
            using (var harness = Start(CreateSettings(), _home))
            {
                CutPower(harness);
                harness.RunUntil(30);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                harness.ApplySettings(CreateSettings());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(60);
                Assert.AreEqual(0, harness.Count("PG1012"));
                Assert.AreEqual(0, harness.Count("PG1013"));
                Assert.AreEqual(1, harness.Count("PG1010"));
            }
        }
        [TestMethod]
        public void Tick_PrimaryNetworkInRangeLongEnough_ReturnsToIt()
        {
            using (var harness = Start(CreateSettings(), _backup))
            {
                Assert.AreEqual(MonitorState.OnBackup, harness.Status.State);
                harness.RunUntil(59.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(2, harness.ScanCount);
                Assert.AreEqual(0, harness.ConnectRequests.Count);
                harness.RunUntil(60);
                CollectionAssert.AreEqual(new[] { "PG1017|Modem" }, harness.TakeEvents());
                Assert.AreEqual(3, harness.ScanCount);
                CollectionAssert.AreEqual(new[] { _home }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                Assert.AreEqual("Modem", harness.Status.StateArgument);
                harness.RunUntil(63);
                CollectionAssert.AreEqual(new[] { "PG1018|Modem" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Switched, harness.Status.State);
                Assert.AreEqual(_home, harness.Status.WifiProfile);
                harness.RunUntil(73);
                CollectionAssert.AreEqual(new[] { "PG1015|Modem" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_PrimaryNetworkDisappearsForAMoment_CountsItsVisibilityFromTheStart()
        {
            using (var harness = Start(CreateSettings(), _backup))
            {
                harness.RunUntil(35);
                harness.InRange.Remove(_home);
                harness.RunUntil(45);
                harness.InRange.Add(_home);
                harness.RunUntil(109.9);
                Assert.AreEqual(0, harness.Count("PG1017"));
                harness.RunUntil(110);
                Assert.AreEqual(1, harness.Count("PG1017"));
            }
        }
        [TestMethod]
        public void Tick_ReturnToThePrimaryNetworkFails_ReconnectsToThePreviousOneAndWaitsTenMinutes()
        {
            using (var harness = Start(CreateSettings(), _backup))
            {
                harness.Unjoinable.Add(_home);
                harness.RunUntil(79.9);
                CollectionAssert.AreEqual(new[] { "PG1017|Modem" }, harness.TakeEvents());
                harness.RunUntil(80);
                CollectionAssert.AreEqual(new[] { "PG1019|Modem" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { _home, _backup }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.Switching, harness.Status.State);
                Assert.AreEqual("Repeater", harness.Status.StateArgument);
                harness.RunUntil(81);
                Assert.AreEqual(MonitorState.Switched, harness.Status.State);
                harness.RunUntil(740.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.OnBackup, harness.Status.State);
                harness.RunUntil(741);
                CollectionAssert.AreEqual(new[] { "PG1017|Modem" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_ReturnToThePrimaryNetworkFailsFromANetworkThatIsNotAConnectionPoint_DoesNotReconnect()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Networks[_modem] = _home;
                harness.Up.UnionWith(new[] { _modem, _camera });
                harness.InRange.Add(_home);
                harness.Unjoinable.Add(_home);
                harness.CurrentProfile = "Guest";
                harness.RunUntil(80);
                CollectionAssert.AreEqual(new[] { "PG1002|Camera", "PG1016|Camera", "PG1017|Modem", "PG1019|Modem" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { _home }, harness.ConnectRequests);
                Assert.AreEqual(MonitorState.WitnessOnly, harness.Status.State);
            }
        }
        [TestMethod]
        [DataRow(false, ConnectionKind.Wifi, _backup, true)]
        [DataRow(true, ConnectionKind.Ethernet, _backup, true)]
        [DataRow(true, ConnectionKind.Automatic, _backup, true)]
        [DataRow(true, ConnectionKind.Wifi, _home, true)]
        [DataRow(true, ConnectionKind.Wifi, null, true)]
        [DataRow(true, ConnectionKind.Wifi, _backup, false)]
        public void Tick_ReturnToThePrimaryNetworkNotPossibleOrNotWanted_NeverScansOrConnects(bool failbackEnabled, ConnectionKind primaryKind, string profile, bool wifiAvailable)
        {
            var settings = CreateSettings();
            settings.FailbackEnabled = failbackEnabled;
            settings.Uplinks = new[] { new Uplink("Modem", _modem, primaryKind, _home, true), settings.Uplinks[1] };
            using (var harness = new MonitorHarness(settings))
            {
                harness.Networks[_modem] = _home;
                harness.Networks[_repeater] = _backup;
                harness.Up.UnionWith(new[] { _modem, _repeater, _camera });
                harness.InRange.UnionWith(new[] { _home, _backup });
                harness.CurrentProfile = profile;
                harness.IsAvailable = wifiAvailable;
                harness.RunUntil(300);
                Assert.IsTrue(harness.Status.Armed);
                Assert.AreEqual(0, harness.ScanCount);
                Assert.AreEqual(0, harness.ConnectRequests.Count);
                Assert.AreEqual(0, harness.Count("PG1017"));
            }
        }
    }
}