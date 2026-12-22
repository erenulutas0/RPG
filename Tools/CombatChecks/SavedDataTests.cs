using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Analytics;
using Cryptforge.Arena;
using Cryptforge.Core;
using Cryptforge.Monetisation;
using Cryptforge.Progression.Achievements;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // "Delete my data" (docs/59 section 9): the list holds every file and PlayerPrefs key the scripts write, read from the
    // sources, so a new store fails here until SavedData names its file; and nothing that lived in memory over the files
    // writes the old game back once they are gone.
    public sealed class SavedDataTests
    {
        private string _folder;
        private string Telemetry => Path.Combine(_folder, FileTelemetryStore.FolderName);

        [SetUp]
        public void Begin()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-saved-data-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Telemetry);
        }

        [TearDown]
        public void End()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        // ---- The list against the sources. ----

        // The scripts that write a file, and the listed names each writes. One that is not here has no entry in SavedData yet:
        // add its file there, then its line here.
        private static readonly Dictionary<string, string[]> Writers = new Dictionary<string, string[]>
        {
            ["SmallSaveFile.cs"] = new string[0],
            ["ProfileStore.cs"] = new[] { ProfileFiles.Main, ProfileFiles.Temp, ProfileFiles.Backup, ProfileFiles.Unreadable },
            ["ArenaSaveStore.cs"] = new[] { ArenaSaveStore.FileName, ArenaSaveStore.TempFileName, ArenaSaveStore.BackupFileName },
            ["AchievementStore.cs"] = Small(AchievementStore.FileName),
            ["TrialStore.cs"] = Small(TrialStore.FileName).Append(TrialStore.UnreadableFileName).ToArray(),
            ["FirstRunStore.cs"] = Small(FirstRunStore.FileName),
            ["RunCheckpointStore.cs"] = Small(RunCheckpointStore.FileName),
            ["RewardLedgerStore.cs"] = Small(RewardLedgerStore.FileName),
            ["EntitlementCache.cs"] = Small(EntitlementCache.FileName),
            ["LifetimeCountersStore.cs"] = Small(LifetimeCountersStore.DevelopmentFileName, LifetimeCountersStore.ReleaseFileName,
                LifetimeCountersStore.LegacyFileName).Select(InTelemetry).ToArray(),
            ["FileTelemetryStore.cs"] = Enumerable.Range(0, FileTelemetryStore.DefaultMaxFiles).Select(FileTelemetryStore.FileNameAt)
                .Select(InTelemetry).ToArray()
        };

        private static string[] Small(params string[] names) => names.SelectMany(name => new[] { name, name + ".tmp", name + ".bak" }).ToArray();
        private static string InTelemetry(string name) => FileTelemetryStore.FolderName + "/" + name;

        private static List<(string Name, string Code)> Scripts()
        {
            string scripts = Path.Combine(LocalisationChecks.Root(), LocalisationChecks.ScriptsPath);
            return Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories)
                .Where(file => !file.Replace('\\', '/').Contains("/Scripts/Editor/"))
                .Select(file => (Path.GetFileName(file), LocalisationChecks.WithoutComments(File.ReadAllText(file)))).ToList();
        }

        private static readonly Regex Writes = new Regex(
            @"new (?:System\.IO\.)?(?:SmallSaveFile|FileStream|StreamWriter|BinaryWriter|FileInfo)\(|" +
            @"\bFile\.(?:Write|Append|Create|Open(?!Read|Text)|Move|Copy|Replace)\w*\(|\bpersistentDataPath\b", RegexOptions.CultureInvariant);

        [Test]
        public void EveryScriptThatWritesAFileIsKnownAndItsFilesAreListed()
        {
            // ProfileLocation writes nothing: it is the one place that names the folder.
            CollectionAssert.AreEquivalent(Writers.Keys.Append("ProfileLocation.cs"),
                Scripts().Where(script => Writes.IsMatch(script.Code)).Select(script => script.Name),
                "A script writes a file \"Delete my data\" may not know: name it in SavedData, then in Writers.");
            CollectionAssert.AreEquivalent(Writers.Values.SelectMany(names => names), SavedData.Files);
            CollectionAssert.AllItemsAreUnique(SavedData.Files);
        }

        // A store that adds a second file is in Writers already: every file name the scripts spell is looked at too. The
        // development switches are not the player's data and stay.
        [Test]
        public void EveryFileNameInTheScriptsIsListedOrADevelopmentSwitch()
        {
            var name = new Regex(@"""(?<name>[\w.\-]+\.(?:json|jsonl|txt|dat|bin|csv|log|sav|save|xml|db))""", RegexOptions.CultureInvariant);
            var named = Scripts().Where(script => script.Name != "DevelopmentStart.cs" && script.Name != "RenderStatsProbe.cs")
                .SelectMany(script => name.Matches(script.Code).Select(match => match.Groups["name"].Value)).Distinct().ToList();
            Assert.That(named, Does.Contain(ProfileFiles.Main).And.Contain(FileTelemetryStore.FileName), "The names are found.");
            string[] listed = SavedData.Files.Select(Path.GetFileName).ToArray();
            Assert.That(named.Except(listed), Is.Empty, "A file name \"Delete my data\" does not know.");
            Assert.That(SavedData.Files.Where(file => file.StartsWith("development", StringComparison.Ordinal)), Is.Empty);
        }

        [Test]
        public void EveryPlayerPrefsKeyInTheScriptsIsListed()
        {
            List<(string Name, string Code)> scripts = Scripts();
            var constants = new Dictionary<string, string>();
            foreach ((string _, string code) in scripts)
                foreach (Match match in Regex.Matches(code, @"const string (?<name>\w*Key\w*) = (?<value>""[^""]*""|[\w.]+);"))
                    constants[match.Groups["name"].Value] = match.Groups["value"].Value;
            var used = new HashSet<string>();
            foreach ((string script, string code) in scripts)
                foreach (Match match in Regex.Matches(code, @"\bPlayerPrefs\.(?:Set|Get|Has)\w+\(\s*(?<key>""[^""]*""|[\w.]+)"))
                {
                    string key = match.Groups["key"].Value;
                    while (key[0] != '"')
                    {
                        Assert.That(constants.TryGetValue(key.Split('.').Last(), out string value), Is.True, $"{script}: {key} is no constant.");
                        key = value;
                    }
                    used.Add(key.Trim('"'));
                }
            CollectionAssert.AreEquivalent(used, SavedData.PreferenceKeys, "A key \"Delete my data\" does not know, or one nothing uses.");
        }

        // ---- The deletion. ----

        private void WriteEverything()
        {
            foreach (string file in SavedData.Files)
                File.WriteAllText(Path.Combine(_folder, file), "old");
        }

        private string[] Left() => Directory.GetFiles(_folder, "*", SearchOption.AllDirectories)
            .Select(file => file.Substring(_folder.Length + 1).Replace('\\', '/')).OrderBy(file => file, StringComparer.Ordinal).ToArray();

        [Test]
        public void ItsOwnFilesGoAndNothingElse()
        {
            WriteEverything();
            Directory.CreateDirectory(Path.Combine(_folder, DevelopmentStart()));
            string[] others = { "development/settings.txt", "profile.json.mine", "telemetry/notes.txt", "UnityPlayer.log" };
            foreach (string file in others)
                File.WriteAllText(Path.Combine(_folder, file), "not the game's");
            string outside = _folder + "-profile.json";
            File.WriteAllText(outside, "outside");
            try
            {
                Assert.That(SavedData.Erase(_folder), Is.Empty);
                CollectionAssert.AreEquivalent(others, Left());
                Assert.That(File.Exists(outside), Is.True);
                Assert.That(SavedData.Erase(_folder), Is.Empty, "And again, with nothing there.");
                Assert.That(SavedData.Erase(Path.Combine(_folder, "missing")), Is.Empty, "Nor a folder.");
                Assert.That(Directory.Exists(Path.Combine(_folder, "missing")), Is.False);
            }
            finally
            {
                File.Delete(outside);
            }
        }

        // The folder's name as the switches' reader spells it; DevelopmentStart itself needs Unity.
        private static string DevelopmentStart()
        {
            string code = Scripts().Single(script => script.Name == "DevelopmentStart.cs").Code;
            return Regex.Match(code, @"const string FolderName = ""(\w+)"";").Groups[1].Value;
        }

        [Test]
        public void TheProfileGoesLastAndItsOwnFileLastOfAll()
        {
            Assert.That(SavedData.Files.Last(), Is.EqualTo(ProfileFiles.Main));
            Assert.That(SavedData.Files.Reverse().Take(4).All(file => file.StartsWith(ProfileFiles.Main, StringComparison.Ordinal)), Is.True);
        }

        [Test]
        public void AFileThatCannotGoIsNamedAndTheRestGo()
        {
            WriteEverything();
            string kept = Path.Combine(_folder, ArenaSaveStore.FileName);
            // Read only on Windows, a folder in its place elsewhere: neither is deleted by File.Delete.
            File.SetAttributes(kept, FileAttributes.ReadOnly);
            try
            {
                List<string> left = SavedData.Erase(_folder);
                if (OperatingSystem.IsWindows())
                    CollectionAssert.AreEqual(new[] { ArenaSaveStore.FileName }, left);
                CollectionAssert.AreEquivalent(left, Left());
            }
            finally
            {
                if (File.Exists(kept))
                    File.SetAttributes(kept, FileAttributes.Normal);
            }
            Assert.That(SavedData.Erase(_folder), Is.Empty, "Asked again, it goes.");
        }

        // Every store of the scene that asked saves once more after the deletion, as a pause, the app leaving or the scene going
        // makes it: nothing comes back. The stores of the next scene write as ever.
        [Test]
        public void NothingTheOldSceneHoldsComesBack()
        {
            var arena = new ArenaSaveStore(_folder);
            ArenaSaveData arenaSave = arena.Load(7);
            arena.Save(arenaSave);
            var achievements = new AchievementStore(_folder);
            AchievementSave earned = achievements.Load();
            earned.granted = new[] { "ach_first_footstep" };
            achievements.Save(earned);
            var firstRun = new FirstRunStore(_folder, true, null);
            firstRun.BeginRun();
            var checkpoint = new SmallSaveFile(_folder, RunCheckpointStore.FileName);
            checkpoint.Write("climb");
            var ledgerStore = new RewardLedgerStore(_folder);
            RewardLedger ledger = ledgerStore.Load();
            ledger.TryCredit("run-1", 10);
            ledgerStore.Save(ledger);
            var counters = new SmallSaveFile(Telemetry, LifetimeCountersStore.ReleaseFileName);
            counters.Write("{}");
            var events = new FileTelemetryStore(Telemetry);
            events.Hold();
            events.Append("{\"event\":\"before\"}\n");
            Assert.That(Left(), Is.Not.Empty);

            // DataEraser's order: the held file is let go of, then the files go.
            events.Release();
            Assert.That(SavedData.Erase(_folder), Is.Empty);

            arena.Save(arenaSave);
            achievements.Save(earned);
            firstRun.BeginRun();
            checkpoint.Write("climb");
            ledgerStore.Save(ledger);
            counters.Write("{}");
            events.Append("{\"event\":\"buffered\"}\n");
            events.Hold();
            Assert.That(events.TryOpen(), Is.False);
            events.Append("{\"event\":\"run_end\"}\n");
            Assert.That(Left(), Is.Empty, "The old scene wrote the old game back.");
            Assert.That((ArenaSaveStore.HoldsUnsaved(_folder), AchievementStore.HoldsUnsaved(_folder)), Is.EqualTo((false, false)));

            // The next scene.
            Assert.That(new AchievementStore(_folder).Load().granted, Is.Empty);
            new ArenaSaveStore(_folder).Save(new ArenaSaveStore(_folder).Load(8));
            new FileTelemetryStore(Telemetry).Append("{\"event\":\"session_start\"}\n");
            CollectionAssert.AreEquivalent(new[] { ArenaSaveStore.FileName, InTelemetry(FileTelemetryStore.FileName) }, Left());
        }

        // A save the full disk refused is held in memory and handed to the next scene: the deletion drops it, and the store that
        // failed cannot hold it again.
        [Test]
        public void ASaveHeldInMemoryIsDropped()
        {
            var arena = new ArenaSaveStore(_folder);
            ArenaSaveData arenaSave = arena.Load(7);
            var achievements = new AchievementStore(_folder);
            var earned = new AchievementSave { granted = new[] { "ach_first_footstep" } };
            // A folder where the temp file goes: every write fails.
            string[] blocks = { ArenaSaveStore.TempFileName, AchievementStore.FileName + ".tmp" };
            foreach (string block in blocks)
                Directory.CreateDirectory(Path.Combine(_folder, block));
            Assert.That(() => arena.Save(arenaSave), Throws.InstanceOf<UnauthorizedAccessException>().Or.InstanceOf<IOException>());
            Assert.That(() => achievements.Save(earned), Throws.InstanceOf<UnauthorizedAccessException>().Or.InstanceOf<IOException>());
            Assert.That((ArenaSaveStore.HoldsUnsaved(_folder), AchievementStore.HoldsUnsaved(_folder)), Is.EqualTo((true, true)));

            SavedData.Erase(_folder);
            arena.Save(arenaSave);
            achievements.Save(earned);
            Assert.That((ArenaSaveStore.HoldsUnsaved(_folder), AchievementStore.HoldsUnsaved(_folder)), Is.EqualTo((false, false)));
            Assert.That(new AchievementStore(_folder).Load().granted, Is.Empty);
        }

        // The Editor without a domain reload: a new Play session is a new launch, and nothing a save of the last one held goes
        // into it. UnsavedProfile drops them all, since only it is Unity's to call (docs/80 j8).
        [Test]
        public void ANewLaunchHoldsNoUnsavedSaveOfTheLast()
        {
            string reset = Regex.Match(Scripts().Single(script => script.Name == "UnsavedProfile.cs").Code,
                @"static void ResetForNewLaunch\(\)\s*\{(?<body>[^}]*)\}").Groups["body"].Value;
            foreach (string store in Scripts().Where(script => script.Code.Contains("static void ForgetUnsaved()")).Select(script => script.Name))
                Assert.That(reset, Does.Contain(Path.GetFileNameWithoutExtension(store) + ".ForgetUnsaved()"), store);
        }

        // Killed after any number of its files, the profile is whole or gone, and the climb goes before anything it belongs to.
        [Test]
        public void AKillAtAnyFileLeavesTheProfileWholeOrGone()
        {
            var files = SavedData.Files.ToList();
            WriteEverything();
            for (int killed = 0; killed < files.Count; killed++)
            {
                Assert.That(File.ReadAllText(Path.Combine(_folder, ProfileFiles.Main)), Is.EqualTo("old"), $"Killed after {killed} files.");
                File.Delete(Path.Combine(_folder, files[killed]));
            }
            Assert.That(Left(), Is.Empty);
            Assert.That(files.IndexOf(RunCheckpointStore.FileName), Is.EqualTo(2), "The climb and its two copies go first.");
        }

        [Test]
        public void ADeletionStopsItsOwnFoldersStoresAlone()
        {
            string other = Path.Combine(_folder, "other");
            var here = new SmallSaveFile(_folder, "a");
            var there = new SmallSaveFile(other, "a");
            SaveFence.Raise(_folder);
            Assert.That((here.IsErased, there.IsErased, new SmallSaveFile(_folder, "a").IsErased), Is.EqualTo((true, false, false)));
        }

        // The Unity side in its source, since only a scene can run it: what is held in memory goes before the files, the
        // preferences after them, and ProfileStore stops as the others do.
        [Test]
        public void TheEraserLetsGoOfTheMemoryBeforeTheFiles()
        {
            List<(string Name, string Code)> scripts = Scripts();
            string eraser = scripts.Single(script => script.Name == "DataEraser.cs").Code;
            int at = -1;
            foreach (string step in new[] { "MonetisationRuntime.Forget()", "TelemetryRuntime.Forget()", "UnsavedProfile.Clear()",
                         "SavedData.Erase(", "PlayerPrefs.DeleteKey(", "PlayerPrefs.Save()", "Loc.SetLanguage(" })
            {
                int next = eraser.IndexOf(step, StringComparison.Ordinal);
                Assert.That(next, Is.GreaterThan(at), step);
                at = next;
            }
            string forget = Regex.Match(scripts.Single(script => script.Name == "TelemetryRuntime.cs").Code,
                @"static void Forget\(\)\s*\{(?<body>[^}]*)\}").Groups["body"].Value;
            Assert.That(forget, Does.Contain("_store?.Release()").And.Not.Contain("Flush"), "Its unwritten lines are dropped.");
            string profile = scripts.Single(script => script.Name == "ProfileStore.cs").Code;
            Assert.That(profile, Does.Match(@"public void Save\(PlayerProfile profile\)\s*\{\s*if \(profile == null\)\s*throw [^;]+;\s*if \(SaveFence\.Passed\(Directory, _fence\)\)\s*return;"));
        }

        // ---- The licences. ----

        [Test]
        public void EveryLicenceNamedInTheCreditsIsThereInFull()
        {
            string file = File.ReadAllText(Path.Combine(LocalisationChecks.Root(), "Assets/_Project/Resources", CreditsText.Resource + ".txt"));
            List<KeyValuePair<string, string>> blocks = CreditsText.Blocks(file);
            Assert.That(blocks.Count, Is.GreaterThan(10));
            Assert.That(blocks.Where(block => block.Key.Length == 0 || block.Value.Length == 0), Is.Empty);
            // A uGUI label holds about 16 000 characters.
            Assert.That(blocks.Where(block => block.Value.Length > 12000), Is.Empty);
            string[] names = blocks.Select(block => block.Key).ToArray();
            foreach (string licence in new[] { "BSD 2-Clause License", "BSD 3-Clause License", "MIT License" })
                Assert.That(blocks.Any(block => block.Value.StartsWith(licence, StringComparison.Ordinal)) && names.Contains(licence), Is.True, licence);
            Assert.That(names, Does.Contain("Liberation Sans").And.Contain("SIL Open Font License"));
            Assert.That(file, Does.Not.Contain("<year>").And.Not.Contain("TODO"));
            Assert.That(CreditsText.Blocks(null), Is.Empty);
        }
    }
}
