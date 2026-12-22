using System;
using System.Linq;
using System.Reflection;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 70: the duel core's rules a mutant survived (Tools/Mutants' run of 2026-12-22 on DuelCore.cs). Where a fight
    // seldom lines a case up, the core's own steps are called on two sides as Play calls them.
    public sealed class MutantsDuelTests
    {
        // Two sides entered as a round enters them, and the core's private steps by name.
        private sealed class Lane
        {
            private const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
            private readonly object _sink;
            public readonly DuelLog Log = new DuelLog();
            public readonly object A;
            public readonly object B;

            public Lane(ArenaFighter a, ArenaFighter b, int seed = 1)
            {
                Type sink = typeof(DuelCore).GetNestedType("Sink", BindingFlags.NonPublic);
                _sink = Activator.CreateInstance(sink, true);
                sink.GetField("Log").SetValue(_sink, Log);
                A = Call("Enter", a, new int[0], -DuelRules.Entry, seed, 0, _sink);
                B = Call("Enter", b, new int[0], DuelRules.Entry, seed, 1, _sink);
            }

            public object Call(string step, params object[] args) => typeof(DuelCore).GetMethod(step, Any).Invoke(null, args);
            public void Tick(string step, object s, object foe, int tick) => Call(step, s, foe, tick, _sink);
            public void Settle(object s, int tick) => Call("Settle", s, tick, _sink);
            public void Wound(object s, object owner, int amount) => Call("Wound", s, owner, amount, 0, _sink);
            public static T Get<T>(object s, string field) => (T)s.GetType().GetField(field).GetValue(s);
            public static void Set(object s, string field, object value) => s.GetType().GetField(field).SetValue(s, value);
        }

        // A fighter with no gear: no armour, no bonus.
        private static ArenaFighter Bare(ArenaRules rules, string hero, string weapon = null, ArenaPolicy policy = ArenaPolicy.Careful)
        {
            ArenaHero h = rules.Hero(hero);
            return ArenaResolver.Resolve(ArenaBuild.Open(h.Id, weapon ?? h.StartingWeaponId, h.SkillIds, policy, new ArenaGearPiece[0]), rules);
        }

        // Play: a side at exactly no health is down, and two sides down on one tick are a drawn round. The weapon strikes every
        // tick across the whole lane for the hero's whole health, so both fall on the first tick: to zero, or below it on a crit.
        [Test]
        public void TwoSidesDownOnOneTickAreADraw()
        {
            ArenaRules rules = ArenaRules.Current;
            ArenaWeapon sword = rules.Weapon(ArenaRules.Sword);
            int whole = rules.Hero(ArenaRules.Vanguard).Health * DuelRules.HealthScale;
            rules = rules.WithWeapon(new ArenaWeapon(sword.Id, sword.Name, whole, 1, 2 * DuelRules.Entry, false, sword.Pattern, 0, 0, 1000));
            ArenaFighter f = Bare(rules, ArenaRules.Vanguard);
            int critA = 0, critB = 0;
            for (int seed = 0; seed < 80; seed++)
            {
                var log = new DuelLog();
                DuelRoundResult round = DuelCore.Round(f, f, seed, log);
                Assert.That((round.Winner, round.Ticks, round.HealthA, round.HealthB), Is.EqualTo((-1, 1, 0, 0)), $"seed {seed}");
                DuelEvent[] strikes = log.Events.Where(e => e.Kind == DuelEventKind.Strike).ToArray();
                Assert.That(strikes, Has.Length.EqualTo(2));
                bool a = strikes.Single(e => e.Side == 0).Value > whole, b = strikes.Single(e => e.Side == 1).Value > whole;
                critA += a && !b ? 1 : 0;
                critB += b && !a ? 1 : 0;
            }
            Assert.That(critA, Is.Positive, "one side past zero, the other at it");
            Assert.That(critB, Is.Positive);
        }

        // Bleed: a payment is the bleed's alone in the credits, never a crit's, also on a foe with no armour.
        [Test]
        public void ABleedsPaymentIsNoCrit()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            var lane = new Lane(Bare(rules, ArenaRules.Riftblade), Bare(rules, ArenaRules.Vanguard));
            Lane.Set(lane.B, "Armour", 0);
            lane.Wound(lane.B, lane.A, 6_000);
            for (int tick = 0; tick < DuelRules.BleedPayments * DuelRules.BleedEveryTicks; tick++)
            {
                Lane.Set(lane.A, "OutCount", 0);
                lane.Call("Bleed", lane.B, lane.A);
                lane.Tick("Land", lane.B, lane.A, tick);
            }
            DuelTally tally = Lane.Get<DuelTally>(lane.A, "Tally");
            Assert.That((tally.Dealt[(int)ArenaEffect.Bleed], tally.Crit), Is.EqualTo((6_000L, 0L)));
            Assert.That(Lane.Get<int>(lane.B, "BleedLeft"), Is.Zero);
        }

        // StepMines under MineBurst.SteppedOnto: a mine laid at the foe's place bursts once the foe has stood off it, armed, and
        // comes back on; not while the foe stands where it was laid.
        [Test]
        public void AMineSteppedOntoBurstsOnceTheFoeHasStoodOffIt()
        {
            ArenaRules rules = ArenaRules.SharedWeapons.WithMines(MineBurst.SteppedOnto, DuelRules.MineTriggerMilli);
            var lane = new Lane(Bare(rules, ArenaRules.Vanguard, ArenaRules.EmberMines), Bare(rules, ArenaRules.Vanguard));
            lane.Tick("Lay", lane.A, lane.B, 0);
            long laid = Lane.Get<long>(lane.B, "X");
            void Steps(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                    lane.Call("StepMines", lane.A, lane.B);
            }
            Steps(DuelRules.MineArmTicks + 5);
            Assert.That((Lane.Get<int>(lane.A, "Mines"), Lane.Get<int>(lane.A, "OutCount")), Is.EqualTo((1, 0)), "the foe never left it");
            Lane.Set(lane.B, "X", laid - (DuelRules.MineTriggerMilli + 1L) * DuelCore.Precision);
            Steps(1);
            Assert.That(Lane.Get<int>(lane.A, "Mines"), Is.EqualTo(1));
            Lane.Set(lane.B, "X", laid);
            Steps(1);
            Assert.That((Lane.Get<int>(lane.A, "Mines"), Lane.Get<int>(lane.A, "OutCount")), Is.EqualTo((0, 1)), "stepped onto");
        }

        // Land: a blow of nothing is no blow and no event. A wound smaller than its six payments pays nothing until the last.
        [Test]
        public void APaymentOfNothingIsNoEvent()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            var lane = new Lane(Bare(rules, ArenaRules.Riftblade), Bare(rules, ArenaRules.Vanguard));
            lane.Wound(lane.B, lane.A, 1);
            for (int tick = 0; tick < DuelRules.BleedPayments * DuelRules.BleedEveryTicks; tick++)
            {
                Lane.Set(lane.A, "OutCount", 0);
                lane.Call("Bleed", lane.B, lane.A);
                lane.Tick("Land", lane.B, lane.A, tick);
            }
            DuelEvent[] paid = lane.Log.Events.Where(e => e.Kind == DuelEventKind.Bleed).ToArray();
            Assert.That(paid.Select(e => (e.Tick, e.Value)), Is.EqualTo(new[] { (DuelRules.BleedPayments * DuelRules.BleedEveryTicks - 1, 1) }));
        }

        // Act: under the Flurry every strike is primed and the stride's own is kept, through the Flurry's last tick; the next
        // strike after it spends it.
        [Test]
        public void TheFlurrysLastTickKeepsTheStridesStrike()
        {
            ArenaRules rules = ArenaRules.SixHeroes;
            var lane = new Lane(Bare(rules, ArenaRules.Riftblade), Bare(rules, ArenaRules.Vanguard));
            Lane.Set(lane.B, "X", Lane.Get<long>(lane.A, "X") + DuelCore.Precision);
            Lane.Set(lane.A, "Primed", true);
            Lane.Set(lane.A, "Cooldowns", new[] { 1000, 1000, 1000 });
            bool PrimedAfterAStrike(int flurry)
            {
                Lane.Set(lane.A, "FlurryTicks", flurry);
                Lane.Set(lane.A, "Strikes", 0);
                Lane.Set(lane.A, "Progress", (long)Lane.Get<int>(lane.A, "IntervalTicks") * 10_000);
                Lane.Set(lane.A, "OutCount", 0);
                lane.Tick("Act", lane.A, lane.B, 1);
                Assert.That(Lane.Get<int>(lane.A, "Strikes"), Is.EqualTo(1), "it struck");
                return Lane.Get<bool>(lane.A, "Primed");
            }
            Assert.That(PrimedAfterAStrike(1), Is.True, "the Flurry's last tick");
            Assert.That(PrimedAfterAStrike(0), Is.False, "spent");
        }

        // Use and Settle, Shield Rush: a rusher beyond its reach leaps to exactly its reach, on either side of the lane, once;
        // within its reach it stays where it stands. No fight of the older tests ever leapt (a mutant that leapt again every
        // tick passed them all).
        [TestCase(1, true)]
        [TestCase(-1, true)]
        [TestCase(1, false)]
        public void AShieldRushLeapsToItsReachOnce(int facing, bool beyond)
        {
            ArenaRules rules = ArenaRules.Current;
            var lane = new Lane(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Vanguard));
            long reach = Lane.Get<long>(lane.A, "Reach"), radius = (long)rules.Skill(ArenaRules.ShieldRush).Radius * DuelCore.Precision;
            long distance = beyond ? reach + radius : reach;
            Lane.Set(lane.A, "X", 0L);
            Lane.Set(lane.B, "X", facing * distance);
            int rush = Array.IndexOf(rules.Hero(ArenaRules.Vanguard).SkillIds.ToArray(), ArenaRules.ShieldRush);
            Assert.That(lane.Call("Use", lane.A, lane.B, rush, distance + (beyond ? 1 : radius + 1)), Is.False, "too far");
            Assert.That(lane.Call("Use", lane.A, lane.B, rush, distance), Is.True);
            lane.Settle(lane.A, 1);
            long landed = beyond ? facing * radius : 0;
            Assert.That(Lane.Get<long>(lane.A, "X"), Is.EqualTo(landed));
            Lane.Set(lane.A, "X", landed - facing * 7);
            lane.Settle(lane.A, 2);
            Assert.That(Lane.Get<long>(lane.A, "X"), Is.EqualTo(landed - facing * 7), "it walks on from there");
            Assert.That(lane.Log.Events.Where(e => e.Kind == DuelEventKind.Move).Select(e => (e.Tick, e.Side, e.Value, e.Aux)),
                Is.EqualTo(beyond ? new[] { (1, 0, (int)landed, 1) } : new (int, int, int, int)[0]));
        }

        // Lay: past the cap a new mine takes the oldest's place, and the others keep their order and their ages.
        [Test]
        public void ANinthMineTakesTheOldestsPlace()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            var lane = new Lane(Bare(rules, ArenaRules.Vanguard, ArenaRules.EmberMines), Bare(rules, ArenaRules.Vanguard));
            for (int i = 0; i <= DuelRules.MineCap; i++)
            {
                Lane.Set(lane.B, "X", (long)i);
                lane.Tick("Lay", lane.A, lane.B, i);
                Lane.Get<int[]>(lane.A, "MineAge")[Lane.Get<int>(lane.A, "Mines") - 1] = 100 + i;
                Lane.Get<bool[]>(lane.A, "MineLeft")[Lane.Get<int>(lane.A, "Mines") - 1] = i % 2 == 0;
            }
            Assert.That(Lane.Get<int>(lane.A, "Mines"), Is.EqualTo(DuelRules.MineCap));
            Assert.That(Lane.Get<long[]>(lane.A, "MineX"), Is.EqualTo(Enumerable.Range(1, DuelRules.MineCap).Select(i => (long)i)));
            Assert.That(Lane.Get<int[]>(lane.A, "MineAge"), Is.EqualTo(Enumerable.Range(1, DuelRules.MineCap).Select(i => 100 + i)));
            Assert.That(Lane.Get<bool[]>(lane.A, "MineLeft"), Is.EqualTo(Enumerable.Range(1, DuelRules.MineCap).Select(i => i % 2 == 0)));
        }

        // Act: a rhythm of one is every strike a crit (ArenaWeapon allows it; no table has one).
        [Test]
        public void ARhythmOfOneIsEveryStrike()
        {
            ArenaRules rules = ArenaRules.Current;
            ArenaWeapon sword = rules.Weapon(ArenaRules.Sword);
            rules = rules.WithWeapon(new ArenaWeapon(sword.Id, sword.Name, sword.Damage, sword.IntervalTicks, sword.Reach, false, sword.Pattern, 1, 200, 1000));
            var log = new DuelLog();
            DuelCore.Round(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Vanguard), 1, log);
            DuelEvent[] strikes = log.Events.Where(e => e.Kind == DuelEventKind.Strike).ToArray();
            Assert.That(strikes, Is.Not.Empty);
            Assert.That(strikes.All(e => e.Aux == 3), Is.True, "critical, by the rhythm");
        }

        // Use: how far off the foe may stand for each skill, to the micro-unit, by the side's policy.
        [Test]
        public void EverySkillIsUsedToItsReachAndNoFurther()
        {
            ArenaRules rules = ArenaRules.SixHeroes;
            foreach (ArenaHero hero in rules.Heroes)
            foreach (ArenaPolicy policy in new[] { ArenaPolicy.Careful, ArenaPolicy.Bold })
            {
                for (int i = 0; i < hero.SkillIds.Count; i++)
                {
                    ArenaSkill skill = rules.Skill(hero.SkillIds[i]);
                    bool Used(long distance, int stacks = DuelRules.BurnMaxStacks)
                    {
                        var lane = new Lane(Bare(rules, hero.Id, null, policy), Bare(rules, ArenaRules.Vanguard));
                        Lane.Set(lane.A, "Health", 1);
                        Lane.Set(lane.B, "BurnStacks", stacks);
                        return (bool)lane.Call("Use", lane.A, lane.B, i, distance);
                    }
                    ArenaFighter me = Bare(rules, hero.Id), foe = Bare(rules, ArenaRules.Vanguard);
                    long reach = (long)me.Reach * DuelCore.Precision, radius = (long)skill.Radius * DuelCore.Precision;
                    long atHand = ((long)foe.Reach + DuelRules.AtHand) * DuelCore.Precision, most;
                    switch (skill.Kind)
                    {
                        case ArenaSkillKind.Rush:
                            most = reach + radius;
                            break;
                        case ArenaSkillKind.Sigil:
                            most = policy == ArenaPolicy.Bold ? (long)DuelRules.SigilBoldReach * DuelCore.Precision
                                : reach + (long)DuelRules.SigilCarefulReach * DuelCore.Precision;
                            break;
                        case ArenaSkillKind.Guard:
                        case ArenaSkillKind.Ward:
                        case ArenaSkillKind.Riposte:
                        case ArenaSkillKind.ArmourGuard:
                        case ArenaSkillKind.Dash:
                            most = atHand;
                            break;
                        case ArenaSkillKind.Flurry:
                        case ArenaSkillKind.Overclock:
                            most = reach;
                            break;
                        default:
                            most = radius;
                            break;
                    }
                    Assert.That((Used(most), Used(most + 1)), Is.EqualTo((true, false)), $"{skill.Id}, {policy}");
                    if (skill.Kind == ArenaSkillKind.Dash)
                    {
                        long gap = reach + (long)DuelRules.DashGap * DuelCore.Precision;
                        Assert.That((Used(gap), Used(gap + 1)), Is.EqualTo((false, true)), "closing in");
                    }
                    if (skill.Kind == ArenaSkillKind.Vent)
                    {
                        int least = policy == ArenaPolicy.Bold ? 1 : DuelRules.VentStacks;
                        Assert.That((Used(most, least - 1), Used(most, least)), Is.EqualTo((false, true)), "the Vent's stacks");
                    }
                }
            }
        }

        // Use, the careful policy: "under 70 %" is under it, never at it; the bold policy asks for no wound.
        [Test]
        public void ACarefulGuardWaitsForHealthUnderItsShare()
        {
            ArenaRules rules = ArenaRules.SixHeroes;
            foreach (ArenaHero hero in rules.Heroes)
            {
                for (int i = 0; i < hero.SkillIds.Count; i++)
                {
                    ArenaSkillKind kind = rules.Skill(hero.SkillIds[i]).Kind;
                    if (kind != ArenaSkillKind.Guard && kind != ArenaSkillKind.Ward && kind != ArenaSkillKind.Riposte &&
                        kind != ArenaSkillKind.ArmourGuard && kind != ArenaSkillKind.Dash)
                        continue;
                    bool Used(ArenaPolicy policy, int less)
                    {
                        var lane = new Lane(Bare(rules, hero.Id, null, policy), Bare(rules, ArenaRules.Vanguard));
                        Lane.Set(lane.A, "MaxHealth", 100_000);
                        Lane.Set(lane.A, "Health", 100 * DuelRules.CarefulHealthPermille - less);
                        return (bool)lane.Call("Use", lane.A, lane.B, i, (long)DuelCore.Precision);
                    }
                    Assert.That((Used(ArenaPolicy.Careful, 0), Used(ArenaPolicy.Careful, 1), Used(ArenaPolicy.Bold, 0)),
                        Is.EqualTo((false, true, true)), $"{hero.Id}, {kind}");
                }
            }
        }

        // Use, Groundbreak: it cashes the bank, so the next strike has no flare until the bank fills again.
        [Test]
        public void GroundbreakLeavesNoFlareBehind()
        {
            ArenaRules rules = ArenaRules.SixHeroes;
            var lane = new Lane(Bare(rules, ArenaRules.Bastion), Bare(rules, ArenaRules.Vanguard));
            Lane.Set(lane.A, "Bank", DuelRules.RetortBankMilli);
            Lane.Set(lane.A, "BankReady", true);
            int slot = Array.IndexOf(rules.Hero(ArenaRules.Bastion).SkillIds.ToArray(), ArenaRules.Groundbreak);
            Assert.That(lane.Call("Use", lane.A, lane.B, slot, 0L), Is.True);
            Assert.That((Lane.Get<int>(lane.A, "Bank"), Lane.Get<bool>(lane.A, "BankReady")), Is.EqualTo((0, false)));
        }

        // Land: the ward takes a blow to its last point, and one point is a blow: it lights the ward's stacks on the striker.
        [Test]
        public void AWardTakesABlowOfOnePoint()
        {
            var lane = new Lane(Bare(ArenaRules.Current, ArenaRules.Vanguard), Bare(ArenaRules.Current, ArenaRules.Ilya));
            Lane.Set(lane.B, "Ward", 3);
            Lane.Set(lane.B, "WardStacks", 2);
            int health = Lane.Get<int>(lane.B, "Health");
            lane.Call("Queue", lane.A, ArenaEffect.Weapon, DuelEventKind.Strike, -1, 1, 0, false, 0, 0, true);
            lane.Tick("Land", lane.B, lane.A, 1);
            Assert.That((health - Lane.Get<int>(lane.B, "Health"), Lane.Get<int>(lane.B, "Ward"), Lane.Get<int>(lane.A, "PendingStacks")),
                Is.EqualTo((0, 2, 2)));
        }

        // Act and StepMines: a blow that is no crit leaves nothing in the crits' credit, also on a foe with no armour.
        [Test]
        public void APlainBlowIsNoCrit()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            var strike = new Lane(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Vanguard));
            Lane.Set(strike.B, "X", Lane.Get<long>(strike.A, "X"));
            Lane.Set(strike.A, "CritPermille", 0);
            Lane.Set(strike.A, "Cooldowns", new[] { 1000, 1000, 1000 });
            Lane.Set(strike.A, "Progress", (long)Lane.Get<int>(strike.A, "IntervalTicks") * 10_000);
            strike.Tick("Act", strike.A, strike.B, 1);
            strike.Tick("Land", strike.B, strike.A, 1);
            DuelTally tally = Lane.Get<DuelTally>(strike.A, "Tally");
            Assert.That((tally.Weapon, tally.Crit), Is.EqualTo(((long)Lane.Get<int>(strike.A, "Damage"), 0L)));

            var mine = new Lane(Bare(rules, ArenaRules.Vanguard, ArenaRules.EmberMines), Bare(rules, ArenaRules.Vanguard));
            mine.Tick("Lay", mine.A, mine.B, 0);
            for (int i = 0; i < DuelRules.MineArmTicks; i++)
            {
                Assert.That(Lane.Get<int>(mine.A, "OutCount"), Is.Zero, "not armed yet");
                mine.Call("StepMines", mine.A, mine.B);
            }
            mine.Tick("Land", mine.B, mine.A, 1);
            tally = Lane.Get<DuelTally>(mine.A, "Tally");
            Assert.That((tally.Dealt[(int)ArenaEffect.Mines], tally.Crit), Is.EqualTo(((long)Lane.Get<int>(mine.A, "Damage"), 0L)));
        }

        // Wound: a wound that joins a bleed keeps the bleed's clock however many payments are left, the last one too; in the
        // fights Nix always wounds again long before the last.
        [Test]
        public void AWoundKeepsTheClockAtEveryPayment()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            for (int left = 1; left <= DuelRules.BleedPayments; left++)
            {
                var lane = new Lane(Bare(rules, ArenaRules.Riftblade), Bare(rules, ArenaRules.Vanguard));
                Lane.Set(lane.B, "BleedPool", 1_000 * left);
                Lane.Set(lane.B, "BleedLeft", left);
                Lane.Set(lane.B, "BleedClock", 17);
                lane.Wound(lane.B, lane.A, 500);
                Assert.That((Lane.Get<int>(lane.B, "BleedPool"), Lane.Get<int>(lane.B, "BleedLeft"), Lane.Get<int>(lane.B, "BleedClock")),
                    Is.EqualTo((1_000 * left + 500, DuelRules.BleedPayments, 17)), $"{left} payments left");
            }
        }

        // Land: Phase Dash's guard and Mirror Riposte turn a blow through their last tick, and none after it: no damage, no
        // pin, no daze, no slow and no ember. A burn's or a bleed's tick is never turned.
        [TestCase("DashTurnTicks")]
        [TestCase("RiposteTicks")]
        public void ATurnHoldsThroughItsLastTick(string guard)
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            foreach (DuelEventKind kind in new[] { DuelEventKind.Strike, DuelEventKind.Burn, DuelEventKind.Bleed })
            for (int ticks = 0; ticks <= 1; ticks++)
            {
                var lane = new Lane(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Riftblade));
                Lane.Set(lane.B, guard, ticks);
                bool turned = ticks > 0 && kind == DuelEventKind.Strike;
                ArenaEffect source = kind == DuelEventKind.Burn ? ArenaEffect.EmberBurn : kind == DuelEventKind.Bleed ? ArenaEffect.Bleed : ArenaEffect.Weapon;
                lane.Call("Queue", lane.A, source, kind, -1, 1_000, 0, false, 0, 0, true);
                object blow = ((Array)lane.A.GetType().GetField("Out").GetValue(lane.A)).GetValue(0);
                Lane.Set(blow, "Pin", true);
                Lane.Set(blow, "Ember", true);
                Lane.Set(blow, "SlowTicks", 9);
                Lane.Set(blow, "SlowPermille", 300);
                int health = Lane.Get<int>(lane.B, "Health");
                lane.Tick("Land", lane.B, lane.A, 1);
                string what = $"{guard} {ticks}, {kind}";
                Assert.That(health - Lane.Get<int>(lane.B, "Health"), Is.EqualTo(turned ? 0 : 1_000), what);
                Assert.That((Lane.Get<bool>(lane.B, "PendingPin"), Lane.Get<int>(lane.B, "PendingStun"), Lane.Get<int>(lane.B, "PendingSlowTicks"),
                    Lane.Get<int>(lane.B, "PendingStacks")), Is.EqualTo(turned ? (false, 0, 0, 0) : (true, DuelRules.PinDazeTicks, 9, 1)), what);
                ArenaEffect by = guard == "DashTurnTicks" ? ArenaEffect.PhaseDash : ArenaEffect.MirrorRiposte;
                Assert.That(lane.Log.Events.Where(e => e.Kind == DuelEventKind.Turned).Select(e => e.Effect),
                    Is.EqualTo(turned ? new[] { by } : new ArenaEffect[0]), what);
            }
        }

        // Act: a side dazed for one more tick neither swings nor casts in it, and its skills' clocks run on.
        [Test]
        public void ADazeHoldsThroughItsLastTick()
        {
            ArenaRules rules = ArenaRules.Current;
            foreach (int ticks in new[] { 1, 0 })
            {
                var lane = new Lane(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Vanguard));
                Lane.Set(lane.B, "X", Lane.Get<long>(lane.A, "X"));
                Lane.Set(lane.A, "Progress", (long)Lane.Get<int>(lane.A, "IntervalTicks") * 10_000);
                Lane.Set(lane.A, "Cooldowns", new[] { 5, 1, 9 });
                Lane.Set(lane.A, "StunTicks", ticks);
                lane.Tick("Act", lane.A, lane.B, 1);
                Assert.That(Lane.Get<int>(lane.A, "OutCount"), Is.EqualTo(1 - ticks));
                Assert.That(Lane.Get<int[]>(lane.A, "Cooldowns"), Is.EqualTo(new[] { 4, 0, 8 }));
            }
        }

        // Settle and Expire: a daze of one tick is a daze; a slow that joins another in its last tick keeps the stronger share,
        // one that comes after it brings its own; a ward stands through its last tick and is gone after it.
        [Test]
        public void ADazeASlowAndAWardLastToTheirLastTick()
        {
            ArenaFighter f = Bare(ArenaRules.Current, ArenaRules.Ilya);
            var lane = new Lane(f, f);
            Lane.Set(lane.A, "PendingStun", 1);
            lane.Settle(lane.A, 1);
            Assert.That((Lane.Get<int>(lane.A, "StunTicks"), lane.Log.Events.Count(e => e.Kind == DuelEventKind.Daze)), Is.EqualTo((1, 1)));

            Lane.Set(lane.A, "SlowTicks", 1);
            Lane.Set(lane.A, "SlowPermille", 400);
            Lane.Set(lane.A, "PendingSlowTicks", 2);
            Lane.Set(lane.A, "PendingSlowPermille", 100);
            lane.Settle(lane.A, 2);
            Assert.That((Lane.Get<int>(lane.A, "SlowTicks"), Lane.Get<int>(lane.A, "SlowPermille")), Is.EqualTo((2, 400)));
            lane.Call("Expire", lane.A);
            Assert.That((Lane.Get<int>(lane.A, "SlowTicks"), Lane.Get<int>(lane.A, "SlowPermille")), Is.EqualTo((1, 400)));
            lane.Call("Expire", lane.A);
            Assert.That((Lane.Get<int>(lane.A, "SlowTicks"), Lane.Get<int>(lane.A, "SlowPermille")), Is.EqualTo((0, 0)));
            Lane.Set(lane.A, "PendingSlowTicks", 2);
            Lane.Set(lane.A, "PendingSlowPermille", 100);
            lane.Settle(lane.A, 3);
            Assert.That(Lane.Get<int>(lane.A, "SlowPermille"), Is.EqualTo(100));

            Lane.Set(lane.A, "Ward", 5);
            Lane.Set(lane.A, "WardTicks", 2);
            lane.Call("Expire", lane.A);
            Assert.That(Lane.Get<int>(lane.A, "Ward"), Is.EqualTo(5));
            lane.Call("Expire", lane.A);
            Assert.That(Lane.Get<int>(lane.A, "Ward"), Is.Zero);
        }

        // Land: a plate of one point keeps its share of a blow (no table's plate is so thin).
        [Test]
        public void APlateOfOnePointKeepsItsShare()
        {
            ArenaRules rules = ArenaRules.SixHeroes;
            ArenaHero orr = rules.Hero(ArenaRules.Bastion);
            rules = rules.WithHero(new ArenaHero(orr.Id, orr.Name, orr.Health, orr.SpeedPerTick, false, 1000, 1000, orr.SkillIds.ToArray(),
                orr.WeaponIds.ToArray(), 0, 1, orr.Passive));
            var lane = new Lane(Bare(rules, ArenaRules.Vanguard), Bare(rules, ArenaRules.Bastion));
            int health = Lane.Get<int>(lane.B, "Health"), kept = 10_000 * ArenaHero.PlateReduction(1) / 10_000;
            lane.Call("Queue", lane.A, ArenaEffect.Weapon, DuelEventKind.Strike, -1, 10_000, 0, false, 0, 0, true);
            lane.Tick("Land", lane.B, lane.A, 1);
            Assert.That(kept, Is.EqualTo(99));
            Assert.That((health - Lane.Get<int>(lane.B, "Health"), Lane.Get<int>(lane.B, "Bank")), Is.EqualTo((10_000 - kept, kept)));
        }

        // StepMines: an armed mine bursts with the foe at its trigger's edge and not past it, and lies MineLifeTicks and no more.
        [Test]
        public void AMineBurstsAtItsEdgeAndLiesItsTime()
        {
            ArenaRules rules = ArenaRules.SharedWeapons;
            Lane Laid(long off)
            {
                var lane = new Lane(Bare(rules, ArenaRules.Vanguard, ArenaRules.EmberMines), Bare(rules, ArenaRules.Vanguard));
                lane.Tick("Lay", lane.A, lane.B, 0);
                Lane.Set(lane.B, "X", Lane.Get<long>(lane.B, "X") - (long)DuelRules.MineTriggerMilli * DuelCore.Precision - off);
                return lane;
            }
            Lane at = Laid(0), past = Laid(1);
            for (int i = 1; i <= DuelRules.MineLifeTicks; i++)
            {
                at.Call("StepMines", at.A, at.B);
                past.Call("StepMines", past.A, past.B);
                Assert.That(Lane.Get<int>(at.A, "OutCount"), Is.EqualTo(i < DuelRules.MineArmTicks ? 0 : 1), $"tick {i}");
                Assert.That(Lane.Get<int>(past.A, "Mines"), Is.EqualTo(i < DuelRules.MineLifeTicks ? 1 : 0), $"tick {i}");
            }
            Assert.That(Lane.Get<int>(past.A, "OutCount"), Is.Zero);
        }

        // Control: a daze and a slow of one tick wait for Settle as longer ones do.
        [Test]
        public void AOneTickDazeAndSlowAreKept()
        {
            ArenaFighter f = Bare(ArenaRules.Current, ArenaRules.Vanguard);
            var lane = new Lane(f, f);
            lane.Call("Queue", lane.A, ArenaEffect.ShieldRush, DuelEventKind.Hit, -1, 1_000, 0, false, 0, 0, true);
            lane.Call("Dazes", lane.A, 1, ArenaEffect.ShieldRush);
            lane.Call("Slows", lane.A, 1, 250);
            lane.Tick("Land", lane.B, lane.A, 1);
            Assert.That((Lane.Get<int>(lane.B, "PendingStun"), Lane.Get<int>(lane.B, "PendingSlowTicks"), Lane.Get<int>(lane.B, "PendingSlowPermille")),
                Is.EqualTo((1, 1, 250)));
        }
    }
}
