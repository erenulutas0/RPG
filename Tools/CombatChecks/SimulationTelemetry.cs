using System;
using System.Collections.Generic;
using System.Globalization;
using Cryptforge.Analytics;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/73 task 50's proof: a run the simulation plays, written as the game's telemetry from the same event sequence. The
    // simulation cannot write telemetry lines; its trace (RunFoundry's trace: each moment as the scene's telemetry would name
    // it, at the run's active second) drives the game's own recorder instead - RunTelemetry over the real RunState, Forge,
    // checkpoint, choices and pause, its TelemetrySession, TelemetryLog and JSON writer, wired as CombatSetup wires them - so
    // every line is written by the code the phone runs, with the trace's seconds between them.
    //
    // Two things the recorder takes from services this harness does not replay (the simulation's build is its own): a
    // level-up's pick is written through the session with the recorder's own keys (RunTelemetry.OnUpgradeSelected's, the
    // card's stacks after it), and the evolutions run_end counts are set into the real UpgradeService as a resumed climb sets
    // them (UpgradeService.RestoreClimb, docs/75 section 10), so run_end writes them as the game does.
    internal sealed class SimulationTelemetry
    {
        // The skill 1 each shipped hero carries (Data/Heroes), which run_start and ability_used name.
        private static readonly Dictionary<string, string> Abilities = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "hero_vanguard", "ability_forge_burst" },
            { "hero_cinder_arcanist", "ability_crucible_vent" },
        };

        private sealed class Hero : IHealable
        {
            public float Current { get; set; }
            public float Maximum { get; set; }
            public bool IsAlive => Current > 0f;

            public void Heal(float amount)
            {
                if (IsAlive)
                    Current = Math.Min(Maximum, Current + amount);
            }
        }

        public readonly TelemetryLogTests.FakeClock Clock = new TelemetryLogTests.FakeClock();
        public readonly TelemetryLogTests.MemoryStore Store = new TelemetryLogTests.MemoryStore();
        public readonly TelemetrySession Session;
        public DescentSimulation.FoundryResult Result { get; private set; }
        public string RunId { get; private set; }

        private SimulationTelemetry(string sessionId)
        {
            var log = new TelemetryLog(Store, Clock, 1 << 20, 64);
            Session = new TelemetrySession(log, Clock, sessionId);
            Session.Start(new TelemetryFields().Add("app_version", "simulation").Add("platform", "editor").Add("development", true));
        }

        // The run of hero on seed under levers, its record (Result) and its telemetry lines (Lines) from one play.
        public static SimulationTelemetry Play(DescentSimulation.FoundryHero hero, int seed, DescentSimulation.FoundryLevers levers,
            string sessionId = "s1")
        {
            var trace = new List<string>();
            DescentSimulation.FoundryResult result = DescentSimulation.RunFoundry(hero, seed, levers, null, line =>
            {
                // Every frame's state is the trace's bulk and no moment of the log.
                if (line.IndexOf(" frame ", StringComparison.Ordinal) < 0)
                    trace.Add(line);
            });
            var written = new SimulationTelemetry(sessionId) { Result = result };
            written.Write(hero, seed, trace);
            return written;
        }

        public List<string> Lines()
        {
            Session.Flush();
            return Store.Lines();
        }

        private void Write(DescentSimulation.FoundryHero definition, int seed, List<string> trace)
        {
            string[] floors = AchievementRecord.ClimbFloors();
            var run = new RunState(10, seed: seed);
            var hero = new Hero { Maximum = definition.MaximumHealth, Current = definition.MaximumHealth };
            // The category engine (as the foundry runs it), so run_end writes the build and its evolutions.
            WeaponCard ownCard = definition.Weapon.CreateCard();
            var loadout = new WeaponLoadout(seed);
            WeaponRuntime primary = ownCard.CreateRuntime();
            loadout.TryAdd(ownCard.Id, primary);
            var upgrades = new UpgradeService(run, primary, new[] { DescentSimulation.Health(), DescentSimulation.Armor() }, 3, null, false,
                loadout, new[] { ownCard }, new[] { DescentSimulation.Force() });
            var forge = new ForgeService(run, hero);
            var checkpoint = new CheckpointService(run);
            var choices = new RunChoices(upgrades, forge, checkpoint);
            var pause = new RunPause(run);
            choices.Changed += () => pause.SetChoiceOpen(choices.IsOpen);
            string killer = null;
            Abilities.TryGetValue(definition.Id, out string ability);
            var recorder = new RunTelemetry(new RunTelemetryContext
            {
                Session = Session, Run = run, Pause = pause, Choices = choices, Upgrades = upgrades, Forge = forge, Checkpoint = checkpoint,
                HeroId = definition.Id, WeaponId = ownCard.Id, AbilityId = ability ?? "ability_" + definition.Id,
                Seed = seed, KillerId = () => killer, HeroHealth = () => hero.Current, HeroMaximumHealth = () => hero.Maximum
            });
            recorder.Begin();
            RunId = recorder.RunId;

            int floor = 1, room = 0;
            double seconds = 0;
            var stacks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string text in trace)
            {
                int space = text.IndexOf(' ');
                double at = double.Parse(text.Substring(0, space), CultureInfo.InvariantCulture);
                string rest = text.Substring(space + 1);
                int nameEnd = rest.IndexOf(' ');
                string name = nameEnd < 0 ? rest : rest.Substring(0, nameEnd);
                if (at > seconds)
                {
                    double step = at - seconds;
                    Clock.Advance(step);
                    recorder.Tick((float)step, (float)step);
                    seconds = at;
                }
                // The hero's health as the trace's moment has it ("hp=81.6" or "hp=81.6/112"), for the lines that report it.
                int hp = rest.IndexOf(" hp=", StringComparison.Ordinal);
                if (hp >= 0)
                {
                    string word = Word(rest, "hp");
                    int slash = word.IndexOf('/');
                    hero.Current = float.Parse(slash < 0 ? word : word.Substring(0, slash), CultureInfo.InvariantCulture);
                    if (slash >= 0)
                        hero.Maximum = float.Parse(word.Substring(slash + 1), CultureInfo.InvariantCulture);
                    hero.Maximum = Math.Max(hero.Maximum, hero.Current);
                }
                string floorId = floors[Math.Min(floors.Length - 1, floor - 1)];
                switch (name)
                {
                    case "room_start":
                        room = (int)Number(rest, "room");
                        recorder.ObserveProgress(floor, floorId, room, (RoomKind)Enum.Parse(typeof(RoomKind), Word(rest, "kind")), null);
                        break;
                    case "boss_start":
                        AchievementRecord.GateBosses.TryGetValue(floorId, out string boss);
                        recorder.ObserveProgress(floor, floorId, room, RoomKind.Boss, boss ?? "enemy_gate_boss");
                        // The gate sent its boss out (RunTelemetryBridge.OnProgressChanged's EncounterController.GateBoss).
                        recorder.ObserveGateBoss();
                        break;
                    case "boss_harm":
                        // A blow of the gate boss's own took health (the bridge's hero Damaged with the gate boss its source).
                        recorder.RecordGateBossHarm(float.Parse(Word(rest, "taken"), CultureInfo.InvariantCulture));
                        break;
                    case "slam_blow":
                    case "nine_downbeat":
                    case "astro_spot":
                        // The gate boss's slam came down (WardenSlamService.Slammed): the Warden's, the Regent's and Myrr's, Nine's
                        // downbeat, the Astronomer's sun spot.
                        recorder.RecordGateBossSlam(Word(rest, "hit") == "True");
                        break;
                    case "altar_taken":
                        recorder.RecordAltarTaken((int)Number(rest, "altar"), (float)Number(rest, "difficulty"));
                        break;
                    case "chest_opened":
                        recorder.RecordChestOpened((ChestRewardKind)Enum.Parse(typeof(ChestRewardKind), Word(rest, "reward")), ChestRule.HealFraction);
                        break;
                    case "pit_eruption":
                        recorder.RecordPitEruption(Word(rest, "hero_burnt") == "True", (int)Number(rest, "burnt"), (int)Number(rest, "killed"));
                        break;
                    case "forge_opened":
                        forge.Open(new[] { DescentSimulation.Mend(), DescentSimulation.Temper() });
                        forge.TrySelect(forge.CurrentOffer, 0);
                        break;
                    case "ability_used":
                        recorder.RecordAbilityUsed(1);
                        break;
                    case "upgrade_selected":
                        string id = rest.Substring(nameEnd + 1, rest.IndexOf(' ', nameEnd + 1) - nameEnd - 1);
                        stacks.TryGetValue(id, out int n);
                        stacks[id] = ++n;
                        Session.Emit("upgrade_selected", new TelemetryFields()
                            .Add("upgrade_id", id).Add("choice_slot", 0).Add("run_level", (long)Number(rest, "level"))
                            .Add("stacks", n).Add("offer_index", -1).Add("rarity", "Common"));
                        break;
                    case "room_complete":
                        if (rest.IndexOf("(floor cleared", StringComparison.Ordinal) >= 0)
                            recorder.RecordFloorCleared(floor, floorId);
                        break;
                    case "floor_descend":
                        checkpoint.Open(new[]
                        {
                            new CheckpointOption(CheckpointKind.Extract, "Extract", string.Empty),
                            new CheckpointOption(CheckpointKind.Descend, "Descend", string.Empty)
                        });
                        checkpoint.TrySelect(checkpoint.CurrentOffer, 1);
                        floor = (int)Number(rest, "floor");
                        break;
                    case "swarm_exit":
                        recorder.RecordSwarmExit((float)Number(rest, "seconds"), (int)Number(rest, "step"));
                        break;
                    case "run_end":
                        SetEvolutions(upgrades, Result);
                        if (rest.StartsWith("run_end defeat", StringComparison.Ordinal))
                        {
                            hero.Current = 0f;
                            run.End(RunOutcome.Defeat);
                        }
                        else
                        {
                            run.End(RunOutcome.Victory);
                        }
                        break;
                }
            }
            // A run stopped at its floor's limit: the scene goes, its run_interrupted closes the run.
            recorder.Dispose();
        }

        private static void SetEvolutions(UpgradeService upgrades, DescentSimulation.FoundryResult first)
        {
            DescentSimulation.FoundryResult last = first;
            while (last.NextFloor != null)
                last = last.NextFloor;
            var state = new ClimbStateData();
            upgrades.CaptureClimb(state);
            state.upgrades.evolutionsTaken = Math.Max(0, last.Evolutions);
            upgrades.RestoreClimb(state);
        }

        // A trace line's "key=value" value.
        private static string Word(string line, string key)
        {
            int at = line.IndexOf(" " + key + "=", StringComparison.Ordinal);
            if (at < 0)
                throw new FormatException($"No {key} in the trace line: {line}");
            int start = at + key.Length + 2;
            int end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }

        private static double Number(string line, string key)
        {
            string word = Word(line, key);
            int slash = word.IndexOf('/');
            return double.Parse(slash < 0 ? word : word.Substring(0, slash), CultureInfo.InvariantCulture);
        }
    }
}
