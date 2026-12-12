using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Tests.Configuration
{
    [TestClass]
    public sealed class SettingsFileTests
    {
        [TestMethod]
        public void TryLoad_MissingFileOrFolder_ReturnsTheDefaults()
        {
            using (var folder = new TemporaryFolder())
            {
                Assert.IsTrue(SettingsFile.TryLoad(folder.Combine("config.json"), out var fromMissingFile));
                Assert.AreEqual(90, fromMissingFile.OutageSeconds);
                Assert.IsTrue(SettingsFile.TryLoad(Path.Combine(folder.Combine("missing"), "config.json"), out var fromMissingFolder));
                Assert.AreEqual(0, fromMissingFolder.Uplinks.Count);
            }
        }
        [TestMethod]
        [DataRow("")]
        [DataRow("{\"PollSeconds\":")]
        [DataRow("[1,2]")]
        [DataRow("\"text\"")]
        public void TryLoad_ContentThatIsNotAJsonObject_ReturnsFalseWithoutSettings(string content)
        {
            using (var folder = new TemporaryFolder())
            {
                File.WriteAllText(folder.Combine("config.json"), content);
                Assert.IsFalse(SettingsFile.TryLoad(folder.Combine("config.json"), out var settings));
                Assert.IsNull(settings);
            }
        }
        [TestMethod]
        public void TryLoad_FileLockedByAnotherWriter_ReturnsFalse()
        {
            using (var folder = new TemporaryFolder())
            {
                File.WriteAllText(folder.Combine("config.json"), "{}");
                using (new FileStream(folder.Combine("config.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert.IsFalse(SettingsFile.TryLoad(folder.Combine("config.json"), out _));
            }
        }
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void TryLoad_Utf8WithOrWithoutByteOrderMark_KeepsNonAsciiNames(bool byteOrderMark)
        {
            using (var folder = new TemporaryFolder())
            {
                File.WriteAllText(folder.Combine("config.json"), "{\"OutageSeconds\":45,\"Uplinks\":[{\"Name\":\"Çatı katı İş\",\"Address\":\"192.168.0.1\",\"Enabled\":true}]}", new UTF8Encoding(byteOrderMark));
                Assert.IsTrue(SettingsFile.TryLoad(folder.Combine("config.json"), out var settings));
                Assert.AreEqual(45, settings.OutageSeconds);
                Assert.AreEqual("Çatı katı İş", settings.Uplinks.Single().Name);
            }
        }
        [TestMethod] public void TryLoad_NullPath_ThrowsArgumentNullException() => Assert.ThrowsException<ArgumentNullException>(() => SettingsFile.TryLoad(null, out _));
        [TestMethod]
        public void Save_NewFolderThenExistingFile_WritesTheSettingsAndLeavesNoTemporaryFile()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = Path.Combine(folder.Combine("data"), "config.json");
                SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 30 });
                SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 40, Witnesses = new[] { new Witness("Kamera ş", "192.168.0.9", true) } });
                Assert.IsTrue(SettingsFile.TryLoad(path, out var settings));
                Assert.AreEqual(40, settings.OutageSeconds);
                Assert.AreEqual("Kamera ş", settings.Witnesses.Single().Name);
                CollectionAssert.AreEqual(new[] { "config.json" }, Directory.GetFiles(folder.Combine("data")).Select(Path.GetFileName).ToArray());
            }
        }
        [TestMethod]
        public void Save_File_IsIndentedUtf8WithByteOrderMark()
        {
            using (var folder = new TemporaryFolder())
            {
                SettingsFile.Save(folder.Combine("config.json"), new PowerGuardSettings());
                var bytes = File.ReadAllBytes(folder.Combine("config.json"));
                CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
                StringAssert.StartsWith(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), "{\r\n  \"Language\": \"auto\",\r\n  \"Enabled\": true,", StringComparison.Ordinal);
            }
        }
        [TestMethod]
        public void Save_TargetLockedByAReader_ThrowsAndKeepsThePreviousContent()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = folder.Combine("config.json");
                SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 30 });
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Assert.ThrowsException<IOException>(() => SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 40 }));
                Assert.IsTrue(SettingsFile.TryLoad(path, out var settings));
                Assert.AreEqual(30, settings.OutageSeconds);
            }
        }
        [TestMethod]
        public void Save_NullArgument_ThrowsArgumentNullException()
        {
            Assert.AreEqual("path", Assert.ThrowsException<ArgumentNullException>(() => SettingsFile.Save(null, new PowerGuardSettings())).ParamName);
            Assert.AreEqual("settings", Assert.ThrowsException<ArgumentNullException>(() => SettingsFile.Save("config.json", null)).ParamName);
        }
    }
}