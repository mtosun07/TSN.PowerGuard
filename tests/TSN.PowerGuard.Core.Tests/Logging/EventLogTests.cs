using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Logging;

namespace TSN.PowerGuard.Tests.Logging
{
    [TestClass]
    public sealed class EventLogTests
    {
        private static readonly DateTime _time = new DateTime(2026, 3, 9, 7, 5, 3, DateTimeKind.Local);



        private static Translator CreateTranslator(TemporaryFolder folder, string code)
        {
            Directory.CreateDirectory(folder.Combine("lang"));
            File.WriteAllText(Path.Combine(folder.Combine("lang"), "en.json"), "{\"event.PG1010\":\"Back ({0}); lasted {1} s.\",\"event.PG1032\":\"Not shown: {0}\",\"event.PG1037\":\"Shutting down.\"}");
            File.WriteAllText(Path.Combine(folder.Combine("lang"), "tr.json"), "{\"event.PG1010\":\"Geri geldi ({0}); {1} sn sürdü.\",\"event.PG1037\":\"Kapatılıyor.\"}", new UTF8Encoding(false));
            return Translator.Load(folder.Combine("lang"), code, CultureInfo.GetCultureInfo("en-US"));
        }
        private static EventLogFile CreateLog(TemporaryFolder folder) => new EventLogFile(folder.Combine("log.txt"), folder.Combine("log.old.txt"), () => _time);

        [TestMethod]
        public void Format_EventWithValues_BuildsTheFourTabSeparatedFields()
        {
            using (var folder = new TemporaryFolder())
                Assert.AreEqual("2026-03-09 07:05:03\tPG1010\t[\"Modem, Kamera\",\"95\"]\tGeri geldi (Modem, Kamera); 95 sn sürdü.", LogEntry.Format(_time, EventIds.OutageEnded, new object[] { "Modem, Kamera", 95 }, CreateTranslator(folder, "tr")));
        }
        [TestMethod]
        public void Format_UnderACultureWithItsOwnCalendarAndDigits_StoresInvariantTimeAndValues()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            try
            {
                StringAssert.StartsWith(LogEntry.Format(_time, EventIds.OutageEnded, new object[] { 1.5, 1234 }, null), "2026-03-09 07:05:03\tPG1010\t[\"1.5\",\"1234\"]\t", StringComparison.Ordinal);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }
        [TestMethod] public void Format_NoTranslatorOrNoDescription_StoresTheIdentifierAsDescription() => Assert.AreEqual("2026-03-09 07:05:03\tPG9999\t[]\tPG9999", LogEntry.Format(_time, "PG9999", Array.Empty<object>(), null));
        [TestMethod]
        public void Format_ValuesWithTabsLineBreaksAndQuotes_KeepsTheLineOnOneRowWithFourFields()
        {
            using (var folder = new TemporaryFolder())
            {
                var line = LogEntry.Format(_time, EventIds.WarningNotShown, new object[] { "a\tb\r\n\r\nc \"d\"", null }, CreateTranslator(folder, "en"));
                Assert.AreEqual("2026-03-09 07:05:03\tPG1032\t[\"a\\tb\\r\\n\\r\\nc \\\"d\\\"\",\"\"]\tNot shown: a b c \"d\"", line);
                Assert.AreEqual(4, line.Split('\t').Length);
            }
        }
        [TestMethod]
        public void Format_NullArguments_ThrowArgumentNullException()
        {
            Assert.ThrowsException<ArgumentNullException>(() => LogEntry.Format(_time, null, Array.Empty<object>(), null));
            Assert.ThrowsException<ArgumentNullException>(() => LogEntry.Format(_time, "PG1001", null, null));
        }
        [TestMethod]
        public void Parse_LineWrittenByFormat_RestoresTimeIdentifierValuesAndText()
        {
            using (var folder = new TemporaryFolder())
            {
                var entry = LogEntry.Parse(LogEntry.Format(_time, EventIds.WarningNotShown, new object[] { "a\tb\nc" }, CreateTranslator(folder, "en")));
                Assert.IsTrue(entry.IsEvent);
                Assert.AreEqual("2026-03-09 07:05:03", entry.Time);
                Assert.AreEqual("PG1032", entry.Id);
                CollectionAssert.AreEqual(new[] { "a\tb\nc" }, entry.Values.ToArray());
                Assert.AreEqual("Not shown: a b c", entry.Text);
            }
        }
        [TestMethod]
        public void Parse_LineWithEscapedPunctuationInValues_DecodesTheValues()
        {
            var entry = LogEntry.Parse("2026-12-12 10:00:00\tPG1011\t[\"Modem \\u0026 Co\",\"Ev \\u0027A\\u0027\"]\tConnecting to Modem & Co (Wi-Fi profile \"Ev 'A'\").");
            CollectionAssert.AreEqual(new[] { "Modem & Co", "Ev 'A'" }, entry.Values.ToArray());
        }
        [TestMethod]
        [DataRow("free text without tabs")]
        [DataRow("2026-12-12 10:00:00\tPG1011")]
        [DataRow("2026-12-12 10:00:00\tPG101\t[]\ttext")]
        [DataRow("2026-12-12 10:00:00\tPG10111\t[]\ttext")]
        [DataRow("2026-12-12 10:00:00\tpg1011\t[]\ttext")]
        [DataRow("2026-12-12 10:00:00\tPG10A1\t[]\ttext")]
        [DataRow("2026-12-12 10:00:00\tXX1011\t[]\ttext")]
        public void Parse_LineThatDoesNotFollowTheFormat_IsReturnedAsTextOnly(string line)
        {
            var entry = LogEntry.Parse(line);
            Assert.IsFalse(entry.IsEvent);
            Assert.AreEqual(string.Empty, entry.Id);
            Assert.AreEqual(string.Empty, entry.Time);
            Assert.AreEqual(line, entry.Text);
            Assert.AreEqual(0, entry.Values.Count);
        }
        [TestMethod]
        public void Parse_EventWithBrokenValuesOrWithoutDescription_IsStillAnEvent()
        {
            var broken = LogEntry.Parse("2026-12-12 10:00:00\tPG1037\tnot json\tShutting down.");
            Assert.IsTrue(broken.IsEvent);
            Assert.AreEqual(0, broken.Values.Count);
            Assert.AreEqual("Shutting down.", broken.Text);
            var short3 = LogEntry.Parse("2026-12-12 10:00:00\tPG1037\t[]");
            Assert.IsTrue(short3.IsEvent);
            Assert.AreEqual(string.Empty, short3.Text);
        }
        [TestMethod]
        public void Parse_DescriptionContainingTabs_KeepsEverythingAfterTheThirdTab()
        {
            Assert.AreEqual("one\ttwo", LogEntry.Parse("2026-12-12 10:00:00\tPG1037\t[]\tone\ttwo").Text);
        }
        [TestMethod]
        public void Describe_AnotherLanguage_RebuildsTheDescriptionFromIdentifierAndValues()
        {
            using (var folder = new TemporaryFolder())
            {
                var entry = LogEntry.Parse(LogEntry.Format(_time, EventIds.OutageEnded, new object[] { "Modem", 95 }, CreateTranslator(folder, "en")));
                Assert.AreEqual("Back (Modem); lasted 95 s.", entry.Text);
                Assert.AreEqual("Geri geldi (Modem); 95 sn sürdü.", entry.Describe(CreateTranslator(folder, "tr")));
            }
        }
        [TestMethod]
        public void Describe_IdentifierUnknownToTheTranslatorOrPlainLine_ReturnsTheStoredText()
        {
            using (var folder = new TemporaryFolder())
            {
                var translator = CreateTranslator(folder, "tr");
                Assert.AreEqual("stored description", LogEntry.Parse("2026-12-12 10:00:00\tPG9999\t[\"x\"]\tstored description").Describe(translator));
                Assert.AreEqual("plain line", LogEntry.Parse("plain line").Describe(translator));
                Assert.ThrowsException<ArgumentNullException>(() => LogEntry.Parse("plain line").Describe(null));
            }
        }
        [TestMethod]
        public void Write_FirstEvents_CreateTheFolderAndAppendLinesWithASingleByteOrderMark()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = new EventLogFile(Path.Combine(folder.Combine("data"), "log.txt"), Path.Combine(folder.Combine("data"), "log.old.txt"), () => _time) { Translator = CreateTranslator(folder, "tr") };
                log.Write(EventIds.ShuttingDown);
                log.Write(EventIds.OutageEnded, "Modem", 12);
                var bytes = File.ReadAllBytes(Path.Combine(folder.Combine("data"), "log.txt"));
                CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
                Assert.AreEqual("2026-03-09 07:05:03\tPG1037\t[]\tKapatılıyor.\r\n2026-03-09 07:05:03\tPG1010\t[\"Modem\",\"12\"]\tGeri geldi (Modem); 12 sn sürdü.\r\n", Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
            }
        }
        [TestMethod]
        public void Write_FileAtTheLimitThenAboveIt_RotatesOnlyWhenTheLimitIsExceeded()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = CreateLog(folder);
                log.MaxKilobytes = 1;
                File.WriteAllText(folder.Combine("log.old.txt"), "previous old");
                File.WriteAllBytes(folder.Combine("log.txt"), Enumerable.Repeat((byte)'a', 1024).ToArray());
                log.Write(EventIds.ShuttingDown);
                Assert.AreEqual("previous old", File.ReadAllText(folder.Combine("log.old.txt")));
                var grown = new FileInfo(folder.Combine("log.txt")).Length;
                Assert.IsTrue(grown > 1024);
                log.Write(EventIds.ShuttingDown);
                Assert.AreEqual(grown, new FileInfo(folder.Combine("log.old.txt")).Length);
                Assert.AreEqual(1, EventLogFile.Read(folder.Combine("log.txt")).Count);
            }
        }
        [TestMethod]
        public void Write_FileLockedByAnotherProcess_WritesTheEventInOrderWhenTheFileIsFree()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = CreateLog(folder);
                log.Write(EventIds.ShuttingDown);
                using (new FileStream(folder.Combine("log.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    log.Write(EventIds.OutageEnded, "Modem", 12);
                Assert.AreEqual(1, EventLogFile.Read(folder.Combine("log.txt")).Count);
                log.Flush();
                log.Flush();
                log.Write(EventIds.WatcherStopped);
                CollectionAssert.AreEqual(new[] { EventIds.ShuttingDown, EventIds.OutageEnded, EventIds.WatcherStopped }, EventLogFile.Read(folder.Combine("log.txt")).Select(x => x.Id).ToArray());
            }
        }
        [TestMethod]
        public void Write_FileLockedForVeryManyEvents_KeepsTheNewestAndRecordsHowManyWereLost()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = CreateLog(folder);
                log.Write(EventIds.ShuttingDown);
                using (new FileStream(folder.Combine("log.txt"), FileMode.Open, FileAccess.Read, FileShare.None))
                    for (var i = 0; i < 300; i++)
                        log.Write(EventIds.OutageEnded, "Modem", i);
                log.Flush();
                var entries = EventLogFile.Read(folder.Combine("log.txt"));
                Assert.AreEqual(EventIds.EventsLost, entries[1].Id);
                Assert.AreEqual("44", entries[1].Values.Single());
                CollectionAssert.AreEqual(Enumerable.Range(44, 256).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray(), entries.Skip(2).Select(x => x.Values[1]).ToArray());
            }
        }
        [TestMethod]
        public void Write_LogAboveTheLimitIsHeldOpen_KeepsTheOldLogAndWritesTheEvent()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = CreateLog(folder);
                log.MaxKilobytes = 1;
                File.WriteAllText(folder.Combine("log.old.txt"), "previous old");
                File.WriteAllText(folder.Combine("log.txt"), new string('a', 2000) + "\r\n");
                using (new FileStream(folder.Combine("log.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    log.Write(EventIds.ShuttingDown);
                Assert.AreEqual("previous old", File.ReadAllText(folder.Combine("log.old.txt")));
                Assert.AreEqual(EventIds.ShuttingDown, EventLogFile.Read(folder.Combine("log.txt"))[1].Id);
            }
        }
        [TestMethod]
        public void RefusedRequests_ManyFromOneSession_AreRecordedOnceAndThenAsOneCountPerMinute()
        {
            using (var folder = new TemporaryFolder())
            {
                var now = TimeSpan.Zero;
                var refusals = new RefusedRequestLog(CreateLog(folder), () => now);
                for (var i = 0; i < 100; i++)
                    refusals.Write("pauseInternet", 1);
                refusals.Write("saveSettings", 2);
                now = TimeSpan.FromSeconds(59);
                refusals.Flush();
                Assert.AreEqual(2, EventLogFile.Read(folder.Combine("log.txt")).Count);
                now = TimeSpan.FromSeconds(60);
                refusals.Flush();
                refusals.Write("pauseInternet", 1);
                refusals.Write("saveSettings", 2);
                CollectionAssert.AreEqual(new[] { "PG2011 pauseInternet 1", "PG2011 saveSettings 2", "PG2303 99 1", "PG2011 saveSettings 2" }, EventLogFile.Read(folder.Combine("log.txt")).Select(x => x.Id + " " + string.Join(" ", x.Values)).ToArray());
                now = TimeSpan.FromSeconds(120);
                refusals.Flush();
                Assert.AreEqual("1", EventLogFile.Read(folder.Combine("log.txt"))[4].Values[0]);
            }
        }
        [TestMethod] public void Write_NullIdentifier_ThrowsArgumentNullException() => Assert.ThrowsException<ArgumentNullException>(() => new EventLogFile("log.txt", "log.old.txt", () => _time).Write(null));
        [TestMethod]
        public void Write_FromManyThreads_KeepsEveryLineWhole()
        {
            using (var folder = new TemporaryFolder())
            {
                var log = CreateLog(folder);
                Parallel.For(0, 200, i => log.Write(EventIds.OutageEnded, "device " + i.ToString(CultureInfo.InvariantCulture), i));
                var entries = EventLogFile.Read(folder.Combine("log.txt"));
                Assert.AreEqual(200, entries.Count);
                Assert.IsTrue(entries.All(x => x.IsEvent && x.Values.Count == 2 && x.Values[0] == "device " + x.Values[1]));
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 200).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray(), entries.Select(x => x.Values[1]).ToArray());
            }
        }
        [TestMethod]
        public void Read_WhileTheLogIsOpenForWriting_ReturnsTheEntriesAndSkipsEmptyLines()
        {
            using (var folder = new TemporaryFolder())
            {
                File.WriteAllText(folder.Combine("log.txt"), "2026-12-12 10:00:00\tPG1037\t[]\tShutting down.\r\n\r\nplain\r\n", new UTF8Encoding(true));
                using (new FileStream(folder.Combine("log.txt"), FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    var entries = EventLogFile.Read(folder.Combine("log.txt"));
                    Assert.AreEqual(2, entries.Count);
                    Assert.AreEqual("2026-12-12 10:00:00", entries[0].Time);
                    Assert.AreEqual("plain", entries[1].Text);
                }
            }
        }
        [TestMethod]
        public void Read_MissingFile_ReturnsAnEmptyList()
        {
            using (var folder = new TemporaryFolder())
                Assert.AreEqual(0, EventLogFile.Read(folder.Combine("log.txt")).Count);
        }
    }
}