using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests
{
    [TestClass]
    public sealed class DataFolderTests
    {
        private static string UsersFolder => Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

        [TestMethod]
        public void IsSafe_SystemFolderFolderOthersMayChangeAndOwnFolder_AcceptsOnlyTheFirst()
        {
            using (var folder = new TemporaryFolder())
            {
                Assert.IsTrue(DataFolder.IsSafe(UsersFolder));
                Assert.IsFalse(DataFolder.IsSafe(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)));
                Assert.IsFalse(DataFolder.IsSafe(folder.Path));
                Assert.IsFalse(DataFolder.IsSafe(folder.Combine("missing")));
            }
        }
        [TestMethod]
        public void Protect_FolderOfAnotherUser_IsNeitherReadNorWritten()
        {
            using (var folder = new TemporaryFolder())
            {
                var config = folder.Combine("config.json");
                var state = folder.Combine("state.json");
                SettingsFile.Save(config, new PowerGuardSettings { OutageSeconds = 30 });
                Assert.IsTrue(WatcherStateFile.TrySaveMetricOverrides(state, new[] { new MetricOverrideRecord("{ETH-1}", 12, true, 35) }));
                try
                {
                    DataFolder.Protect(folder.Path);
                    Assert.IsFalse(DataFolder.IsTrusted(folder.Path));
                    Assert.IsFalse(SettingsFile.TryLoad(config, out _));
                    Assert.IsFalse(WatcherStateFile.TryLoadMetricOverrides(state, out _));
                    Assert.ThrowsException<UnauthorizedAccessException>(() => SettingsFile.Save(config, new PowerGuardSettings { OutageSeconds = 40 }));
                }
                finally
                {
                    DataFolder.Protect(folder.Combine("other"));
                }
                Assert.IsTrue(SettingsFile.TryLoad(config, out var settings));
                Assert.AreEqual(30, settings.OutageSeconds);
            }
        }
    }
}