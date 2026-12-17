using System.Linq;
using System.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Tests.Net
{
    [TestClass]
    public sealed class PointerQueryTests
    {
        private static readonly byte[] _question = PointerQuery.Create(IPAddress.Parse("192.0.2.7"), 9);



        private static byte[] CreateAnswer(params byte[] name)
        {
            var header = _question.Take(12).ToArray();
            header[7] = 1;
            return header.Concat(_question.Skip(12)).Concat(new byte[] { 0xC0, 12, 0, 12, 0, 1, 0, 0, 0, 60, 0, (byte)name.Length }).Concat(name).ToArray();
        }

        [TestMethod]
        public void TryReadAnswer_CompressedName_ReadsTheWholeName()
        {
            Assert.IsTrue(PointerQuery.TryReadAnswer(CreateAnswer(2, (byte)'t', (byte)'v', 0xC0, 22), out var name));
            Assert.AreEqual("tv.in-addr.arpa", name);
        }
        [TestMethod]
        public void TryReadAnswer_DamagedOrEndlessMessage_IsRejected()
        {
            var endless = CreateAnswer(0xC0, 0);
            endless[endless.Length - 1] = (byte)(endless.Length - 2);
            Assert.IsFalse(PointerQuery.TryReadAnswer(endless, out _));
            Assert.IsFalse(PointerQuery.TryReadAnswer(_question, out _));
            var valid = CreateAnswer(2, (byte)'t', (byte)'v', 0);
            for (var length = 0; length < valid.Length; length++)
                Assert.IsFalse(PointerQuery.TryReadAnswer(valid.Take(length).ToArray(), out _));
        }
    }
}