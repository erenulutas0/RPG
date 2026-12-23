using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/75 section 10 (step 2a): the run's state restored, not replayed. A climb cut at a gate is captured through each
    // class's CaptureClimb alone, written to text and read back, restored into a fresh run built at the floor below the gate
    // and played on: the floors below are the uncut climb's, bit for bit (the same comparison as ClimbCheckpointTests). The
    // restored run's whole graph is also the cut's, but for the floor above's leftovers. The classes the simulation does not
    // run (the relic, the satchel and the bank, the legacy engine, an open offer, a live movement budget, the magnet) are
    // restored here on their own.
    public sealed class ClimbRestoreTests
    {
        // JsonUtility's stand-in, which the checks cannot call: System.Text.Json over the same public fields, nested classes
        // and arrays. ClimbStateData's sections hold nothing else (no dictionary, property or float), so both write them alike.
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };

        internal static string Text(ClimbStateData state) => JsonSerializer.Serialize(state, Json);

        internal static ClimbStateData RoundTrip(ClimbStateData state) => JsonSerializer.Deserialize<ClimbStateData>(Text(state), Json);

        // What a restored run may still hold apart from the cut: the floor above's enemies, packs, exit, floor rules and
        // scratch lists (the scene builds the floor below anew), the kill reward's guard over dead enemies, the autopilot's
        // route (the pilot's), a strike's scratch, a weapon's stride handed at each strike, a card's cached answer, the
        // last offer answered (telemetry's, read as it is answered), the empty mines' slots, the kindling's dead target, the
        // burn of floor 1's spill (its own since docs/82 section 9.7; StepPit and PitEruptionService hand the clock the floor's
        // before each step), and the simulation's own bookkeeping.
        private static readonly Regex Leftover = new Regex(
            @"^\._(abilityTargets|arcStruck|arcX|arcY|burning|burst|distances|hordeSpawns|nearby|pulse|spread|crit|ventSplash|fan|" +
            @"wave|waveEnemies|waveMotion|placements|lastAttacker|exitDwell|gloamFloor|route|routeMap|pollen|regentLanes|snare|" +
            @"ashExposure|checkpointLast|rewards\._rewarded)(\.|\[|$)" +
            @"|^\._mines\._(x|y|age)\[\]$|^\._kindles\[\]\._target$|\._felled$|\.Momentum$|\._holdsACrowd$|\.LastSelected$|^\.Carried$|" +
            @"^\._pit\.Tuning\.HeroShare$",
            RegexOptions.Compiled);

        internal static List<string> Unexplained(object cut, object restored) =>
            DescentSimulation.Differences(cut, restored, 100000)
                .Select(d => d.Split(':')[0])
                .Select(p => Regex.Replace(p, @"\[\d+\]", "[]"))
                .Where(p => !Leftover.IsMatch(p))
                .Distinct()
                .ToList();

        // How many cuts were compared, and the first that differed, for a hero over the seeds: each cut's state through the
        // explicit capture and a text round trip, restored into a fresh run below its gate and played on. With `graph`, the
        // restored run's graph is compared with the cut's before the first frame as well. `skip` leaves restores out, `spoil`
        // changes the captured state to a fresh run's: the proof that each piece is needed.
        internal static (int cuts, string first) CutRestoreAndResume(DescentSimulation.FoundryHero hero,
            DescentSimulation.FoundryLevers levers, int[] seeds, ICollection<string> skip = null, bool graph = false,
            Action<ClimbStateData, ClimbStateData> spoil = null, bool floors = true)
        {
            int cuts = 0;
            string first = null;
            foreach (int seed in seeds)
            {
                DescentSimulation.FoundryResult whole = floors ? DescentSimulation.RunFoundry(hero, seed, levers) : null;
                for (int gate = 1; gate <= DescentSimulation.PlacedFinaleFloor - 1; gate++)
                {
                    DescentSimulation.ClimbCut cut = DescentSimulation.CutAtGate(hero, seed, levers, gate);
                    DescentSimulation.FoundryResult below = floors ? ClimbCheckpointTests.Below(whole, gate) : null;
                    if (floors && (below == null) != (cut == null))
                        first = first ?? $"{hero.Id} seed {seed}: gate {gate} reached by one climb only";
                    if (cut == null || (floors && below == null))
                        continue;
                    ClimbStateData state = RoundTrip(DescentSimulation.CaptureState(cut));
                    if (spoil != null)
                        spoil(state, DescentSimulation.CaptureFresh(hero, seed, levers, gate));
                    object restored;
                    try
                    {
                        restored = DescentSimulation.RestoreBelowGate(hero, seed, levers, gate, state, cut, skip);
                    }
                    catch (Exception e) when (skip != null || spoil != null)
                    {
                        first = first ?? $"{hero.Id} seed {seed}: gate {gate} threw {e.GetType().Name}: {e.Message}";
                        continue;
                    }
                    cuts++;
                    if (graph)
                    {
                        List<string> apart = Unexplained(cut.Run, restored);
                        if (apart.Count > 0)
                            first = first ?? $"{hero.Id} seed {seed}: gate {gate}: the restored graph differs at {string.Join(", ", apart.Take(6))}";
                    }
                    if (!floors)
                        continue;
                    DescentSimulation.FoundryResult resumed;
                    try
                    {
                        resumed = DescentSimulation.PlayOn(restored);
                    }
                    catch (Exception e) when (skip != null || spoil != null)
                    {
                        first = first ?? $"{hero.Id} seed {seed}: gate {gate} threw while playing on: {e.GetType().Name}";
                        continue;
                    }
                    string a = ClimbCheckpointTests.Floors(resumed), b = ClimbCheckpointTests.Floors(below);
                    if (first == null && a != b)
                    {
                        string[] la = a.Split('\n'), lb = b.Split('\n');
                        int line = Enumerable.Range(0, Math.Min(la.Length, lb.Length)).FirstOrDefault(i => la[i] != lb[i]);
                        string at = line < la.Length && line < lb.Length
                            ? $"{la[line].Substring(0, Math.Min(160, la[line].Length))} | {lb[line].Substring(0, Math.Min(160, lb[line].Length))}"
                            : "length";
                        first = $"{hero.Id} seed {seed}: the floors below gate {gate} differ after the restore: {at}";
                    }
                }
            }
            return (cuts, first);
        }

        internal static (int cuts, string first)[] SixHeroes(string cohort, int[] seeds, ICollection<string> skip = null,
            bool graph = false, Action<ClimbStateData, ClimbStateData> spoil = null, bool floors = true, int threads = -1)
        {
            DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers(cohort);
            DescentSimulation.FoundryHero[] heroes = ClimbCheckpointTests.SixHeroes();
            var results = new (int cuts, string first)[heroes.Length * seeds.Length];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = threads },
                i => results[i] = CutRestoreAndResume(heroes[i / seeds.Length], levers, new[] { seeds[i % seeds.Length] }, skip, graph,
                    spoil, floors));
            return results;
        }

        // docs/73 task 62: one climb cut at every gate it reaches, twice over. Each gate alone: its state restored into a fresh
        // run and played to the climb's end. And every gate in one climb: killed at the first, restored, played to the second,
        // killed again there, and so on (what one restore loses, the next captures lost, so the climb killed at every gate
        // shows whatever any gate alone would). Both against the uncut climb, floor by floor, bit for bit. The uncut climb is
        // played once and handed over at each gate; `each` false leaves the gates alone out, less than half the time.
        internal static (int cuts, int chained, string first) CutAtEveryGate(DescentSimulation.FoundryHero hero,
            DescentSimulation.FoundryLevers levers, int seed, bool each = true)
        {
            string first = null;
            int gates = 0;
            var alone = new List<(int gate, object restored)>();
            object chain = null;
            DescentSimulation.FoundryResult whole = DescentSimulation.PlayThroughGates(hero, seed, levers, cut =>
            {
                gates++;
                ClimbStateData state = RoundTrip(DescentSimulation.CaptureState(cut));
                if (each)
                    alone.Add((cut.Gate, DescentSimulation.RestoreBelowGate(hero, seed, levers, cut.Gate, state, cut)));
                if (cut.Gate == 1)
                    chain = DescentSimulation.RestoreBelowGate(hero, seed, levers, 1, RoundTrip(state), cut);
            });
            string[] floors = ClimbCheckpointTests.Floors(whole).Split(new[] { "--\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach ((int gate, object restored) in alone)
            {
                string[] below = ClimbCheckpointTests.Floors(DescentSimulation.PlayOn(restored))
                    .Split(new[] { "--\n" }, StringSplitOptions.RemoveEmptyEntries);
                if (!below.SequenceEqual(floors.Skip(gate)))
                    first = first ?? $"{hero.Id} seed {seed}: the floors below gate {gate} differ after the restore";
            }
            int chained = 0;
            for (int gate = 1; chain != null; gate++)
            {
                (DescentSimulation.FoundryResult floor, DescentSimulation.ClimbCut next) = DescentSimulation.PlayToNextGate(chain, gate);
                chained++;
                if (floors.Length <= gate || ClimbCheckpointTests.Floors(floor) != floors[gate] + "--\n")
                    first = first ?? $"{hero.Id} seed {seed}: killed at every gate, floor {gate + 1} differs";
                chain = next == null ? null : DescentSimulation.RestoreBelowGate(hero, seed, levers, gate + 1,
                    RoundTrip(DescentSimulation.CaptureState(next)), next);
            }
            if (chained != gates)
                first = first ?? $"{hero.Id} seed {seed}: {gates} gates uncut, {chained} when killed at each";
            return (alone.Count, chained, first);
        }

        [Test]
        public void AClimbKilledAtEveryGateEndsAsTheUncutOne()
        {
            DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers("careful");
            DescentSimulation.FoundryHero[] heroes = ClimbCheckpointTests.SixHeroes();
            var results = new (int cuts, int chained, string first)[heroes.Length];
            Parallel.For(0, heroes.Length, h => results[h] = CutAtEveryGate(heroes[h], levers, 3));
            Assert.That(results.Select(r => r.first).Where(f => f != null), Is.Empty);
            Assert.That(results.Sum(r => r.chained), Is.GreaterThan(20), "most of these climbs reach every gate");
        }

        [Test]
        public void AClimbRestoredAtAnyGateEndsAsTheUncutOne()
        {
            (int cuts, string first)[] results = SixHeroes("careful", new[] { 1, 2 });
            TestContext.Progress.WriteLine($"{results.Sum(r => r.cuts)} cuts restored and played on");
            Assert.That(results.Select(r => r.first).Where(f => f != null), Is.Empty);
            Assert.That(results.Sum(r => r.cuts), Is.GreaterThan(40), "most of these climbs reach several gates");
        }

        // The restore against the whole graph: whatever the floors below happened not to read, a restored run holds what the
        // cut held, but for the floor above's leftovers.
        [Test]
        public void ARestoredRunIsTheCutButTheFloorAbovesLeftovers()
        {
            (int cuts, string first)[] results = SixHeroes("clumsy", new[] { 1, 2 }, graph: true, floors: false);
            TestContext.Progress.WriteLine($"{results.Sum(r => r.cuts)} restored graphs compared");
            Assert.That(results.Select(r => r.first).Where(f => f != null), Is.Empty);
            Assert.That(results.Sum(r => r.cuts), Is.GreaterThan(12));
        }

        // A float's bits survive the text, whatever the float: negative zero, NaN, the smallest and largest.
        [Test]
        public void TheStateSurvivesItsTextExactly()
        {
            DescentSimulation.ClimbCut cut = DescentSimulation.CutAtGate(DescentSimulation.Riftblade(), 2,
                ClimbCheckpointTests.SixStageLevers("careful"), 2);
            ClimbStateData state = DescentSimulation.CaptureState(cut);
            Assert.That(Text(RoundTrip(state)), Is.EqualTo(Text(state)));
            foreach (float odd in new[] { -0f, float.NaN, float.Epsilon, float.MaxValue, -1.17549435e-38f, 0.1f })
            {
                state.pitSecondsBits = ClimbBits.Of(odd);
                Assert.That(RoundTrip(state).pitSecondsBits, Is.EqualTo(ClimbBits.Of(odd)));
                Assert.That(ClimbBits.Of(ClimbBits.Float(state.pitSecondsBits)), Is.EqualTo(ClimbBits.Of(odd)));
            }
            // docs/75 section 13: telemetry's seconds are doubles, kept as a long's bits.
            foreach (double odd in new[] { -0d, double.NaN, double.Epsilon, double.MaxValue, 1234.5678901234567, 0.1 })
            {
                state.telemetry.activeBits = ClimbBits.OfDouble(odd);
                Assert.That(RoundTrip(state).telemetry.activeBits, Is.EqualTo(ClimbBits.OfDouble(odd)));
                Assert.That(ClimbBits.OfDouble(ClimbBits.Double(state.telemetry.activeBits)), Is.EqualTo(ClimbBits.OfDouble(odd)));
            }
        }

        // The legacy engine, restored with an offer open and a book taken: a fresh service on new option objects (found by id,
        // never by the old objects) draws the same open offer and the same offers after it.
        [Test]
        public void TheLegacyEngineIsRestoredWithItsOpenOffer()
        {
            (RunState run, HeroStats stats, WeaponRuntime weapon, UpgradeService upgrades) Build()
            {
                var r = new RunState(10, 0.5f, 5, 77);
                var s = new HeroStats(100f, 3f, 2f);
                var w = new WeaponRuntime(10f, 1f, 2f);
                return (r, s, w, new UpgradeService(r, w, DescentSimulation.Pool(), 3, s));
            }

            var cut = Build();
            cut.run.AddExperience(200);
            for (int i = 0; i < 6 && cut.upgrades.CurrentOffer != null; i++)
                Assert.That(cut.upgrades.TrySelect(cut.upgrades.CurrentOffer, i % cut.upgrades.CurrentOffer.Choices.Count), Is.True);
            Assert.That(cut.upgrades.TryGrantBook(3, out _, out _), Is.True);
            Assert.That(cut.upgrades.CurrentOffer, Is.Not.Null, "an offer is open at the cut");
            cut.weapon.Tick(0.37f);

            var state = new ClimbStateData();
            cut.run.CaptureClimb(state);
            state.heroStats = cut.stats.CaptureClimb();
            cut.upgrades.CaptureClimb(state);
            state = RoundTrip(state);

            var fresh = Build();
            int opened = 0;
            fresh.upgrades.OfferChanged += () => opened++;
            fresh.run.RestoreClimb(state);
            fresh.stats.RestoreClimb(state.heroStats);
            fresh.upgrades.RestoreClimb(state);
            Assert.That(opened, Is.EqualTo(1), "the open offer is announced once");
            Assert.That(GraphDiff.Compare(cut.upgrades, fresh.upgrades, 20, p => p.EndsWith(".LastSelected") || p.Contains("OfferChanged")),
                Is.Empty);
            for (int i = 0; i < 4 && cut.upgrades.CurrentOffer != null; i++)
            {
                Assert.That(Offer(fresh.upgrades.CurrentOffer), Is.EqualTo(Offer(cut.upgrades.CurrentOffer)));
                cut.upgrades.TrySelect(cut.upgrades.CurrentOffer, 0);
                fresh.upgrades.TrySelect(fresh.upgrades.CurrentOffer, 0);
            }
            Assert.That(GraphDiff.Compare(cut.weapon, fresh.weapon), Is.Empty);
            Assert.That(GraphDiff.Compare(cut.stats, fresh.stats), Is.Empty);
        }

        private static string Offer(UpgradeOffer offer) =>
            offer == null ? "none" : offer.Index + ":" + string.Join(",", offer.Choices.Select((c, i) => c.Id + "/" + offer.RarityAt(i)));

        // The relic's second wind, the game's only second chance, stays spent across a resume.
        [Test]
        public void ASpentSecondWindStaysSpent()
        {
            var cut = new RelicRuntime(DescentSimulation.SecondWind());
            var hero = new HealthState(100f);
            hero.ApplyDamage(new DamageContext(80f));
            Assert.That(cut.OnHeroDamaged(hero, null, 0f), Is.True);
            ClimbStateData.RelicData data = RoundTrip(new ClimbStateData { relic = cut.CaptureClimb() }).relic;

            var fresh = new RelicRuntime(DescentSimulation.SecondWind());
            fresh.RestoreClimb(data);
            Assert.That(GraphDiff.Compare(cut, fresh), Is.Empty);
            var again = new HealthState(100f);
            again.ApplyDamage(new DamageContext(80f));
            Assert.That(fresh.OnHeroDamaged(again, null, 0f), Is.False, "spent before the gate");
            Assert.That(new RelicRuntime(DescentSimulation.SecondWind()).OnHeroDamaged(again, null, 0f), Is.True,
                "an unrestored relic would wind again");
            Assert.Throws<InvalidOperationException>(() => new RelicRuntime(DescentSimulation.Counterweight()).RestoreClimb(data));
        }

        private static readonly ItemTemplate[] Items =
        {
            new ItemTemplate("item_foundry_mail", "Foundry Mail", GearSlot.Armour, 1),
            new ItemTemplate("item_ember_locket", "Ember Locket", GearSlot.Amulet, 1),
            new ItemTemplate("item_cinder_ring", "Cinder Ring", GearSlot.Ring, 1)
        };

        // The satchel and the bank at a gate, restored into a resumed climb's (docs/75 section 8's resumedClimb): what the
        // gates secured, the gift still owed, the gate last cleared, the items and the ledger; and the run's end afterwards
        // deposits what the uncut climb's does.
        [Test]
        public void TheSatchelAndTheBankAreRestored()
        {
            (RunState run, RunLoot loot, RunBank bank, PlayerProfile profile) Start(bool resumed)
            {
                var profile = new PlayerProfile();
                var run = new RunState(10, 0.5f, 0, 31);
                var loot = new RunLoot(run, Items, true);
                return (run, loot, new RunBank(run, profile, loot, resumed), profile);
            }

            var cut = Start(false);
            for (int floor = 1; floor <= 2; floor++)
            {
                for (int i = 0; i < 5; i++)
                    cut.loot.EliteFelled(floor);
                cut.loot.BossFelled(floor);
                cut.run.AddGold(40 * floor);
                cut.loot.FloorCleared(floor);
                cut.run.SecureGold();
                cut.loot.Secure();
            }
            Assert.That(cut.loot.Items, Is.Not.Empty, "the climb drops items before the gate");

            var state = new ClimbStateData();
            cut.bank.CaptureClimb(state);
            cut.loot.CaptureClimb(state);
            cut.run.CaptureClimb(state);
            state = RoundTrip(state);

            var fresh = Start(true);
            fresh.loot.RestoreClimb(state);
            fresh.bank.RestoreClimb(state);
            fresh.run.RestoreClimb(state);
            // The profiles are apart by design; the result screen's item deposits hold the other profile's pieces (LootLedgerTests
            // reads what they tell); the bank's gate decision is made again at the next gate's first deposit, and its one-item list is a deposit's scratch.
            static bool Profile(string path) => path.Contains("._profile") || path.Contains(".ItemDeposits") ||
                                                path.EndsWith("._gateFloor") || path.EndsWith("._gateBanks") || path.EndsWith("._oneItem");
            Assert.That(GraphDiff.Compare(cut.loot, fresh.loot, 20, Profile), Is.Empty);
            Assert.That(GraphDiff.Compare(cut.run, fresh.run, 20, Profile), Is.Empty);

            // Floor 3 and the walk-out on both: the same drops, and the run's end deposits the same gold and loot.
            int goldBefore = cut.profile.Gold, freshGoldBefore = fresh.profile.Gold;
            foreach (var climb in new[] { cut, fresh })
            {
                for (int i = 0; i < 5; i++)
                    climb.loot.EliteFelled(3);
                climb.loot.BossFelled(3);
                climb.run.AddGold(70);
                climb.loot.WalkedOut(3);
                climb.run.End(RunOutcome.Victory);
            }
            Assert.That(fresh.profile.Gold - freshGoldBefore, Is.EqualTo(cut.profile.Gold - goldBefore));
            for (int i = 0; i < GearCurrency.MaterialCount; i++)
                Assert.That(fresh.bank.MaterialDeposited((MaterialKind)i), Is.EqualTo(cut.bank.MaterialDeposited((MaterialKind)i)));
            for (int i = 0; i < GearCurrency.BoosterCount; i++)
                Assert.That(fresh.bank.BoosterDeposited((BoosterKind)i), Is.EqualTo(cut.bank.BoosterDeposited((BoosterKind)i)));
            Assert.That(fresh.loot.Items.Select(x => x.ItemId + x.Rarity), Is.EqualTo(cut.loot.Items.Select(x => x.ItemId + x.Rarity)));
        }

        // docs/73 task 60 (a): a hero's unlock feat is the run's - four of the five strikes above the gate and the fifth below
        // it, after a kill, still unlock at the floor's clear.
        [Test]
        public void TheUnlocksFeatsAreRestored()
        {
            var cut = new UnlockFeats();
            cut.TookSlam();
            for (int i = 1; i < HeroUnlock.ThreeKillStrikesNeeded; i++)
                cut.Struck(HeroUnlock.StrikeKills);
            cut.Struck(HeroUnlock.StrikeKills - 1);
            cut.FelledElite(HeroUnlock.SwiftEliteSeconds);
            cut.FelledElite(HeroUnlock.SwiftEliteSeconds + 1f);
            var resumed = new UnlockFeats();
            resumed.RestoreClimb(RoundTrip(new ClimbStateData { feats = cut.CaptureClimb() }).feats);
            Assert.That((resumed.SlamsTaken, resumed.ThreeKillStrikes, resumed.SwiftElites), Is.EqualTo((1, HeroUnlock.ThreeKillStrikesNeeded - 1, 1)));
            Assert.That(resumed.Done(HeroUnlockFeat.WardenSlamTaken), Is.True, "the slam was taken on the floor above");
            Assert.That(resumed.Done(HeroUnlockFeat.ThreeKillStrikes), Is.False);
            resumed.Struck(HeroUnlock.StrikeKills + 2);
            Assert.That(resumed.Done(HeroUnlockFeat.ThreeKillStrikes), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => resumed.RestoreClimb(new ClimbStateData.FeatsData { swiftElites = -1 }));
        }

        // A live movement budget (off as shipped, HeroStamina.CurrentRulesEnabled), the magnet's serials and a ward, which the
        // six-stage climb never holds at a gate.
        [Test]
        public void ABudgetTheMagnetAndAWardAreRestored()
        {
            var bar = new HeroStamina(2f, 1.5f, 0.4f, true);
            bar.SetBar(2.5f);
            bar.Step(1.3f, true);
            var freshBar = new HeroStamina(2f, 1.5f, 0.4f, true);
            freshBar.RestoreClimb(RoundTrip(new ClimbStateData { staminaState = bar.CaptureClimb() }).staminaState);
            Assert.That(GraphDiff.Compare(bar, freshBar), Is.Empty);

            var drops = new GroundDrops(new RunState(10));
            drops.Add(0f, 0f, 1, 1);
            drops.SetMagnet(3f);
            drops.Add(1f, 1f, 1, 1);
            drops.Add(2f, 1f, 1, 1);
            drops.CollectAll();
            var freshDrops = new GroundDrops(new RunState(10));
            freshDrops.RestoreClimb(RoundTrip(new ClimbStateData { drops = drops.CaptureClimb() }).drops);
            drops.Add(5f, 5f, 1, 1);
            freshDrops.Add(5f, 5f, 1, 1);
            Assert.That(freshDrops.At(0).Serial, Is.EqualTo(drops.At(0).Serial));
            Assert.That(freshDrops.IsPulled(freshDrops.At(0)), Is.EqualTo(drops.IsPulled(drops.At(0))));
            Assert.That(GraphDiff.Compare(drops, freshDrops, 20, p => p.Contains("._run")), Is.Empty);

            var hero = new HealthState(100f);
            hero.ApplyDamage(new DamageContext(45f));
            hero.RaiseWard(30f);
            hero.ApplyDamage(new DamageContext(12f));
            hero.SetDamageReduction(0.25f);
            var freshHero = new HealthState(100f);
            freshHero.RestoreClimb(RoundTrip(new ClimbStateData { healthState = hero.CaptureClimb() }).healthState);
            Assert.That(GraphDiff.Compare(hero, freshHero), Is.Empty);
        }

        // A weapon mid-cooldown with its crits rolling: at a gate every weapon is ready again, so the climb never holds this.
        [Test]
        public void AWeaponMidCooldownIsRestored()
        {
            WeaponRuntime Make()
            {
                var w = new WeaponRuntime(12f, 0.8f, 2.5f, 0.2f);
                w.AddModifier(UpgradeStat.CritChance, new StatModifier(ModifierOperation.Flat, 0.35f));
                w.AddModifier(UpgradeStat.AttackSpeed, new StatModifier(ModifierOperation.Percent, 0.15f));
                w.Seed = 99;
                return w;
            }

            WeaponRuntime cut = Make();
            var target = new HealthState(10000f);
            for (int i = 0; i < 7; i++)
            {
                cut.Tick(1f);
                Assert.That(cut.TryAttack(target), Is.True);
            }
            cut.Tick(0.3f);
            cut.AddModifier(UpgradeStat.Damage, new StatModifier(ModifierOperation.Multiply, 0.1f));
            var slot = new ClimbStateData.WeaponData();
            cut.CaptureClimb(slot);
            WeaponRuntime fresh = Make();
            fresh.RestoreClimb(RoundTrip(new ClimbStateData { loadout = { slots = new[] { slot } } }).loadout.slots[0]);
            Assert.That(GraphDiff.Compare(cut, fresh, 20, p => p.Contains("StatsChanged")), Is.Empty);
            var a = new HealthState(10000f);
            var b = new HealthState(10000f);
            for (int i = 0; i < 9; i++)
            {
                cut.Tick(0.25f);
                fresh.Tick(0.25f);
                Assert.That(fresh.TryAttack(b), Is.EqualTo(cut.TryAttack(a)));
                Assert.That(fresh.LastStrikeCritical, Is.EqualTo(cut.LastStrikeCritical));
            }
            Assert.That(ClimbBits.Of(b.Current), Is.EqualTo(ClimbBits.Of(a.Current)));
        }

        [Test, Explicit("docs/75 section 10: the inventory of what still differs after the restore, and what the simulation carries.")]
        public void Inventory()
        {
            var lines = new SortedDictionary<string, int>();
            var carried = new SortedDictionary<string, int>();
            foreach (string cohort in new[] { "careful", "clumsy" })
            foreach (DescentSimulation.FoundryHero hero in ClimbCheckpointTests.SixHeroes())
            {
                DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers(cohort);
                foreach (int seed in Enumerable.Range(1, 6))
                foreach (int gate in new[] { 1, 2, 3, 4, 5 })
                {
                    DescentSimulation.ClimbCut cut = DescentSimulation.CutAtGate(hero, seed, levers, gate);
                    if (cut == null)
                        continue;
                    object restored = DescentSimulation.RestoreBelowGate(hero, seed, levers, gate, RoundTrip(DescentSimulation.CaptureState(cut)), cut);
                    foreach (string c in DescentSimulation.CarriedLast(restored))
                        carried[c] = carried.TryGetValue(c, out int m) ? m + 1 : 1;
                    foreach (string d in DescentSimulation.Differences(cut.Run, restored, 5000))
                    {
                        string key = Regex.Replace(d.Split(':')[0], @"\[\d+\]", "[]");
                        lines[key] = lines.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                }
            }
            TestContext.Progress.WriteLine("CARRIED\n" + string.Join("\n", carried.Select(l => l.Key + "  x" + l.Value)));
            TestContext.Progress.WriteLine("DIFFER\n" + string.Join("\n", lines.Select(l => l.Key + "  x" + l.Value)));
        }
    }

    // docs/75 section 10's longer proofs, run by name: 200 seeds; each restore and each piece of the state left out in turn;
    // and what the simulation carries itself, each field left out in turn.
    [Explicit("docs/75 section 10: the explicit restore's research; run it by name.")]
    public sealed class ClimbRestoreResearch
    {
        [Test]
        public void TwoHundredSeedsSixHeroesEveryGate()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("CHECKPOINT_SEEDS"), out int s) ? s : 200;
            int[] list = Enumerable.Range(1, seeds).ToArray();
            DescentSimulation.FoundryHero[] heroes = ClimbCheckpointTests.SixHeroes();
            var lines = new List<string>();
            foreach (string cohort in new[] { "careful", "clumsy" })
            {
                (int cuts, string first)[] results = ClimbRestoreTests.SixHeroes(cohort, list, threads: 9);
                for (int h = 0; h < heroes.Length; h++)
                {
                    var mine = results.Skip(h * list.Length).Take(list.Length).ToArray();
                    lines.Add($"{cohort}\t{heroes[h].Id}\t{mine.Sum(r => r.cuts)} cuts\t{mine.Count(r => r.first != null)} differing" +
                              (mine.Any(r => r.first != null) ? "\t" + mine.First(r => r.first != null).first : ""));
                }
            }
            TestContext.Progress.WriteLine(string.Join("\n", lines));
            Assert.That(lines.Where(l => !l.Contains("\t0 differing")), Is.Empty);
        }

        // docs/73 task 62's proof, in parts to run side by side: CLIMB_FROM to CLIMB_TO by CLIMB_STEP (seeds), CLIMB_COHORT
        // (careful or clumsy), CLIMB_EACH=0 for the climb killed at every gate alone; one line a hero and seed into CLIMB_OUT.
        // One thread; a part run again goes on after the lines it wrote.
        [Test]
        public void EveryGateOfOneClimbInParts()
        {
            int from = int.Parse(Environment.GetEnvironmentVariable("CLIMB_FROM") ?? "1");
            int to = int.Parse(Environment.GetEnvironmentVariable("CLIMB_TO") ?? "10");
            int step = int.Parse(Environment.GetEnvironmentVariable("CLIMB_STEP") ?? "1");
            bool each = Environment.GetEnvironmentVariable("CLIMB_EACH") != "0";
            string cohort = Environment.GetEnvironmentVariable("CLIMB_COHORT") ?? "careful";
            string path = Environment.GetEnvironmentVariable("CLIMB_OUT") ??
                          System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"climb-{cohort}-{from}-{to}.tsv");
            var done = new HashSet<string>(System.IO.File.Exists(path)
                ? System.IO.File.ReadAllLines(path).Select(l => l.Split('\t')).Where(l => l.Length == 6).Select(l => l[1] + " " + l[2])
                : Enumerable.Empty<string>());
            DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers(cohort);
            int differing = 0;
            for (int seed = from; seed <= to; seed += step)
                foreach (DescentSimulation.FoundryHero hero in ClimbCheckpointTests.SixHeroes())
                {
                    if (done.Contains(hero.Id + " " + seed))
                        continue;
                    (int cuts, int chained, string first) = ClimbRestoreTests.CutAtEveryGate(hero, levers, seed, each);
                    differing += first != null ? 1 : 0;
                    System.IO.File.AppendAllText(path, $"{cohort}\t{hero.Id}\t{seed}\t{cuts}\t{chained}\t{first ?? "same"}\n");
                }
            Assert.That(differing, Is.Zero, path);
        }

        // Each restore left out, one at a time, and each piece of the state spoilt to what a fresh run below the gate holds:
        // which of the two proofs fails (the floors below: careful hands, two seeds a hero; the graph: careful and clumsy hands,
        // two seeds a hero). RESTORE_CASES names the cases to run, all without it.
        [Test]
        public void EachRestoreIsNeeded()
        {
            var cases = new List<(string name, ICollection<string> skip, Action<ClimbStateData, ClimbStateData> spoil)>();
            foreach (string name in new[]
                     {
                         "RunState", "HeroStats", "UpgradeService", "HealthState", "HeroStamina", "HeroMotion", "AbilityRuntime",
                         "MomentumState", "HeroDash", "RetortState", "KindleState", "PitEruptionClock", "GroundDrops",
                         "EncounterProgress", "EmberMineField"
                     })
                cases.Add((name, new[] { name }, null));

            void Spoil(string name, Action<ClimbStateData, ClimbStateData> spoil) => cases.Add((name, null, spoil));
            void Slots(string name, Action<ClimbStateData.WeaponData, ClimbStateData.WeaponData> spoil) =>
                Spoil(name, (cut, fresh) =>
                {
                    for (int i = 0; i < cut.loadout.slots.Length; i++)
                        spoil(cut.loadout.slots[i], i < fresh.loadout.slots.Length ? fresh.loadout.slots[i] : new ClimbStateData.WeaponData());
                });
            Spoil("upgrades: stacks", (c, f) => c.upgrades.stacks = f.upgrades.stacks);
            Spoil("upgrades: offersCreated", (c, f) => c.upgrades.offersCreated = f.upgrades.offersCreated);
            Spoil("upgrades: tomeLevels", (c, f) => c.upgrades.tomeLevels = f.upgrades.tomeLevels);
            Spoil("upgrades: evolved", (c, f) => c.upgrades.evolved = f.upgrades.evolved);
            Spoil("upgrades: booksGranted", (c, f) => c.upgrades.booksGranted = f.upgrades.booksGranted);
            Spoil("upgrades: evolutionsTaken", (c, f) => c.upgrades.evolutionsTaken = f.upgrades.evolutionsTaken);
            Spoil("loadout: globals", (c, f) =>
            {
                c.loadout.globalStats = f.loadout.globalStats;
                c.loadout.globalOperations = f.loadout.globalOperations;
                c.loadout.globalAmountBits = f.loadout.globalAmountBits;
            });
            Slots("slots: level", (c, f) => c.level = Math.Max(1, f.level));
            Slots("slots: stat sums", (c, f) =>
            {
                c.damage = f.damage;
                c.attackSpeed = f.attackSpeed;
                c.range = f.range;
                c.critChance = f.critChance;
                c.pulseDamage = f.pulseDamage;
                c.critSplash = f.critSplash;
                c.killBurst = f.killBurst;
                c.area = f.area;
            });
            Slots("slots: cooldown", (c, f) => c.cooldownBits = f.cooldownBits);
            Slots("slots: attacksMade", (c, f) => c.attacksMade = f.attacksMade);
            Slots("slots: fired counters", (c, f) =>
            {
                c.pulsesFired = f.pulsesFired;
                c.splintersFired = f.splintersFired;
                c.killBurstsFired = f.killBurstsFired;
                c.minesLaid = f.minesLaid;
                c.minesBurst = f.minesBurst;
            });
            Slots("slots: last strike", (c, f) =>
            {
                c.lastStrikeCritical = f.lastStrikeCritical;
                c.lastStrikePrimed = f.lastStrikePrimed;
                c.lastLandingBits = f.lastLandingBits;
            });
            Spoil("heroStats: sums", (c, f) =>
            {
                ClimbStateData.HeroStatsData h = f.heroStats;
                h.guardBits = c.heroStats.guardBits;
                c.heroStats = h;
            });
            Spoil("health: current", (c, f) => c.healthState.currentBits = f.healthState.currentBits);
            Spoil("motion: position", (c, f) =>
            {
                c.motion.xBits = f.motion.xBits;
                c.motion.yBits = f.motion.yBits;
            });
            Spoil("abilities: remaining", (c, f) =>
            {
                for (int i = 0; i < c.abilities.Length && i < f.abilities.Length; i++)
                    c.abilities[i].remainingBits = f.abilities[i].remainingBits;
            });
            Spoil("abilities: usesMade", (c, f) =>
            {
                for (int i = 0; i < c.abilities.Length && i < f.abilities.Length; i++)
                    c.abilities[i].usesMade = f.abilities[i].usesMade;
            });
            Spoil("drops: serial", (c, f) => c.drops.added = f.drops.added);
            Spoil("encounter: number", (c, f) => c.encounter.encounterNumber = f.encounter.encounterNumber);
            Spoil("mines: laid", (c, f) => c.mines.laid = 0);

            string only = Environment.GetEnvironmentVariable("RESTORE_CASES");
            var lines = new List<string> { "piece\tfloors (careful, 2 seeds)\tgraph (careful and clumsy, 2 seeds)" };
            foreach ((string name, ICollection<string> skip, Action<ClimbStateData, ClimbStateData> spoil) in cases)
            {
                if (only != null && !only.Split(',').Contains(name))
                    continue;
                (int cuts, string first)[] play = ClimbRestoreTests.SixHeroes("careful", new[] { 1, 2 }, skip, spoil: spoil, threads: 9);
                (int cuts, string first)[] graph = ClimbRestoreTests.SixHeroes("careful", new[] { 1, 2 }, skip, true, spoil, false, 9)
                    .Concat(ClimbRestoreTests.SixHeroes("clumsy", new[] { 1, 2 }, skip, true, spoil, false, 9)).ToArray();
                static string Of((int cuts, string first)[] r)
                {
                    string first = r.Select(x => x.first).FirstOrDefault(f => f != null);
                    return r.Count(x => x.first != null) + " of " + r.Length + " climbs fail" +
                           (first != null ? " (" + first.Substring(0, Math.Min(150, first.Length)) + ")" : "");
                }
                lines.Add($"{name}\t{Of(play)}\t{Of(graph)}");
                TestContext.Progress.WriteLine(lines[lines.Count - 1]);
            }
            TestContext.Progress.WriteLine(string.Join("\n", lines));
        }

        // What the simulation carries itself (DescentSimulation.CarrySimulation), each field left out in turn: whether the
        // floors below then differ (careful and clumsy hands, three seeds a hero). CARRY_FROM starts at that name.
        [Test]
        public void WhatTheSimulationCarries()
        {
            var names = new SortedSet<string>();
            foreach (string cohort in new[] { "careful", "clumsy" })
            {
                DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers(cohort);
                foreach (DescentSimulation.FoundryHero hero in ClimbCheckpointTests.SixHeroes())
                foreach (int seed in new[] { 1, 2, 3 })
                foreach (int gate in new[] { 1, 2, 3 })
                {
                    DescentSimulation.ClimbCut cut = DescentSimulation.CutAtGate(hero, seed, levers, gate);
                    if (cut == null)
                        continue;
                    object restored = DescentSimulation.RestoreBelowGate(hero, seed, levers, gate, DescentSimulation.CaptureState(cut), cut);
                    names.UnionWith(DescentSimulation.CarriedLast(restored));
                }
            }
            var lines = new List<string>();
            string from = Environment.GetEnvironmentVariable("CARRY_FROM");
            foreach (string name in names)
            {
                if (from != null && string.CompareOrdinal(name, from) < 0)
                    continue;
                int failing = 0;
                string first = null;
                foreach (string cohort in new[] { "careful", "clumsy" })
                {
                    (int cuts, string first)[] r = ClimbRestoreTests.SixHeroes(cohort, new[] { 1, 2, 3 }, new[] { name }, threads: 9);
                    failing += r.Count(x => x.first != null);
                    first = first ?? r.Select(x => x.first).FirstOrDefault(f => f != null);
                }
                lines.Add($"{name}\t{failing} of 36 climbs differ" + (first != null ? "\t" + first.Substring(0, Math.Min(140, first.Length)) : ""));
                TestContext.Progress.WriteLine(lines[lines.Count - 1]);
            }
            TestContext.Progress.WriteLine(string.Join("\n", lines));
        }
    }
}
