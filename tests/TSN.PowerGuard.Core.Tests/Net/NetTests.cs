using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Tests.Net
{
    [TestClass]
    public sealed class NetTests
    {
        private const string _loopback = "127.0.0.1";



        [TestMethod]
        public void Ping_LoopbackAmongAddressesThatCannotBePinged_ReportsEachAddressInOrder()
        {
            CollectionAssert.AreEqual(new[] { false, true, false, false, true, false }, new Pinger().Ping(new[] { "localhost", _loopback, string.Empty, "192.168.0.256", _loopback, null }, 1000, 1).ToArray());
        }
        [TestMethod] public void Ping_NoAttempts_ReportsNoResponse() => CollectionAssert.AreEqual(new[] { false }, new Pinger().Ping(new[] { _loopback }, 1000, 0).ToArray());
        [TestMethod] public void Ping_NoAddresses_ReturnsAnEmptyList() => Assert.AreEqual(0, new Pinger().Ping(Array.Empty<string>(), 1000, 2).Count);
        [TestMethod]
        public void Ping_InvalidArguments_Throw()
        {
            Assert.ThrowsException<ArgumentNullException>(() => new Pinger().Ping(null, 1000, 2));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new Pinger().Ping(new[] { _loopback }, -1, 2));
        }
        [TestMethod]
        public void FindAdapter_LoopbackAddress_ReturnsAnAdapterThatIsUsable()
        {
            var adapters = new NetworkAdapters();
            var id = adapters.FindAdapter(_loopback);
            Assert.IsFalse(string.IsNullOrEmpty(id));
            Assert.IsTrue(adapters.IsUsable(id));
            Assert.IsTrue(adapters.IsUsable(id.ToUpperInvariant()));
        }
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("localhost")]
        [DataRow("192.168.0.256")]
        public void FindAdapter_NotAnAddress_ReturnsNull(string address) => Assert.IsNull(new NetworkAdapters().FindAdapter(address));
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("{00000000-0000-0000-0000-000000000001}")]
        public void IsUsable_AdapterThatDoesNotExist_ReturnsFalse(string adapterId) => Assert.IsFalse(new NetworkAdapters().IsUsable(adapterId));
        [TestMethod]
        public void GetProfiles_SavedProfiles_AreNamedAndDistinct()
        {
            var profiles = WlanClient.GetProfiles();
            Assert.IsTrue(profiles.All(x => !string.IsNullOrEmpty(x)));
            Assert.AreEqual(profiles.Count, profiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
        [TestMethod]
        public void IsProfileInRange_ProfileThatDoesNotExist_ReturnsFalse()
        {
            var client = new WlanClient();
            Assert.IsFalse(client.IsProfileInRange(null));
            Assert.IsFalse(client.IsProfileInRange(string.Empty));
            Assert.IsFalse(client.IsProfileInRange(Guid.NewGuid().ToString()));
            Assert.IsFalse(client.Connect(null));
            Assert.IsFalse(client.Connect(string.Empty));
        }
        [TestMethod]
        public void CurrentProfile_WhenConnected_IsASavedProfileThatIsInRange()
        {
            var client = new WlanClient();
            var current = client.CurrentProfile;
            if (current == null)
                Assert.Inconclusive("The computer is not connected over Wi-Fi.");
            Assert.IsTrue(client.IsAvailable);
            CollectionAssert.Contains(WlanClient.GetProfiles().ToArray(), current);
            Assert.IsTrue(client.IsProfileInRange(current));
            Assert.IsTrue(client.IsProfileInRange(current.ToUpperInvariant()));
        }
        [TestMethod]
        public void Uptime_AndElapsed_AdvanceWithoutGoingBackwards()
        {
            var clock = new SystemClock();
            var uptime = SystemClock.Uptime;
            var elapsed = clock.Elapsed;
            Assert.IsTrue(uptime > TimeSpan.Zero);
            Assert.IsTrue(Math.Abs((DateTime.Now - SystemClock.BootTime - uptime).TotalSeconds) < 5);
            Assert.IsTrue(clock.Elapsed >= elapsed);
            Assert.IsTrue(Math.Abs((DateTime.Now - clock.Now).TotalSeconds) < 5);
        }
    }
}