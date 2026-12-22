using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;

namespace TSN.PowerGuard.Tests.Configuration
{
    [TestClass]
    public sealed class SettingsFileTests
    {
        [TestMethod]
        public void TryLoad_MissingFileOrFolder_ReturnsDefaultsWithoutMigration()
        {
            using (var folder = new TemporaryFolder())
            {
                Assert.IsTrue(SettingsFile.TryLoad(folder.Combine("config.json"), out var fromMissingFile, out var migrated));
                Assert.IsFalse(migrated);
                Assert.AreEqual(90, fromMissingFile.OutageSeconds);
                Assert.IsTrue(SettingsFile.TryLoad(Path.Combine(folder.Combine("missing"), "config.json"), out var fromMissingFolder));
                Assert.AreEqual(0, fromMissingFolder.Devices.Count);
            }
        }
        [TestMethod]
        public void TryLoad_LegacyFile_ReportsMigrationAndBackupDoesNotOverwriteExistingBackup()
        {
            using (var folder = new TemporaryFolder())
            {
                var config = folder.Combine("config.json");
                var backup = folder.Combine("config.v1.bak.json");
                var legacyText = "{\"OutageSeconds\":75,\"Uplinks\":[{\"Name\":\"Modem\",\"Address\":\"192.168.0.1\",\"Enabled\":true}]}";
                File.WriteAllText(config, legacyText, new UTF8Encoding(true));
                Assert.IsTrue(SettingsFile.TryLoad(config, out var settings, out var migrated));
                Assert.IsTrue(migrated);
                Assert.AreEqual(75, settings.OutageSeconds);
                SettingsFile.BackupLegacyIfNeeded(config, backup);
                Assert.AreEqual(legacyText, File.ReadAllText(backup));
                SettingsFile.Save(config, settings);
                SettingsFile.BackupLegacyIfNeeded(config, backup);
                Assert.AreEqual(legacyText, File.ReadAllText(backup));
                Assert.IsTrue(SettingsFile.TryLoad(config, out _, out var migratedAfterSave));
                Assert.IsFalse(migratedAfterSave);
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
        public void Save_NewFolderThenExistingFile_WritesIndentedUtf8WithBomAndLeavesNoTemporaryFile()
        {
            using (var folder = new TemporaryFolder())
            {
                var path = Path.Combine(folder.Combine("data"), "config.json");
                SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 30 });
                SettingsFile.Save(path, new PowerGuardSettings { OutageSeconds = 40, Devices = new[] { new PowerDevice("d1", "Çatı Ş", true, true, "192.168.0.1", null, false, null, null, false, null) } });
                Assert.IsTrue(SettingsFile.TryLoad(path, out var settings));
                Assert.AreEqual(40, settings.OutageSeconds);
                Assert.AreEqual("Çatı Ş", settings.Devices.Single().Name);
                CollectionAssert.AreEqual(new[] { "config.json" }, Directory.GetFiles(folder.Combine("data")).Select(Path.GetFileName).ToArray());
                var bytes = File.ReadAllBytes(path);
                CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
            }
        }
        [TestMethod]
        public void Save_TargetLockedByAReader_ThrowsAndKeepsPreviousContent()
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
        public void SaveCopy_NewThenExistingCopy_KeepsOtherUsersOut()
        {
            using (var folder = new TemporaryFolder())
            using (var identity = WindowsIdentity.GetCurrent())
            {
                var path = folder.Combine("config.last.json");
                SettingsFile.SaveCopy(path, new PowerGuardSettings { OutageSeconds = 30 });
                SettingsFile.SaveCopy(path, new PowerGuardSettings { OutageSeconds = 40 });
                Assert.IsTrue(SettingsFile.TryLoad(path, out var settings));
                Assert.AreEqual(40, settings.OutageSeconds);
                var allowed = File.GetAccessControl(path).GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Select(x => x.IdentityReference).Distinct().ToArray();
                CollectionAssert.AreEquivalent(new[] { identity.User, new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) }, allowed);
            }
        }
    }
}