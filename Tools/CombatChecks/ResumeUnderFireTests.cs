using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.Progression.Achievements;
using Cryptforge.Save;
using NUnit.Framework;
using UnityEngine;

namespace Cryptforge.Tests
{
    // docs/73 task 62, the resume under fire (docs/75 section 16): the climb's checkpoint and the profile's climb ledger
    // together, on their real files (ProfileStore, ClimbCheckpoints), over a whole climb's gates, drops and end. The app is
    // killed at every step of every write - the temporary part written, whole, the backup gone, the file moved, the new one in
    // place - and at every deletion; a byte of any file is changed or its end cut; a save fails. What the next launch then
    // reads must go on to the uncut climb's holdings: nothing banked twice, nothing a file still holds lost, no ended climb
    // played again.
    public sealed class ResumeUnderFireTests
    {
        private static readonly ItemTemplate[] Items =
        {
            new ItemTemplate("item_foundry_mail", "Foundry Mail", GearSlot.Armour, 1),
            new ItemTemplate("item_ember_locket", "Ember Locket", GearSlot.Amulet, 1),
            new ItemTemplate("item_cinder_ring", "Cinder Ring", GearSlot.Ring, 1)
        };

        private const int LastFloor = 4;
        private const int Elites = 4;

        private string _folder;

        [SetUp]
        public void Begin()
        {
            _folder = Path.Combine(Path.GetTempPath(), "resume-fire-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            UnsavedProfile.Clear();
        }

        [TearDown]
        public void End()
        {
            UnsavedProfile.Clear();
            Directory.Delete(_folder, true);
        }

        // ---- The folder, step by step ---------------------------------------------------------------------------------

        // The folder as it stood: each file's bytes by name.
        private sealed class Image
        {
            public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            // What was happening, for a failure's message, and whether a write had just come to its end.
            public string At;
            public bool Settled;

            public Image With(string at, params (string name, byte[] bytes)[] changes)
            {
                var image = new Image { At = at, Files = new Dictionary<string, byte[]>(Files, StringComparer.Ordinal) };
                foreach ((string name, byte[] bytes) in changes)
                    if (bytes == null)
                        image.Files.Remove(name);
                    else
                        image.Files[name] = bytes;
                return image;
            }
        }

        private Image Read(string at) => new Image
        {
            At = at, Settled = true,
            Files = Directory.GetFiles(_folder).Where(path => !path.EndsWith(ProfileStore.UnreadableFileName))
                .ToDictionary(Path.GetFileName, File.ReadAllBytes, StringComparer.Ordinal)
        };

        private void Put(Image image)
        {
            foreach (string path in Directory.GetFiles(_folder))
                File.Delete(path);
            foreach (KeyValuePair<string, byte[]> file in image.Files)
                File.WriteAllBytes(Path.Combine(_folder, file.Key), file.Value);
        }

        // Every state a kill can leave between two: a write of `name` (ProfileStore.Save and SmallSaveFile.Write take the same
        // steps), or the checkpoint's Clear.
        private static IEnumerable<Image> Between(Image before, Image after, string name)
        {
            string temp = name + ".tmp", backup = name + ".bak";
            if (!after.Files.TryGetValue(name, out byte[] written))
            {
                Image left = before;
                foreach (string copy in new[] { name, temp, backup })
                    if (left.Files.ContainsKey(copy))
                        yield return left = left.With($"{after.At}: {copy} deleted", (copy, null));
                yield break;
            }
            if (before.Files.TryGetValue(name, out byte[] same) && same.SequenceEqual(written))
            {
                yield return after;
                yield break;
            }
            foreach (int cut in new[] { 0, written.Length / 2, written.Length - 1 })
                yield return before.With($"{after.At}: {cut} bytes of the temporary", (temp, written.Take(cut).ToArray()));
            yield return before.With($"{after.At}: the temporary whole", (temp, written));
            if (before.Files.TryGetValue(name, out byte[] old))
            {
                yield return before.With($"{after.At}: the backup deleted", (temp, written), (backup, null));
                yield return before.With($"{after.At}: the file moved to the backup", (temp, written), (backup, old), (name, null));
            }
            yield return after;
        }

        // ---- One launch of the app, as CombatSetup plays it ------------------------------------------------------------

        private sealed class Launch
        {
            public PlayerProfile Profile;
            public RunState Run;
            public RunLoot Loot;
            public RunBank Bank;
            public bool Resumed;
            public string Refused;
            public int Floor = 1;
        }

        // The launch in progress: every state of the folder goes to _steps where it is asked for, and the saves with these
        // numbers (the launch's first is 0) fail as a full phone's do.
        private List<Image> _steps;
        private Predicate<int> _saveFails = _ => false;
        private int _saves;

        private void Watch(string at, string name, Action write)
        {
            Image before = _steps != null ? Read("") : null;
            write();
            _steps?.AddRange(Between(before, Read(at), name));
        }

        // CombatSetup.Awake to the first wave. fresh: the climb begins (the map was chosen); otherwise the checkpoint is
        // resumed if there is one to resume, and nothing begins where there is none.
        private Launch Open(int seed, bool fresh)
        {
            _saves = 0;
            var launch = new Launch();
            var store = new ProfileStore(_folder);
            launch.Profile = store.LoadSession();
            var climb = new ClimbCheckpoints(_folder);
            ClimbStateData state = null;
            RunCheckpoint checkpoint = null;
            if (!fresh)
            {
                CheckpointRead read = climb.Load(out checkpoint);
                launch.Refused = read == CheckpointRead.Resumed ? null : read.ToString();
                if (launch.Refused == null)
                {
                    state = ClimbCheckpoints.StateOf(checkpoint.State);
                    launch.Refused = state.version != ClimbStateData.CurrentVersion ? "version" : ClimbResumeRule.LedgerProblem(launch.Profile.Gear, store.RevisionInHand, checkpoint.Seed, state);
                }
                launch.Resumed = launch.Refused == null;
                if (launch.Resumed)
                    ClimbResumeRule.RestoreProfile(launch.Profile, state, checkpoint.Floor, DifficultyTier.Forged);
            }
            if (!launch.Resumed)
                climb.Clear();
            if (!launch.Resumed && !fresh)
                return launch;

            launch.Run = new RunState(10, 0.5f, 0, launch.Resumed ? checkpoint.Seed : seed);
            launch.Loot = new RunLoot(launch.Run, Items, !launch.Profile.Gear.FirstArmourGiven);
            launch.Bank = new RunBank(launch.Run, launch.Profile, launch.Loot, resumedClimb: launch.Resumed);
            launch.Run.Ended += () =>
            {
                if (Save(launch.Profile, store, "the result's save"))
                    Watch("the end's clear", RunCheckpointStore.FileName, climb.Clear);
            };
            launch.Profile.Changed += () => Save(launch.Profile, store, $"save {_saves}");
            if (launch.Resumed)
            {
                launch.Floor = checkpoint.Floor;
                store.RaiseRevision(state.profileRevision);
                launch.Loot.RestoreClimb(state);
                launch.Bank.RestoreClimb(state);
                launch.Run.RestoreClimb(state);
            }
            _climb = climb;
            _store = store;
            _read = checkpoint;
            return launch;
        }

        private ClimbCheckpoints _climb;
        private ProfileStore _store;
        private RunCheckpoint _read;

        private bool Save(PlayerProfile profile, ProfileStore store, string at)
        {
            bool fails = _saveFails(_saves++);
            string blocked = Path.Combine(_folder, ProfileStore.TempFileName);
            byte[] left = fails && File.Exists(blocked) ? File.ReadAllBytes(blocked) : null;
            if (fails)
            {
                File.Delete(blocked);
                Directory.CreateDirectory(blocked);
            }
            try
            {
                if (fails)
                    store.Save(profile);
                else
                    Watch(at, ProfileStore.FileName, () => store.Save(profile));
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
            finally
            {
                if (fails)
                {
                    Directory.Delete(blocked);
                    if (left != null)
                        File.WriteAllBytes(blocked, left);
                }
            }
        }

        // From the launch's floor to the climb's end: each floor's elites, boss and gold, its clear, and the Descend with its
        // checkpoint; then the last floor's Extract or a death on it. more: gold a floor over the first launch's, so a floor
        // played again is not the same floor.
        private void Play(Launch launch, RunOutcome end, int more = 0, int last = LastFloor)
        {
            for (int floor = launch.Floor; ; floor++)
            {
                for (int i = 0; i < _elites(floor); i++)
                    launch.Loot.EliteFelled(floor);
                launch.Run.AddGold(GoldOf(floor, more));
                if (floor == last && end == RunOutcome.Defeat)
                {
                    launch.Run.End(end);
                    return;
                }
                launch.Loot.BossFelled(floor);
                launch.Profile.RecordFloorCleared(floor);
                launch.Loot.FloorCleared(floor);
                if (floor > 1)
                    launch.Profile.UnlockHero("hero_of_floor_" + floor);
                if (floor == last)
                {
                    if (end == RunOutcome.Victory)
                    {
                        launch.Loot.WalkedOut(floor);
                        launch.Profile.RecordDescentCompleted(DifficultyTier.Forged);
                    }
                    launch.Run.End(end);
                    return;
                }
                launch.Bank.SecureGate();
                var state = new ClimbStateData { startFloor = 1 };
                ClimbResumeRule.CaptureProfile(launch.Profile, _store.RevisionInHand, state);
                launch.Run.CaptureClimb(state);
                launch.Loot.CaptureClimb(state);
                launch.Bank.CaptureClimb(state);
                var checkpoint = new RunCheckpoint
                {
                    GameVersion = Application.version, Seed = launch.Run.Seed, HeroId = "vanguard", TierId = "forged", Floor = floor + 1,
                    State = ClimbCheckpoints.StateBytes(state)
                };
                WriteCheckpoint(checkpoint);
            }
        }

        // The gate's checkpoint, or a write that fails as a full phone's does, for the floors _checkpointFails names.
        private void WriteCheckpoint(RunCheckpoint checkpoint)
        {
            bool fails = _checkpointFails(checkpoint.Floor);
            string blocked = Path.Combine(_folder, RunCheckpointStore.FileName + ".tmp");
            byte[] left = fails && File.Exists(blocked) ? File.ReadAllBytes(blocked) : null;
            if (fails)
            {
                File.Delete(blocked);
                Directory.CreateDirectory(blocked);
            }
            Watch($"floor {checkpoint.Floor}'s checkpoint", RunCheckpointStore.FileName, () => Assert.That(_climb.Write(checkpoint), Is.EqualTo(!fails), _climb.LastProblem));
            if (fails)
                Directory.Delete(blocked);
            if (left != null)
                File.WriteAllBytes(blocked, left);
        }

        private Predicate<int> _checkpointFails = _ => false;
        private Func<int, int> _elites = _ => Elites;

        private static int GoldOf(int floor, int more) => 10 * floor + more;

        // Everything a climb leaves in a profile: gold, the depth, the heroes, materials and boosters by kind, and the bag.
        private static string Holdings(PlayerProfile profile) =>
            $"{profile.Gold} | {profile.DeepestFloorCleared} | {string.Join(",", profile.UnlockedHeroIds)} | " +
            string.Join(",", Enumerable.Range(0, GearCurrency.MaterialCount).Select(i => profile.Gear.Material((MaterialKind)i))) + " | " +
            string.Join(",", Enumerable.Range(0, GearCurrency.BoosterCount).Select(i => profile.Gear.Booster((BoosterKind)i))) + " | " +
            string.Join(";", profile.Gear.Bag.Select(item => $"{item.ItemId}/{item.Rarity}/{string.Join(",", item.Lines.Select(l => l.Stat + ":" + l.Tier))}"));

        private string OnDisk()
        {
            UnsavedProfile.Clear();
            return Holdings(new ProfileStore(_folder).Load());
        }

        // The uncut climb with every state of the folder on the way, from a profile that has played before (so the first save
        // of the climb has a file and a backup under it); its holdings at the end.
        private (List<Image> steps, string holdings) Uncut(int seed, RunOutcome end)
        {
            PlayedBefore(seed);
            _steps = new List<Image> { Read("before the climb") };
            Launch uncut = Open(seed, true);
            Play(uncut, end);
            List<Image> steps = _steps;
            _steps = null;
            Assert.That(uncut.Profile.Gear.Bag, Is.Not.Empty, "the climb drops items");
            Assert.That(OnDisk(), Is.EqualTo(Holdings(uncut.Profile)));
            return (steps, Holdings(uncut.Profile));
        }

        private void PlayedBefore(int seed)
        {
            Put(new Image());
            UnsavedProfile.Clear();
            Play(Open(seed + 5000, true), RunOutcome.Defeat, last: 1);
        }

        // The seeds of the short runs: each drops items on more than one floor.
        private static readonly int[] Seeds = { 3, 11 };

        // A kill at any step of any write, then the next launch: where the folder holds a checkpoint of a climb that has not
        // ended it goes on and ends with the uncut climb's holdings; where it holds none, the folder keeps what it had.
        [Test]
        public void AKillAtAnyStepOfAClimbLosesNothingAndBanksNothingTwice()
        {
            foreach (RunOutcome end in new[] { RunOutcome.Extracted, RunOutcome.Defeat, RunOutcome.Victory })
                foreach (int seed in Seeds)
                {
                    (List<Image> steps, string uncut) = Uncut(seed, end);
                    int resumed = 0;
                    var wrong = new List<string>();
                    bool written = false;
                    foreach (Image step in steps)
                    {
                        // From the first checkpoint's whole temporary on, every kill has a climb to go on with, or its end.
                        written |= step.Files.TryGetValue(RunCheckpointStore.FileName + ".tmp", out byte[] t) && t.Length > 0 &&
                                   RunCheckpointText.TryRead(Encoding.UTF8.GetString(t), Application.version, out _) == CheckpointRead.Resumed;
                        Put(step);
                        UnsavedProfile.Clear();
                        string kept = OnDisk();
                        Launch launch = Open(seed, false);
                        if (launch.Resumed)
                        {
                            resumed++;
                            Play(launch, end);
                        }
                        string expected = written ? uncut : kept;
                        if (OnDisk() != expected)
                            wrong.Add($"{step.At} ({(launch.Resumed ? "resumed" : launch.Refused)}):\n  {OnDisk()}\n  {expected}");
                    }
                    Assert.That(wrong, Is.Empty, $"{end}, seed {seed}: {wrong.Count} of {steps.Count} steps");
                    Assert.That(resumed, Is.GreaterThan(steps.Count / 3));
                }
        }

        // The next launch over the folder as it stands: it resumes and plays to the end, or starts nothing. What is on disk then.
        private (string holdings, Launch launch) Relaunch(int seed, RunOutcome end, int more = 0)
        {
            UnsavedProfile.Clear();
            Launch launch = Open(seed, false);
            if (launch.Resumed)
                Play(launch, end, more);
            return (OnDisk(), launch);
        }

        private static bool HoldsACheckpoint(Image image) => new[] { "", ".tmp", ".bak" }.Any(copy =>
            image.Files.TryGetValue(RunCheckpointStore.FileName + copy, out byte[] bytes) &&
            RunCheckpointText.TryRead(Encoding.UTF8.GetString(bytes), Application.version, out _) == CheckpointRead.Resumed);

        // Killed twice in one climb: at a step of the first launch, then at a step of the launch that resumed it.
        [Test]
        public void ASecondKillInTheResumedClimbLosesNothingEither() => Assert.That(KilledTwice(Seeds[0], RunOutcome.Extracted, 7, 5), Is.GreaterThan(50));

        [Test, Explicit("docs/73 task 62: every pair of kills in one climb; run it by name.")]
        public void EveryPairOfKillsInOneClimb()
        {
            foreach (RunOutcome end in new[] { RunOutcome.Extracted, RunOutcome.Defeat })
                foreach (int seed in Seeds)
                    TestContext.Progress.WriteLine($"seed {seed}, {end}: {KilledTwice(seed, end, 1, 1)} pairs, none wrong");
        }

        // Killed once the temporary was whole and before it was moved, a launch reads the temporary. Its own next write begins
        // by writing that file over, and a second kill there must not lose what the launch went on from: the only checkpoint
        // of a climb at its first gate, or the profile's last save.
        [Test]
        public void TheCopyALaunchReadOutlivesItsNextWrite()
        {
            RunCheckpoint At(int floor) => new RunCheckpoint
            {
                GameVersion = "1.0", Seed = 7, HeroId = "vanguard", TierId = "forged", Floor = floor, State = new byte[] { 1, 2, (byte)floor }
            };
            Outlives(RunCheckpointStore.FileName, () =>
            {
                var store = new RunCheckpointStore(_folder);
                int floor = store.Load("1.0", out RunCheckpoint read) == CheckpointRead.Resumed ? read.Floor : 1;
                return (floor, () => store.Save(At(floor + 1)));
            });
            Outlives(ProfileStore.FileName, () =>
            {
                var store = new ProfileStore(_folder);
                PlayerProfile profile = store.Load();
                return (store.Revision, () => store.Save(profile));
            });
        }

        // open: a launch - what it reads, higher for a later write, and its next write.
        private void Outlives(string name, Func<(int read, Action write)> open)
        {
            Put(new Image());
            _steps = new List<Image>();
            for (int i = 0; i < 3; i++)
                Watch($"write {i + 1}", name, open().write);
            List<Image> steps = _steps;
            foreach (Image step in steps)
            {
                Put(step);
                (int read, Action write) = open();
                // The launch finished the write that was cut short: a kill between its own moves.
                string temp = name + ".tmp", backup = name + ".bak";
                if (step.Files.ContainsKey(temp) && !Read("").Files.ContainsKey(temp))
                {
                    step.Files.TryGetValue(name, out byte[] file);
                    foreach (Image half in new[] { step.With("the backup deleted", (backup, null)), step.With("the file moved", (backup, file), (name, null)) })
                    {
                        Put(half);
                        Assert.That(open().read, Is.EqualTo(read), $"{name}, {step.At}, {half.At}");
                    }
                    Put(step);
                    (read, write) = open();
                }
                _steps = new List<Image>();
                Watch("the next write", name, write);
                foreach (Image again in _steps)
                {
                    Put(again);
                    Assert.That(open().read, Is.GreaterThanOrEqualTo(read), $"{name}, {step.At}, then {again.At}");
                }
            }
            _steps = null;
        }

        // Every step-th kill of the first launch with every next-th of the second; how many pairs, none of them wrong.
        private int KilledTwice(int seed, RunOutcome end, int step, int next)
        {
            (List<Image> steps, string uncut) = Uncut(seed, end);
            int pairs = 0;
            var wrong = new List<string>();
            for (int i = 0; i < steps.Count; i += step)
            {
                if (!HoldsACheckpoint(steps[i]))
                    continue;
                Put(steps[i]);
                _steps = new List<Image>();
                (string once, Launch first) = Relaunch(seed, end);
                List<Image> again = _steps;
                _steps = null;
                if (!first.Resumed)
                    continue;
                Assert.That(once, Is.EqualTo(uncut), steps[i].At);
                for (int j = i % next; j < again.Count; j += next)
                {
                    Put(again[j]);
                    pairs++;
                    if (Relaunch(seed, end).holdings != uncut)
                        wrong.Add($"{steps[i].At}, then {again[j].At}: {OnDisk()}");
                }
            }
            Assert.That(wrong, Is.Empty, $"{wrong.Count} of {pairs}; uncut {uncut}");
            return pairs;
        }

        // The floor played again is another floor (its gold differs), so what is banked shows whose it was: each gate the
        // killed launch banked keeps that launch's, on the disk or only in the checkpoint; every later one is the second's.
        [Test]
        public void AFloorPlayedAgainOtherwiseBanksEachGateOnce()
        {
            const int More = 7;
            foreach (int seed in Seeds)
            {
                (List<Image> steps, string _) = Uncut(seed, RunOutcome.Extracted);
                foreach (Image step in steps.Where(HoldsACheckpoint))
                {
                    Put(step);
                    PlayerProfile disk = new ProfileStore(_folder).Load();
                    new ClimbCheckpoints(_folder).Load(out RunCheckpoint checkpoint);
                    int gate = disk.Gear.ClimbSeed == seed ? disk.Gear.ClimbGateFloor : 0;
                    int expected = disk.Gold;
                    for (int floor = 1; floor <= LastFloor; floor++)
                        if (floor > gate)
                            expected += GoldOf(floor, floor < checkpoint.Floor ? 0 : More);
                    (string _, Launch launch) = Relaunch(seed, RunOutcome.Extracted, More);
                    if (launch.Resumed)
                        Assert.That(new ProfileStore(_folder).Load().Gold, Is.EqualTo(expected), $"seed {seed}, {step.At}");
                    else
                        Assert.That(disk.Gear.ClimbEnded, Is.True, $"seed {seed}, {step.At}: {launch.Refused}");
                }
            }
        }

        // A save that fails (a full phone), alone or with every save after it, and the app killed at a later step: the profile
        // on disk is older than the checkpoint. The climb goes on, and what the file lost is banked from the checkpoint; a
        // climb whose end could not be saved is not over.
        [Test]
        public void ASaveThatFailsLosesNothingTheCheckpointHolds()
        {
            int seed = Seeds[0];
            string uncut = Uncut(seed, RunOutcome.Extracted).holdings;
            var wrong = new List<string>();
            int cases = 0;
            foreach (bool alone in new[] { true, false })
                for (int failed = 0; failed < 14; failed++)
                {
                    int from = failed;
                    PlayedBefore(seed);
                    _saveFails = n => alone ? n == from : n >= from;
                    _steps = new List<Image>();
                    Launch climb = Open(seed, true);
                    Play(climb, RunOutcome.Extracted);
                    _saveFails = _ => false;
                    List<Image> steps = _steps;
                    _steps = null;
                    if (failed >= _saves)
                        break;
                    for (int i = failed % 3; i < steps.Count; i += 3)
                    {
                        if (!HoldsACheckpoint(steps[i]))
                            continue;
                        Put(steps[i]);
                        cases++;
                        if (Relaunch(seed, RunOutcome.Extracted).holdings != uncut)
                            wrong.Add($"save {failed}{(alone ? "" : " and on")} failed, killed at {steps[i].At}: {OnDisk()}");
                    }
                    if (steps.Count > 0)
                    {
                        Put(steps[steps.Count - 1]);
                        cases++;
                        if (Relaunch(seed, RunOutcome.Extracted).holdings != uncut)
                            wrong.Add($"save {failed}{(alone ? "" : " and on")} failed, played to the end: {OnDisk()}");
                    }
                }
            Assert.That(wrong, Is.Empty, $"{wrong.Count} of {cases}; uncut {uncut}");
        }

        // The profile's file is older than the checkpoint, and the launch that banks what it lacks is killed too, at every step
        // of its own saves: the next one finds a profile no longer older by its revision, and still gives it everything.
        [Test]
        public void AKillAsTheResumeBanksWhatTheFileLostLosesNothing()
        {
            int seed = Seeds[0];
            string uncut = Uncut(seed, RunOutcome.Extracted).holdings;
            var wrong = new List<string>();
            int cases = 0;
            foreach (int from in new[] { 0, 3, 6 })
            {
                PlayedBefore(seed);
                _saveFails = n => n >= from;
                _steps = new List<Image>();
                Play(Open(seed, true), RunOutcome.Extracted);
                _saveFails = _ => false;
                Image killed = _steps.Last();
                Assert.That(HoldsACheckpoint(killed), Is.True);
                Put(killed);
                UnsavedProfile.Clear();
                _steps = new List<Image>();
                Assert.That(Open(seed, false).Resumed, Is.True);
                List<Image> steps = _steps;
                _steps = null;
                foreach (Image step in steps)
                {
                    Put(step);
                    cases++;
                    (string holdings, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
                    if (holdings != uncut)
                        wrong.Add($"saves from {from} on failed, the resume killed at {step.At} ({launch.Refused ?? "resumed"}): {holdings}");
                }
            }
            Assert.That(cases, Is.GreaterThan(20));
            Assert.That(wrong, Is.Empty, $"{wrong.Count} of {cases}; uncut {uncut}");
        }

        // A profile that reads far below its checkpoint - every copy damaged, or a newer build's file, which this one may not
        // read - on a phone where no save lands: the climb goes on, ends, and another begins. The first is not offered again,
        // and its gates are not banked a second time.
        [TestCase(false)]
        [TestCase(true)]
        public void AClimbEndedOverAProfileFarBehindItIsNotOfferedAgain(bool newerBuild)
        {
            int seed = Seeds[0];
            Image gate = Uncut(seed, RunOutcome.Extracted).steps.Last(step => step.Settled && step.At.EndsWith("checkpoint", StringComparison.Ordinal));
            byte[] file = newerBuild ? Encoding.UTF8.GetBytes("{\"saveVersion\":99,\"revision\":50}") : new byte[0];
            Put(gate.With("the profile gone", (ProfileStore.FileName, file), (ProfileStore.BackupFileName, null)));
            UnsavedProfile.Clear();
            try
            {
                _saveFails = _ => !newerBuild;
                Launch first = Open(seed, false);
                Assert.That(first.Resumed, Is.True, first.Refused);
                Play(first, RunOutcome.Extracted);
                Launch second = Open(seed + 1, true);
                second.Profile.Deposit(1);
                int gold = second.Profile.Gold;
                Launch again = Open(seed, false);
                Assert.That((again.Resumed, again.Profile.Gold), Is.EqualTo((false, gold)));
            }
            finally
            {
                _saveFails = _ => false;
                UnsavedProfile.Clear();
            }
        }

        // A floor played again whose kills come in another order: an item it shows at a moment the killed part banked as another
        // is not the profile's, and with room in the bag nothing was melted, so the result screen promises no gold for it.
        [Test]
        public void AnItemOfAReplayedFloorIsNotToldAsMeltedWhileTheBagHasRoom()
        {
            int others = 0;
            try
            {
                for (int seed = 1; seed <= 12; seed++)
                {
                    _elites = _ => Elites;
                    List<Image> steps = Uncut(seed, RunOutcome.Extracted).steps;
                    _elites = _ => 1;
                    foreach (Image step in steps.Where(step => step.Settled && HoldsACheckpoint(step)))
                    {
                        Put(step);
                        UnsavedProfile.Clear();
                        Launch launch = Open(seed, false);
                        if (!launch.Resumed)
                            continue;
                        Play(launch, RunOutcome.Extracted);
                        LootDeposit told = launch.Bank.ItemDeposits;
                        Assert.That(launch.Profile.Gear.IsBagFull, Is.False);
                        Assert.That((told.Melted.Count, told.MeltGold), Is.EqualTo((0, 0)), $"seed {seed}, {step.At}");
                        others += launch.Loot.Items.Count - told.Stored.Count;
                    }
                }
            }
            finally
            {
                _elites = _ => Elites;
            }
            Assert.That(others, Is.GreaterThan(0), "a replay that differs");
        }

        // The same by hand on a phone whose saves land: a copy of the profile from before the climb is put back, the climb goes on
        // over it and ends, another begins, and the climb's checkpoint is put back too.
        [Test]
        public void ACheckpointPutBackAfterItsClimbEndedOverAnOldProfileIsRefused()
        {
            int seed = Seeds[0];
            (List<Image> steps, string uncut) = Uncut(seed, RunOutcome.Extracted);
            Image gate = steps.Last(step => step.Settled && step.At.EndsWith("checkpoint", StringComparison.Ordinal));
            Put(gate.With("an old profile put back", (ProfileStore.FileName, steps[0].Files[ProfileStore.FileName]), (ProfileStore.BackupFileName, null)));
            (string holdings, Launch first) = Relaunch(seed, RunOutcome.Extracted);
            Assert.That((first.Resumed, holdings), Is.EqualTo((true, uncut)));
            Launch second = Open(seed + 1, true);
            second.Profile.Deposit(1);
            string after = OnDisk();
            File.WriteAllBytes(Path.Combine(_folder, RunCheckpointStore.FileName), gate.Files[RunCheckpointStore.FileName]);
            (string again, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
            Assert.That((launch.Resumed, launch.Refused, again), Is.EqualTo((false, "the profile's climb ledger is another climb's", after)));
        }

        // The main file damaged, a whole temporary the kill left, a good backup: the load that finishes the move keeps the backup, so
        // one more damaged copy costs a save and not the profile, as before loads moved anything (docs/80 i5).
        [Test]
        public void ALoadThatFinishesAMoveKeepsTheGoodBackup()
        {
            string PathOf(string name) => Path.Combine(_folder, name);
            var store = new ProfileStore(_folder);
            PlayerProfile profile = store.Load();
            for (int i = 0; i < 3; i++)
            {
                profile.Deposit(10);
                store.Save(profile);
            }
            byte[] newest = File.ReadAllBytes(PathOf(ProfileStore.FileName)), damaged = newest.Take(40).ToArray();
            File.WriteAllBytes(PathOf(ProfileStore.TempFileName), newest);
            File.WriteAllBytes(PathOf(ProfileStore.FileName), damaged);

            Assert.That(new ProfileStore(_folder).Load().Gold, Is.EqualTo(30));
            Assert.That(File.ReadAllBytes(PathOf(ProfileStore.FileName)), Is.EqualTo(newest), "moved into place");
            Assert.That(File.ReadAllBytes(PathOf(ProfileStore.UnreadableFileName)), Is.EqualTo(damaged), "kept aside");
            File.WriteAllBytes(PathOf(ProfileStore.FileName), damaged);
            Assert.That(new ProfileStore(_folder).Load().Gold, Is.EqualTo(20), "the backup");
        }

        // On a phone where no save lands, the climb is taken back, its loot banked in memory alone, and then the restore throws (a
        // skill or a relic bought in a save that never landed). The checkpoint is still all the disk has: it stays for a later
        // launch, unread in this session, and goes once a save has landed.
        [Test]
        public void ARestoreThatFailsKeepsTheOnlyCopyOfWhatTheGatesBanked()
        {
            int seed = Seeds[0];
            string uncut = Uncut(seed, RunOutcome.Extracted).holdings;
            PlayedBefore(seed);
            try
            {
                _saveFails = _ => true;
                Play(Open(seed, true), RunOutcome.Extracted);
                UnsavedProfile.Clear();
                int tried = 0;
                while (Open(seed, false).Resumed)
                {
                    Assert.That(++tried, Is.LessThanOrEqualTo(2), "the file, then its backup, once each");
                    _climb.Refuse(_read);
                }
                Assert.That((tried, HoldsACheckpoint(Read(""))), Is.EqualTo((2, true)), "tried, and kept");

                RunCheckpointStore.ForgetRefused();
                _saveFails = _ => false;
                (string holdings, Launch later) = Relaunch(seed, RunOutcome.Extracted);
                Assert.That((later.Resumed, holdings), Is.EqualTo((true, uncut)), later.Refused);

                Put(Uncut(seed, RunOutcome.Extracted).steps.Last(step => step.Settled && step.At.EndsWith("checkpoint", StringComparison.Ordinal)));
                Assert.That(Open(seed, false).Resumed, Is.True);
                _climb.Refuse(_read);
                Assert.That(HoldsACheckpoint(Read("")), Is.False, "the profile has it all: nothing to keep");
            }
            finally
            {
                _saveFails = _ => false;
                RunCheckpointStore.ForgetRefused();
                UnsavedProfile.Clear();
            }
        }

        // The profile behind the checkpoint may lack what the climb began with: its hero, and the tier the completed one opened.
        [Test]
        public void AnOlderProfileIsGivenTheHeroAndTheTierTheClimbBeganWith()
        {
            var played = new PlayerProfile();
            played.RecordDescentCompleted(DifficultyTier.Forged);
            played.RecordDescentCompleted(DifficultyTier.Tempered);
            played.UnlockHero("hero_of_the_climb");
            var state = new ClimbStateData { startFloor = 1 };
            ClimbResumeRule.CaptureProfile(played, 9, state);
            played.RecordFloorCleared(1, DifficultyTier.Inferno);

            var older = new PlayerProfile();
            ClimbResumeRule.RestoreProfile(older, state, 2, DifficultyTier.Inferno);
            Assert.That((older.Tiers.IsOpen(DifficultyTier.Inferno), older.HasUnlockedHero("hero_of_the_climb")), Is.EqualTo((true, true)));
            foreach (DifficultyTier tier in new[] { DifficultyTier.Forged, DifficultyTier.Tempered, DifficultyTier.Inferno })
                Assert.That((older.Tiers.HasCompleted(tier), older.Tiers.DeepestFloorCleared(tier)),
                    Is.EqualTo((played.Tiers.HasCompleted(tier), played.Tiers.DeepestFloorCleared(tier))), tier.ToString());
            int changes = 0;
            played.Changed += () => changes++;
            ClimbResumeRule.RestoreProfile(played, state, 2, DifficultyTier.Inferno);
            Assert.That(changes, Is.Zero, "a profile that has it all takes nothing");
        }

        // Climbs whose floors differ in their kills, over a bag with room for a few items, so that some melt; saves and
        // checkpoints fail at random, and the app is killed up to three times at any step. The end is the uncut climb's, and
        // the uncut climb's bank says what its run and satchel do (telemetry's run_bank lines without a resume).
        [Test]
        public void AnyClimbOverAnyFaultsEndsAsTheUncutOne()
        {
            var wrong = new List<string>();
            int melted = 0, resumes = 0, older = 0;
            var random = new System.Random(63);
            try
            {
                for (int seed = 1; seed <= 30; seed++)
                {
                    int bag = random.Next(26, 31), most = random.Next(4, 12);
                    int number = seed;
                    _elites = floor => (number * 7 + floor * 5) % most;
                    RunOutcome end = random.Next(2) == 0 ? RunOutcome.Extracted : RunOutcome.Defeat;
                    PlayedBefore(seed);
                    var filled = new ProfileStore(_folder);
                    PlayerProfile full = filled.Load();
                    while (full.Gear.Bag.Count < bag)
                        full.DepositLoot(null, null, new[] { new ItemDrop(Items[0].Id, Items[0].DisplayName, Items[0].Slot, UpgradeRarity.Common, new EfsunLine[0], 1, LootSource.Elite) });
                    filled.Save(full);
                    Image start = Read("before");

                    Launch uncut = Open(seed, true);
                    Play(uncut, end);
                    string expected = OnDisk();
                    melted += uncut.Bank.ItemDeposits.Melted.Count;
                    LootSettlement settled = uncut.Loot.Settlement;
                    Assert.That(uncut.Bank.GoldBanked, Is.EqualTo(uncut.Run.GoldBanked));
                    for (int i = 0; i < GearCurrency.MaterialCount; i++)
                        Assert.That(uncut.Bank.MaterialBanked((MaterialKind)i), Is.EqualTo(uncut.Loot.SecuredMaterial((MaterialKind)i) + settled.MaterialsKept[i]));
                    for (int i = 0; i < GearCurrency.BoosterCount; i++)
                        Assert.That(uncut.Bank.BoosterBanked((BoosterKind)i), Is.EqualTo(uncut.Loot.SecuredBooster((BoosterKind)i) + settled.BoostersKept[i]));

                    for (int fault = 0; fault < 5; fault++)
                    {
                        Put(start);
                        UnsavedProfile.Clear();
                        string story = $"seed {seed}, {end}, bag {bag}";
                        for (int kill = 0; kill <= 3; kill++)
                        {
                            int from = random.Next(0, 12), until = from + random.Next(1, 40), missed = random.Next(1, 8);
                            bool last = kill == 3;
                            _saveFails = n => !last && n >= from && n < until;
                            _checkpointFails = floor => !last && kill > 0 && floor == missed;
                            _steps = new List<Image>();
                            Launch launch = Open(seed, kill == 0);
                            if (kill > 0 && !launch.Resumed)
                                break;
                            resumes += launch.Resumed ? 1 : 0;
                            Play(launch, end);
                            List<Image> steps = _steps;
                            _steps = null;
                            if (last)
                                break;
                            List<Image> kept = steps.Where(HoldsACheckpoint).ToList();
                            if (kept.Count == 0)
                                break;
                            Image at = kept[random.Next(kept.Count)];
                            story += $"; saves {from}-{until} fail, no checkpoint {missed}, killed at {at.At}";
                            Put(at);
                            UnsavedProfile.Clear();
                            older += new ProfileStore(_folder).Load().Gear.ClimbSeed != seed ? 1 : 0;
                        }
                        // What the last launch left in memory alone is not the disk's: one more launch where a checkpoint stands.
                        _saveFails = _ => false;
                        _checkpointFails = _ => false;
                        _steps = null;
                        string holdings = Relaunch(seed, end).holdings;
                        if (holdings != expected)
                            wrong.Add($"{story}\n  {holdings}\n  {expected}");
                    }
                }
            }
            finally
            {
                _elites = _ => Elites;
                _saveFails = _ => false;
                _checkpointFails = _ => false;
                _steps = null;
            }
            Assert.That(wrong, Is.Empty, $"{wrong.Count} wrong of {resumes} resumes");
            Assert.That((melted > 10, resumes > 200, older > 10), Is.EqualTo((true, true, true)), $"{melted} melted, {resumes} resumes, {older} older");
        }

        // One byte of any file changed, or its end cut, at every point the climb writes to: a copy so damaged is skipped or
        // reads as it was (every byte and every cut, in memory), and the launch over the copies left - the file, its backup,
        // the other file's - goes on to the uncut climb's holdings. Only where no good checkpoint is left does the climb stop,
        // with what the profile holds.
        [Test]
        public void ADamagedCopyIsSkippedAndTheClimbGoesOnFromTheOthers()
        {
            foreach (int seed in Seeds)
            {
                (List<Image> steps, string uncut) = Uncut(seed, RunOutcome.Extracted);
                Image[] settled = steps.Where(step => step.Settled).ToArray();
                Assert.That(settled.Count(HoldsACheckpoint), Is.GreaterThan(6));
                foreach (KeyValuePair<string, byte[]> file in settled[settled.Length / 2].Files)
                    for (int at = 0; at < file.Value.Length; at++)
                        foreach (bool cut in new[] { false, true })
                            Assert.That(ReadsAsItWasOrNotAtAll(file.Key, file.Value, Damaged(file.Value, at, cut)), Is.True, $"{file.Key} byte {at}, cut {cut}");
                foreach (Image image in settled)
                    foreach (KeyValuePair<string, byte[]> file in image.Files)
                    {
                        AssertGoesOn(seed, uncut, image, file, file.Value.Length / 2, false);
                        AssertGoesOn(seed, uncut, image, file, file.Value.Length / 3, true);
                    }
            }
        }

        // The same with every byte and every cut played on, from each gate's checkpoint (about half an hour).
        [Test, Explicit("docs/73 task 62: every byte of every file played on; run it by name.")]
        public void EveryDamagedByteAndEveryCutPlayedOn()
        {
            int seed = int.Parse(Environment.GetEnvironmentVariable("FIRE_SEED") ?? "3");
            int from = int.Parse(Environment.GetEnvironmentVariable("FIRE_FROM") ?? "0"), step = int.Parse(Environment.GetEnvironmentVariable("FIRE_STEP") ?? "1");
            (List<Image> steps, string uncut) = Uncut(seed, RunOutcome.Extracted);
            int cases = 0;
            foreach (Image image in steps.Where(s => s.Settled && s.At.EndsWith("checkpoint", StringComparison.Ordinal)))
                foreach (KeyValuePair<string, byte[]> file in image.Files)
                    for (int at = from; at < file.Value.Length; at += step)
                        foreach (bool cut in new[] { false, true })
                        {
                            AssertGoesOn(seed, uncut, image, file, at, cut);
                            cases++;
                        }
            TestContext.Progress.WriteLine($"seed {seed}, bytes {from} by {step}: {cases} damaged launches, none wrong");
        }

        private void AssertGoesOn(int seed, string uncut, Image image, KeyValuePair<string, byte[]> file, int at, bool cut)
        {
            Image damaged = image.With($"{image.At}, then {file.Key} {(cut ? "cut at" : "changed at")} {at}", (file.Key, Damaged(file.Value, at, cut)));
            Put(damaged);
            string kept = OnDisk();
            (string holdings, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
            if (launch.Resumed)
                Assert.That(holdings, Is.EqualTo(uncut), damaged.At);
            else
            {
                Assert.That(holdings, Is.EqualTo(kept), damaged.At);
                if (launch.Profile.Gear.ClimbEnded && launch.Profile.Gear.ClimbSeed == seed)
                    Assert.That(holdings, Is.EqualTo(uncut), damaged.At);
                else
                    Assert.That(HoldsACheckpoint(damaged), Is.False, damaged.At + ": " + launch.Refused);
            }
        }

        private static byte[] Damaged(byte[] bytes, int at, bool cut)
        {
            if (cut)
                return bytes.Take(at).ToArray();
            var changed = (byte[])bytes.Clone();
            changed[at] ^= 0x04;
            return changed;
        }

        private static bool ReadsAsItWasOrNotAtAll(string name, byte[] whole, byte[] damaged)
        {
            string text = Encoding.UTF8.GetString(damaged);
            if (name.StartsWith(RunCheckpointStore.FileName, StringComparison.Ordinal))
                return RunCheckpointText.TryRead(text, Application.version, out _) != CheckpointRead.Resumed;
            if (!SaveCheck.Holds(text))
                return true;
            try
            {
                return JsonUtility.ToJson(JsonUtility.FromJson<ProfileSaveData>(text)) ==
                       JsonUtility.ToJson(JsonUtility.FromJson<ProfileSaveData>(Encoding.UTF8.GetString(whole)));
            }
            catch (ArgumentException)
            {
                return true;
            }
        }

        // The gate's checkpoint could not be written (a full phone): the last gate's stands, a good copy the write must not
        // lose, and a climb killed then goes on from it - the floor played again, its gate banked once.
        [Test]
        public void AGateWhoseCheckpointCouldNotBeWrittenKeepsTheLastOne()
        {
            int seed = Seeds[0];
            string uncut = Uncut(seed, RunOutcome.Extracted).holdings;
            foreach (int gate in new[] { 2, 3 })
            {
                PlayedBefore(seed);
                _steps = new List<Image>();
                _checkpointFails = floor => floor == gate + 1;
                Play(Open(seed, true), RunOutcome.Extracted);
                _checkpointFails = _ => false;
                List<Image> steps = _steps;
                _steps = null;
                int failed = steps.FindIndex(step => step.At == $"floor {gate + 1}'s checkpoint");
                int next = steps.FindIndex(failed + 1, step => step.At.StartsWith(gate + 2 <= LastFloor ? $"floor {gate + 2}'s" : "the end's clear", StringComparison.Ordinal));
                Assert.That(next, Is.GreaterThan(failed + 1));
                for (int i = failed; i < next; i++)
                {
                    Assert.That(HoldsACheckpoint(steps[i]), Is.True, $"gate {gate}: {steps[i].At}");
                    Put(steps[i]);
                    (string holdings, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
                    Assert.That(holdings, Is.EqualTo(uncut), $"gate {gate}: {steps[i].At}, {launch.Refused}");
                }
            }
        }

        // The end is on disk and its checkpoint could not be deleted, or the app was killed before it was: no launch plays the
        // ended climb again, however often it finds the file.
        [Test]
        public void AnEndedClimbIsNeverPlayedAgain()
        {
            foreach (RunOutcome end in new[] { RunOutcome.Extracted, RunOutcome.Defeat, RunOutcome.Victory })
            {
                (List<Image> steps, string uncut) = Uncut(Seeds[1], end);
                Image left = steps.Last(HoldsACheckpoint);
                Assert.That(left.At, Does.StartWith("the end's clear"));
                byte[] checkpoint = left.Files[RunCheckpointStore.FileName + ".bak"];
                Put(steps.Last());
                for (int launches = 0; launches < 3; launches++)
                {
                    File.WriteAllBytes(Path.Combine(_folder, RunCheckpointStore.FileName), checkpoint);
                    (string holdings, Launch launch) = Relaunch(Seeds[1], end);
                    Assert.That((launch.Resumed, launch.Refused), Is.EqualTo((false, "the profile's climb ledger says the climb ended")));
                    Assert.That(holdings, Is.EqualTo(uncut));
                }
            }
        }

        // End climb on the resume offer (CombatSetup.EndTheKeptClimb): the ledger's mark is saved, then the checkpoint goes. A
        // kill at any step leaves the climb to be offered again or over, and what its gates banked in the profile either way.
        [Test]
        public void EndingAKeptClimbIsAllOrNothing()
        {
            int seed = Seeds[0];
            (List<Image> steps, string uncut) = Uncut(seed, RunOutcome.Extracted);
            foreach (Image gate in steps.Where(step => step.Settled && step.At.EndsWith("checkpoint", StringComparison.Ordinal)))
            {
                Put(gate);
                UnsavedProfile.Clear();
                string kept = OnDisk();
                Launch offered = Open(seed, false);
                Assert.That(offered.Resumed, Is.True, offered.Refused);
                _steps = new List<Image> { Read("the offer") };
                offered.Profile.Gear.EndClimb(seed);
                Assert.That(Save(offered.Profile, _store, "the ledger's mark"), Is.True);
                Watch("the clear", RunCheckpointStore.FileName, _climb.Clear);
                List<Image> ending = _steps;
                _steps = null;
                // The mark could not be saved, and its button loads the scene again: the climb is over for this session, and
                // what it banked is on disk only in the checkpoint, so a kill now offers it again.
                Put(gate);
                UnsavedProfile.Clear();
                Launch unsaved = Open(seed, false);
                unsaved.Profile.Gear.EndClimb(seed);
                _saveFails = _ => true;
                Assert.That(Save(unsaved.Profile, _store, "the ledger's mark"), Is.False);
                _climb.Clear();
                Assert.That(Open(seed, false).Refused, Is.EqualTo("the profile's climb ledger says the climb ended"));
                _saveFails = _ => false;
                (string again, Launch goesOn) = Relaunch(seed, RunOutcome.Extracted);
                Assert.That((goesOn.Resumed, again), Is.EqualTo((true, uncut)), gate.At);
                int over = 0;
                foreach (Image step in ending)
                {
                    Put(step);
                    (string holdings, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
                    Assert.That(holdings, Is.EqualTo(launch.Resumed ? uncut : kept), $"{gate.At}, {step.At}");
                    Assert.That(launch.Resumed && over > 0, Is.False, $"{gate.At}, {step.At}: over, and offered again");
                    over += launch.Resumed ? 0 : 1;
                }
                Assert.That(over, Is.GreaterThan(1));
            }
        }

        // The same in one session whose saves all fail: the ended climb's profile, and then the next climb's, are held in memory
        // over the scene's reloads, and the disk's is older than the checkpoint. The profile in hand is not: it says that the
        // climb ended, or that another one began.
        [Test]
        public void AnEndedClimbTheDiskDoesNotKnowOfIsNotPlayedAgainInItsSession()
        {
            int seed = Seeds[0];
            PlayedBefore(seed);
            try
            {
                _saveFails = _ => true;
                Launch first = Open(seed, true);
                Play(first, RunOutcome.Extracted);
                Assert.That(HoldsACheckpoint(Read("")), Is.True, "the end is not on disk");
                byte[] checkpoint = File.ReadAllBytes(Path.Combine(_folder, RunCheckpointStore.FileName));
                string ended = Holdings(first.Profile);

                Launch again = Open(seed, false);
                Assert.That((again.Resumed, again.Refused, Holdings(again.Profile)),
                    Is.EqualTo((false, "the profile's climb ledger says the climb ended", ended)));
                Launch second = Open(seed + 1, true);
                second.Profile.Deposit(1);
                File.WriteAllBytes(Path.Combine(_folder, RunCheckpointStore.FileName), checkpoint);
                again = Open(seed, false);
                Assert.That((again.Resumed, again.Refused), Is.EqualTo((false, "the profile's climb ledger is another climb's")));
            }
            finally
            {
                _saveFails = _ => false;
                UnsavedProfile.Clear();
            }
        }

        // A phone so full that no profile was saved all climb while its smaller checkpoints landed: they are all the disk has of
        // the climb. The player starts another (the scene loads again, and a new run begins) and the app is killed: the climb
        // goes on from its last gate. Once a save lands, the profile has it all and the climb is over.
        [TestCase(false)]
        [TestCase(true)]
        public void AFreshRunKeepsTheOnlyCopyOfAClimbTheDiskDoesNotHold(bool aSaveLands)
        {
            int seed = Seeds[0];
            string uncut = Uncut(seed, RunOutcome.Extracted).holdings;
            PlayedBefore(seed);
            try
            {
                _saveFails = _ => true;
                Play(Open(seed, true), RunOutcome.Extracted);
                Assert.That(Open(seed, false).Resumed, Is.False, "ended in this session");
                Launch next = Open(seed + 1, true);
                if (aSaveLands)
                {
                    _saveFails = _ => false;
                    Assert.That(Save(next.Profile, _store, "a save that lands"), Is.True);
                }
            }
            finally
            {
                _saveFails = _ => false;
            }
            (string holdings, Launch launch) = Relaunch(seed, RunOutcome.Extracted);
            Assert.That((launch.Resumed, holdings), Is.EqualTo((!aSaveLands, uncut)), launch.Refused);
        }

        // The achievements' run counters stand in achievements.json alone, the climb in the checkpoint alone, and the two are
        // written one after the other at a gate. Killed at any step of either, the climb resumed counts each floor once: where
        // the files are of one gate it earns what the uncut climb earns, and where they are a gate apart it never earns more.
        [TestCase(0, 3, true)]
        [TestCase(1, 2, false)]
        public void TheAchievementsCountOneGateOrNothing(int chestFloor, int altars, bool earns)
        {
            string[] judged = { "ach_found_not_bought", "ach_double_or_nothing" };
            var climb = new ClimbCheckpoints(_folder);
            void PlayOn(AchievementEngine engine, AchievementStore store, int from)
            {
                int seq = 0;
                void Feed(string kind, string subject = null) => engine.Feed(new AchievementEvent(kind, "r1", ++seq, 0,
                    AchievementCatalogue.Vanguard, AchievementCatalogue.Foundry, subject));
                for (int floor = from; floor < LastFloor; floor++)
                {
                    if (floor == chestFloor)
                        Feed(AchievementEvents.ChestOpened);
                    if (floor <= altars)
                        Feed(AchievementEvents.AltarTaken);
                    Watch($"floor {floor}'s own save", AchievementStore.FileName, () => store.Save(engine.Save()));
                    engine.KeepRun(floor + 1);
                    Watch($"floor {floor + 1}'s counters", AchievementStore.FileName, () => store.Save(engine.Save()));
                    Watch($"floor {floor + 1}'s checkpoint", RunCheckpointStore.FileName, () => climb.Write(new RunCheckpoint
                    {
                        GameVersion = Application.version, Seed = 7, HeroId = "vanguard", TierId = "forged", Floor = floor + 1, State = new byte[] { 1 }
                    }));
                }
                Feed(AchievementEvents.BossKilled, AchievementCatalogue.Warden);
                Feed(AchievementEvents.ExtractCompleted, "gate");
            }

            Put(new Image());
            _steps = new List<Image>();
            var uncut = new AchievementEngine(AchievementCatalogue.All(), null);
            PlayOn(uncut, new AchievementStore(_folder), 1);
            List<Image> steps = _steps;
            _steps = null;
            Assert.That(judged.Select(uncut.IsGranted), Is.All.EqualTo(earns));

            int agreed = 0, apart = 0;
            foreach (Image step in steps)
            {
                Put(step);
                if (climb.Load(out RunCheckpoint checkpoint) != CheckpointRead.Resumed)
                    continue;
                var store = new AchievementStore(_folder);
                var engine = new AchievementEngine(AchievementCatalogue.All(), store.Load());
                engine.ResumeRun("r1", checkpoint.Floor, out bool known);
                PlayOn(engine, store, checkpoint.Floor);
                Assert.That(judged.Select(engine.IsGranted), known ? Is.All.EqualTo(earns) : Is.All.False, $"{step.At}, floor {checkpoint.Floor}");
                agreed += known ? 1 : 0;
                apart += known ? 0 : 1;
            }
            Assert.That(agreed, Is.GreaterThan(10));
            Assert.That(apart, Is.GreaterThan(5), "kills between the two files");
        }

        // docs/73 task 60 (d): a checkpoint whose restore fails and whose file cannot be deleted. The scene drops it and loads
        // again for a fresh run; that load must not take it up, or it would fail and load again for ever. Each copy the folder
        // holds is tried at most once in a session.
        [Test]
        public void ACheckpointWhoseRestoreFailedIsNotReadAgainThisSession()
        {
            RunCheckpoint At(int floor) => new RunCheckpoint
            {
                GameVersion = "1.0", Seed = 7, HeroId = "vanguard", TierId = "forged", Floor = floor, State = new byte[] { 1, 2, (byte)floor }
            };
            var climb = new RunCheckpointStore(_folder);
            climb.Save(At(2));
            climb.Save(At(3));
            Dictionary<string, byte[]> undeletable = Read("").Files;
            int loads = 0;
            try
            {
                while (climb.Load("1.0", out RunCheckpoint read) == CheckpointRead.Resumed)
                {
                    Assert.That(++loads, Is.LessThanOrEqualTo(2), "a copy tried again");
                    climb.Refuse(read);
                    climb.Clear();
                    Put(new Image { Files = undeletable });
                    climb = new RunCheckpointStore(_folder);
                }
                Assert.That(loads, Is.EqualTo(2), "floor 3's, then floor 2's in the backup");
                Assert.That(climb.Load("1.0", out _), Is.EqualTo(CheckpointRead.Refused), "and its files are the refuser's to drop");

                // Another climb's checkpoint in the same session, and the same one in a later launch, are read as ever.
                climb.Save(At(4));
                Assert.That(climb.Load("1.0", out RunCheckpoint other), Is.EqualTo(CheckpointRead.Resumed));
                Assert.That(other.Floor, Is.EqualTo(4));
                RunCheckpointStore.ForgetRefused();
                Put(new Image { Files = undeletable });
                Assert.That(climb.Load("1.0", out RunCheckpoint later), Is.EqualTo(CheckpointRead.Resumed));
                Assert.That(later.Floor, Is.EqualTo(3));
            }
            finally
            {
                RunCheckpointStore.ForgetRefused();
            }
        }
    }
}
