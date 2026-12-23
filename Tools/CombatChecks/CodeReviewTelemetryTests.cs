using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Analytics;
using Cryptforge.Localisation;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 section (b) (task 34b): Analytics and Localisation. Each failed before its fix.
    public sealed class CodeReviewTelemetryTests
    {
        private string _folder;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-34b-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        private List<string> AllLines() =>
            Directory.GetFiles(_folder, "*.jsonl").SelectMany(File.ReadAllLines).Where(l => l.Length > 0).ToList();

        // (b1) A batch that crosses a rotation and fails at it: the lines already written to the old file are not
        // written again by the retry.
        [Test]
        public void AFailedRotationDoesNotWriteItsBatchTwice()
        {
            var store = new FileTelemetryStore(_folder, maxFileBytes: 100, maxFiles: 2);
            store.Append(new string('x', 59) + "\n");
            // A folder where the rotated file must go makes the move fail.
            Directory.CreateDirectory(Path.Combine(_folder, "events.1.jsonl"));
            var clock = new TelemetryLogTests.FakeClock();
            var log = new TelemetryLog(store, clock);
            log.Enqueue("A" + new string('a', 28));
            log.Enqueue("B" + new string('b', 28));
            Assert.That(log.Flush(), Is.False, "the rotation failed");
            Directory.Delete(Path.Combine(_folder, "events.1.jsonl"));
            Assert.That(log.Flush(), Is.True);
            List<string> lines = AllLines();
            Assert.That(lines.Count(l => l.StartsWith("A", StringComparison.Ordinal)), Is.EqualTo(1), string.Join("\n", lines));
            Assert.That(lines.Count(l => l.StartsWith("B", StringComparison.Ordinal)), Is.EqualTo(1), string.Join("\n", lines));
        }

        // (b1, the long failure) The disk stays full while more lines come than the buffer holds: the overflow drops the
        // oldest line still waiting, never one of the lines the failed rotation already wrote, and none of those is written
        // again once the disk has room.
        [Test]
        public void ALongFailureNeitherDropsNorRewritesWhatTheRotationWrote()
        {
            var store = new FileTelemetryStore(_folder, maxFileBytes: 100, maxFiles: 2);
            store.Append(new string('x', 38) + "\n");
            Directory.CreateDirectory(Path.Combine(_folder, "events.1.jsonl"));
            var clock = new TelemetryLogTests.FakeClock();
            var log = new TelemetryLog(store, clock, maxBufferedEvents: 3, flushEveryEvents: 1);
            log.Enqueue("A" + new string('a', 28));
            log.Enqueue("C" + new string('c', 28));
            log.Enqueue("B" + new string('b', 28));
            Assert.That(log.Flush(), Is.False, "the rotation failed after A and C were written");
            // One more line while the disk is still full: the buffer of three dropped A, and the retry, no longer starting
            // with A, wrote C a second time.
            log.Enqueue("D" + new string('d', 28));
            Assert.That(log.Flush(), Is.False, "still full");
            Directory.Delete(Path.Combine(_folder, "events.1.jsonl"));
            Assert.That(log.Flush(), Is.True);
            List<string> lines = AllLines();
            foreach (string first in new[] { "A", "C", "B", "D" })
                Assert.That(lines.Count(l => l.StartsWith(first, StringComparison.Ordinal)), Is.EqualTo(1), first + "\n" + string.Join("\n", lines));
            Assert.That(log.Dropped, Is.EqualTo(0), "Nothing on disk is counted as dropped.");
            Assert.That(log.TakeDroppedSinceLastReport(), Is.EqualTo(0), "Nor reported in telemetry_dropped.");
            Assert.That(log.Written, Is.EqualTo(4));
        }

        // (b1, the retry that fails to open) A retry refused before its first write (another process holds the file) does
        // not forget the lines the failed rotation wrote: the next retry still leaves them out.
        [Test]
        public void ARetryThatCannotOpenTheFileDoesNotForgetWhatWasWritten()
        {
            var store = new FileTelemetryStore(_folder, maxFileBytes: 100, maxFiles: 2);
            store.Append(new string('x', 59) + "\n");
            Directory.CreateDirectory(Path.Combine(_folder, "events.1.jsonl"));
            var clock = new TelemetryLogTests.FakeClock();
            var log = new TelemetryLog(store, clock);
            log.Enqueue("A" + new string('a', 28));
            log.Enqueue("B" + new string('b', 28));
            Assert.That(log.Flush(), Is.False, "the rotation failed after A was written");
            using (new FileStream(Path.Combine(_folder, "events.jsonl"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.That(log.Flush(), Is.False, "the file is held by another process");
            Directory.Delete(Path.Combine(_folder, "events.1.jsonl"));
            Assert.That(log.Flush(), Is.True);
            List<string> lines = AllLines();
            Assert.That(lines.Count(l => l.StartsWith("A", StringComparison.Ordinal)), Is.EqualTo(1), string.Join("\n", lines));
            Assert.That(lines.Count(l => l.StartsWith("B", StringComparison.Ordinal)), Is.EqualTo(1), string.Join("\n", lines));
            Assert.That(log.Written, Is.EqualTo(2));
        }

        // (b2) A last line cut by a power loss stays alone: the next launch's first line starts a line of its own.
        [Test]
        public void ATornLastLineDoesNotSwallowTheNextLaunchsFirst()
        {
            File.WriteAllBytes(Path.Combine(_folder, "events.jsonl"), Encoding.UTF8.GetBytes("{\"v\":2,\"seq\":1"));
            var store = new FileTelemetryStore(_folder);
            store.Append("{\"a\":1}\n");
            string[] lines = File.ReadAllLines(Path.Combine(_folder, "events.jsonl"));
            Assert.That(lines[lines.Length - 1], Is.EqualTo("{\"a\":1}"));
        }

        // (b2, the append that fails) The first append, refused before it closed the torn line, leaves the torn line for the
        // next append to close: its first line still starts a line of its own.
        [Test]
        public void AFailedFirstAppendStillLeavesTheTornLineToBeClosed()
        {
            string path = Path.Combine(_folder, "events.jsonl");
            File.WriteAllBytes(path, Encoding.UTF8.GetBytes("{\"v\":2,\"seq\":1"));
            var store = new FileTelemetryStore(_folder);
            // The tail can be read, the file cannot be opened for writing. Read-only, because another handle's share refuses a
            // writer on Windows alone, and these tests run on Linux too (combat-checks.yml).
            File.SetAttributes(path, FileAttributes.ReadOnly);
            Assert.Throws<UnauthorizedAccessException>(() => store.Append("{\"a\":1}\n"));
            File.SetAttributes(path, FileAttributes.Normal);
            store.Append("{\"a\":1}\n");
            string[] lines = File.ReadAllLines(path);
            Assert.That(lines, Is.EqualTo(new[] { "{\"v\":2,\"seq\":1", "{\"a\":1}" }));
        }

        // (b3) The install's first_open survives a buffer that overflows while writes fail: the oldest ordinary line goes.
        [Test]
        public void AFirstIsNotTheLineTheFullBufferDrops()
        {
            var clock = new TelemetryLogTests.FakeClock();
            var store = new TelemetryLogTests.MemoryStore();
            for (int i = 0; i < 20; i++)
                store.Failures.Enqueue(new IOException("held by another process"));
            var log = new TelemetryLog(store, clock, maxBufferedEvents: 4, flushEveryEvents: 1);
            var session = new TelemetrySession(log, clock, "s1", new LifetimeTelemetry(new LifetimeCounters(), c => { }));
            session.Start(new TelemetryFields().Add("app_version", "0.1.0"));
            for (int i = 0; i < 4; i++)
                session.Emit("app_background", new TelemetryFields().Add("run_active", false));
            store.Failures.Clear();
            Assert.That(log.Flush(), Is.True);
            Assert.That(store.Lines().Any(l => l.Contains("\"event\":\"first_open\"")), Is.True, string.Join("\n", store.Lines()));
        }

        // (b4) A Turkish cell that starts and ends with a quote of its own is not a spreadsheet's quoted cell.
        [Test]
        public void QuotesThatAreTheTextStay()
        {
            LocTable table = LocTable.Parse(LocTable.Header + "\n" +
                "a.quoted\tFire and Ice\t\"Ateş\" ve \"Buz\"\n" +
                "a.sheet\tA\t\"Altın \"\"bol\"\"\"\n");
            Assert.That(table.TryGet("a.quoted", out LocEntry quoted), Is.True);
            Assert.That(quoted.Turkish, Is.EqualTo("\"Ateş\" ve \"Buz\""));
            Assert.That(table.TryGet("a.sheet", out LocEntry sheet), Is.True);
            Assert.That(sheet.Turkish, Is.EqualTo("Altın \"bol\""), "a spreadsheet's quoting is still read");
        }
    }
}
