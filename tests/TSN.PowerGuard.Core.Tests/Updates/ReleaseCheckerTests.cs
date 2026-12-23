using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Tests.Updates
{
    [TestClass]
    public sealed class ReleaseCheckerTests
    {
        private const string _sampleHash = "741ecc2d808ad52501e5299f5f8403f3da4899f7f4eb1ca4c62936c27e01682f";



        [TestMethod]
        public void TryParseLatestRelease_NewerReleaseWithSignature_ExtractsAssetAndSignature()
        {
            var json = "{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://github.com/mtosun07/TSN.PowerGuard/releases/tag/v2.0.0\",\"assets\":[{\"name\":\"TSN.PowerGuard-2.0.0-Setup.exe.sig\",\"browser_download_url\":\"https://github.com/mtosun07/TSN.PowerGuard/releases/download/v2.0.0/TSN.PowerGuard-2.0.0-Setup.exe.sig\"},{\"name\":\"TSN.PowerGuard-2.0.0-Setup.exe\",\"browser_download_url\":\"https://github.com/mtosun07/TSN.PowerGuard/releases/download/v2.0.0/TSN.PowerGuard-2.0.0-Setup.exe\"}]}";
            Assert.IsTrue(ReleaseChecker.TryParseLatestRelease(json, new Version(1, 0, 0), out var info, out var isUpToDate));
            Assert.IsFalse(isUpToDate);
            Assert.IsNotNull(info);
            Assert.AreEqual(new Version(2, 0, 0), info.Version);
            Assert.AreEqual("TSN.PowerGuard-2.0.0-Setup.exe", info.AssetName);
            Assert.AreEqual("https://github.com/mtosun07/TSN.PowerGuard/releases/download/v2.0.0/TSN.PowerGuard-2.0.0-Setup.exe", info.DownloadUri.AbsoluteUri);
            Assert.AreEqual("https://github.com/mtosun07/TSN.PowerGuard/releases/download/v2.0.0/TSN.PowerGuard-2.0.0-Setup.exe.sig", info.SignatureUri.AbsoluteUri);
        }
        [TestMethod]
        public void TryParseLatestRelease_SameOrOlderVersion_MarksUpToDate()
        {
            var json = "{\"tag_name\":\"v2.0.0\",\"assets\":[]}";
            Assert.IsTrue(ReleaseChecker.TryParseLatestRelease(json, new Version(2, 0, 0), out var info, out var isUpToDate));
            Assert.IsTrue(isUpToDate);
            Assert.IsNull(info);
        }
        [TestMethod]
        public void TryParseLatestRelease_MissingSignatureOrHttpUri_IsRejected()
        {
            var unsigned = "{\"tag_name\":\"v2.0.0\",\"assets\":[{\"name\":\"TSN.PowerGuard-2.0.0-Setup.exe\",\"digest\":\"sha256:" + _sampleHash + "\",\"browser_download_url\":\"https://example.com/setup-Setup.exe\"}]}";
            Assert.IsFalse(ReleaseChecker.TryParseLatestRelease(unsigned, new Version(1, 0, 0), out var unsignedInfo, out var unsignedUp));
            Assert.IsNull(unsignedInfo);
            Assert.IsFalse(unsignedUp);
            var httpUri = "{\"tag_name\":\"v2.0.0\",\"assets\":[{\"name\":\"TSN.PowerGuard-2.0.0-Setup.exe\",\"browser_download_url\":\"http://example.com/setup-Setup.exe\"},{\"name\":\"TSN.PowerGuard-2.0.0-Setup.exe.sig\",\"browser_download_url\":\"https://example.com/setup-Setup.exe.sig\"}]}";
            Assert.IsFalse(ReleaseChecker.TryParseLatestRelease(httpUri, new Version(1, 0, 0), out _, out _));
            var invalidName = "{\"tag_name\":\"v2.0.0\",\"assets\":[{\"name\":\"TSN|2.0.0-Setup.exe\",\"browser_download_url\":\"https://example.com/setup-Setup.exe\"},{\"name\":\"TSN|2.0.0-Setup.exe.sig\",\"browser_download_url\":\"https://example.com/setup-Setup.exe.sig\"}]}";
            Assert.IsFalse(ReleaseChecker.TryParseLatestRelease(invalidName, new Version(1, 0, 0), out _, out _));
        }
        [TestMethod]
        public void VerifyFileSha256_ValidAndTamperedFile_MatchesExpectedResult()
        {
            using (var folder = new TemporaryFolder())
            {
                var file = folder.Combine("setup.exe");
                var bytes = Encoding.UTF8.GetBytes("sample installer payload");
                File.WriteAllBytes(file, bytes);
                string actualHex;
                using (var sha = SHA256.Create())
                    actualHex = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty);
                Assert.IsTrue(ReleaseChecker.VerifyFileSha256(file, actualHex));
                Assert.IsFalse(ReleaseChecker.VerifyFileSha256(file, new string('0', 64)));
            }
        }
        [TestMethod]
        public void GetVersionTermsUri_PointsToTheTextOfTheReleaseTag()
        {
            Assert.AreEqual("https://github.com/mtosun07/TSN.PowerGuard/blob/v2.4.0/installer/VersionTerms.tr.txt", ReleaseChecker.GetVersionTermsUri(new Version(2, 4, 0, 7), true).AbsoluteUri);
            Assert.AreEqual("https://github.com/mtosun07/TSN.PowerGuard/blob/v2.4.0/installer/VersionTerms.txt", ReleaseChecker.GetVersionTermsUri(new Version(2, 4, 0), false).AbsoluteUri);
        }
    }
}