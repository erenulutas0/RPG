using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/74 section 11 (task 37): docs/70's shared weapons in the lane - the six-hero table's next version, version 4.
    public sealed class ArenaSharedWeaponsTests
    {
        // ArenaRules.SharedWeapons's hash and the XOR of the pinned batch's fingerprints under it (research's table: write
        // the new values here when it moves).
        private const ulong PinnedHash = 0xFE6AA0364D797A53UL;
        private const ulong PinnedFingerprint = 0x83488B09FD2F6F9CUL;

        private static ArenaRules Shared => ArenaRules.SharedWeapons;

        private static ArenaFighter Fighter(ArenaHero hero, string weapon, ArenaPolicy policy)
        {
            List<ArenaStat> lines = Shared.RankedPool(hero).Take(Shared.RankedLines).ToList();
            return ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id, weapon, hero.SkillIds, policy, lines, Shared.Version), Shared);
        }

        private static readonly string[] SharedIds = { ArenaRules.GravityAnvil, ArenaRules.EmberMines, ArenaRules.SearingLance };

        // Every hero with each shared weapon against every hero with its own, a few seeds.
        private static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> SharedAgainstOwn(int seeds)
        {
            int n = 0;
            foreach (ArenaHero x in Shared.Heroes)
            foreach (string weapon in SharedIds)
            foreach (ArenaHero y in Shared.Heroes)
            {
                for (int s = 0; s < seeds; s++)
                    yield return (Fighter(x, weapon, (ArenaPolicy)(s % 2)), Fighter(y, y.StartingWeaponId, (ArenaPolicy)((s / 2) % 2)), 3700 + n++);
            }
        }

        internal static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> PinnedBatch()
        {
            for (int i = 0; i < 60; i++)
            {
                yield return (ArenaResolver.Resolve(ArenaRivals.Ranked(37, i, Shared), Shared),
                    ArenaResolver.Resolve(ArenaRivals.Ranked(37, 60 + i, Shared), Shared), 3700 + i);
            }
        }

        [Test]
        public void TheOlderTablesAreUntouchedAndTheNewOneIsItsOwn()
        {
            Assert.That(ArenaRules.Current.Version, Is.EqualTo(2));
            Assert.That(ArenaRules.SixHeroes.Version, Is.EqualTo(ArenaRules.SixHeroesVersion));
            Assert.That(Shared.Version, Is.EqualTo(ArenaRules.SharedWeaponsVersion));
            Assert.That(Shared.Hash, Is.Not.EqualTo(ArenaRules.SixHeroes.Hash));
            Assert.That(ArenaRules.SixHeroes.Weapons.Select(w => w.Id), Has.None.AnyOf(SharedIds));
            foreach (ArenaHero h in Shared.Heroes)
            {
                ArenaHero six = ArenaRules.SixHeroes.Hero(h.Id);
                Assert.That(h.WeaponIds, Is.EqualTo(six.WeaponIds.Concat(SharedIds)), h.Id + " carries its own and the three");
                Assert.That((h.Health, h.Passive, h.ReachBonus, h.PlatePoints), Is.EqualTo((six.Health, six.Passive, six.ReachBonus, six.PlatePoints)));
                // The shipped heroes keep their coefficients; the new heroes' are task 41's calibration (docs/74 section 11).
                if (ArenaRules.Current.Hero(h.Id) != null)
                    Assert.That((h.DamagePermille, h.HealthPermille), Is.EqualTo((six.DamagePermille, six.HealthPermille)));
            }
            Assert.That(Shared.Weapons.Where(w => w.Shared).Select(w => w.Id), Is.EqualTo(SharedIds));
            Assert.That(ArenaRules.SixHeroes.Weapons.Concat(ArenaRules.Current.Weapons).Any(w => w.Shared), Is.False);
        }

        [Test]
        public void TheNewTableIsPinned()
        {
            ulong fingerprint = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in PinnedBatch())
                fingerprint ^= DuelCore.BestOfThree(a, b, seed).Fingerprint;
            Assert.That(Shared.Hash, Is.EqualTo(PinnedHash), $"0x{Shared.Hash:X16}: the shared weapons' table moved");
            Assert.That(fingerprint, Is.EqualTo(PinnedFingerprint), $"0x{fingerprint:X16}: a shared-weapon duel moved");
        }

        // The Anvil pins, the Mines lay and burst, the Lance strikes: each shows in the log and the credits.
        [Test]
        public void EachWeaponShowsInTheLog()
        {
            var dazes = 0;
            var laid = 0;
            long bursts = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                dazes += log.Events.Count(e => e.Kind == DuelEventKind.Daze && e.Effect == ArenaEffect.Pin && e.Side == 1);
                laid += log.Events.Count(e => e.Kind == DuelEventKind.MineLaid && e.Side == 0);
                bursts += match.CreditsA[(int)ArenaEffect.Mines];
            }
            Assert.That(dazes, Is.GreaterThan(0), "the Anvil's blows pin");
            Assert.That(laid, Is.GreaterThan(0), "the Mines lay");
            Assert.That(bursts, Is.GreaterThan(0), "and burst on the foe");
        }

        // docs/73 task 41 (a): a new hero's passive and its reach bonus ride on the hero's own weapon alone, as in the game
        // (RiftbladeReachRule, MomentumRule, BleedRule, BastionKit, VoltwrightKit, BeaconkeeperKit): with a shared weapon Nix
        // primes nothing and opens no wound (only Mirror Riposte's, right after a blow it turned), Quicksilver Flurry primes
        // nothing (Nix crits no more often than the Vanguard with the same weapon and lines), Orr's Saw does not flare, Tess's
        // shells do not arc and Sable's shots do not kindle. With their own weapons each does.
        [Test]
        public void APassiveAndTheReachBonusRideOnTheHerosOwnWeaponAlone()
        {
            var withShared = new Dictionary<ArenaPassive, int>();
            var withOwn = new Dictionary<ArenaPassive, int>();
            var strikes = new Dictionary<string, (int all, int crits)>();
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                foreach (bool own in new[] { false, true })
                {
                    ArenaFighter x = own ? Fighter(a.Hero, a.Hero.StartingWeaponId, a.Policy) : a;
                    if (x.Hero.Passive == ArenaPassive.None && x.Hero.Id != ArenaRules.Vanguard)
                        continue;
                    var log = new DuelLog();
                    DuelCore.BestOfThree(x, b, seed, log);
                    IReadOnlyList<DuelEvent> events = log.Events;
                    int passive = 0;
                    for (int i = 0; i < events.Count; i++)
                    {
                        DuelEvent e = events[i];
                        if (e.Side != 0)
                            continue;
                        bool riposte = i > 0 && events[i - 1].Kind == DuelEventKind.Turned && events[i - 1].Side == 0;
                        if (e.Kind == DuelEventKind.Primed || (e.Kind == DuelEventKind.Wound && !riposte) || e.Kind == DuelEventKind.Kindle ||
                            (e.Kind == DuelEventKind.Hit && (e.Effect == ArenaEffect.Retort || e.Effect == ArenaEffect.Conductive || e.Effect == ArenaEffect.Kindle)))
                            passive++;
                        if (!own && e.Kind == DuelEventKind.Strike)
                        {
                            string key = x.Hero.Id + "/" + x.Weapon.Id;
                            strikes.TryGetValue(key, out (int all, int crits) t);
                            strikes[key] = (t.all + 1, t.crits + ((e.Aux & 1) != 0 ? 1 : 0));
                        }
                    }
                    Dictionary<ArenaPassive, int> tally = own ? withOwn : withShared;
                    tally.TryGetValue(x.Hero.Passive, out int sum);
                    tally[x.Hero.Passive] = sum + passive;
                }
            }
            foreach (ArenaPassive p in new[] { ArenaPassive.Stride, ArenaPassive.Retort, ArenaPassive.Conductive, ArenaPassive.Kindle })
            {
                Assert.That(withOwn[p], Is.GreaterThan(0), p + " shows with the hero's own weapon");
                Assert.That(withShared[p], Is.EqualTo(0), p + " makes no event with a shared weapon");
            }
            foreach (string weapon in new[] { ArenaRules.GravityAnvil, ArenaRules.SearingLance })
            {
                (int all, int crits) n = strikes[ArenaRules.Riftblade + "/" + weapon], v = strikes[ArenaRules.Vanguard + "/" + weapon];
                double nixShare = n.crits / (double)n.all, vanguardShare = v.crits / (double)v.all;
                Assert.That(nixShare, Is.EqualTo(vanguardShare).Within(0.05), $"{weapon}: Nix crits {nixShare:0.000}, the Vanguard {vanguardShare:0.000}");
            }
            ArenaHero nix = Shared.Hero(ArenaRules.Riftblade);
            Assert.That(Fighter(nix, ArenaRules.Daggers, ArenaPolicy.Careful).Reach, Is.EqualTo(Shared.Weapon(ArenaRules.Daggers).Reach + nix.ReachBonus));
            foreach (string weapon in SharedIds)
                Assert.That(Fighter(nix, weapon, ArenaPolicy.Careful).Reach, Is.EqualTo(Shared.Weapon(weapon).Reach), weapon);
        }

        // docs/73 task 41 (b): the Anvil's pin is 0.25 s, and the foe is immune to it for 1.8 s after.
        [Test]
        public void ThePinIsAQuarterSecondThenTheFoeIsImmune()
        {
            Assert.That((DuelRules.PinDazeTicks, DuelRules.PinImmuneTicks), Is.EqualTo((15, 108)));
            int pins = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                if (a.Weapon.Id != ArenaRules.GravityAnvil)
                    continue;
                var log = new DuelLog();
                DuelCore.BestOfThree(a, b, seed, log);
                int round = -1, last = int.MinValue;
                foreach (DuelEvent e in log.Events)
                {
                    if (e.Round != round)
                    {
                        round = e.Round;
                        last = int.MinValue / 2;
                    }
                    if (e.Kind != DuelEventKind.Daze || e.Effect != ArenaEffect.Pin)
                        continue;
                    Assert.That(e.Side, Is.EqualTo(1), "the Anvil pins its foe");
                    Assert.That(e.Value, Is.EqualTo(DuelRules.PinDazeTicks));
                    Assert.That(e.Tick - last, Is.GreaterThanOrEqualTo(DuelRules.PinDazeTicks + DuelRules.PinImmuneTicks),
                        $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}, round {round}: pinned again at {e.Tick}, {e.Tick - last} ticks after the last");
                    last = e.Tick;
                    pins++;
                }
            }
            Assert.That(pins, Is.GreaterThan(0));
        }

        // The Anvil's pin and Groundbreak's longer daze in the same tick (docs/74 section 11): a Bastion carrying the Anvil
        // swings and casts Groundbreak in one tick, the weapon's blow queued first. The daze wins, no pin is logged, and so
        // the foe is not made immune to the pin: the Anvil's next blow pins it. DuelCore's own Control and Settle, called in
        // the order Land and the tick call them (the duels rarely line the two up on a foe open to the pin).
        [Test]
        public void ALongerDazeOverThePinLeavesTheFoeOpenToTheNextPin()
        {
            const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
            Type core = typeof(DuelCore);
            Type sideType = core.GetNestedType("Side", BindingFlags.NonPublic);
            Type blowType = core.GetNestedType("Blow", BindingFlags.NonPublic);
            Type sinkType = core.GetNestedType("Sink", BindingFlags.NonPublic);
            MethodInfo control = core.GetMethod("Control", any);
            MethodInfo settle = core.GetMethod("Settle", any);

            ArenaFighter bastion = Fighter(Shared.Hero(ArenaRules.Bastion), ArenaRules.GravityAnvil, ArenaPolicy.Bold);
            Assert.That(bastion.Weapon.Pattern, Is.EqualTo(ArenaWeaponPattern.Pin));
            ArenaSkill groundbreak = Shared.Skill(ArenaRules.Groundbreak);
            Assert.That(groundbreak.StunTicks, Is.GreaterThan(DuelRules.PinDazeTicks), "Groundbreak's daze is the longer");

            object foe = Activator.CreateInstance(sideType, true);
            sideType.GetField("Index").SetValue(foe, 1);
            var log = new DuelLog();
            object sink = Activator.CreateInstance(sinkType, true);
            sinkType.GetField("Log").SetValue(sink, log);

            object Blow(ArenaEffect source, int stun, bool pin)
            {
                object blow = Activator.CreateInstance(blowType, true);
                blowType.GetField("Source").SetValue(blow, source);
                blowType.GetField("Stun").SetValue(blow, stun);
                blowType.GetField("StunEffect").SetValue(blow, stun > 0 ? source : ArenaEffect.ShieldRush);
                blowType.GetField("Pin").SetValue(blow, pin);
                return blow;
            }

            // The tick both land: the Anvil's blow, then Groundbreak's.
            control.Invoke(null, new[] { foe, Blow(ArenaEffect.Weapon, 0, true) });
            control.Invoke(null, new[] { foe, Blow(ArenaEffect.Groundbreak, groundbreak.StunTicks, false) });
            settle.Invoke(null, new[] { foe, (object)100, sink });
            List<DuelEvent> dazes = log.Events.Where(e => e.Kind == DuelEventKind.Daze).ToList();
            Assert.That(dazes.Select(e => (e.Side, e.Effect, e.Value)), Is.EqualTo(new[] { (1, ArenaEffect.Groundbreak, groundbreak.StunTicks) }));
            Assert.That(sideType.GetField("PinImmune").GetValue(foe), Is.EqualTo(0), "no pin logged, so no immunity");

            // The Anvil's next blow pins, and only then is the foe immune.
            control.Invoke(null, new[] { foe, Blow(ArenaEffect.Weapon, 0, true) });
            settle.Invoke(null, new[] { foe, (object)101, sink });
            Assert.That(log.Events.Count(e => e.Kind == DuelEventKind.Daze && e.Effect == ArenaEffect.Pin && e.Side == 1), Is.EqualTo(1));
            Assert.That(sideType.GetField("PinImmune").GetValue(foe), Is.EqualTo(DuelRules.PinDazeTicks + DuelRules.PinImmuneTicks));
        }

        // Nix's guard and riposte against every hero with every weapon, the shared table (or another).
        private static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> AgainstNix(ArenaRules rules, int seeds, string only = null)
        {
            int n = 0;
            ArenaHero nix = rules.Hero(ArenaRules.Riftblade);
            foreach (ArenaHero x in rules.Heroes.Where(h => only == null || h.Id == only))
            foreach (string weapon in x.WeaponIds)
            {
                for (int s = 0; s < seeds; s++)
                {
                    List<ArenaStat> lines = rules.RankedPool(x).Take(rules.RankedLines).ToList();
                    ArenaFighter a = ArenaResolver.Resolve(ArenaBuild.Ranked(x.Id, weapon, x.SkillIds, (ArenaPolicy)(s % 2), lines, rules.Version), rules);
                    ArenaFighter b = ArenaResolver.Resolve(ArenaBuild.Ranked(nix.Id, ArenaRules.Daggers, nix.SkillIds, (ArenaPolicy)((s / 2) % 2),
                        rules.RankedPool(nix).Take(rules.RankedLines).ToList(), rules.Version), rules);
                    yield return (a, b, 4100 + n++);
                }
            }
        }

        // docs/73 task 41 (b), the lead's decision: a blow turned away (Phase Dash's guard, Mirror Riposte) neither pins, nor
        // dazes, nor slows - docs/74's "turned away" is the rule. Nix (side 1) is never dazed in a tick it turned a blow; and
        // against Sable and Tess (Scatter Shot's and Coil Anchor's slows, the only ones on Nix there) Nix never walks at a
        // slowed pace but after a slowing blow that landed. The six heroes' table keeps its own behaviour (its pins hold):
        // there a turned blow still dazes and slows.
        [Test]
        public void ATurnedBlowNeitherPinsNorDazesNorSlows()
        {
            (int dazed, int slowed) Read(ArenaRules rules)
            {
                int dazed = 0, slowed = 0;
                foreach ((ArenaFighter a, ArenaFighter b, int seed) in AgainstNix(rules, 24))
                {
                    var log = new DuelLog();
                    DuelCore.BestOfThree(a, b, seed, log);
                    IReadOnlyList<DuelEvent> events = log.Events;
                    for (int i = 0; i < events.Count; i++)
                    {
                        if (events[i].Kind != DuelEventKind.Turned || events[i].Side != 1)
                            continue;
                        for (int j = i; j < events.Count && events[j].Round == events[i].Round && events[j].Tick == events[i].Tick; j++)
                        {
                            if (events[j].Kind == DuelEventKind.Daze && events[j].Side == 1)
                                dazed++;
                        }
                    }
                }
                // The slowed walks: Nix's step at each slow, and how long a landed blow's slow lasts.
                long Step(ArenaHero nix, int permille) => nix.SpeedPerTick * (long)DuelCore.Precision * (1000 - ArenaSkill.AtRank(permille, rules.SkillRank)) / 1000;
                foreach (string slower in new[] { ArenaRules.Beaconkeeper, ArenaRules.Voltwright })
                foreach ((ArenaFighter a, ArenaFighter b, int seed) in AgainstNix(rules, 24, slower))
                {
                    ArenaSkill scatter = rules.Skill(ArenaRules.ScatterShot), zone = rules.Skill(ArenaRules.CoilAnchor);
                    long scattered = Step(b.Hero, scatter.SlowPermille), zoned = Step(b.Hero, zone.SlowPermille);
                    var log = new DuelLog();
                    DuelCore.BestOfThree(a, b, seed, log);
                    int round = -1, scatterHit = int.MinValue / 2, zoneHit = int.MinValue / 2;
                    foreach (DuelEvent e in log.Events)
                    {
                        if (e.Round != round)
                        {
                            round = e.Round;
                            scatterHit = zoneHit = int.MinValue / 2;
                        }
                        if (e.Kind == DuelEventKind.Hit && e.Side == 0 && e.Effect == ArenaEffect.ScatterShot)
                            scatterHit = e.Tick;
                        else if (e.Kind == DuelEventKind.Hit && e.Side == 0 && e.Effect == ArenaEffect.CoilAnchor)
                            zoneHit = e.Tick;
                        else if (e.Kind == DuelEventKind.Move && e.Side == 1 && e.Aux == 0)
                        {
                            long step = Math.Abs((long)e.Extra);
                            if ((step == scattered && e.Tick - scatterHit > scatter.DurationTicks) ||
                                (step == zoned && e.Tick - zoneHit > DuelRules.BurnTickTicks + 1))
                                slowed++;
                        }
                    }
                }
                return (dazed, slowed);
            }

            Assert.That(Read(Shared), Is.EqualTo((0, 0)), "no daze, no slow from a blow Nix turned");
            (int dazed, int slowed) six = Read(ArenaRules.SixHeroes);
            Assert.That(six.dazed, Is.GreaterThan(0), "the six heroes' table keeps its own: a turned blow still dazes there");
            Assert.That(six.slowed, Is.GreaterThan(0), "and slows");
        }

        // docs/73 task 41 (c): a mine is laid at the foe's place (the lane's "step on it").
        [Test]
        public void AMineIsLaidAtTheFoesPlace()
        {
            int laid = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                if (a.Weapon.Id != ArenaRules.EmberMines)
                    continue;
                var log = new DuelLog();
                DuelCore.BestOfThree(a, b, seed, log);
                // The foe's position at a tick: its last Move's, walked on at that Move's step.
                (int tick, long x, long step) foe = (0, 0, 0);
                foreach (DuelEvent e in log.Events)
                {
                    if (e.Side == 1 && e.Kind == DuelEventKind.RoundStart)
                        foe = (0, e.Extra, 0);
                    else if (e.Side == 1 && e.Kind == DuelEventKind.Move)
                        foe = (e.Tick, e.Value, e.Extra);
                    else if (e.Side == 0 && e.Kind == DuelEventKind.MineLaid)
                    {
                        Assert.That((long)e.Value, Is.EqualTo(foe.x + (e.Tick - foe.tick) * foe.step), $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}, tick {e.Tick}");
                        laid++;
                    }
                }
            }
            Assert.That(laid, Is.GreaterThan(0));
        }

        // docs/74 section 13: the research options are off in every table, and each that is set makes a table of its own.
        [Test]
        public void TheResearchOptionsAreOffAndNeverShareAHash()
        {
            foreach (ArenaRules table in new[] { ArenaRules.Current, ArenaRules.SixHeroes, Shared })
            {
                Assert.That(table.Heroes.All(h => h.SharedDamagePermille == 0 && h.SharedHealthPermille == 0), Is.True);
                Assert.That((table.MinesBurst, table.MineTriggerMilli), Is.EqualTo((MineBurst.Near, DuelRules.MineTriggerMilli)));
            }
            Assert.That(Shared.WithMines(MineBurst.Near, DuelRules.MineTriggerMilli).Hash, Is.EqualTo(PinnedHash));
            ArenaHero sable = Shared.Hero(ArenaRules.Beaconkeeper), orr = Shared.Hero(ArenaRules.Bastion);
            ulong[] hashes =
            {
                Shared.Hash, Shared.WithMines(MineBurst.SteppedOnto, DuelRules.MineTriggerMilli).Hash, Shared.WithMines(MineBurst.Near, 400).Hash,
                Shared.WithMines(MineBurst.Walking, 400).Hash, Shared.WithMines(MineBurst.SteppedOnto, 400).Hash, Shared.WithHero(sable.WithSharedCoefficients(1000, 0)).Hash,
                Shared.WithHero(sable.WithSharedCoefficients(0, 1000)).Hash, Shared.WithHero(orr.WithSharedCoefficients(1000, 0)).Hash
            };
            Assert.That(hashes, Is.Unique);
        }

        // The second coefficients price a hero with a shared weapon alone: its own weapon's duels do not move.
        [Test]
        public void ASecondCoefficientTouchesTheSharedWeaponsAlone()
        {
            ArenaRules priced = Shared.Heroes.Aggregate(Shared, (r, h) => r.WithHero(h.WithSharedCoefficients(700, 600)));
            int moved = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(1))
            {
                ArenaFighter own = ArenaResolver.Resolve(b.Build, priced), shared = ArenaResolver.Resolve(a.Build, priced);
                Assert.That(DuelCore.BestOfThree(own, own, seed).Fingerprint, Is.EqualTo(DuelCore.BestOfThree(b, b, seed).Fingerprint), b.Hero.Id);
                if (DuelCore.BestOfThree(shared, own, seed).Fingerprint != DuelCore.BestOfThree(a, b, seed).Fingerprint)
                    moved++;
            }
            Assert.That(moved, Is.GreaterThan(0));
        }

        // The walk: a mine bursts under a foe whose last Move says it is walking, and never under one that stands and trades.
        [Test]
        public void AMineThatNeedsAWalkingFoeSparesTheOneThatStands()
        {
            ArenaRules rules = Shared.WithMines(MineBurst.Walking, DuelRules.MineTriggerMilli);
            int bursts = 0, standing = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                if (a.Weapon.Id != ArenaRules.EmberMines)
                    continue;
                foreach (bool walk in new[] { true, false })
                {
                    var log = new DuelLog();
                    DuelCore.BestOfThree(walk ? ArenaResolver.Resolve(a.Build, rules) : a, walk ? ArenaResolver.Resolve(b.Build, rules) : b, seed, log);
                    int step = 0;
                    foreach (DuelEvent e in log.Events)
                    {
                        if (e.Side == 1 && e.Kind == DuelEventKind.RoundStart)
                            step = 0;
                        else if (e.Side == 1 && e.Kind == DuelEventKind.Move)
                            step = e.Extra;
                        else if (e.Side == 0 && e.Kind == DuelEventKind.Hit && e.Effect == ArenaEffect.Mines && walk)
                        {
                            Assert.That(step, Is.Not.Zero, $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}, tick {e.Tick}");
                            bursts++;
                        }
                        else if (e.Side == 0 && e.Kind == DuelEventKind.Hit && e.Effect == ArenaEffect.Mines && step == 0)
                            standing++;
                    }
                }
            }
            Assert.That(bursts, Is.GreaterThan(0));
            Assert.That(standing, Is.GreaterThan(0), "v4's mines burst under a standing foe");
        }

        [Test]
        public void EveryMatchReplaysFromItsLogAlone()
        {
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(3))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                Assert.That(log.Fingerprint(), Is.EqualTo(match.Fingerprint));
                List<DuelReplayRound> rounds = DuelReplay.Play(log);
                Assert.That(rounds.Count, Is.EqualTo(match.Rounds.Count));
                for (int r = 0; r < rounds.Count; r++)
                {
                    Assert.That(rounds[r].Winner, Is.EqualTo(match.Rounds[r].Winner), $"{a.Hero.Id}/{a.Weapon.Id} v {b.Hero.Id}, seed {seed}");
                    Assert.That((rounds[r].HealthA, rounds[r].HealthB), Is.EqualTo((match.Rounds[r].HealthA, match.Rounds[r].HealthB)),
                        $"{a.Hero.Id}/{a.Weapon.Id} v {b.Hero.Id}, seed {seed}, round {r}");
                }
            }
        }

        [Test]
        public void SequentialEqualsParallel()
        {
            (ArenaFighter a, ArenaFighter b, int seed)[] batch = SharedAgainstOwn(1).ToArray();
            ulong[] first = batch.Select(m => DuelCore.BestOfThree(m.a, m.b, m.seed).Fingerprint).ToArray();
            var second = new ulong[batch.Length];
            Parallel.For(0, batch.Length, i => second[i] = DuelCore.BestOfThree(batch[i].a, batch[i].b, batch[i].seed).Fingerprint);
            Assert.That(second, Is.EqualTo(first));
        }
    }
}
