using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Tests.Updates
{
    [TestClass]
    public sealed class ReleaseSignatureTests
    {
        private const string _assetName = "TSN.PowerGuard-3.1.0-Setup.exe";
        private const string _sha256 = "741ecc2d808ad52501e5299f5f8403f3da4899f7f4eb1ca4c62936c27e01682f";

        private static readonly Version _version = new Version(3, 1, 0);



        private static string Sign(RSA key, string version, string file, string sha256)
        {
            var signature = key.SignData(Encoding.UTF8.GetBytes("TSN.PowerGuard release\nRSA-PKCS1-SHA256\n1\n" + version + "\n" + file + "\n" + sha256), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return "{\"algorithm\":\"RSA-PKCS1-SHA256\",\"key\":\"1\",\"version\":\"" + version + "\",\"file\":\"" + file + "\",\"sha256\":\"" + sha256 + "\",\"signature\":\"" + Convert.ToBase64String(signature) + "\"}";
        }

        [TestMethod]
        public void TryVerify_SignedForThisRelease_ReturnsTheSignedDigest()
        {
            using (var key = new RSACryptoServiceProvider(3072))
            {
                Assert.IsTrue(ReleaseSignature.TryVerify(Sign(key, "3.1.0", _assetName, _sha256), _version, _assetName, key.ExportParameters(false).Modulus, out var sha256));
                Assert.AreEqual(_sha256, sha256);
            }
        }
        [TestMethod]
        public void TryVerify_EmbeddedKey_IsCompleteAndRejectsAForeignSignature()
        {
            Assert.AreEqual(3072, ReleaseSignature.KeyBits);
            using (var foreignKey = new RSACryptoServiceProvider(3072))
                Assert.IsFalse(ReleaseSignature.TryVerify(Sign(foreignKey, "3.1.0", _assetName, _sha256), _version, _assetName, out _));
        }
        [TestMethod]
        public void TryVerify_ChangedReusedOrForeignSignature_IsRejected()
        {
            using (var key = new RSACryptoServiceProvider(3072))
            using (var foreignKey = new RSACryptoServiceProvider(3072))
            {
                var modulus = key.ExportParameters(false).Modulus;
                var valid = Sign(key, "3.1.0", _assetName, _sha256);
                var texts = new[]
                {
                    valid.Replace(_sha256, new string('0', 64)),
                    Sign(foreignKey, "3.1.0", _assetName, _sha256),
                    Sign(key, "3.0.0", _assetName, _sha256),
                    Sign(key, "3.0.0", _assetName, _sha256).Replace("3.0.0", "3.1.0"),
                    Sign(key, "3.1.0", "Other-Setup.exe", _sha256),
                    valid.Replace("RSA-PKCS1-SHA256", "none"),
                    valid.Substring(0, valid.IndexOf(",\"signature\"", StringComparison.Ordinal)) + "}",
                    "not a signature",
                    string.Empty
                };
                foreach (var text in texts)
                {
                    Assert.IsFalse(ReleaseSignature.TryVerify(text, _version, _assetName, modulus, out var sha256), text);
                    Assert.IsNull(sha256);
                }
            }
        }
    }
}