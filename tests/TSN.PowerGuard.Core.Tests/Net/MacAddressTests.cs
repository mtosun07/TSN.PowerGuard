using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Tests.Net
{
    [TestClass]
    public sealed class MacAddressTests
    {
        [TestMethod]
        [DataRow("A8:10:20:30:40:50", "A8:10:20:30:40:50", true)]
        [DataRow("A8:10:20:30:40:50", "A8:10:20:30:40:54", true)]
        [DataRow("A8:10:20:30:40:50", "aa:10:20:30:40:51", true)]
        [DataRow("A8:10:20:30:40:50", "A8:10:20:30:40:70", false)]
        [DataRow("A8:10:20:30:40:50", "A8:10:20:30:41:50", false)]
        [DataRow("A8:10:20:30:40:50", "AC:10:20:30:40:50", false)]
        [DataRow("A8:10:20:30:40:50", "", false)]
        [DataRow("", "", false)]
        [DataRow("A8:10:20:30:40:50", "not an address", false)]
        public void AreSameDevice_AddressPairs_MatchesOnlyTheAddressBlockOfOneDevice(string first, string second, bool expected) => Assert.AreEqual(expected, MacAddress.AreSameDevice(first, second));
    }
}