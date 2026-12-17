using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Tests.Updates
{
    [TestClass]
    public sealed class UpdateNoticeStateTests
    {
        private static readonly DateTime _now = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);



        [TestMethod]
        public void RecordCheck_SavedAndLoadedAgain_AnnouncesEachVersionOnceAndChecksWeeklyAfterAWeek()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("update.json");
                var state = UpdateNoticeState.Load(path);
                Assert.IsTrue(state.IsDue(UpdateCheck.Weekly, false, _now));
                Assert.IsFalse(state.IsDue(UpdateCheck.Off, false, _now));
                Assert.IsTrue(state.RecordCheck(_now, "2.4.1"));
                state.Save(path);
                state = UpdateNoticeState.Load(path);
                Assert.IsFalse(state.RecordCheck(_now.AddDays(1), "2.4.1"));
                Assert.IsFalse(state.IsDue(UpdateCheck.Weekly, false, _now.AddDays(6)));
                Assert.IsTrue(state.IsDue(UpdateCheck.Weekly, false, _now.AddDays(8)));
                Assert.IsTrue(state.IsDue(UpdateCheck.EveryStart, false, _now.AddDays(1)));
                Assert.IsFalse(state.IsDue(UpdateCheck.EveryStart, true, _now.AddDays(1)));
                Assert.IsTrue(state.RecordCheck(_now.AddDays(8), "2.5.0"));
            }
        }
    }
}