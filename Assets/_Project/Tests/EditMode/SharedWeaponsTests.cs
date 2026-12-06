using System;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/70's three new shared weapons (2026-12-07): the Gravity Anvil, Ember Mines and the Searing Lance - their pure rules
    // (GravityAnvilRule, EmberMineRule and EmberMineField, SearingLanceRule), the two behaviours appended for them
    // (WeaponBehavior.Pierce and Mines; WeaponRuntime.TryLay and Blast), the pool they refill (FoundryLevers.SharedWeapons:
    // in with all three of docs/69's new heroes on the roster, never at the default levers) and each played in the foundry
    // simulation through the existing weapon machinery.
    public sealed class SharedWeaponsTests
    {
        private static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };
        private static readonly string[] NewWeaponIds = { GravityAnvilRule.WeaponId, EmberMineRule.WeaponId, SearingLanceRule.WeaponId };

        private static DescentSimulation.FoundryLevers SixOnTheRoster(int floors = 1)
        {
            DescentSimulation.FoundryLevers six = FoundryBatch.Shipped().Copy("six on the roster");
            six.RiftbladeOnRoster = true;
            six.NewHeroesOnRoster = NewHeroIds;
            six.Floors = floors;
            return six;
        }

        [Test]
        public void TheThreeAreDocs70sNumbersThroughTheirRules()
        {
            DescentSimulation.HeroWeapon anvil = DescentSimulation.GravityAnvil();
            Assert.That((anvil.Id, anvil.Damage, anvil.Interval, anvil.Range), Is.EqualTo((GravityAnvilRule.WeaponId, 48f, 1.8f, 3.5f)));
            Assert.That((anvil.Pattern.Behavior, anvil.Pattern.SplashRadius, anvil.Pattern.SplashFraction),
                Is.EqualTo((WeaponBehavior.Area, 2.75f, 1f)));
            Assert.That(GravityAnvilRule.DazeSeconds, Is.EqualTo(.8f));

            DescentSimulation.HeroWeapon mines = DescentSimulation.EmberMines();
            Assert.That((mines.Id, mines.Damage, mines.Interval, mines.Range), Is.EqualTo((EmberMineRule.WeaponId, 34f, 1f, 5f)));
            Assert.That((mines.Pattern.Behavior, mines.Pattern.SplashRadius, mines.Pattern.SplashFraction),
                Is.EqualTo((WeaponBehavior.Mines, 2.2f, 1f)));
            Assert.That((EmberMineRule.TriggerRadius, EmberMineRule.ArmSeconds, EmberMineRule.LifeSeconds, EmberMineRule.Cap,
                EmberMineRule.RingRadius), Is.EqualTo((.8f, .3f, 8f, 8, 1.6f)));

            DescentSimulation.HeroWeapon lance = DescentSimulation.SearingLance();
            Assert.That((lance.Id, lance.Damage, lance.Interval, lance.Range), Is.EqualTo((SearingLanceRule.WeaponId, 40f, 1.6f, 4f)));
            Assert.That((lance.Pattern.Behavior, lance.Pattern.SplashRadius, lance.Pattern.SplashFraction),
                Is.EqualTo((WeaponBehavior.Pierce, .6f, .5f)));

            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.SharedWeapons())
            {
                Assert.That(weapon.Lines.Length, Is.EqualTo(3), weapon.Id);
                Assert.That(weapon.Lines.All(l => l.Id.StartsWith("line_" + weapon.Id.Substring("weapon_".Length), StringComparison.Ordinal)),
                    weapon.Id + ": its lines are its own");
                Assert.That(weapon.Lines.Where(l => l.Stat == UpgradeStat.Damage).All(l => l.ModifierFor(UpgradeRarity.Common).Operation == ModifierOperation.Flat),
                    weapon.Id + ": a Damage line is Flat (docs/42)");
                Assert.That((weapon.Evolution, weapon.EvolvesWithTome, weapon.CategoryDamage), Is.EqualTo(((UpgradeOption)null, (string)null, 0f)),
                    weapon.Id + ": no evolution yet, one base");
            }
            Assert.That(DescentSimulation.SharedWeapons().Select(w => w.Id), Is.EqualTo(NewWeaponIds));
        }

        [Test]
        public void PierceAndMinesAreAppendedAndReadAsDesigned()
        {
            Assert.That(((int)WeaponBehavior.Aura, (int)WeaponBehavior.Pierce, (int)WeaponBehavior.Mines), Is.EqualTo((3, 4, 5)),
                "Appended, never renumbered: a WeaponDefinition serializes its behaviour by number.");
            foreach (WeaponBehavior behavior in new[] { WeaponBehavior.Area, WeaponBehavior.Aura, WeaponBehavior.Mines })
                Assert.That(new AttackPattern(behavior, 2f, 1f).HoldsACrowd, Is.True, behavior + " holds a crowd");
            Assert.That(new AttackPattern(WeaponBehavior.Pierce, .6f, .5f).HoldsACrowd, Is.False, "a line is no crowd weapon");
            Assert.That(new AttackPattern(WeaponBehavior.Cleave, 2f, .6f).HoldsACrowd, Is.False);
            Assert.That(new AttackPattern(WeaponBehavior.DirectHit).HoldsACrowd, Is.False);
            Assert.That((new AttackPattern(WeaponBehavior.Pierce, .6f, .5f).StrikesAlongLine, new AttackPattern(WeaponBehavior.Area, 2f, 1f).StrikesAlongLine),
                Is.EqualTo((true, false)));
            Assert.That((new AttackPattern(WeaponBehavior.Mines, 2f, 1f).LaysMines, new AttackPattern(WeaponBehavior.Aura, 2f, 1f).LaysMines),
                Is.EqualTo((true, false)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AttackPattern(WeaponBehavior.Pierce, 0f, .5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AttackPattern(WeaponBehavior.Mines, 2f, 0f));
        }

        [Test]
        public void TheAnvilPinsWhatItStrikesAnEliteHalfAndNeverTheGateBoss()
        {
            Assert.That(GravityAnvilRule.DazeOf(GravityAnvilRule.WeaponId), Is.EqualTo(GravityAnvilRule.DazeSeconds));
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.AllHeroWeapons().Where(w => w.Id != GravityAnvilRule.WeaponId))
                Assert.That(GravityAnvilRule.DazeOf(weapon.Id), Is.Zero, weapon.Id);
            Assert.That(GravityAnvilRule.DazeOn(.6f, false, false), Is.EqualTo(.6f));
            Assert.That(GravityAnvilRule.DazeOn(.6f, false, true), Is.EqualTo(.6f * GravityAnvilRule.EliteDazeShare));
            Assert.That(GravityAnvilRule.DazeOn(.6f, true, false), Is.Zero);
            Assert.That(GravityAnvilRule.DazeOn(.6f, true, true), Is.Zero);
        }

        [Test]
        public void TheMinesRingTurnsRoundTheHero()
        {
            for (int laid = 0; laid < 16; laid++)
            {
                EmberMineRule.Spot(laid, 3f, -2f, EmberMineRule.RingRadius, out float x, out float y);
                float d = (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(x, y, 3f, -2f));
                Assert.That(d, Is.EqualTo(EmberMineRule.RingRadius).Within(1e-5f), $"mine {laid} on the ring");
                EmberMineRule.Spot(laid + 8, 3f, -2f, EmberMineRule.RingRadius, out float again, out float againY);
                Assert.That((again, againY), Is.EqualTo((x, y)), "eight turns, then the ring again");
            }
            // Four mines in a row stand on four sides of the hero: no two within the ring's radius of each other.
            var spots = Enumerable.Range(0, 4).Select(k =>
            {
                EmberMineRule.Spot(k, 0f, 0f, 1f, out float x, out float y);
                return (x, y);
            }).ToArray();
            for (int a = 0; a < spots.Length; a++)
                for (int b = a + 1; b < spots.Length; b++)
                    Assert.That(ArenaFloor.FloorDistanceSquared(spots[a].x, spots[a].y, spots[b].x, spots[b].y), Is.GreaterThan(.5f), $"{a} and {b}");
            Assert.Throws<ArgumentOutOfRangeException>(() => EmberMineRule.Spot(-1, 0f, 0f, 1f, out _, out _));
            Assert.That(EmberMineRule.Triggers(.48f, .7f), Is.True);
            Assert.That(EmberMineRule.Triggers(.5f, .7f), Is.False);
            Assert.That(EmberMineRule.InBlast(4f, 2f), Is.True);
            Assert.That(EmberMineRule.InBlast(4.01f, 2f), Is.False);
        }

        [Test]
        public void AFieldArmsAgesHoldsWithTheFightAndKeepsItsCap()
        {
            var field = new EmberMineField(3, .5f, 2f);
            field.Lay(1f, 1f);
            Assert.That((field.Count, field.Laid, field.IsArmed(0)), Is.EqualTo((1, 1, false)));
            field.Step(.25f);
            field.Step(.25f);
            Assert.That(field.IsArmed(0), Is.True, "armed at its arm seconds");
            field.Step(1f, held: true);
            Assert.That(field.Age(0), Is.EqualTo(.5f), "the reveal holds its clock");
            field.Lay(2f, 2f);
            field.Lay(3f, 3f);
            field.Lay(4f, 4f);
            Assert.That((field.Count, field.Laid, field.Replaced), Is.EqualTo((3, 4, 1)), "at the cap the oldest makes room");
            Assert.That((field.X(0), field.X(2)), Is.EqualTo((2f, 4f)), "oldest first");
            field.RemoveAt(1);
            Assert.That((field.Count, field.X(0), field.X(1)), Is.EqualTo((2, 2f, 4f)), "a burst mine leaves the order of the rest");
            field.Step(2f);
            Assert.That((field.Count, field.Expired), Is.EqualTo((0, 2)), "a mine lies its life and is gone");
            field.Lay(5f, 5f);
            field.Clear();
            Assert.That(field.Count, Is.Zero, "the floor's end clears the field");
            Assert.Throws<ArgumentOutOfRangeException>(() => field.X(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EmberMineField(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EmberMineField(2, 1f, 1f));
        }

        [Test]
        public void TryLaySpendsTheCadenceAndBlastLandsTheBurstThroughTheShares()
        {
            WeaponRuntime mines = DescentSimulation.EmberMines().CreateRuntime();
            Assert.That(mines.TryLay(), Is.True);
            Assert.That((mines.AttacksMade, mines.MinesLaid, mines.IsReady), Is.EqualTo((1, 1, false)));
            Assert.That(mines.TryLay(), Is.False, "the cadence runs");
            mines.Tick(EmberMineRule.Interval);
            Assert.That(mines.TryLay(), Is.True);

            var hero = new HealthState(100f);
            var near = new HealthState(100f);
            var boss = new HealthState(1000f);
            var dead = new HealthState(1f);
            dead.ApplyDamage(new DamageContext(5f, hero));
            mines.GateBossShare = .5f;
            int reached = mines.Blast(new IDamageable[] { near, boss, dead, null }, hero, null, boss, null);
            Assert.That(reached, Is.EqualTo(2), "the living caught");
            Assert.That(near.Current, Is.EqualTo(100f - EmberMineRule.Damage));
            Assert.That(boss.Current, Is.EqualTo(1000f - EmberMineRule.Damage * .5f), "a burst lands through the gate boss's share");
            Assert.That(mines.MinesBurst, Is.EqualTo(1));
            Assert.That(mines.AttacksMade, Is.EqualTo(2), "a burst is no attack: the lay was");
        }

        [Test]
        public void TheLancesLineRunsFromTheHeroThroughItsTargetToItsReach()
        {
            SearingLanceRule.LineEnd(0f, 0f, 1f, 0f, 4f, out float x, out float y);
            Assert.That((x, y), Is.EqualTo((4f, 0f)));
            SearingLanceRule.LineEnd(1f, 1f, 1f, 1f, 4f, out x, out y);
            Assert.That((x, y), Is.EqualTo((1f, 1f)), "a target on the hero: the line is the target");
            Assert.That(SearingLanceRule.OnLine(3.5f, .5f, 0f, 0f, 4f, 0f, .6f), Is.True, "behind the target, inside the width");
            Assert.That(SearingLanceRule.OnLine(3.5f, .7f, 0f, 0f, 4f, 0f, .6f), Is.False, "outside it");
            Assert.That(SearingLanceRule.OnLine(4.7f, 0f, 0f, 0f, 4f, 0f, .6f), Is.False, "past the reach");

            // The strike: the target the full thrust, the line's others the fraction; an elite the lance's share.
            WeaponRuntime lance = DescentSimulation.SearingLance().CreateRuntime();
            var hero = new HealthState(100f);
            var target = new HealthState(200f);
            var behind = new HealthState(200f);
            var elite = new HealthState(400f);
            lance.EliteShare = EliteRule.EliteShareOf(SearingLanceRule.WeaponId);
            Assert.That(lance.TryAttack(target, hero, new IDamageable[] { target, behind, elite }, elites: new IDamageable[] { elite }), Is.True);
            Assert.That(target.Current, Is.EqualTo(200f - SearingLanceRule.Damage));
            Assert.That(behind.Current, Is.EqualTo(200f - SearingLanceRule.Damage * SearingLanceRule.PierceFraction));
            Assert.That(elite.Current, Is.EqualTo(400f - SearingLanceRule.Damage * SearingLanceRule.PierceFraction * SearingLanceRule.EliteShare));
            Assert.That(EliteRule.EliteShareOf(SearingLanceRule.WeaponId), Is.EqualTo(1.5f));
            Assert.That(EliteRule.EliteShareOf(EliteRule.DaggersId), Is.EqualTo(EliteRule.DaggersShare), "the Daggers' share as it was");
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.AllHeroWeapons()
                         .Where(w => w.Id != SearingLanceRule.WeaponId && w.Id != EliteRule.DaggersId))
                Assert.That(EliteRule.EliteShareOf(weapon.Id), Is.EqualTo(1f), weapon.Id);
        }

        // The pool: the default levers and every roster short of the three new heroes read nothing new; with all three on
        // the roster the three refill it; Always puts them in any roster's pool and Never keeps docs/69's empty one.
        [Test]
        public void TheThreeRefillThePoolWithTheNewHeroesAndNowhereByDefault()
        {
            DescentSimulation.FoundryLevers shipped = FoundryBatch.Shipped();
            Assert.That(DescentSimulation.SharedWeaponsIn(shipped), Is.False);
            Assert.That(DescentSimulation.SharedPoolFor(shipped), Is.Null, "the shipped path hands the roster nothing new");
            Assert.That(DescentSimulation.CatalogueFor(DescentSimulation.SwordId, shipped).Select(w => w.Id),
                Is.EqualTo(new[] { DescentSimulation.SwordId, DescentSimulation.DaggersId, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }));

            DescentSimulation.FoundryLevers today = shipped.Copy("today + the Bastion");
            today.RiftbladeOnRoster = true;
            today.NewHeroesOnRoster = new[] { BastionRule.HeroId };
            Assert.That(DescentSimulation.SharedWeaponsIn(today), Is.False, "one new hero leaves the pool two weapons: docs/69's read");

            DescentSimulation.FoundryLevers six = SixOnTheRoster();
            Assert.That(DescentSimulation.SharedWeaponsIn(six), Is.True);
            foreach (DescentSimulation.FoundryHero hero in DescentSimulation.RosterHeroes(true, six.NewHeroesOnRoster))
                Assert.That(DescentSimulation.CatalogueFor(hero.Weapon.Id, six).Select(w => w.Id),
                    Is.EqualTo(new[] { hero.Weapon.Id }.Concat(NewWeaponIds)), hero.Name + ": its own, then the three");

            six.SharedWeapons = DescentSimulation.SharedPool.Never;
            Assert.That(DescentSimulation.CatalogueFor(DescentSimulation.SwordId, six).Select(w => w.Id), Is.EqualTo(new[] { DescentSimulation.SwordId }));

            DescentSimulation.FoundryLevers always = shipped.Copy("always");
            always.SharedWeapons = DescentSimulation.SharedPool.Always;
            Assert.That(DescentSimulation.CatalogueFor(DescentSimulation.StaffId, always).Select(w => w.Id),
                Is.EqualTo(new[] { DescentSimulation.StaffId, DescentSimulation.DaggersId, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId,
                    WeaponRoster.CinderSawId }.Concat(NewWeaponIds)));
        }

        // The game's runs never reach the new weapons' paths at the default levers (the default batch is held to the byte by
        // hand, docs/70 section 7).
        [Test]
        public void TheGamesRunsReachNoneOfTheNewPaths()
        {
            DescentSimulation.FoundryLevers two = FoundryBatch.Shipped().Copy("two floors");
            two.Floors = 2;
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(hero, 11, two); floor != null; floor = floor.NextFloor)
                {
                    Assert.That((floor.AnvilDazed, floor.MinesLaid, floor.MinesBurst, floor.MineCaught, floor.LancePierced),
                        Is.EqualTo((0, 0, 0, 0, 0)), $"{hero.Name} floor {floor.Floor}");
                    Assert.That(floor.WeaponWork.Select(w => w.Id).Intersect(NewWeaponIds), Is.Empty);
                }
        }

        // Each plays in the foundry through the existing weapon machinery, as a hero's first weapon on all six's roster: the
        // Anvil strikes and pins, the Mines lay, burst and reach enemies, the Lance runs through its line - each its own
        // weapon's work.
        [Test]
        public void EachNewWeaponPlaysInTheFoundryAsItsWeaponsWork()
        {
            DescentSimulation.FoundryLevers six = SixOnTheRoster();
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.SharedWeapons())
            {
                DescentSimulation.FoundryHero hero = DescentSimulation.Vanguard();
                hero.Weapon = weapon;
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, 11, six);
                string where = weapon.Id;
                DescentSimulation.FoundryWeaponWork work = run.WeaponWork.First(w => w.Id == weapon.Id);
                Assert.That(work.DealtHorde + work.DealtNode + work.DealtWarden, Is.GreaterThan(0f), where + ": it deals damage");
                Assert.That(work.Strikes, Is.GreaterThan(0), where);
                bool Holds(string id) => run.WeaponWork.Any(w => w.Id == id);
                if (weapon.Id == GravityAnvilRule.WeaponId)
                    Assert.That((run.AnvilDazed > 0, run.AnvilDazeSeconds > 0f), Is.EqualTo((true, true)), where + ": it pins");
                else if (!Holds(GravityAnvilRule.WeaponId))
                    Assert.That(run.AnvilDazed, Is.Zero, where + ": no pin without the Anvil");
                if (weapon.Id == EmberMineRule.WeaponId)
                {
                    Assert.That((run.MinesLaid > 0, run.MinesBurst > 0, run.MineCaught >= run.MinesBurst), Is.EqualTo((true, true, true)), where);
                    Assert.That(run.MinesLaid, Is.GreaterThanOrEqualTo(run.MinesBurst + run.MinesExpired), where + ": a mine bursts or runs out once");
                    Assert.That(work.Strikes, Is.EqualTo(run.MinesBurst), where + ": a burst is the weapon's strike");
                }
                else if (!Holds(EmberMineRule.WeaponId))
                    Assert.That(run.MinesLaid, Is.Zero, where + ": no mine without the Mines");
                if (weapon.Id == SearingLanceRule.WeaponId)
                    Assert.That(run.LancePierced, Is.GreaterThan(0), where + ": the line reaches past its target");
                else if (!Holds(SearingLanceRule.WeaponId))
                    Assert.That(run.LancePierced, Is.Zero, where + ": no line without the Lance");
            }
        }

        // With all six on the roster the crowd-weapon guarantee hands a hero whose own weapon holds no crowd - the Vanguard,
        // the Riftblade, the Beaconkeeper - the Anvil or the Mines as its first new weapon, never the Lance.
        [Test]
        public void TheGuaranteeHandsTheSingleTargetHeroesACrowdWeaponFirst()
        {
            DescentSimulation.FoundryLevers six = SixOnTheRoster();
            int seen = 0;
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.Riftblade(), DescentSimulation.Beaconkeeper() })
                foreach (int seed in new[] { 1, 2, 3 })
                {
                    DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, six);
                    if (run.WeaponWork.Count < 2)
                        continue;
                    seen++;
                    string second = run.WeaponWork[1].Id;
                    Assert.That(second == GravityAnvilRule.WeaponId || second == EmberMineRule.WeaponId, Is.True,
                        $"{hero.Name} seed {seed}: {second}");
                }
            Assert.That(seen, Is.GreaterThan(6), "the heroes took a second weapon");
        }
    }
}
