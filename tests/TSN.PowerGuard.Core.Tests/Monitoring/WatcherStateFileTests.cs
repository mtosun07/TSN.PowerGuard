using System;
using System.IO;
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
        public void LoadMetricOverride_PreservesPausesAndDeletesFileWhenAllCleared()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                var metric = new MetricOverrideRecord("{ETH-1}", 12, true, 35);
                WatcherStateFile.SavePauses(path, _now.AddMinutes(15), _now.AddMinutes(30), _bootTime);
                WatcherStateFile.SaveMetricOverride(path, metric);
                Assert.AreEqual(metric, WatcherStateFile.LoadMetricOverride(path));
                Assert.AreEqual(TimeSpan.FromMinutes(25), WatcherStateFile.LoadInternetPause(path, _now.AddMinutes(5), _bootTime));
                WatcherStateFile.SavePauses(path, null, null, _bootTime);
                Assert.IsTrue(File.Exists(path));
                Assert.AreEqual(metric, WatcherStateFile.LoadMetricOverride(path));
                WatcherStateFile.ClearMetricOverride(path);
                Assert.IsFalse(File.Exists(path));
            }
        }
    }
}