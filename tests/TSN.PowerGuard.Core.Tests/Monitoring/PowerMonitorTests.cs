using System;
using System.Globalization;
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



        private static PowerDevice PingDevice(string id, string name, string address, bool enabled = true, string parentId = null) => new PowerDevice(id, name, enabled, true, address, parentId, false, null, null, false, null);
        private static PowerGuardSettings CreateSettings() => new PowerGuardSettings { Devices = new[] { PingDevice("d1", "Modem", _modem), PingDevice("d2", "Repeater", _repeater), PingDevice("d3", "Camera", _camera, true, "d1") } };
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
                Assert.IsTrue(status.PowerWatcherEnabled);
                Assert.IsFalse(status.TestMode);
                Assert.IsNull(status.DownSince);
                Assert.IsNull(status.PausedUntil);
                CollectionAssert.AreEqual(new[] { "Modem|Working|Ping|192.168.0.1|True", "Repeater|NoResponse|None|192.168.0.2|False", "Camera|Working|Ping|192.168.0.50|True" }, status.Devices.Select(x => string.Join("|", x.Name, x.Health, x.Signal, x.Detail, x.IsUp)).ToArray());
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
                CollectionAssert.AreEqual(new[] { "PG1003|120" }, harness.TakeEvents());
                Assert.IsTrue(harness.Status.Armed);
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
            }
        }
        [TestMethod]
        public void Tick_DisabledDeviceRespondsLongAfterStartup_IsNotCheckedAndProtectionArmsByDelay()
        {
            var settings = CreateSettings();
            settings.Devices = new[] { PingDevice("d1", "Modem", _modem), PingDevice("d3", "Camera", _camera, false) };
            using (var harness = new MonitorHarness(settings, TimeSpan.FromSeconds(500)))
            {
                harness.Up.Add(_camera);
                harness.RunUntil(0);
                CollectionAssert.AreEqual(new[] { "PG1005", "PG1003|500" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        [DataRow(true, 0)]
        [DataRow(false, 1)]
        public void Tick_FirstStep_ReportsASingleIndependentDeviceOnce(bool secondIndependentEnabled, int expected)
        {
            var settings = new PowerGuardSettings
            {
                Devices = new[]
                {
                    PingDevice("d1", "Modem", _modem),
                    PingDevice("d2", "Repeater", _repeater, secondIndependentEnabled),
                    PingDevice("d3", "Camera", _camera, true, "d1")
                }
            };
            using (var harness = new MonitorHarness(settings))
            {
                harness.Up.Add(_modem);
                harness.RunUntil(20);
                Assert.AreEqual(expected, harness.Count("PG1005"));
                Assert.AreEqual(3, harness.PingCount);
            }
        }
        [TestMethod]
        public void Tick_NoDeviceRespondsForTheOutageThreshold_ShowsTheWarningThenShutsDown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(99.9);
                CollectionAssert.AreEqual(new[] { "PG2007|3" }, harness.TakeEvents());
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
        public void Tick_ShutdownCannotBeStartedAndTheOutageContinues_TriesAgainSoonWithoutAnotherCountAndForcesProgramsToClose()
        {
            var settings = CreateSettings();
            settings.ForceCloseApplications = false;
            using (var harness = StartOutage(settings))
            {
                harness.ShutdownError = "access denied";
                harness.RunUntil(189.9);
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1031|90", "PG1037", "PG1048|access denied" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.ShuttingDown, harness.Status.State);
                harness.RunUntil(190);
                CollectionAssert.AreEqual(new[] { "PG1050", "PG1037", "PG1048|access denied" }, harness.TakeEvents());
                CollectionAssert.AreEqual(new[] { false, true }, harness.ShutdownRequests);
            }
        }
        [TestMethod]
        public void Tick_HibernationStartedButTheComputerKeepsRunningWithoutPower_ShutsDownAfterTheGracePeriod()
        {
            var settings = CreateSettings();
            settings.HibernateInsteadOfShutdown = true;
            using (var harness = StartOutage(settings))
            {
                harness.CanHibernate = true;
                harness.RunUntil(279.9);
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1031|90", "PG2012" }, harness.TakeEvents());
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(280);
                CollectionAssert.AreEqual(new[] { "PG1050", "PG1037" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.HibernateRequests);
                CollectionAssert.AreEqual(new[] { true }, harness.ShutdownRequests);
            }
        }
        [TestMethod]
        public void Tick_CheckFailsUnexpectedly_LogsTheErrorOnceAndKeepsProtecting()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.PingFailure = new InvalidOperationException("boom");
                harness.RunUntil(60);
                CollectionAssert.AreEqual(new[] { "PG1052|InvalidOperationException: boom" }, harness.TakeEvents());
                harness.PingFailure = null;
                harness.RunUntil(300);
                Assert.AreEqual(1, harness.Count("PG1031"));
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_HibernationChosenAndAvailable_HibernatesInsteadOfShuttingDownAndStartsOverAfterWaking()
        {
            var settings = CreateSettings();
            settings.HibernateInsteadOfShutdown = true;
            using (var harness = StartOutage(settings))
            {
                harness.CanHibernate = true;
                harness.RunUntil(160);
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1031|90", "PG2012" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.HibernateRequests);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                Assert.AreEqual(MonitorState.ShuttingDown, harness.Status.State);
                Assert.IsTrue(harness.Status.Hibernates);
                harness.NotifyResumed();
                harness.RunUntil(165);
                Assert.AreNotEqual(MonitorState.ShuttingDown, harness.Status.State);
                Assert.AreEqual(1, harness.HibernateRequests);
            }
        }
        [TestMethod]
        public void Tick_FirstStepAfterHibernationComesBeforeTheResumeNotice_DoesNotShutDown()
        {
            var settings = CreateSettings();
            settings.HibernateInsteadOfShutdown = true;
            using (var harness = StartOutage(settings))
            {
                harness.CanHibernate = true;
                harness.RunUntil(160);
                Assert.AreEqual(1, harness.HibernateRequests);
                harness.Sleep(3600);
                harness.RunUntil(3770);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(3910);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [DataTestMethod]
        [DataRow(false, null, new[] { "PG2007|3", "PG1031|90", "PG2013", "PG1037" }, 0)]
        [DataRow(true, "exit code 50", new[] { "PG2007|3", "PG1031|90", "PG2012", "PG2014|exit code 50", "PG1037" }, 1)]
        public void Tick_HibernationChosenButNotPossible_ShutsDownInstead(bool canHibernate, string hibernateError, string[] expectedEvents, int expectedHibernateRequests)
        {
            var settings = CreateSettings();
            settings.HibernateInsteadOfShutdown = true;
            using (var harness = StartOutage(settings))
            {
                harness.CanHibernate = canHibernate;
                harness.HibernateError = hibernateError;
                harness.RunUntil(160);
                CollectionAssert.AreEqual(expectedEvents, harness.TakeEvents());
                Assert.AreEqual(expectedHibernateRequests, harness.HibernateRequests);
                CollectionAssert.AreEqual(new[] { true }, harness.ShutdownRequests);
                Assert.AreEqual(canHibernate, harness.Status.Hibernates);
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
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1031|90", "PG1036" }, harness.TakeEvents());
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
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1010|Modem|36" }, harness.TakeEvents());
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
                CollectionAssert.AreEqual(new[] { "PG2007|3", "PG1031|90", "PG1032|no session" }, harness.TakeEvents());
                harness.RunUntil(160);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void ApplySettings_PowerWatcherDisabledDuringWarning_EndsWarningAndStaysDisabled()
        {
            var settings = CreateSettings();
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(110);
                harness.TakeEvents();
                settings.PowerWatcherEnabled = false;
                harness.ApplySettings(settings);
                CollectionAssert.AreEqual(new[] { "PG1034" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Disabled, harness.Status.State);
                Assert.IsFalse(harness.Status.PowerWatcherEnabled);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(0, harness.Status.Devices.Count);
                harness.Pause(TimeSpan.FromMinutes(1));
                Assert.AreEqual(MonitorState.Disabled, harness.Status.State);
                harness.RunUntil(500);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void ApplySettings_DevicesRemovedAndAdded_ReportsNotConfiguredOnceEachTime()
        {
            var empty = CreateSettings();
            empty.Devices = new[] { PingDevice("d1", "Unnamed", string.Empty), PingDevice("d2", "Modem", _modem, false) };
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
                CollectionAssert.AreEqual(new[] { "PG1033" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                Assert.AreEqual(AlertKind.None, harness.Status.Alert);
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(410), harness.Status.PausedUntil);
                Assert.IsNull(harness.Status.SecondsToShutdown);
                harness.RunUntil(405);
                CollectionAssert.AreEqual(new[] { "PG2007|3" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Paused, harness.Status.State);
                harness.RunUntil(499.9);
                CollectionAssert.AreEqual(new[] { "PG2007|3" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                Assert.IsNull(harness.Status.PausedUntil);
                harness.RunUntil(500);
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
                Assert.AreEqual(MonitorState.AllDown, harness.Status.State);
                harness.RunUntil(1089.9);
                CollectionAssert.AreEqual(new[] { "PG2007|3" }, harness.TakeEvents());
                harness.RunUntil(1090);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Pause_PowerReturnsAndGoesAgain_OnlyAPauseGivenForAFalseAlarmEndsAndProtects(bool givenDuringTheWarning)
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(givenDuringTheWarning ? 110 : 50);
                harness.Pause(TimeSpan.FromMinutes(60));
                harness.Up.Add(_modem);
                harness.RunUntil(200);
                Assert.AreEqual(givenDuringTheWarning ? 1 : 0, harness.Count("PG1051"));
                Assert.AreEqual(givenDuringTheWarning ? MonitorState.Normal : MonitorState.Paused, harness.Status.State);
                Assert.AreEqual(givenDuringTheWarning, harness.Status.PausedUntil == null);
                Assert.IsFalse(harness.Monitor.PauseEndsWhenPowerReturns);
                harness.TakeEvents();
                harness.Up.Clear();
                harness.RunUntil(400);
                Assert.AreEqual(givenDuringTheWarning ? 1 : 0, harness.Count("PG1031"));
            }
        }
        [TestMethod]
        public void Pause_FalseAlarmThenPowerReturns_ReportsTheOutageFromItsFirstDetection()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(110);
                harness.Pause(TimeSpan.FromMinutes(60));
                harness.RunUntil(170);
                harness.TakeEvents();
                harness.Up.Add(_modem);
                harness.RunUntil(200);
                var ended = harness.TakeEvents().Single(x => x.StartsWith("PG1010|", StringComparison.Ordinal));
                var seconds = int.Parse(ended.Substring(ended.LastIndexOf('|') + 1), CultureInfo.InvariantCulture);
                Assert.IsTrue(seconds >= 150 && seconds <= 190, ended);
            }
        }
        [TestMethod]
        public void Tick_OutageGoesOn_ChecksAgainAfterThreeSecondsInsteadOfThePollInterval()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(20);
                var before = harness.PingCount;
                harness.RunUntil(50);
                Assert.IsTrue(harness.PingCount - before >= 8, (harness.PingCount - before).ToString(CultureInfo.InvariantCulture));
            }
        }
        [TestMethod]
        public void PauseWarning_SentTwiceDuringTheWarning_StillEndsWhenPowerReturns()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(110);
                harness.PauseWarning(TimeSpan.FromMinutes(60), TimeSpan.FromDays(7));
                Assert.AreEqual(MonitorHarness.Start.AddSeconds(110).AddMinutes(60), harness.Status.PausedUntil);
                harness.Up.Add(_modem);
                harness.RunUntil(200);
                Assert.IsNull(harness.Status.PausedUntil);
            }
        }
        [TestMethod]
        public void PauseWarning_NoWarningIsOpen_DoesNotPause()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.RunUntil(50);
                harness.PauseWarning(TimeSpan.FromMinutes(60));
                Assert.IsNull(harness.Status.PausedUntil);
                harness.RunUntil(110);
                Assert.AreEqual(1, harness.Count("PG1031"));
            }
        }
        [TestMethod]
        public void Tick_TwoDevicesHaveTheSameId_StillWarnsAboutTheOutage()
        {
            using (var harness = StartOutage(new PowerGuardSettings { Devices = new[] { PingDevice("d1", "Modem", _modem), PingDevice("d1", "Repeater", _repeater) } }))
            {
                harness.RunUntil(110);
                Assert.AreEqual(0, harness.Count("PG1052"));
                Assert.AreEqual(1, harness.Count("PG1031"));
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
        public void Answer_ManualAndTheSmallWindowStaysOpen_ShowsTheWarningAgainAfterTheReminderDelayAndShutsDownIfUnanswered()
        {
            using (var harness = StartManual(CreateSettings()))
            {
                CollectionAssert.AreEqual(new[] { "PG1038" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Manual, harness.Status.State);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                Assert.IsNull(harness.Status.SecondsToShutdown);
                harness.RunUntil(225);
                Assert.AreEqual(0, harness.TakeEvents().Length);
                Assert.AreEqual(AlertKind.Manual, harness.Status.Alert);
                harness.RunUntil(235);
                CollectionAssert.AreEqual(new[] { "PG1040" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
                harness.RunUntil(300);
                CollectionAssert.AreEqual(new[] { "PG1037" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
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
                harness.RunUntil(250);
                CollectionAssert.AreEqual(new[] { "PG1040" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                Assert.AreEqual(MonitorState.Warning, harness.Status.State);
                harness.RunUntil(310);
                CollectionAssert.AreEqual(new[] { "PG1037" }, harness.TakeEvents());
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
                harness.RunUntil(190);
                CollectionAssert.AreEqual(new[] { "PG1043|60" }, harness.TakeEvents());
                Assert.AreEqual(AlertKind.FinalWarning, harness.Status.Alert);
                harness.RunUntil(250);
                CollectionAssert.AreEqual(new[] { "PG1041", "PG1037" }, harness.TakeEvents());
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Answer_ManualAfterAPause_CountsTheUpsLimitFromTheStartOfTheOutage(bool pausedDuringTheWarning)
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            settings.UpsRuntimeSeconds = 1200;
            settings.ManualReminderSeconds = 3600;
            using (var harness = StartOutage(settings))
            {
                harness.RunUntil(pausedDuringTheWarning ? 110 : 50);
                harness.Pause(TimeSpan.FromMinutes(10));
                harness.RunUntil(pausedDuringTheWarning ? 810 : 750);
                Assert.AreEqual(AlertKind.Warning, harness.Status.Alert);
                harness.TakeEvents();
                harness.Answer(AlertAnswer.Manual);
                CollectionAssert.AreEqual(new[] { "PG1038", "PG1039|12:19:10" }, harness.TakeEvents());
                harness.RunUntil(1150);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_FinalWarningIsDueDuringAScan_IsShownAtOnceWithoutRepeatingTheStep()
        {
            var settings = CreateSettings();
            settings.ForceShutdownAtUpsLimit = true;
            settings.Devices = settings.Devices.Concat(new[] { new PowerDevice("d4", "Access point", true, false, null, null, true, "HomeWifi", null, false, null) }).ToArray();
            using (var harness = StartManual(settings))
            {
                var before = harness.Statuses.Count;
                while (harness.Status.Alert != AlertKind.FinalWarning && harness.Elapsed < TimeSpan.FromSeconds(260))
                    harness.RunUntil(harness.Elapsed.TotalSeconds + 0.1);
                Assert.AreEqual(60, harness.Status.SecondsToShutdown);
                harness.RunUntil(harness.Elapsed.TotalSeconds + 50);
                Assert.IsTrue(harness.Statuses.Count - before < 120, (harness.Statuses.Count - before).ToString(CultureInfo.InvariantCulture));
            }
        }
        [TestMethod]
        public void Tick_StatusHandlerFailsDuringTheShutdown_StillShutsDown()
        {
            using (var harness = StartOutage(CreateSettings()))
            {
                harness.Monitor.StatusChanged += (sender, e) =>
                {
                    if (harness.Status.State == MonitorState.ShuttingDown)
                        throw new InvalidOperationException();
                };
                harness.RunUntil(170);
                Assert.AreEqual(1, harness.ShutdownRequests.Count);
            }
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
                Assert.IsNull(harness.Status.ShutdownAt);
                harness.RunUntil(1000);
                Assert.AreEqual(0, harness.ShutdownRequests.Count);
            }
        }
        [TestMethod]
        public void Tick_AdapterOfTheDevicesTurnedOff_SuspendsTheChecksAndArmsAgainWhenItIsBack()
        {
            using (var harness = new MonitorHarness(CreateSettings()))
            {
                harness.Routes[_modem] = MonitorHarness.WifiAdapterId;
                harness.Up.Add(_modem);
                harness.RunUntil(5);
                harness.WifiSoftwareOn = false;
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(1000);
                CollectionAssert.AreEqual(new[] { "PG1020" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.LocalNetworkOff, harness.Status.State);
                Assert.IsFalse(harness.Status.Armed);
                Assert.AreEqual(0, harness.Status.Devices.Count);
                Assert.AreEqual(1, harness.PingCount);
                harness.WifiSoftwareOn = true;
                harness.RunUntil(1129.9);
                CollectionAssert.AreEqual(new[] { "PG1021|120" }, harness.TakeEvents());
                Assert.AreEqual(MonitorState.Arming, harness.Status.State);
                harness.RunUntil(1130);
                CollectionAssert.AreEqual(new[] { "PG1003|120" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Tick_AdapterTurnedOffInTestMode_IsTreatedAsAnOutage()
        {
            var settings = CreateSettings();
            settings.TestMode = true;
            using (var harness = new MonitorHarness(settings))
            {
                harness.Routes[_modem] = MonitorHarness.WifiAdapterId;
                harness.Up.Add(_modem);
                harness.RunUntil(5);
                harness.WifiSoftwareOn = false;
                harness.Up.Clear();
                harness.TakeEvents();
                harness.RunUntil(20);
                CollectionAssert.AreEqual(new[] { "PG2007|3" }, harness.TakeEvents());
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
                harness.RunUntil(259.9);
                CollectionAssert.AreEqual(new[] { "PG1003|120", "PG2007|3" }, harness.TakeEvents());
                harness.RunUntil(260);
                CollectionAssert.AreEqual(new[] { "PG1031|90" }, harness.TakeEvents());
            }
        }
        [TestMethod]
        public void Constructor_NullArgument_ThrowsArgumentNullException()
        {
            var settings = CreateSettings();
            using (var harness = new MonitorHarness(settings))
            {
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(null, harness, harness, harness, harness, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, null, harness, harness, harness, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, null, harness, harness, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, null, harness, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, null, harness, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, null, harness, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, null, harness, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, harness, null, harness, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, harness, harness, null, harness, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, harness, harness, harness, null, harness, TimeSpan.Zero));
                Assert.ThrowsException<ArgumentNullException>(() => new PowerMonitor(settings, harness, harness, harness, harness, harness, harness, harness, harness, harness, null, TimeSpan.Zero));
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