using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Game.Runs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.EditMode.Runs
{
    /// <summary>The run-record store on a temp path: each append adds one parseable line, the default path sits under the results root, a write that cannot land is logged with its path, not thrown, and export packs the file, plus sibling feedback when present, into a zip named from the build label or the commit.</summary>
    [Category("Bootstrap")]
    public class RunRecordStoreEditModeTests
    {
        private string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "run-record-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        private static RunRecord Record(int kills) => new() { schema = RunRecord.SchemaId, kills = kills };

        [Test]
        public void Append_AddsOneParseableLinePerRecord_CreatingTheFolder()
        {
            var store = new RunRecordStore(Path.Combine(dir, "nested", "run-records.jsonl"));

            store.Append(Record(1));
            store.Append(Record(2));

            var lines = File.ReadAllLines(store.Path);
            Assert.AreEqual(2, lines.Length);
            for (var i = 0; i < lines.Length; i++)
            {
                var read = JsonUtility.FromJson<RunRecord>(lines[i]);
                Assert.AreEqual(RunRecord.SchemaId, read.schema);
                Assert.AreEqual(i + 1, read.kills, "appends keep their order");
            }
        }

        [Test]
        public void AppendFeedback_WritesBesideTheRecords_PairedByTheRunsEndTime()
        {
            var store = new RunRecordStore(Path.Combine(dir, "nested", "run-records.jsonl"));
            var run = new RunRecord
            {
                endedUtc = "2026-11-25T08:00:00Z", outcome = RunRecord.Died, sector = "Sector 2",
                buildIdentity = new BuildIdentity { commit = "abc", playtest = true },
            };

            Assert.IsTrue(store.AppendFeedback(RunFeedback.Of(run, new DateTime(2026, 11, 25, 8, 1, 0), "too dark")));

            Assert.AreEqual(Path.Combine(dir, "nested", RunRecordStore.FeedbackFileName), store.FeedbackPath);
            Assert.IsFalse(File.Exists(store.Path), "feedback never lands in the run-record file");
            var read = JsonUtility.FromJson<RunFeedback>(File.ReadAllLines(store.FeedbackPath)[0]);
            Assert.AreEqual(RunFeedback.SchemaId, read.schema);
            Assert.AreEqual(run.endedUtc, read.runEndedUtc);
            Assert.AreEqual("2026-11-25T08:01:00Z", read.writtenUtc);
            Assert.AreEqual("Sector 2", read.sector);
            Assert.IsTrue(read.buildIdentity.playtest);
            Assert.AreEqual("too dark", read.note);
        }

        [Test]
        public void DefaultPath_IsTheBalanceFileUnderTheResultsRoot()
        {
            var path = new RunRecordStore().Path.Replace('\\', '/');

            StringAssert.EndsWith("/results/balance/run-records.jsonl", path);
        }

        [Test]
        public void Append_ThatCannotLand_LogsThePathAndReportsIt()
        {
            var blocker = Path.Combine(dir, "blocker");
            File.WriteAllText(blocker, "a file where the store wants a folder");
            var store = new RunRecordStore(Path.Combine(blocker, "run-records.jsonl"));

            LogAssert.Expect(LogType.Error, new Regex("Run record not written to '" + Regex.Escape(store.Path) + "'"));
            Assert.IsFalse(store.Append(Record(1)), "a write that cannot land returns false instead of throwing");
        }

        [Test]
        public void Export_CopiesTheBytes_AndNamesTheFileFromTheLabel()
        {
            var storePath = Path.Combine(dir, "run-records.jsonl");
            var bytes = Encoding.UTF8.GetBytes("{\"kills\":1}\n");
            File.WriteAllBytes(storePath, bytes);
            var folder = Path.Combine(dir, "out");
            Directory.CreateDirectory(folder);

            var export = new RunRecordStore(storePath).Export(folder,
                new BuildIdentity { commit = "abc123def4567890", label = "friends-1" });

            Assert.AreEqual(RunRecordExport.Kind.Saved, export.Outcome);
            Assert.IsTrue(Regex.IsMatch(Path.GetFileName(export.WrittenPath),
                "^andromeda-runs-friends-1-\\d{8}-\\d{4}\\.zip$"));
            CollectionAssert.AreEqual(bytes, EntryBytes(export.WrittenPath, RunRecordStore.FileName));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(storePath));
        }

        [Test]
        public void Export_WithoutALabel_NamesTheFileFromTheCommitPrefix()
        {
            var storePath = Path.Combine(dir, "run-records.jsonl");
            var bytes = Encoding.UTF8.GetBytes("{\"kills\":1}\n");
            File.WriteAllBytes(storePath, bytes);
            var folder = Path.Combine(dir, "out");
            Directory.CreateDirectory(folder);

            var export = new RunRecordStore(storePath).Export(folder,
                new BuildIdentity { commit = "abc123def4567890", label = "" });

            Assert.AreEqual(RunRecordExport.Kind.Saved, export.Outcome);
            Assert.IsTrue(Regex.IsMatch(Path.GetFileName(export.WrittenPath),
                "^andromeda-runs-abc123de-\\d{8}-\\d{4}\\.zip$"));
            CollectionAssert.AreEqual(bytes, EntryBytes(export.WrittenPath, RunRecordStore.FileName));
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(storePath));
        }

        [Test]
        public void Export_BundlesFeedbackWhenItExists_AndOmitsItWhenAbsent()
        {
            var storePath = Path.Combine(dir, "run-records.jsonl");
            var records = Encoding.UTF8.GetBytes("{\"kills\":1}\n");
            var notes = Encoding.UTF8.GetBytes("{\"note\":\"too dark\"}\n");
            File.WriteAllBytes(storePath, records);
            var folder = Path.Combine(dir, "out");
            Directory.CreateDirectory(folder);
            var identity = new BuildIdentity { commit = "abc123def4567890", label = "friends-1" };

            var recordsOnly = new RunRecordStore(storePath).Export(folder, identity);

            Assert.AreEqual(RunRecordExport.Kind.Saved, recordsOnly.Outcome);
            using (var archive = OpenZip(recordsOnly.WrittenPath))
            {
                Assert.AreEqual(1, archive.Entries.Count);
                CollectionAssert.AreEqual(records, EntryBytes(archive, RunRecordStore.FileName));
                Assert.IsNull(archive.GetEntry(RunRecordStore.FeedbackFileName));
            }

            CollectionAssert.AreEqual(records, File.ReadAllBytes(storePath));
            File.WriteAllBytes(Path.Combine(dir, RunRecordStore.FeedbackFileName), notes);
            var bothFolder = Path.Combine(dir, "out-both");
            Directory.CreateDirectory(bothFolder);

            var both = new RunRecordStore(storePath).Export(bothFolder, identity);

            Assert.AreEqual(RunRecordExport.Kind.Saved, both.Outcome);
            using (var archive = OpenZip(both.WrittenPath))
            {
                Assert.AreEqual(2, archive.Entries.Count);
                CollectionAssert.AreEqual(records, EntryBytes(archive, RunRecordStore.FileName));
                CollectionAssert.AreEqual(notes, EntryBytes(archive, RunRecordStore.FeedbackFileName));
            }

            CollectionAssert.AreEqual(records, File.ReadAllBytes(storePath));
            CollectionAssert.AreEqual(notes, File.ReadAllBytes(Path.Combine(dir, RunRecordStore.FeedbackFileName)));
        }

        [Test]
        public void Export_WithFeedbackButNoRunRecords_BundlesOnlyFeedback()
        {
            var folder = Path.Combine(dir, "out");
            Directory.CreateDirectory(folder);
            var store = new RunRecordStore(Path.Combine(dir, "run-records.jsonl"));
            var identity = new BuildIdentity { commit = "abc123def4567890", label = "friends-1", playtest = true };
            Assert.IsTrue(store.AppendFeedback(RunFeedback.DuringRun(1, identity,
                new DateTime(2026, 12, 3, 8, 1, 0), "too dark")));
            var notes = File.ReadAllBytes(store.FeedbackPath);

            var export = store.Export(folder, identity);

            Assert.AreEqual(RunRecordExport.Kind.Saved, export.Outcome);
            using var archive = OpenZip(export.WrittenPath);
            Assert.AreEqual(1, archive.Entries.Count);
            Assert.IsNull(archive.GetEntry(RunRecordStore.FileName));
            CollectionAssert.AreEqual(notes, EntryBytes(archive, RunRecordStore.FeedbackFileName));
            CollectionAssert.AreEqual(notes, File.ReadAllBytes(store.FeedbackPath));
            Assert.IsFalse(File.Exists(store.Path));
        }

        [Test]
        public void Export_WithNoStoreFile_ReportsNothingYet_AndWritesNothing()
        {
            var folder = Path.Combine(dir, "out");
            Directory.CreateDirectory(folder);
            var store = new RunRecordStore(Path.Combine(dir, "missing.jsonl"));

            var export = store.Export(folder, new BuildIdentity { commit = "abc123def4567890", label = "friends-1" });

            Assert.AreEqual(RunRecordExport.Kind.NothingYet, export.Outcome);
            Assert.IsFalse(File.Exists(store.Path));
            Assert.AreEqual(0, Directory.GetFiles(folder).Length);
        }

        private static ZipArchive OpenZip(string zipPath) =>
            new(File.OpenRead(zipPath), ZipArchiveMode.Read);

        private static byte[] EntryBytes(string zipPath, string name)
        {
            using var archive = OpenZip(zipPath);
            return EntryBytes(archive, name);
        }

        private static byte[] EntryBytes(ZipArchive archive, string name)
        {
            var entry = archive.GetEntry(name);
            Assert.IsNotNull(entry, name);
            using var entryStream = entry.Open();
            using var buffer = new MemoryStream();
            entryStream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
