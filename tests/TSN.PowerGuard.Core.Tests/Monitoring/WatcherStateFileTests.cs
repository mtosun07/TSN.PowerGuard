using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class WatcherStateFileTests
    {
        private static readonly DateTime _bootTime = new DateTime(2026, 3, 9, 8, 0, 0, DateTimeKind.Local);
        private static readonly DateTime _now = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Local);

        [TestMethod]
        public void LoadPowerPause_SameBoot_ReturnsRemainingAndClearsWhenExpiredOrRebooted()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                WatcherStateFile.SavePauses(path, _now.AddMinutes(30), null, _bootTime);
                Assert.AreEqual(TimeSpan.FromMinutes(20), WatcherStateFile.LoadPowerPause(path, _now.AddMinutes(10), _bootTime.AddSeconds(2)));
                Assert.IsNull(WatcherStateFile.LoadPowerPause(path, _now.AddMinutes(30), _bootTime));
                Assert.IsNull(WatcherStateFile.LoadPowerPause(path, _now.AddMinutes(10), _bootTime.AddMinutes(8)));
            }
        }
        [TestMethod]
        public void LoadWokenAdapters_PersistedBeforeReboot_SurvivesBootChangeAndPreservesPauses()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                var records = new[] { new WokenAdapterRecord("{NIC-1}", WokenTargetKind.AdapterEnable), new WokenAdapterRecord(Guid.Empty.ToString("D"), WokenTargetKind.WifiRadio) };
                WatcherStateFile.SavePauses(path, _now.AddMinutes(25), null, _bootTime);
                WatcherStateFile.SaveWokenAdapters(path, records);
                Assert.AreEqual(TimeSpan.FromMinutes(15), WatcherStateFile.LoadPowerPause(path, _now.AddMinutes(10), _bootTime));
                Assert.AreEqual(2, WatcherStateFile.LoadWokenAdapters(path).Count);
                WatcherStateFile.SavePauses(path, null, null, _bootTime);
                Assert.IsTrue(File.Exists(path));
                Assert.AreEqual(2, WatcherStateFile.LoadWokenAdapters(path).Count);
                WatcherStateFile.SaveWokenAdapters(path, Array.Empty<WokenAdapterRecord>());
                Assert.IsFalse(File.Exists(path));
            }
        }
        [TestMethod]
        public void LoadPowerPause_LegacyPausedUntilKey_IsStillSupported()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                File.WriteAllText(path, "{\"PausedUntil\":\"" + _now.AddMinutes(20).ToUniversalTime().ToString("o") + "\",\"BootTime\":\"" + _bootTime.ToUniversalTime().ToString("o") + "\"}");
                Assert.AreEqual(TimeSpan.FromMinutes(10), WatcherStateFile.LoadPowerPause(path, _now.AddMinutes(10), _bootTime));
            }
        }
        [TestMethod]
        public void LoadLearnedDevices_SavedOrDamagedFile_ReturnsTheDevicesOrNothing()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("devices.json");
                var store = new FileLearnedDeviceStore(path);
                Assert.AreEqual(0, store.LoadLearnedDevices().Count);
                for (var i = 0; i < 2; i++)
                    store.SaveLearnedDevices(new[] { new LearnedDevice("d1", "192.168.0.50", "192.168.0.77", new[] { new LearnedHardwareAddress("{NIC-1}", "Ev", "AA:BB:CC:DD:EE:FF") }) });
                var device = new FileLearnedDeviceStore(path).LoadLearnedDevices()[0];
                Assert.AreEqual("192.168.0.50", device.RecordedAddress);
                Assert.AreEqual("192.168.0.77", device.CurrentAddress);
                Assert.AreEqual("AA:BB:CC:DD:EE:FF", device.HardwareAddresses[0].Address);
                File.WriteAllText(path, "{\"Devices\":[{\"Id\":");
                Assert.AreEqual(0, store.LoadLearnedDevices().Count);
            }
        }
        [TestMethod]
        public void TakeApplicationSessions_SavedBeforeTheServiceStopped_ReturnsThemOnceAndNotAfterAReboot()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("sessions.json");
                ApplicationSessionsFile.Save(path, new[] { 1, 3 }, _bootTime);
                CollectionAssert.AreEqual(new[] { 1, 3 }, ApplicationSessionsFile.Take(path, _bootTime.AddSeconds(2)).ToArray());
                Assert.AreEqual(0, ApplicationSessionsFile.Take(path, _bootTime).Count);
                ApplicationSessionsFile.Save(path, new[] { 1 }, _bootTime);
                Assert.AreEqual(0, ApplicationSessionsFile.Take(path, _bootTime.AddMinutes(8)).Count);
                Assert.IsFalse(File.Exists(path));
            }
        }
        [TestMethod]
        public void TryLoadMetricOverrides_PreservesPausesWithTheirKindAndDeletesFileWhenAllCleared()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                var metrics = new[] { new MetricOverrideRecord("{ETH-1}", 12, true, 35), new MetricOverrideRecord("{ETH-2}", 14, false, 50) };
                WatcherStateFile.SavePauses(path, _now.AddMinutes(15), _now.AddMinutes(30), _bootTime, true);
                Assert.IsTrue(WatcherStateFile.TrySaveMetricOverrides(path, metrics));
                Assert.IsTrue(WatcherStateFile.LoadPowerPauseEndsWithPower(path));
                Assert.IsTrue(WatcherStateFile.TryLoadMetricOverrides(path, out var loaded));
                CollectionAssert.AreEqual(metrics, loaded.ToArray());
                Assert.AreEqual(TimeSpan.FromMinutes(25), WatcherStateFile.LoadInternetPause(path, _now.AddMinutes(5), _bootTime));
                WatcherStateFile.SavePauses(path, null, null, _bootTime);
                Assert.IsTrue(File.Exists(path));
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.IsFalse(WatcherStateFile.TryLoadMetricOverrides(path, out _));
                    Assert.IsFalse(WatcherStateFile.TrySaveMetricOverrides(path, Array.Empty<MetricOverrideRecord>()));
                }
                Assert.IsTrue(WatcherStateFile.TryLoadMetricOverrides(path, out loaded));
                CollectionAssert.AreEqual(metrics, loaded.ToArray());
                Assert.IsTrue(WatcherStateFile.TrySaveMetricOverrides(path, Array.Empty<MetricOverrideRecord>()));
                Assert.IsFalse(File.Exists(path));
            }
        }
        [TestMethod]
        public void TryLoadMetricOverrides_FileOfAnEarlierVersion_ReturnsItsSingleRecord()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                File.WriteAllText(path, "{\"MetricOverride\":{\"AdapterId\":\"{ETH-1}\",\"InterfaceIndex\":12,\"OriginalAutomaticMetric\":true,\"OriginalMetric\":35}}");
                Assert.IsTrue(WatcherStateFile.TryLoadMetricOverrides(path, out var records));
                Assert.AreEqual(new MetricOverrideRecord("{ETH-1}", 12, true, 35), records.Single());
                File.WriteAllText(path, "{\"MetricOverrides\":[{\"AdapterId\":\"{ETH-1}\",\"InterfaceIndex\":12,\"OriginalMetric\":35}]}");
                Assert.IsTrue(WatcherStateFile.TryLoadMetricOverrides(path, out records));
                Assert.AreEqual(0, records.Count);
            }
        }
    }
}