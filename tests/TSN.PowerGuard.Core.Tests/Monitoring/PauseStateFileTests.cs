using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Monitoring
{
    [TestClass]
    public sealed class PauseStateFileTests
    {
        private static readonly DateTime _bootTime = new DateTime(2026, 3, 9, 8, 0, 0, DateTimeKind.Local);
        private static readonly DateTime _now = new DateTime(2026, 3, 9, 12, 0, 0, DateTimeKind.Local);

        [TestMethod]
        public void Load_PauseSavedDuringTheSameBoot_ReturnsWhatIsLeftUntilItEnds()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                PauseStateFile.Save(path, _now.AddMinutes(30), _bootTime);
                Assert.AreEqual(TimeSpan.FromMinutes(20), PauseStateFile.Load(path, _now.AddMinutes(10), _bootTime.AddSeconds(2)));
                Assert.IsNull(PauseStateFile.Load(path, _now.AddMinutes(30), _bootTime));
            }
        }
        [TestMethod]
        public void Load_ComputerRestartedSinceThePauseWasSaved_ReturnsNull()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                PauseStateFile.Save(path, _now.AddMinutes(30), _bootTime);
                Assert.IsNull(PauseStateFile.Load(path, _now.AddMinutes(10), _now.AddMinutes(8)));
            }
        }
        [TestMethod]
        public void Save_NoPause_RemovesTheFileSoThatNothingIsRestored()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("state.json");
                PauseStateFile.Save(path, _now.AddMinutes(30), _bootTime);
                PauseStateFile.Save(path, null, _bootTime);
                Assert.IsFalse(File.Exists(path));
                Assert.IsNull(PauseStateFile.Load(path, _now, _bootTime));
                File.WriteAllText(path, "{\"PausedUntil\":5");
                Assert.IsNull(PauseStateFile.Load(path, _now, _bootTime));
            }
        }
    }
}