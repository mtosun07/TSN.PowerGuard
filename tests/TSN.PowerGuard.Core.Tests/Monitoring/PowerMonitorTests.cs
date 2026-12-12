using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class PowerMonitorTests
    {
        private const string _modem = "192.168.0.1";
        private const string _repeater = "192.168.0.2";
        private const string _camera = "192.168.0.50";



        private static PowerGuardSettings CreateSettings() => new PowerGuardSettings { Uplinks = new[] { new Uplink("Modem", _modem, ConnectionKind.Automatic, null, true), new Uplink("Repeater", _repeater, ConnectionKind.Automatic, null, true) }, Witnesses = new[] { new Witness("Camera", _camera, true) } };
        private static MonitorHarness StartOutage(PowerGuardSettings settings)
        {
            var harness = new MonitorHarness(settings);
            harness.Up.Add(_modem);
            harness.RunUntil(5);
            harness.Up.Clear();
            harness.TakeEvents();
            return harness;
        }
        private static MonitorHarness StartManual(PowerGuardSettings settings)
        {
            var harness = StartOutage(settings);
            harness.RunUntil(110);
            harness.TakeEvents();
            harness.Answer(AlertAnswer.Manual);
            return harness;
        }

        [TestMethod]
        public void Tick_DeviceRespondsAtStartup_ArmsByResponseAndPublishesTheDevices()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Up.UnionWith(new[] { _modem, _camera });
                harness.RunUntil(0);
                CollectionAssert.AreEqual(new[] { "PG1002|Modem, Camera" }, harness.TakeEvents());
                var status = harness.Status;
                Assert.IsTrue(status.Armed);
                Assert.AreEqual(MonitorState.Normal, status.State);
                Assert.AreEqual(MonitorHarness.Start, status.Updated);
                Assert.AreEqual(string.Empty, status.WifiProfile);
                Assert.IsFalse(status.TestMode);
                Assert.IsNull(status.DownSince);
                Assert.IsNull(status.PausedUntil);
                CollectionAssert.AreEqual(new[] { "Modem|192.168.0.1|Uplink|0|True", "Repeater|192.168.0.2|Uplink|1|False", "Camera|192.168.0.50|Witness|-1|True" }, status.Devices.Select(x => string.Join("|", x.Name, x.Address, x.Role, x.Index, x.IsUp)).ToArray());
                Assert.AreEqual(1000, harness.LastTimeout);
                Assert.AreEqual(2, harness.LastAttempts);
            }
        }
        [TestMethod]
        public void Tick_NothingRespondsAfterStartup_ArmsWhenTheArmingDelayHasPassedSinceStartup()
        {
            using (var harness = new MonitorHarness(CreateSettings(), TimeSpan.FromSeconds(30)))
            {
                harness.RunUntil(80);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.Arming, harness.Status.State);
                Assert.IsFalse(harness.Status.Armed);
                harness.RunUntil(90);
                CollectionAssert.AreEqual(new[] { "PG1003|120", "PG1030|2|1" }, harness.TakeEvents());
                Assert.IsTrue(harness.Status.Armed);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_DisabledWitnessRespondsLongAfterStartup_IsNotCheckedAndProtectionArmsByDelay()
        {
            var settings = CreateSettings();
            settings.Witnesses = new[] { new Witness("Camera", _camera, false), new Witness("Printer", string.Empty, true) };
            using (var harness = new MonitorHarness(settings, TimeSpan.FromSeconds(500)))
            {
                harness.Up.Add(_camera);
                harness.RunUntil(0);
                CollectionAssert.AreEqual(new[] { "PG1003|500", "PG1030|2|0" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        [DataRow(true, 0)]
        [DataRow(false, 1)]
        public void Tick_FirstStep_ReportsASingleConnectionPointOnce(bool secondEnabled, int expected)
        {
            var settings = CreateSettings();
            settings.Uplinks = new[] { new Uplink("Modem", _modem, ConnectionKind.Automatic, null, true), new Uplink("Repeater", _repeater, ConnectionKind.Automatic, null, secondEnabled) };
            using (var harness = new MonitorHarness(settings))
            {
                harness.Up.Add(_modem);
                harness.RunUntil(20);
                Assert.AreEqual(expected, harness.Count("PG1005"));
                Assert.AreEqual(3, harness.PingCount);
            }
        }
        [TestMethod]
        public void Tick_PrimaryThenAllConnectionPointsStopResponding_ReportsEachChangeOnceAndCountsNoOutage()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Up.UnionWith(new[] { _modem, _repeater, _camera });
                harness.RunUntil(5);
                harness.Up.Remove(_modem);
                harness.TakeEvents();
                harness.RunUntil(30);
                CollectionAssert.AreEqual(new[] { "PG1014|Modem|Repeater, Camera" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.OnBackup, harness.Status.State);
                harness.Up.Remove(_repeater);
                harness.RunUntil(1000);
                CollectionAssert.AreEqual(new[] { "PG1016|Camera" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.WitnessOnly, harness.Status.State);
                Assert.IsNull(harness.Status.DownSince);
                Assert.AreEqual(0, harness.PresentCount);
                harness.Up.Add(_modem);
                harness.RunUntil(1010);
                CollectionAssert.AreEqual(new[] { "PG1015|Modem" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_FirstConnectionPointTurnedOff_TreatsTheNextOneAsPrimary()
        {
            var settings = CreateSettings();
            settings.Uplinks = new[] { new Uplink("Old", "192.168.0.9", ConnectionKind.Automatic, null, false) }.Concat(settings.Uplinks).ToArray();
            using (var harness = new MonitorHarness(settings))
            {
                harness.Up.UnionWith(new[] { "192.168.0.9", _repeater });
                harness.RunUntil(0);
                CollectionAssert.AreEqual(new[] { "PG1002|Repeater", "PG1014|Modem|Repeater" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { "Modem|0", "Repeater|1", "Camera|-1" }, harness.Status.Devices.Select(x => x.Name + "|" + x.Index).ToArray());
            }
        }
        [TestMethod]
        public void Tick_NoDeviceRespondsForTheOutageThreshold_ShowsTheWarningThenShutsDown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(99.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(10), harness.Status.DownSince);
                Assert.IsNull(harness.Status.SecondsToShutdown);
                harness.RunUntil(100);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.PresentCount);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Assert.AreEqual(60, harness.Status.SecondsToShutdown);
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(160), harness.Status.ShutdownAt);
                harness.RunUntil(159.9);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.AreEqual(2, harness.Status.SecondsToShutdown);
                harness.RunUntil(160);
                CollectionAssert.AreEqual(new[] { "PG1037" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { true }, harness.ShutdownRequests);
                Assert.AreEqual(MonitorState.ShuttingDown, harness.StateAtShutdown);
                Assert.AreEqual(MonitorState.ShuttingDown, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
            }
        }
        [TestMethod]
        public void Tick_SystemClockChangedDuringAnOutage_KeepsTheThresholdAndTheCountdown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(50);
                harness.ClockShift = TimeSpan.FromHours(3);
                harness.RunUntil(99.9);
                Assert.AreEqual(0, harness.Count("PG1031"));
                harness.RunUntil(110);
                Assert.AreEqual(1, harness.Count("PG1031"));
                harness.ClockShift = TimeSpan.FromHours(-3);
                harness.RunUntil(159.9);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.AreEqual(2, harness.Status.SecondsToShutdown);
                harness.RunUntil(160);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_ForceCloseApplicationsTurnedOff_AsksForAShutdownThatDoesNotForce()
        {
            var settings = CreateSettings();
            settings.ForceCloseApplications = false;
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(160);
                CollectionAssert.AreEqual(new[] { false }, harness.ShutdownRequests);
            }
        }
        [TestMethod]
        public void Tick_ShutdownCannotBeStartedAndTheOutageContinues_ReportsItAndStartsOverAfterTheGracePeriod()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.ShutdownError = "access denied";
                harness.RunUntil(279.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1031|90", "PG1037", "PG1048|access denied" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
                Assert.AreEqual(MonitorState.ShuttingDown, harness.Status.State);
                harness.RunUntil(429.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1031|90" }, harness.TakeEvents());
                harness.RunUntil(430);
                Assert.AreEqual(2, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_TestMode_LogsInsteadOfShuttingDownAndCountsTheOutageAgain()
        {
            var settings = CreateSettings();
            settings.TestMode = true;
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(160);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1031|90", "PG1036" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.IsTrue(harness.Status.TestMode);
                harness.RunUntil(249.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                harness.RunUntil(310);
                CollectionAssert.AreEqual(new[] { "PG1031|90", "PG1036" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_DeviceRespondsBeforeTheWarning_ReportsTheLengthOfTheOutage()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(45);
                harness.Up.Add(_modem);
                harness.RunUntil(55);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1010|Modem|45" }, harness.TakeEvents());
                Assert.IsNull(harness.Status.DownSince);
            }
        }
        [TestMethod]
        public void Tick_DeviceRespondsDuringTheWarning_CancelsTheShutdown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(110);
                harness.Up.Add(_modem);
                harness.TakeEvents();
                harness.RunUntil(112);
                CollectionAssert.AreEqual(new[] { "PG1035|Modem" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                harness.RunUntil(500);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_WarningCannotBeShown_ReportsItAndStillShutsDown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.PresentError = "no session";
                harness.RunUntil(100);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1", "PG1031|90", "PG1032|no session" }, harness.TakeEvents());
                harness.RunUntil(160);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void ApplySettings_ProtectionTurnedOffDuringTheWarning_EndsTheWarningWithoutShutdown()
        {
            var settings = CreateSettings();
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(110);
                harness.TakeEvents();
                settings.Enabled = false;
                harness.ApplySettings(settings);
                CollectionAssert.AreEqual(new[] { "PG1034" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Disabled, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(0, harness.Status.Devices.Count);
                harness.Pause(TimeSpan.FromMinutes(1));
                Assert.AreEqual(MonitorState.Disabled, harness.Status.State);
                harness.RunUntil(500);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void ApplySettings_ProtectionTurnedOffAndOnBeforeTheWarning_CountsTheOutageFromTheStart()
        {
            var settings = CreateSettings();
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(50);
                harness.TakeEvents();
                settings.Enabled = false;
                harness.ApplySettings(settings);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                harness.RunUntil(60);
                settings.Enabled = true;
                harness.ApplySettings(settings);
                harness.RunUntil(149.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                harness.RunUntil(150);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void ApplySettings_SettingsObjectChangedAfterwards_DoesNotAffectTheWatcher()
        {
            var settings = CreateSettings();
            using (var harness = new MonitorHarness(settings))
            {
                harness.Up.Add(_modem);
                settings.Enabled = false;
                harness.RunUntil(0);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
                var changed = CreateSettings();
                changed.TestMode = true;
                harness.ApplySettings(changed);
                changed.TestMode = false;
                harness.RunUntil(10);
                Assert.IsTrue(harness.Status.TestMode);
                Assert.ThrowsException<ArgumentNullException>(() => harness.Monitor.ApplySettings(null));
            }
        }
        [TestMethod]
        public void ApplySettings_ConnectionPointsRemovedAndAdded_ReportsNotConfiguredOnceEachTime()
        {
            var empty = CreateSettings();
            empty.Uplinks = new[] { new Uplink("Unnamed", string.Empty, ConnectionKind.Automatic, null, true), new Uplink("Modem", _modem, ConnectionKind.Automatic, null, false) };
            using (var harness = new MonitorHarness(empty))
            {
                harness.Up.UnionWith(new[] { _modem, _camera });
                harness.RunUntil(30);
                CollectionAssert.AreEqual(new[] { "PG1004" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.NotConfigured, harness.Status.State);
                Assert.AreEqual(0, harness.PingCount);
                harness.ApplySettings(CreateSettings());
                CollectionAssert.AreEqual(new[] { "PG1002|Modem, Camera" }, harness.TakeEvents());
                harness.ApplySettings(empty);
                harness.RunUntil(60);
                CollectionAssert.AreEqual(new[] { "PG1004" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Pause_DuringTheWarning_EndsTheWarningAndCountsTheOutageAgainWhenThePauseEnds()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(110);
                harness.TakeEvents();
                harness.Pause(TimeSpan.FromMinutes(5));
                CollectionAssert.AreEqual(new[] { "PG1033", "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(410), harness.Status.PausedUntil);
                Assert.IsNull(harness.Status.SecondsToShutdown);
                harness.RunUntil(405);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                harness.RunUntil(504.9);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.IsNull(harness.Status.PausedUntil);
                harness.RunUntil(505);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Pause_BeforeTheWarningThenResume_ShowsNoWarningWhilePausedAndCountsTheOutageAgainAfterwards()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(50);
                harness.TakeEvents();
                harness.Pause(TimeSpan.FromMinutes(60));
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                harness.RunUntil(1000);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(0, harness.PresentCount);
                harness.Resume();
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(1089.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                harness.RunUntil(1090);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Pause_AfterTheUserChoseToShutDown_ClosesTheSmallWindow()
        {
            using (var harness = StartManual(CreateSettings()))
            {
                harness.RunUntil(120);
                harness.TakeEvents();
                harness.Pause(TimeSpan.FromMinutes(1));
                CollectionAssert.AreEqual(new[] { "PG1033", "PG1030|2|1" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
            }
        }
        [TestMethod]
        public void Pause_DurationOutOfRange_IsRejectedOrLimitedToOneWeek()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Up.Add(_modem);
                harness.RunUntil(0);
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => harness.Monitor.Pause(TimeSpan.Zero));
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => harness.Monitor.Pause(TimeSpan.FromSeconds(-1)));
                harness.Pause(TimeSpan.FromDays(30));
                Assert.AreEqual(MonitorHarness.Start.AddDays(7), harness.Status.PausedUntil);
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
            }
        }
        [TestMethod]
        public void Answer_ManualDuringTheWarning_StopsTheCountdownAndNeverShutsDown()
        {
            using (var harness = StartManual(CreateSettings()))
            {
                CollectionAssert.AreEqual(new[] { "PG1038" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Manual, harness.Status.State);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                Assert.IsNull(harness.Status.SecondsToShutdown);
                Assert.IsNull(harness.Status.ShutdownAt);
                harness.RunUntil(2000);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.AreEqual(1, harness.PresentCount);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
            }
        }
        [TestMethod]
        public void Answer_ThatDoesNotFitWhatIsShown_IsIgnored()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(50);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.Manual);
                harness.Answer(AlertAnswer.ShutdownNow);
                harness.Answer(AlertAnswer.StopFinal);
                harness.CloseSmallWindow();
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(110);
                harness.Answer(AlertAnswer.StopFinal);
                harness.Answer(AlertAnswer.None);
                harness.CloseSmallWindow();
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void NotifySmallWindowClosed_OutageContinues_ShowsTheWarningAgainAfterTheReminderDelay()
        {
            using (var harness = StartManual(CreateSettings()))
            {
                harness.RunUntil(130);
                harness.TakeEvents();
                harness.CloseSmallWindow();
                CollectionAssert.AreEqual(new[] { "PG1042|120" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Manual, harness.Status.State);
                harness.RunUntil(200);
                harness.CloseSmallWindow();
                harness.RunUntil(249.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                harness.RunUntil(250);
                CollectionAssert.AreEqual(new[] { "PG1040" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                Assert.AreEqual(60, harness.Status.SecondsToShutdown);
                Assert.AreEqual(2, harness.PresentCount);
                harness.RunUntil(309.9);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(310);
                CollectionAssert.AreEqual(new[] { "PG1037" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_DeviceRespondsAfterTheUserChoseToShutDown_ClosesTheSmallWindow()
        {
            using (var harness = StartManual(CreateSettings()))
            {
                harness.RunUntil(115);
                harness.Up.Add(_modem);
                harness.TakeEvents();
                harness.RunUntil(120);
                CollectionAssert.AreEqual(new[] { "PG1010|Modem|110" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Normal, harness.Status.State);
            }
        }
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Answer_ShutdownNowInTheWarningOrTheSmallWindow_ShutsDownAtOnce(bool manual)
        {
            using (var harness = manual ? StartManual(CreateSettings()) : StartOutage(CreateSettings()))
            {
                harness.RunUntil(120);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.ShutdownNow);
                CollectionAssert.AreEqual(new[] { "PG1049", "PG1037" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { true }, harness.ShutdownRequests);
                Assert.AreEqual(MonitorState.ShuttingDown, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
            }
        }
        [TestMethod]
        public void Answer_ShutdownNowInTestMode_OnlyLogs()
        {
            var settings = CreateSettings();
            settings.TestMode = true;
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(110);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.ShutdownNow);
                CollectionAssert.AreEqual(new[] { "PG1049", "PG1036" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
            }
        }
        [TestMethod]
        public void Tick_UpsLimitEnabledAndTheUserChoseToShutDown_ShowsTheFinalWarningThenShutsDownAtTheLimit()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            using (var harness = StartManual(settings))
            {
                CollectionAssert.AreEqual(new[] { "PG1038", "PG1039|12:04:10" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                Assert.AreEqual(140, harness.Status.SecondsToShutdown);
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(250), harness.Status.ShutdownAt);
                harness.Answer(AlertAnswer.StopFinal);
                harness.RunUntil(189.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.Manual, harness.Status.State);
                harness.RunUntil(190);
                CollectionAssert.AreEqual(new[] { "PG1043|60" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.FinalWarning, harness.Status.Alert);
                Assert.AreEqual(MonitorState.FinalWarning, harness.Status.State);
                Assert.AreEqual(60, harness.Status.SecondsToShutdown);
                Assert.AreEqual(2, harness.PresentCount);
                harness.RunUntil(249.9);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(250);
                CollectionAssert.AreEqual(new[] { "PG1041", "PG1037" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_UpsLimitAlreadyNearWhenTheUserChoosesToShutDown_LeavesHalfAMinuteBeforeTheShutdown()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            settings.UpsRuntimeSeconds = 150;
            using (var harness = StartManual(settings))
            {
                CollectionAssert.AreEqual(new[] { "PG1038", "PG1039|12:02:20" }, harness.TakeEvents());
                harness.RunUntil(119.9);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                harness.RunUntil(120);
                CollectionAssert.AreEqual(new[] { "PG1043|20" }, harness.TakeEvents());
                harness.RunUntil(139.9);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(140);
                CollectionAssert.AreEqual(new[] { "PG1041", "PG1037" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_UpsLimitMarginChanged_MovesTheShutdownTime()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            settings.UpsLimitMarginSeconds = 20;
            using (var harness = StartManual(settings))
                CollectionAssert.AreEqual(new[] { "PG1038", "PG1039|12:04:50" }, harness.TakeEvents());
        }
        [TestMethod]
        public void Answer_StopFinalDuringTheFinalWarning_DisablesTheUpsLimitForThisOutageOnly()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            using (var harness = StartManual(settings))
            {
                harness.RunUntil(200);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.StopFinal);
                CollectionAssert.AreEqual(new[] { "PG1044" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Manual, harness.Status.State);
                Assert.IsNull(harness.Status.ShutdownAt);
                harness.RunUntil(1000);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.CloseSmallWindow();
                harness.RunUntil(1130);
                CollectionAssert.AreEqual(new[] { "PG1042|120", "PG1040" }, harness.TakeEvents());
                harness.Answer(AlertAnswer.Manual);
                CollectionAssert.AreEqual(new[] { "PG1038" }, harness.TakeEvents());
                Assert.IsNull(harness.Status.ShutdownAt);
                harness.Up.Add(_modem);
                harness.RunUntil(1140);
                harness.Up.Clear();
                harness.RunUntil(1270);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.Manual);
                var events = harness.TakeEvents();
                Assert.AreEqual(2, events.Length);
                StringAssert.StartsWith(events[1], "PG1039|", StringComparison.Ordinal);
                Assert.IsNotNull(harness.Status.ShutdownAt);
            }
        }
        [TestMethod]
        public void Tick_SmallWindowClosedBeforeTheUpsLimit_StillShowsTheFinalWarningAndStoppingItBringsTheSmallWindowBack()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            using (var harness = StartManual(settings))
            {
                harness.RunUntil(120);
                harness.CloseSmallWindow();
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                harness.RunUntil(245);
                Assert.AreEqual(AlertKind.FinalWarning, harness.Status.Alert);
                Assert.AreEqual(0, harness.Count("PG1040"));
                harness.Answer(AlertAnswer.StopFinal);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                harness.RunUntil(1000);
                Assert.AreEqual(0, harness.Count("PG1040"));
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_AdapterOfTheConnectionPointsTurnedOff_SuspendsTheChecksAndArmsAgainWhenItIsBack()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Routes[_modem] = "eth0";
                harness.Up.Add(_modem);
                harness.RunUntil(5);
                harness.Unusable.Add("eth0");
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(1000);
                CollectionAssert.AreEqual(new[] { "PG1020" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                Assert.IsFalse(harness.Status.Armed);
                Assert.AreEqual(0, harness.Status.Devices.Count);
                Assert.AreEqual(1, harness.PingCount);
                harness.Unusable.Clear();
                harness.RunUntil(1129.9);
                CollectionAssert.AreEqual(new[] { "PG1021|120" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Arming, harness.Status.State);
                harness.RunUntil(1130);
                CollectionAssert.AreEqual(new[] { "PG1003|120", "PG1030|2|1" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_AdapterTurnedOffInTestMode_IsTreatedAsAnOutage()
        {
            var settings = CreateSettings();
            settings.TestMode = true;
            using (var harness = new MonitorHarness(settings))
            {
                harness.Routes[_modem] = "eth0";
                harness.Up.Add(_modem);
                harness.RunUntil(5);
                harness.Unusable.Add("eth0");
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(10);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_OneOfTwoAdaptersTurnedOff_IsAnOutageUntilTheOtherIsTurnedOffToo()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Routes[_modem] = "eth0";
                harness.Routes[_repeater] = "wlan0";
                harness.Routes[_camera] = "eth1";
                harness.Up.UnionWith(new[] { _modem, _repeater, _camera });
                harness.RunUntil(5);
                harness.Unusable.UnionWith(new[] { "eth0", "eth1" });
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(10);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
                harness.Unusable.Add("wlan0");
                harness.RunUntil(20);
                CollectionAssert.AreEqual(new[] { "PG1020" }, harness.TakeEvents());
                Assert.IsNull(harness.Status.DownSince);
            }
        }
        [TestMethod]
        public void Tick_OnlyTheAdapterOfAWitnessIsKnownAndTurnedOff_IsTreatedAsAnOutage()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Routes[_camera] = "eth0";
                harness.Up.Add(_camera);
                harness.RunUntil(5);
                harness.Unusable.Add("eth0");
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(10);
                CollectionAssert.AreEqual(new[] { "PG1030|2|1" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void NotifyResumed_DuringAnOutageCount_ArmsAgainAsAfterStartup()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(50);
                harness.TakeEvents();
                harness.NotifyResumed();
                CollectionAssert.AreEqual(new[] { "PG1047|120" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Arming, harness.Status.State);
                Assert.IsFalse(harness.Status.Armed);
                Assert.IsNull(harness.Status.DownSince);
                harness.RunUntil(169.9);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                harness.RunUntil(259.9);
                CollectionAssert.AreEqual(new[] { "PG1003|120", "PG1030|2|1" }, harness.TakeEvents());
                harness.RunUntil(260);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void NotifyResumed_ProtectionTurnedOff_LogsNothing()
        {
            var settings = CreateSettings();
            settings.Enabled = false;
            using (var harness = new MonitorHarness(settings))
            {
                harness.NotifyResumed();
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(MonitorState.Disabled, harness.Status.State);
            }
        }
        [TestMethod]
        public void Constructor_NullArgument_ThrowsArgumentNullException()
        {
            var settings = CreateSettings();
            using (var harness = new MonitorHarness(settings))
            {
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(null, harness, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, null, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, null, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, null, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, null, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, null, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, null, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, harness, null, TimeSpan.Zero));
            }
        }
        [TestMethod]
        public void Run_RequestMadeFromAnotherThread_IsAppliedWithoutWaitingForTheNextCheck()
        {
            var settings = CreateSettings();
            settings.PollSeconds = 300;
            using (var harness = new MonitorHarness(settings))
            using (var cancellation = new CancellationTokenSource())
            {
                harness.Up.Add(_modem);
                var monitor = harness.Monitor;
                var run = Task.Run(() => monitor.Run(cancellation.Token));
                Assert.IsTrue(SpinWait.SpinUntil(() => monitor.Status.State == MonitorState.Normal, TimeSpan.FromSeconds(10)));
                monitor.Pause(TimeSpan.FromMinutes(1));
                Assert.IsTrue(SpinWait.SpinUntil(() => monitor.Status.State == MonitorState.Paused, TimeSpan.FromSeconds(10)));
                cancellation.Cancel();
                Assert.IsTrue(run.Wait(TimeSpan.FromSeconds(10)));
            }
        }
    }
}