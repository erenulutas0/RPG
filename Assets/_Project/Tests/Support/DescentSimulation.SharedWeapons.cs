using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/70's three new shared weapons in the foundry simulation (2026-12-07): the Gravity Anvil (a crowd weapon that pins
    // what it crushes), Ember Mines (area denial: mines round the hero that burst when an enemy steps on them) and the
    // Searing Lance (a heavy single-target thrust that runs on through the line behind, x1.5 on the elites). With all six
    // heroes of docs/69 on the roster every older weapon is a signature and the shared pool is empty (docs/69 section 6);
    // these three refill it. Played through their pure bodies (GravityAnvilRule, EmberMineRule and EmberMineField,
    // SearingLanceRule; WeaponRuntime.TryLay and Blast) and the existing weapon machinery: the Anvil is an Area weapon and
    // strikes as the Staff and the Mortar do, the daze after its strike; the Lance's line is gathered where an area weapon's
    // circle is; the Mines' slot steps its field, bursts what was stepped on and lays a mine when it is ready.
    //
    // Research behind FoundryLevers.SharedWeapons: by default they join the pool exactly when all three new heroes stand on
    // the roster (FoundryLevers.NewHeroesOnRoster), which no batch, gate or cohort report sets - the default batch reads
    // nothing new. Always puts them in any roster's pool (the shipped roster's read, docs/70 section 6), Never keeps docs/69's
    // empty pool.
    internal static partial class DescentSimulation
    {
        // Weapon_GravityAnvil.asset (docs/70 section 2.1): 48 every 1.8 s on the nearest enemy within 3.5, the full blow to
        // every enemy within 2.75 of it, each pinned 0.8 s (GravityAnvilRule). One base for both engines, no evolution.
        public static HeroWeapon GravityAnvil() => new HeroWeapon
        {
            Id = GravityAnvilRule.WeaponId, DisplayName = "Gravity Anvil", Lines = GravityAnvilLines(),
            Damage = GravityAnvilRule.Damage, Interval = GravityAnvilRule.Interval, Range = GravityAnvilRule.Reach,
            Pattern = new AttackPattern(WeaponBehavior.Area, GravityAnvilRule.Radius, GravityAnvilRule.Fraction)
        };

        // Weapon_EmberMines.asset (docs/70 section 2.2): a mine every 1.0 s while an enemy is within 5, bursting for 34 on every
        // enemy within 2.2 of it (EmberMineRule; its field's numbers EmberMineRule's too).
        public static HeroWeapon EmberMines() => new HeroWeapon
        {
            Id = EmberMineRule.WeaponId, DisplayName = "Ember Mines", Lines = EmberMinesLines(),
            Damage = EmberMineRule.Damage, Interval = EmberMineRule.Interval, Range = EmberMineRule.LayReach,
            Pattern = new AttackPattern(WeaponBehavior.Mines, EmberMineRule.BlastRadius, EmberMineRule.Fraction)
        };

        // Weapon_SearingLance.asset (docs/70 section 2.3): 40 every 1.6 s at 4, half of it to every enemy within 0.6 of the
        // line behind, x1.5 on the elites (SearingLanceRule, EliteRule.EliteShareOf).
        public static HeroWeapon SearingLance() => new HeroWeapon
        {
            Id = SearingLanceRule.WeaponId, DisplayName = "Searing Lance", Lines = SearingLanceLines(),
            Damage = SearingLanceRule.Damage, Interval = SearingLanceRule.Interval, Range = SearingLanceRule.Reach,
            Pattern = new AttackPattern(WeaponBehavior.Pierce, SearingLanceRule.LineHalfWidth, SearingLanceRule.PierceFraction)
        };

        // Their lines, as each asset's _levelUps holds them (docs/42: a Damage line Flat; tiers 1 / 1.25 / 1.5 / 2):
        // - the Anvil's +7 damage (docs/40 5.2's common), +12 % area (docs/40's "+12 % size": the ring it crushes and pins)
        //   and +8 % attack speed (docs/40's "+10 % knockback" has no stat: a pin is no push, and a faster drop pins more);
        // - the Mines' +5 damage (docs/40's common), +15 % area (the burst) and +8 % attack speed (docs/40's "+12 % duration"
        //   has no stat: a mine laid sooner is one more on the floor);
        // - the Lance's +6 damage, +8 % attack speed and +0.4 reach (the line's length with it).
        public static UpgradeOption[] GravityAnvilLines() => new[]
        {
            Line("line_gravity_anvil_damage", "Gravity Anvil", "+{0:0.##} damage", UpgradeStat.Damage, ModifierOperation.Flat, 7f, 8.75f, 10.5f, 14f),
            Line("line_gravity_anvil_area", "Gravity Anvil", "+{0:0.#}% area", UpgradeStat.Area, ModifierOperation.Percent, 0.12f, 0.15f, 0.18f, 0.24f),
            Line("line_gravity_anvil_attack_speed", "Gravity Anvil", "+{0:0.#}% attack speed", UpgradeStat.AttackSpeed, ModifierOperation.Percent, 0.08f, 0.1f, 0.12f, 0.16f)
        };

        public static UpgradeOption[] EmberMinesLines() => new[]
        {
            Line("line_ember_mines_damage", "Ember Mines", "+{0:0.##} damage", UpgradeStat.Damage, ModifierOperation.Flat, 5f, 6.25f, 7.5f, 10f),
            Line("line_ember_mines_area", "Ember Mines", "+{0:0.#}% area", UpgradeStat.Area, ModifierOperation.Percent, 0.15f, 0.1875f, 0.225f, 0.3f),
            Line("line_ember_mines_attack_speed", "Ember Mines", "+{0:0.#}% attack speed", UpgradeStat.AttackSpeed, ModifierOperation.Percent, 0.08f, 0.1f, 0.12f, 0.16f)
        };

        public static UpgradeOption[] SearingLanceLines() => new[]
        {
            Line("line_searing_lance_damage", "Searing Lance", "+{0:0.##} damage", UpgradeStat.Damage, ModifierOperation.Flat, 6f, 7.5f, 9f, 12f),
            Line("line_searing_lance_attack_speed", "Searing Lance", "+{0:0.#}% attack speed", UpgradeStat.AttackSpeed, ModifierOperation.Percent, 0.08f, 0.1f, 0.12f, 0.16f),
            Line("line_searing_lance_range", "Searing Lance", "+{0:0.0#} reach", UpgradeStat.Range, ModifierOperation.Flat, 0.4f, 0.5f, 0.6f, 0.8f)
        };

        // The three in the scene's order to come (docs/70 section 8: after CombatSetup._rosterWeapons).
        public static HeroWeapon[] SharedWeapons() => new[] { GravityAnvil(), EmberMines(), SearingLance() };

        // docs/70 section 2's evolution proposals in docs/63 section 16's pattern (research, FoundryLevers.RosterEvolutions with
        // the new pool; no asset holds them): an existing behaviour on the weapon's runtime alone at the tiers of the shipped
        // evolution carrying the same stat, a tome that fits it, the world harder by every evolution's 0.2.
        // - The Gravity Anvil with Tempo: Collapse, its kills burst (KillBurst, Cinder Nova's tiers) - what the anvil crushes
        //   caves into the ring round it. Tempo, so a single-target hero's likely three (its own, the Anvil, the Mines) evolve
        //   with three tomes: the Sword's Force, the Daggers' or the Bow's Precision, and the Mines' Reach beside it.
        // - Ember Mines with Reach: Chain Mines, a burst's kills burst too (KillBurst, the same tiers), widened with the field.
        // - The Searing Lance with Precision: Brand, its crits splinter (CritSplash, Rift Echo's tiers) - the lance's rare crit
        //   (Precision's chance, its own Bow-free line of play) sprays into the pack its target stands in.
        public static UpgradeOption GravityAnvilEvolution() =>
            Tiered("evolution_gravity_anvil", "Collapse", "Kills cave in for {0:0%} damage nearby, and a harder world",
                UpgradeStat.KillBurst, ModifierOperation.Flat, 0.4f, 0.6f, 1f, 1.33f, 1);

        public static UpgradeOption EmberMinesEvolution() =>
            Tiered("evolution_ember_mines", "Chain Mines", "Kills burst for {0:0%} damage nearby, and a harder world",
                UpgradeStat.KillBurst, ModifierOperation.Flat, 0.4f, 0.6f, 1f, 1.33f, 1);

        public static UpgradeOption SearingLanceEvolution() =>
            Tiered("evolution_searing_lance", "Brand", "Crits splinter for {0:0%} nearby, and a harder world",
                UpgradeStat.CritSplash, ModifierOperation.Flat, 0.4f, 0.6f, 1f, 1.33f, 1);

        // The tomes docs/70 pairs with the Anvil, the Mines and the Lance, in that order.
        public static readonly string[] SharedEvolutionTomes = { "tome_tempo", "tome_reach", "tome_precision" };

        // When the three join the roster's pool (FoundryLevers.SharedWeapons).
        internal enum SharedPool
        {
            // Exactly when all three of docs/69's new heroes stand on the roster (NewHeroesOnRoster), the pool they empty.
            WithTheNewHeroes,
            // Never: docs/69's six-hero read with its empty pool, run for run.
            Never,
            // On any roster (docs/70 section 6: the shipped roster's read with the new pool).
            Always
        }

        // docs/70 section 5's research levers for the mines' field (null: EmberMineRule's numbers).
        internal sealed class MineSpec
        {
            public float TriggerRadius = EmberMineRule.TriggerRadius;
            public float ArmSeconds = EmberMineRule.ArmSeconds;
            public float LifeSeconds = EmberMineRule.LifeSeconds;
            public int Cap = EmberMineRule.Cap;
            public float RingRadius = EmberMineRule.RingRadius;

            public MineSpec Copy() => (MineSpec)MemberwiseClone();
        }

        internal sealed partial class FoundryLevers
        {
            // docs/70: when the Gravity Anvil, Ember Mines and the Searing Lance join the roster's pool, after the shipped
            // pool's weapons. By default with all three new heroes on the roster (none of the default batch's runs).
            public SharedPool SharedWeapons = SharedPool.WithTheNewHeroes;
            // Research (docs/70 section 5's sweeps): the Anvil's daze seconds in place of GravityAnvilRule.DazeSeconds (NaN:
            // the rule's), and the mines' field in place of EmberMineRule's (null: the rule's).
            public float AnvilDazeSeconds = float.NaN;
            public MineSpec Mines;
        }

        // Whether the three join this run's pool.
        internal static bool SharedWeaponsIn(FoundryLevers levers)
        {
            switch (levers.SharedWeapons)
            {
                case SharedPool.Always:
                    return true;
                case SharedPool.Never:
                    return false;
                default:
                    if (levers.NewHeroesOnRoster == null)
                        return false;
                    foreach (FoundryHero hero in NewHeroes())
                        if (Array.IndexOf(levers.NewHeroesOnRoster, hero.Id) < 0)
                            return false;
                    return true;
            }
        }

        // The roster's pool a run draws from: the shipped six (RosterWeapons) and, where SharedWeaponsIn says so, the three
        // after them; null where they are not in, so the shipped path hands RosterCatalogue nothing new.
        internal static HeroWeapon[] SharedPoolFor(FoundryLevers levers)
        {
            if (!SharedWeaponsIn(levers))
                return null;
            var pool = new List<HeroWeapon>(RosterWeapons());
            pool.AddRange(SharedWeapons());
            return pool.ToArray();
        }

        // Every hero weapon the reports name, the three new after the shipped six.
        public static HeroWeapon[] AllHeroWeapons()
        {
            var all = new List<HeroWeapon>(RosterWeapons());
            all.AddRange(SharedWeapons());
            return all.ToArray();
        }

        internal sealed partial class FoundryResult
        {
            // docs/70's weapons on this floor: the enemies the Anvil dazed (and its pin's seconds laid); the mines laid, burst,
            // run out and replaced at the cap, and the enemies their bursts reached; the enemies the Lance's line reached
            // past its target.
            public int AnvilDazed;
            public float AnvilDazeSeconds;
            public int MinesLaid;
            public int MinesBurst;
            public int MinesExpired;
            public int MinesReplaced;
            public int MineCaught;
            public int LancePierced;
        }

        private sealed partial class FoundryRun
        {
            // The mines on the floor (made the first time the Mines' slot steps), the mines' numbers, and the enemies a burst
            // caught; whether the Anvil has dazed anything this run (its touched enemies' clocks then step here when no skill
            // steps them).
            private EmberMineField _mines;
            private MineSpec _mineSpec;
            private readonly List<IDamageable> _mineCaught = new List<IDamageable>();
            private bool _weaponTouches;

            // The Ember Mines' slot in HeroAttacks, after its cadence ticked: the field ages (HeroAttacks runs only while the
            // fight is not held, so the reveal holds it), every armed mine an enemy stands on bursts - oldest first - and a
            // ready weapon lays a mine round the hero while an enemy stands within its reach.
            private void MinesSlot(int slot, WeaponRuntime weapon)
            {
                if (_mines == null)
                {
                    _mineSpec = _levers.Mines ?? new MineSpec();
                    _mines = new EmberMineField(_mineSpec.Cap, _mineSpec.ArmSeconds, _mineSpec.LifeSeconds);
                }
                int expired = _mines.Expired;
                _mines.Step(Step);
                _result.MinesExpired += _mines.Expired - expired;
                for (int i = 0; i < _mines.Count;)
                {
                    Foe trigger = _mines.IsArmed(i) ? SteppedOn(_mines.X(i), _mines.Y(i)) : null;
                    if (trigger == null)
                    {
                        i++;
                        continue;
                    }
                    float x = _mines.X(i), y = _mines.Y(i);
                    _mines.RemoveAt(i);
                    BurstMine(slot, weapon, trigger, x, y);
                    if (!_heroHealth.IsAlive)
                        return;
                }
                if (!weapon.IsReady || Acquire(weapon.TargetReach) == null || !weapon.TryLay())
                    return;
                EmberMineRule.Spot(_mines.Laid, HeroX, HeroY, _mineSpec.RingRadius, out float mx, out float my);
                // A spot off the floor (a wall, the court's edge) is no spot: the mine falls at the hero's feet.
                if (!Ground.Contains(mx, my, 0f))
                {
                    mx = HeroX;
                    my = HeroY;
                }
                int replaced = _mines.Replaced;
                _mines.Lay(mx, my);
                _result.MinesReplaced += _mines.Replaced - replaced;
                _result.MinesLaid++;
            }

            // The first living enemy (Targeting's order) standing within the trigger's reach of a mine, or none.
            private Foe SteppedOn(float x, float y)
            {
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && EmberMineRule.Triggers(ArenaFloor.FloorDistanceSquared(foe.X, foe.Y, x, y), _mineSpec.TriggerRadius))
                        return foe;
                }
                return null;
            }

            // One mine's burst, as the weapon's strike: every living enemy within its blast (the weapon's SplashRadius, Area
            // widening it) takes its landing (WeaponRuntime.Blast), the weapon's work; Ember Memory lights the enemy that set it
            // off, as it lights a strike's target.
            private void BurstMine(int slot, WeaponRuntime weapon, Foe trigger, float x, float y)
            {
                _mineCaught.Clear();
                float blast = weapon.SplashRadius;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && EmberMineRule.InBlast(ArenaFloor.FloorDistanceSquared(foe.X, foe.Y, x, y), blast))
                        _mineCaught.Add(foe);
                }
                _source = DamageSource.Weapon;
                _striking = WorkAt(slot);
                _strikingWeapon = weapon;
                _procsBeforeStrike = ProcsFired(weapon);
                _result.MineCaught += weapon.Blast(_mineCaught, _hero, weapon.KillBurst > 0f ? this : null, _slamBoss, _elites);
                _result.MinesBurst++;
                _striking.Strikes++;
                _striking = null;
                _strikingWeapon = null;
                _mineCaught.Clear();
                _lastStrike = _seconds;
                if (_result.FirstStrikeSeconds < 0f)
                    _result.FirstStrikeSeconds = FloorTime;
                if (_heroDefinition.EmberMemory && IsValid(trigger))
                    Ignite(trigger, 1, false);
            }

            // The Searing Lance's line (AttackPattern.StrikesAlongLine), gathered where an area weapon's circle is: every
            // living target within the line's half-width of the segment from the hero through the target to the lance's reach
            // (SearingLanceRule.LineEnd, OnLine), in Targeting's order - the target among them, which the strike skips.
            private void CollectAlongLine(Foe target, float reach, float halfWidth, List<IDamageable> results)
            {
                results.Clear();
                SearingLanceRule.LineEnd(HeroX, HeroY, target.X, target.Y, reach, out float endX, out float endY);
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && SearingLanceRule.OnLine(foe.X, foe.Y, HeroX, HeroY, endX, endY, halfWidth))
                        results.Add(foe);
                }
                _result.LancePierced += Math.Max(0, results.Count - (results.Contains(target) ? 1 : 0));
            }

            // After a strike of the weapon in this slot: the Gravity Anvil's pin on what it struck - its target and its ring
            // (the strike's _nearby), each dazed GravityAnvilRule.DazeOn of its seconds (an elite half, a gate boss none).
            // Nothing for any other weapon.
            private void PinStruck(int slot, Foe target)
            {
                float seconds = GravityAnvilRule.DazeOf(_loadout.At(slot).WeaponId);
                if (seconds <= 0f)
                    return;
                if (!float.IsNaN(_levers.AnvilDazeSeconds))
                    seconds = _levers.AnvilDazeSeconds;
                if (seconds <= 0f)
                    return;
                Pin(target, seconds);
                for (int i = 0; i < _nearby.Count; i++)
                    if (!ReferenceEquals(_nearby[i], target))
                        Pin((Foe)_nearby[i], seconds);
            }

            private void Pin(Foe foe, float seconds)
            {
                if (!IsValid(foe))
                    return;
                float daze = GravityAnvilRule.DazeOn(seconds, foe.GateBoss, foe.Elite);
                if (daze <= 0f)
                    return;
                Touch(foe).Daze(daze);
                _weaponTouches = true;
                _result.AnvilDazed++;
                _result.AnvilDazeSeconds += daze;
            }

            // The pinned enemies' clocks, at the ability's place in the frame, where no skill steps them (docs/57's skills
            // 2 and 3 and docs/69's research skills step the same list in TickSkills and TickKit): each daze ticks and is handed
            // to its pack, and a quiet one leaves the list - TickSkills' loop.
            private void TickWeaponTouches()
            {
                if (!_weaponTouches || _skills != null || _kitSkills != null)
                    return;
                bool held = _revealHold;
                for (int i = 0; i < _skillTouched.Count; i++)
                    _skillTouched[i].Slow.Tick(Step, held);
                for (int i = _skillTouched.Count - 1; i >= 0; i--)
                {
                    Foe foe = _skillTouched[i];
                    if (foe.Released || !foe.IsAlive)
                    {
                        _skillTouched.RemoveAt(i);
                        continue;
                    }
                    foe.Motion.SetSlow(foe.Slot, foe.Slow.Current);
                    if (foe.Slow.IsQuiet)
                        _skillTouched.RemoveAt(i);
                }
            }

            // The descent: the mines go out with the floor they were laid on.
            private void SharedWeaponsLeaveFloor() => _mines?.Clear();
        }
    }
}
