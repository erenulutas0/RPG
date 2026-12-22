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
    }
}
