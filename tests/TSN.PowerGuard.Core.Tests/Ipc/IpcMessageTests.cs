using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Tests.Ipc
{
    [TestClass]
    public sealed class IpcMessageTests
    {
        private static IpcMessage Reparse(IpcMessage message)
        {
            Assert.IsTrue(IpcMessage.TryParse(message.ToString(), out var parsed));
            return parsed;
        }
        private static async Task<IpcMessage> ReadAsync(params byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return await IpcFraming.ReadAsync(stream).ConfigureAwait(false);
        }
        private static IpcMessage CreatePadded(int length)
        {
            const string format = "{{\"v\":2,\"type\":\"x\",\"p\":\"{0}\"}}";
            Assert.IsTrue(IpcMessage.TryParse(string.Format(System.Globalization.CultureInfo.InvariantCulture, format, new string('a', length - string.Format(System.Globalization.CultureInfo.InvariantCulture, format, string.Empty).Length)), out var message));
            return message;
        }

        [TestMethod]
        public void Factories_EveryMessage_CarriesTheProtocolVersionAndItsType()
        {
            var settings = new PowerGuardSettings();
            var messages = new[] { IpcMessage.Hello(), IpcMessage.Pause(1), IpcMessage.Resume(), IpcMessage.PauseInternet(2), IpcMessage.ResumeInternet(), IpcMessage.PauseBoth(3), IpcMessage.ResumeBoth(), IpcMessage.Answer(AlertAnswer.Manual), IpcMessage.SmallWindowClosed(), IpcMessage.SaveSettings(settings), IpcMessage.Settings(settings, "2.1.0"), IpcMessage.SaveResult(SettingsValidator.Validate(settings)), IpcMessage.Incompatible() };
            CollectionAssert.AreEqual(new[] { "hello", "pause", "resume", "pauseInternet", "resumeInternet", "pauseBoth", "resumeBoth", "answer", "smallWindowClosed", "saveSettings", "settings", "saveResult", "incompatible" }, messages.Select(x => Reparse(x).Type).ToArray());
            Assert.IsTrue(messages.All(x => Reparse(x).Version == 2 && x.Version == 2));
            StringAssert.StartsWith(IpcMessage.Hello().ToString(), "{\"v\":2,\"type\":\"hello\"", StringComparison.Ordinal);
        }
        [TestMethod]
        [DataRow(1, true)]
        [DataRow(10080, true)]
        [DataRow(0, false)]
        [DataRow(-5, false)]
        public void TryGetMinutes_PauseMessage_AcceptsOnlyPositiveMinutes(int minutes, bool expected)
        {
            Assert.AreEqual(expected, Reparse(IpcMessage.Pause(minutes)).TryGetMinutes(out var read));
            Assert.AreEqual(expected ? minutes : read, read);
            Assert.IsFalse(expected && read != minutes);
        }
        [TestMethod]
        [DataRow(AlertAnswer.Manual, "manual")]
        [DataRow(AlertAnswer.ShutdownNow, "shutdownNow")]
        [DataRow(AlertAnswer.StopFinal, "stopFinal")]
        public void TryGetAnswer_AnswerMessage_RestoresTheAnswer(AlertAnswer answer, string code)
        {
            var message = IpcMessage.Answer(answer);
            StringAssert.Contains(message.ToString(), "\"answer\":\"" + code + "\"", StringComparison.Ordinal);
            Assert.IsTrue(Reparse(message).TryGetAnswer(out var read));
            Assert.AreEqual(answer, read);
        }
        [TestMethod]
        [DataRow("none")]
        [DataRow("Manual")]
        [DataRow("MANUAL")]
        [DataRow("manual,shutdownNow")]
        [DataRow("2")]
        [DataRow("")]
        [DataRow("pause")]
        public void TryGetAnswer_UnknownCode_ReturnsFalse(string code)
        {
            Assert.IsTrue(IpcMessage.TryParse("{\"v\":2,\"type\":\"answer\",\"answer\":\"" + code + "\"}", out var message));
            Assert.IsFalse(message.TryGetAnswer(out var answer));
            Assert.AreEqual(AlertAnswer.None, answer);
            Assert.IsFalse(IpcMessage.Hello().TryGetAnswer(out _));
            Assert.IsFalse(Reparse(IpcMessage.Answer((AlertAnswer)9)).TryGetAnswer(out _));
        }
        [TestMethod]
        public void TryGetSettings_SettingsMessages_RestoreEveryValue()
        {
            var settings = new PowerGuardSettings { Language = "tr", TestMode = true, OutageSeconds = 45, ForceShutdownAtUpsLimit = true, Devices = new[] { new PowerDevice("d1", "Çatı katı", true, true, "192.168.0.1", null, true, "Ev ağı", "AA:BB:CC:DD:EE:FF", false, null), new PowerDevice("d2", "Kamera", true, true, "192.168.0.50", "d1", false, null, null, false, null) } };
            foreach (var message in new[] { IpcMessage.Settings(settings, "2.1.0"), IpcMessage.SaveSettings(settings) })
            {
                Assert.IsTrue(Reparse(message).TryGetSettings(out var read));
                Assert.AreEqual(settings.ToJson().ToString(), read.ToJson().ToString());
            }
            Assert.AreEqual("2.1.0", Reparse(IpcMessage.Settings(settings, "2.1.0")).ServiceVersion);
            Assert.IsTrue(IpcMessage.TryParse("{\"v\":2,\"type\":\"settings\",\"settings\":{}}", out var fromOlderService));
            Assert.IsTrue(fromOlderService.TryGetSettings(out _));
            Assert.AreEqual(string.Empty, fromOlderService.ServiceVersion);
            Assert.IsFalse(IpcMessage.Hello().TryGetSettings(out var missing));
            Assert.IsNull(missing);
            Assert.IsTrue(IpcMessage.TryParse("{\"v\":2,\"type\":\"settings\",\"settings\":[]}", out var mistyped));
            Assert.IsFalse(mistyped.TryGetSettings(out _));
        }
        [TestMethod]
        public void TryGetStatus_StatusMessage_RestoresEveryValue()
        {
            var time = new DateTime(2026, 3, 9, 7, 5, 3, 123, DateTimeKind.Local).AddTicks(4567);
            var status = new MonitorStatus(time, MonitorState.FinalWarning, "Çatı katı", true, true, true, "Ev ağı", true, true, new[] { new DeviceStatus("d1", "Modem", DeviceHealth.NoResponse, DeviceSignalKind.None, "192.168.0.1", "192.168.0.1", true), new DeviceStatus("d2", "Kamera", DeviceHealth.Unknown, DeviceSignalKind.None, "192.168.0.50") }, time.AddSeconds(-90), time.AddMinutes(5), time.AddSeconds(42), AlertKind.FinalWarning, 42, InternetState.BackupOnline, "Yedek Ağ", true, true, "Yedek Ağ", true, time.AddMinutes(7), "Yeni Ağ", "d1", true);
            Assert.IsTrue(Reparse(IpcMessage.Status(status)).TryGetStatus(out var read));
            Assert.AreEqual(status.Updated, read.Updated);
            Assert.AreEqual(DateTimeKind.Local, read.Updated.Kind);
            Assert.AreEqual(MonitorState.FinalWarning, read.State);
            Assert.AreEqual("Çatı katı", read.StateArgument);
            Assert.IsTrue(read.Armed);
            Assert.IsTrue(read.PowerWatcherEnabled);
            Assert.IsTrue(read.TestMode);
            Assert.AreEqual("Ev ağı", read.WifiProfile);
            Assert.IsTrue(read.WifiLocationDenied);
            Assert.IsTrue(read.WokenAdaptersActive);
            CollectionAssert.AreEqual(new[] { "d1|Modem|NoResponse|None|192.168.0.1|False|192.168.0.1|True", "d2|Kamera|Unknown|None|192.168.0.50|False||False" }, read.Devices.Select(x => string.Join("|", x.Id, x.Name, x.Health, x.Signal, x.Detail, x.IsUp, x.Address, x.OtherDeviceAnswers)).ToArray());
            Assert.AreEqual(status.DownSince, read.DownSince);
            Assert.AreEqual(status.PausedUntil, read.PausedUntil);
            Assert.AreEqual(status.ShutdownAt, read.ShutdownAt);
            Assert.AreEqual(AlertKind.FinalWarning, read.Alert);
            Assert.AreEqual(42, read.SecondsToShutdown);
            Assert.AreEqual(InternetState.BackupOnline, read.InternetState);
            Assert.AreEqual("Yedek Ağ", read.InternetStateArgument);
            Assert.IsTrue(read.InternetWatcherEnabled);
            Assert.IsTrue(read.InternetSwitchEnabled);
            Assert.AreEqual("Yedek Ağ", read.ActiveNetworkName);
            Assert.IsTrue(read.OnBackupNetwork);
            Assert.AreEqual(status.InternetPausedUntil, read.InternetPausedUntil);
            Assert.AreEqual("Yeni Ağ", read.UnassignedWifiName);
            Assert.AreEqual("d1", read.SuggestedDeviceId);
            Assert.IsTrue(read.Hibernates);
        }
        [TestMethod]
        public void TryGetStatus_StatusWithoutOptionalValues_KeepsThemEmpty()
        {
            Assert.IsTrue(Reparse(IpcMessage.Status(new MonitorStatus(DateTime.Now, MonitorState.Normal, null, false, true, false, null, false, false, null, null, null, null, AlertKind.None, null, false))).TryGetStatus(out var read));
            Assert.AreEqual(MonitorState.Normal, read.State);
            Assert.AreEqual(string.Empty, read.StateArgument);
            Assert.AreEqual(string.Empty, read.WifiProfile);
            Assert.AreEqual(0, read.Devices.Count);
            Assert.IsFalse(read.Armed);
            Assert.IsNull(read.DownSince);
            Assert.IsNull(read.PausedUntil);
            Assert.IsNull(read.ShutdownAt);
            Assert.IsNull(read.SecondsToShutdown);
            Assert.AreEqual(AlertKind.None, read.Alert);
            Assert.IsFalse(IpcMessage.Hello().TryGetStatus(out _));
            Assert.IsTrue(IpcMessage.TryParse("{\"v\":2,\"type\":\"status\",\"status\":{\"state\":\"somethingNew\",\"alert\":\"somethingNew\",\"devices\":[5,{\"health\":\"x\"}]}}", out var unknown));
            Assert.IsTrue(unknown.TryGetStatus(out var tolerant));
            Assert.AreEqual(MonitorState.None, tolerant.State);
            Assert.AreEqual(AlertKind.None, tolerant.Alert);
            Assert.AreEqual(DeviceHealth.None, tolerant.Devices.Single().Health);
        }
        [TestMethod]
        public void SaveResult_RejectedSettings_CarriesTheErrorsWithTheirArgumentTypes()
        {
            var settings = new PowerGuardSettings { ForceShutdownAtUpsLimit = true, UpsLimitMarginSeconds = 600, UpsRuntimeSeconds = 30, Devices = new[] { new PowerDevice("d1", "Çatı", true, false, "x", null, true, "", null, false, null), new PowerDevice("d2", "b", true, true, "192.168.0.1", null, false, null, null, false, null), new PowerDevice("d3", "c", true, true, "192.168.0.1", null, false, null, null, false, null) } };
            var validation = SettingsValidator.Validate(settings);
            var message = Reparse(IpcMessage.SaveResult(validation));
            Assert.IsFalse(message.IsSaved);
            Assert.IsTrue(validation.Errors.Count >= 3);
            CollectionAssert.AreEqual(validation.Errors.Select(x => x.Key + "|" + string.Join(",", x.Arguments.Select(y => y.GetType().Name + ":" + y))).ToArray(), message.Errors.Select(x => x.Key + "|" + string.Join(",", x.Arguments.Select(y => y.GetType().Name + ":" + y))).ToArray());
            Assert.AreEqual(0, message.Notes.Count);
            Assert.AreEqual(0, IpcMessage.Hello().Errors.Count);
            Assert.IsFalse(IpcMessage.Hello().IsSaved);
        }
        [TestMethod]
        public void SaveResult_AcceptedSettings_CarriesTheNotes()
        {
            var validation = SettingsValidator.Validate(new PowerGuardSettings { OutageSeconds = 10, WakeClosedAdapters = true, UpsRuntimeSeconds = 30, Devices = new[] { new PowerDevice("d1", "a", true, true, "192.168.0.1", null, true, "p", null, false, null) } });
            var message = Reparse(IpcMessage.SaveResult(validation));
            Assert.IsTrue(message.IsSaved);
            Assert.AreEqual(0, message.Errors.Count);
            Assert.AreEqual(3, message.Notes.Count);
            CollectionAssert.AreEqual(validation.Notes.Select(x => x.Key + "|" + string.Join(",", x.Arguments.Select(y => y.GetType().Name + ":" + y))).ToArray(), message.Notes.Select(x => x.Key + "|" + string.Join(",", x.Arguments.Select(y => y.GetType().Name + ":" + y))).ToArray());
        }
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("hello")]
        [DataRow("[]")]
        [DataRow("{\"type\":\"hello\"}")]
        [DataRow("{\"v\":1}")]
        [DataRow("{\"v\":\"1\",\"type\":\"hello\"}")]
        [DataRow("{\"v\":1.5,\"type\":\"hello\"}")]
        [DataRow("{\"v\":1,\"type\":null}")]
        [DataRow("{\"v\":1,\"type\":5}")]
        public void TryParse_TextThatIsNotAMessage_ReturnsFalse(string text)
        {
            Assert.IsFalse(IpcMessage.TryParse(text, out var message));
            Assert.IsNull(message);
        }
        [TestMethod]
        public void Encode_Message_WritesTheLengthLeastSignificantByteFirstThenTheUtf8Text()
        {
            var message = IpcMessage.SaveResult(SettingsValidator.Validate(new PowerGuardSettings { Devices = new[] { new PowerDevice("d1", "Çağrı ığüşöç", true, true, "x", null, false, null, null, false, null) } }));
            var frame = IpcFraming.Encode(message);
            var payload = Encoding.UTF8.GetBytes(message.ToString());
            Assert.IsTrue(payload.Length > 256 || payload.Length > message.ToString().Length);
            CollectionAssert.AreEqual(new[] { (byte)(payload.Length & 0xFF), (byte)(payload.Length >> 8), (byte)0, (byte)0 }, frame.Take(4).ToArray());
            CollectionAssert.AreEqual(payload, frame.Skip(4).ToArray());
        }
        [TestMethod]
        public async Task ReadAsync_FramesOneAfterAnother_ReturnsEachMessageThenNullAtTheEnd()
        {
            using (var stream = new MemoryStream(IpcFraming.Encode(IpcMessage.Pause(3)).Concat(IpcFraming.Encode(IpcMessage.Answer(AlertAnswer.StopFinal))).ToArray()))
            {
                Assert.IsTrue((await IpcFraming.ReadAsync(stream).ConfigureAwait(false)).TryGetMinutes(out var minutes));
                Assert.AreEqual(3, minutes);
                Assert.IsTrue((await IpcFraming.ReadAsync(stream).ConfigureAwait(false)).TryGetAnswer(out var answer));
                Assert.AreEqual(AlertAnswer.StopFinal, answer);
                Assert.IsNull(await IpcFraming.ReadAsync(stream).ConfigureAwait(false));
            }
        }
        [TestMethod]
        public async Task Encode_MessageAtAndAboveTheMaximumLength_IsAcceptedOrRefused()
        {
            var largest = IpcFraming.Encode(CreatePadded(IpcFraming.MaximumLength));
            Assert.AreEqual(IpcFraming.MaximumLength + 4, largest.Length);
            Assert.AreEqual("x", (await ReadAsync(largest).ConfigureAwait(false)).Type);
            Assert.IsNull(IpcFraming.Encode(CreatePadded(IpcFraming.MaximumLength + 1)));
        }
        [TestMethod]
        public async Task ReadAsync_FrameWithAnInvalidLengthOrCutShort_ThrowsInvalidDataException()
        {
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(0, 0, 0, 0)).ConfigureAwait(false);
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(0xFF, 0xFF, 0xFF, 0xFF)).ConfigureAwait(false);
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(1, 0, 1, 0)).ConfigureAwait(false);
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(5, 0)).ConfigureAwait(false);
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(10, 0, 0, 0, (byte)'{', (byte)'}', (byte)' ')).ConfigureAwait(false);
            await Assert.ThrowsExceptionAsync<InvalidDataException>(() => ReadAsync(2, 0, 0, 0, 0xC3, 0x28)).ConfigureAwait(false);
        }
    }
}