using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/57's skills 2 and 3 in the foundry simulation (phase 1, the owner's answers 2026-11-18): Iron Resolve and Shield
    // Rush for the Vanguard, Flame Sigil and Cinder Ward for Ilya, carried by a run whose FoundryLevers.Skills says so and
    // played by its cohort (SkillFootwork; AutopilotCohort.Habit.TimesTheSkills). Every shipped run carries skill 1 alone
    // (Skills 1): nothing below is made, drawn, traced or counted, so the default batch is the one it was to the byte.
    // docs/69's Bastion and Beaconkeeper carry theirs the same way since 2026-12-08 (docs/69 section 12): Groundbreak and
    // Halo Cast, Piercing Volley and Scatter Shot, pressed by SkillFootwork's moments for them and struck at the press
    // through the bodies the scene's AbilityController calls (DescentSimulation.NewHeroes.cs: Slam, Scatter, Throw).
    // docs/46's Riftblade carries its two the same way since 2026-12-09 (docs/46 section 9; the research's RiftbladeKit
    // levers of 2026-12-06 moved here): Quicksilver Flurry, whose seconds prime every strike of the Daggers
    // (MomentumState.Flurry, read in WeaponRuntime.TryAttack), and Mirror Riposte, whose seconds guard the hero at the walk
    // step (RiftbladeSkillRule.Guarded, RiftWalk) and wound the striker of every hit it turns (HeroTurned).
    // docs/69's Voltwright carries its two the same way since 2026-12-09 (docs/69 section 14; the research's KitSkill bodies of
    // 2026-12-08 moved here, DescentSimulation.Barrage.cs): the Barrage, the Magma Mortar's shells at once on the densest
    // point within its reach (BarrageRule), and the Coil Anchor, a coil at the hero's feet that slows and shocks on
    // SigilZone's clock.
    //
    // What the scene does, through the same bodies: the guard is armour on HeroStats for its seconds (SetGuardArmor, into
    // HealthState by HeroStatsBinding); the ward a pool in HealthState (RaiseWard; its WardAbsorbed sets the striker alight);
    // the Rush a HeroDash at the walk step and one capsule strike at the press (SkillRule.OnPath), its damage scaled by the
    // first weapon (SkillRule.Scaled), its daze a SlowState; the glyph a SigilZone on BurnRule's clock, whose ticks slow
    // (PackMotion.SetSlow), heat (a burn tick x SigilHeat) and light the enemies inside. The pilot presses a skill as
    // DevelopmentAutopilot does - a reaction after its moment came, never in a lapse (PilotRealism), never while the boss's
    // reveal holds the fight, never the Rush while Myrr's roots plant the hero (SkillRule.RefusedWhilePlanted).
    //
    // The review of 2026-12-04, as the scene has it: the reveal holds the skills' clocks - cooldowns, the guard's and the
    // ward's seconds, the glyph, the slows and dazes - through the held bodies (AbilityRuntime, SigilZone and SlowState's
    // Tick with held); a dash in flight stops while the hero cannot walk (the reveal, the roots); the glyph goes out as the
    // run descends (Descend, as CombatSetup's AbilityController.LeaveFloor).
    internal static partial class DescentSimulation
    {
        // Data/Abilities/Ability_IronResolve.asset: +100 armour for 4 s, every 20 s; 2 is the crowd's reach its pilot reads.
        public static HeroAbility IronResolve() => new HeroAbility
        {
            Kind = AbilityKind.Guard, Damage = 0f, Radius = SkillFootwork.CrowdReach, Cooldown = 20f, Duration = 4f, Amount = 100f
        };

        // Data/Abilities/Ability_ShieldRush.asset: 4 units in 0.3 s, 15 (scaled) to every enemy within 0.8 of the path and a
        // 0.5 s daze, every 12 s.
        public static HeroAbility ShieldRush() => new HeroAbility
        {
            Kind = AbilityKind.Rush, Damage = 15f, Radius = .8f, Cooldown = 12f, Duration = .3f, Amount = 4f
        };

        // Data/Abilities/Ability_FlameSigil.asset: a glyph of 2.5 for 5 s slowing the walk inside 40 %, every 20 s.
        public static HeroAbility FlameSigil() => new HeroAbility
        {
            Kind = AbilityKind.Sigil, Damage = 0f, Radius = 2.5f, Cooldown = 20f, Duration = 5f, Amount = .4f
        };

        // Data/Abilities/Ability_CinderWard.asset: a ward of 20 % of the maximum health for 2 s, every 20 s.
        public static HeroAbility CinderWard() => new HeroAbility
        {
            Kind = AbilityKind.Ward, Damage = 0f, Radius = SkillFootwork.CrowdReach, Cooldown = 20f, Duration = 2f, Amount = .2f
        };

        // Data/Abilities/Ability_QuicksilverFlurry.asset: for 3 s every Daggers strike takes the primed crit, every 20 s; its
        // ring the Daggers' 2.2 in the Riftblade's hands, no damage, no amount.
        public static HeroAbility QuicksilverFlurry() => new HeroAbility
        {
            Kind = AbilityKind.QuicksilverFlurry, Damage = 0f, Radius = RiftbladeSkillRule.FlurryReach,
            Cooldown = RiftbladeSkillRule.FlurryCooldown, Duration = RiftbladeSkillRule.FlurrySeconds, Amount = 0f
        };

        // Data/Abilities/Ability_MirrorRiposte.asset: for 1.2 s every hit turned away, its striker wounded 60 % of it, every
        // 18 s; 2 the crowd's reach its clumsy pilot reads.
        public static HeroAbility MirrorRiposte() => new HeroAbility
        {
            Kind = AbilityKind.MirrorRiposte, Damage = 0f, Radius = RiftbladeSkillRule.RiposteReach,
            Cooldown = RiftbladeSkillRule.RiposteCooldown, Duration = RiftbladeSkillRule.RiposteSeconds,
            Amount = RiftbladeSkillRule.RiposteWoundShare
        };

        // A hero's skills 2 and 3 as its HeroDefinition carries them, by its id; null for a hero without. docs/69's Bastion and
        // Beaconkeeper carry theirs since 2026-12-08 (DescentSimulation.NewHeroes.cs: Groundbreak and Halo Cast, Piercing
        // Volley and Scatter Shot), docs/46's Riftblade since 2026-12-09 (Quicksilver Flurry, Mirror Riposte), docs/69's
        // Voltwright since 2026-12-09 (DescentSimulation.Barrage.cs: the Barrage, Coil Anchor).
        public static HeroAbility[] SkillsOf(FoundryHero hero)
        {
            if (hero == null)
                return null;
            if (hero.Id == "hero_vanguard")
                return new[] { IronResolve(), ShieldRush() };
            if (hero.Id == "hero_cinder_arcanist")
                return new[] { FlameSigil(), CinderWard() };
            if (hero.Id == BastionRule.HeroId)
                return new[] { Groundbreak(), HaloCast() };
            if (hero.Id == BeaconkeeperRule.HeroId)
                return new[] { PiercingVolley(), ScatterShot() };
            if (hero.Id == RiftbladeSkillRule.HeroId)
                return new[] { QuicksilverFlurry(), MirrorRiposte() };
            if (hero.Id == VoltwrightRule.HeroId)
                return new[] { Barrage(), CoilAnchor() };
            return null;
        }

        internal sealed partial class FoundryLevers
        {
            // docs/57 section 6.1: how many of the hero's skills the run carries - 1, the shipped kit (skill 1 alone, every
            // report's default); 2 adds skill 2; 3 adds skill 3 as well. SkillTwoOff leaves skill 2 out of a run of 3 (skill 3
            // read beside skill 1 alone). Research levers, the simulation's alone until docs/57 phase 4 opens the skills.
            public int Skills = 1;
            public bool SkillTwoOff;
            // Research (phase 2's tuning): each skill's numbers as the run makes it, from its asset's (the delegate gets a
            // copy); null keeps the assets'.
            public Action<HeroAbility> TuneSkill;
            // Research: the share of the glyph's heat a gate boss takes (SkillRule.GateBossHeatShare, the scene's).
            public float SkillBossHeatShare = SkillRule.GateBossHeatShare;
            // Research (phase 2), each default the scene's: the Rush stops on impact - RushImpactGap short of the first enemy
            // ahead on its path, striking up to it (SkillRule.ImpactTravel) - where section 3 carried the hero its whole length
            // through what it met; and the timing pilot's engage on the gate boss in the window after its blow, which section 3
            // had and phase 2 dropped (SkillFootwork.RushesTheGateBoss).
            public bool RushStopsOnImpact = SkillRule.RushStopsOnImpact;
            public bool RushEngagesTheGateBoss = SkillFootwork.RushesTheGateBoss;
        }

        internal sealed partial class FoundryResult
        {
            // docs/57's skills 2 and 3 on this floor (index 0 skill 2, 1 skill 3): presses, and what each dealt (the Rush's
            // strikes; the glyph's extra burn is SigilBurnExtra, the ward's strikers' burns are DealtByBurn's).
            public int[] SkillUses = new int[2];
            public float[] SkillDealt = new float[2];
            // Iron Resolve: blows taken under it and what its armour kept off them. Cinder Ward: blows it took (some or all
            // of) and what it absorbed. Shield Rush: enemies its strikes landed on, and those it dazed. Flame Sigil: its ticks,
            // the enemies it slowed a tick (an enemy-tick each), the direct stacks it lit and what its heat added to burns.
            public int GuardedBlows;
            public float GuardPrevented;
            public int WardedBlows;
            public float WardAbsorbed;
            public int RushStruck;
            public int RushDazed;
            public int SigilTicks;
            public int SigilSlowed;
            public int SigilStacksLit;
            public float SigilBurnExtra;
            // Of the Rush's presses, those that were the escape out of a surround (the rest engaged, or were the clumsy
            // press at the nearest enemy).
            public int RushEscapes;
            // Seconds the pilot held a node fight across the glyph (SkillFootwork.AcrossTheGlyph).
            public float SigilLureSeconds;

            public float DealtBySkills => SkillDealt[0] + SkillDealt[1];
        }

        private sealed partial class Foe
        {
            // A skill's slow, daze and heat on it (SlowState): null until a skill first touches it.
            public SlowState Slow;
        }

        private sealed partial class FoundryRun
        {
            // The run's skills 2 and 3 (index 0, 1; null where the run leaves one out), null for a run of skill 1 alone.
            private AbilityRuntime[] _skills;
            // The Rush's dash, the press the next walk step takes and its heading; the glyph (put out as the run descends);
            // every enemy a skill has slowed, dazed or heated; the slot whose damage is being applied (Skill).
            private HeroDash _rush;
            private bool _rushPressed;
            private float _rushUnits;
            private float _rushX;
            private float _rushY;
            private SigilZone _sigil;
            private readonly List<Foe> _skillTouched = new List<Foe>();
            private int _skillSlot;
            // The pilot's read of the blows (SkillFootwork): the last one, the one that opened the fight; and since when each
            // skill's moment has held (PilotRealism: a press a reaction after it), NaN while not.
            private float _lastBlowAt = float.NegativeInfinity;
            private float _fightOpenedAt = float.NegativeInfinity;
            private float[] _skillSince;

            // CombatSetup's skills 2 and 3 as the run begins (phase 4 opens them; until then the lever): each made from its
            // asset's numbers (FoundryLevers.TuneSkill on a copy), its cooldown shortened by the gear's ability-cooldown line
            // as skill 1's is (GearStats.Apply). Nothing for a run of skill 1 alone. The Riftblade's two are wired to its
            // stride and its guard where the stride is made (SkillOf).
            private void BuildSkills()
            {
                if (_runLevers.Skills <= 1)
                    return;
                HeroAbility[] own = SkillsOf(_heroDefinition);
                if (own == null)
                    return;
                _skills = new AbilityRuntime[2];
                _skillSince = new[] { float.NaN, float.NaN };
                float cooldown = GearStats.Factor(_heroDefinition.Gear, GearStat.AbilityCooldown);
                for (int i = 0; i < own.Length && i + 2 <= _runLevers.Skills; i++)
                {
                    if (i == 0 && _runLevers.SkillTwoOff)
                        continue;
                    HeroAbility made = own[i].Copy();
                    _runLevers.TuneSkill?.Invoke(made);
                    AbilityRuntime skill = made.CreateRuntime();
                    if (cooldown != 1f)
                        skill.ShortenCooldown(cooldown);
                    _skills[i] = skill;
                    if (skill.Kind == AbilityKind.Rush)
                        _rush = new HeroDash(skill.Amount, skill.Duration);
                    if (skill.Kind == AbilityKind.Ward)
                        _heroHealth.WardAbsorbed += WardTook;
                }
            }

            // The run's skill of kind (AbilityController.SkillOf), null with none - every run of skill 1 alone.
            private AbilityRuntime SkillOf(AbilityKind kind)
            {
                if (_skills == null)
                    return null;
                for (int i = 0; i < _skills.Length; i++)
                    if (_skills[i] != null && _skills[i].Kind == kind)
                        return _skills[i];
                return null;
            }

            // HeroMovementInput's walk step for a hero with the Rush: a pressed Rush begins along its heading and, while it
            // travels, moves the hero its step (HeroDash.Move), the stick ignored. False when the walk is the stick's.
            private bool RushWalk()
            {
                if (_rushPressed)
                {
                    _rushPressed = false;
                    _rush.Begin(_rushX, _rushY, _rushUnits);
                }
                if (!_rush.IsDashing)
                    return false;
                _rush.Move(_heroMotion, Map, Step);
                return true;
            }

            // AbilityController's stop, at the walk step the hero cannot take (the reveal holds the fight, or the roots plant
            // it): the dash in flight - or the one pressed for this step - stops where it is, never kept to lunge on along
            // its old heading once the hero walks again (HeroDash.Stop).
            private void StopRush()
            {
                _rushPressed = false;
                _rush.Stop();
            }

            // CombatSetup's descent (AbilityController.LeaveFloor): the glyph and the Voltwright's coil go out with the floor
            // they were laid on.
            private void SkillsLeaveFloor()
            {
                _sigil?.End();
                _anchor?.End();
            }

            // The skills' clocks, at the ability's place in the frame (the AbilityController's Update): an effect that ends -
            // the guard's armour, the ward - is taken off; the glyph ticks, then every touched enemy's slow is stepped and
            // handed to its pack, which reads it at its next step. While the boss's reveal holds the fight none of them runs
            // (the held bodies, as AbilityController and SlowStatus hold the scene's).
            private void TickSkills()
            {
                bool held = _revealHold;
                for (int i = 0; i < _skills.Length; i++)
                {
                    AbilityRuntime skill = _skills[i];
                    if (skill == null)
                        continue;
                    bool active = skill.IsActive;
                    skill.Tick(Step, held);
                    if (!active || skill.IsActive)
                        continue;
                    if (skill.Kind == AbilityKind.Guard)
                        _heroStats.SetGuardArmor(0f);
                    else if (skill.Kind == AbilityKind.Ward)
                        _heroHealth.ClearWard();
                }
                for (int i = 0; i < _skillTouched.Count; i++)
                    _skillTouched[i].Slow.Tick(Step, held);
                if (_sigil != null && _sigil.IsLive)
                    for (int t = _sigil.Tick(Step, held); t > 0; t--)
                        SigilTick();
                // docs/69's Coil Anchor (DescentSimulation.Barrage.cs), on the glyph's clock.
                if (_anchor != null && _anchor.IsLive)
                    for (int t = _anchor.Tick(Step, held); t > 0; t--)
                        AnchorTick();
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

            // The trace's read of the skills' clocks as the boss's reveal takes the fight and gives it back (skills_held,
            // skills_free) and as the run descends, before the glyph goes out (skills_descend): skill 1's cooldown (s1, since
            // 2026-12-05, when the reveal came to hold it too - so a shipped run's trace has these lines as well), and in a
            // run carrying skills 2 and 3 each one's cooldown and effect seconds, the glyph's age and ticks while it lives,
            // and the slow, daze and heat seconds on the enemies the skills touched that stand on the floor - every float in
            // round-trip form, so a test reads a clock the reveal held to the bit. The Riftblade's research active is not read.
            private void TraceSkillClocks(string what)
            {
                if (_trace == null || (_ability == null && _skills == null))
                    return;
                var line = new System.Text.StringBuilder(what);
                if (_ability != null)
                    line.Append(" s1=").Append(Exact(_ability.Remaining));
                if (_skills == null)
                {
                    Emit(line.ToString());
                    return;
                }
                for (int i = 0; i < _skills.Length; i++)
                    if (_skills[i] != null)
                        line.Append(" s").Append(i + 2).Append('=').Append(Exact(_skills[i].Remaining)).Append('/')
                            .Append(Exact(_skills[i].ActiveLeft));
                if (_sigil != null && _sigil.IsLive)
                    line.Append(" sigil=").Append(Exact(_sigil.Elapsed)).Append('/').Append(_sigil.Ticks);
                int standing = 0;
                float slow = 0f, daze = 0f, heat = 0f;
                for (int i = 0; i < _skillTouched.Count; i++)
                {
                    Foe foe = _skillTouched[i];
                    if (foe.Released || !foe.IsAlive)
                        continue;
                    standing++;
                    slow += foe.Slow.SlowLeft;
                    daze += foe.Slow.DazeLeft;
                    heat += foe.Slow.HeatLeft;
                }
                line.Append(" touched=").Append(standing).Append(':').Append(Exact(slow)).Append('/').Append(Exact(daze))
                    .Append('/').Append(Exact(heat));
                Emit(line.ToString());
            }

            private static string Exact(float value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

            private SlowState Touch(Foe foe)
            {
                if (foe.Slow == null)
                    foe.Slow = new SlowState();
                if (!_skillTouched.Contains(foe))
                    _skillTouched.Add(foe);
                return foe.Slow;
            }

            // One tick of the glyph: every enemy inside slowed (half on a gate boss) and heated until the next, an unburnt one
            // lit with a direct stack.
            private void SigilTick()
            {
                _result.SigilTicks++;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !_sigil.Contains(foe.X, foe.Y))
                        continue;
                    SlowState slow = Touch(foe);
                    slow.ApplySlow(SkillRule.SlowOn(_sigil.Slow, foe.GateBoss), SigilZone.HoldSeconds);
                    slow.ApplyHeat(SkillRule.HeatOn(SkillRule.SigilHeat, foe.GateBoss, _runLevers.SkillBossHeatShare),
                        SigilZone.HoldSeconds);
                    _result.SigilSlowed++;
                    if (foe.Burn == null || !foe.Burn.IsBurning)
                    {
                        Ignite(foe, SkillRule.SigilStacks, false);
                        _result.SigilStacksLit++;
                    }
                }
            }

            // The glyph's lure (SkillFootwork.AcrossTheGlyph): a node fight held across the live glyph, for a cohort that times
            // the skills and lures, the spot on the floor.
            private bool SigilLure(AutopilotCohort cohort, float x, float y, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                if (!_sigil.IsLive || !cohort.TimesTheSkills || !cohort.Lures)
                    return false;
                float cx = 0f, cy = 0f;
                int crowd = 0;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !SkillRule.Within(foe.X, foe.Y, x, y, SkillFootwork.LureReach))
                        continue;
                    cx += foe.X;
                    cy += foe.Y;
                    crowd++;
                }
                if (crowd == 0 || !SkillFootwork.AcrossTheGlyph(_sigil.X, _sigil.Y, _sigil.Radius, cx / crowd, cy / crowd, out gx, out gy) ||
                    !Ground.Contains(gx, gy, HeroMotion.EdgeMargin))
                    return false;
                _result.SigilLureSeconds += Step;
                return true;
            }

            // A burn tick on an enemy inside the glyph: x SigilHeat (BurnRule.Scaled, the burn's own one body).
            private float Heated(Foe foe, float damage)
            {
                if (foe.Slow == null || !foe.Slow.IsHeated)
                    return damage;
                float heated = BurnRule.Scaled(damage, foe.Slow.CurrentHeat);
                _result.SigilBurnExtra += heated - damage;
                return heated;
            }

            // A daze holds the enemy's swing (its weapon's clock runs on), as the Sword's stagger did (EnemyAttack).
            private static bool Dazed(Foe foe) => foe.Slow != null && foe.Slow.IsDazed;

            // The ward took (some of) a blow: the striker - an enemy, never the pit - catches its direct stacks.
            private void WardTook(DamageContext context, float absorbed)
            {
                _result.WardedBlows++;
                _result.WardAbsorbed += absorbed;
                if (context.Source is Foe striker && IsValid(striker))
                    Ignite(striker, SkillRule.WardStacks, false);
            }

            // A blow the hero took (HeroDamaged, before the engaged clock reads it): the pilot's read of it, and the guard's
            // share of it.
            private void SkillsTookABlow(DamageContext context)
            {
                if (_seconds - _lastHeroHit > SkillFootwork.FightGap)
                    _fightOpenedAt = _seconds;
                _lastBlowAt = _seconds;
                if (_heroStats.GuardArmor > 0f)
                {
                    _result.GuardedBlows++;
                    float armour = _heroStats.Armor;
                    float without = armour / (armour + HeroStats.ArmorSoftness);
                    _result.GuardPrevented += context.Amount * (_heroStats.DamageReduction - without);
                }
            }

            // ---------------------------------------------------------------------------------------------------------
            // The pilot's presses (SkillFootwork)
            // ---------------------------------------------------------------------------------------------------------

            private void PilotSkills()
            {
                bool hold = !_heroHealth.IsAlive || _revealHold;
                AutopilotCohort cohort = _levers.Cohort;
                for (int i = 0; i < _skills.Length; i++)
                {
                    AbilityRuntime skill = _skills[i];
                    if (skill == null)
                        continue;
                    float hx = 0f, hy = 0f;
                    bool boss = false;
                    // The Rush's button stands greyed while the roots plant the hero (DevelopmentAutopilot reads
                    // AbilityController.IsBlockedByPlant): no moment then, as for a skill that cools down.
                    bool moment = !hold && skill.IsReady && !(skill.Kind == AbilityKind.Rush && (_rush.IsDashing || _rushPressed)) &&
                                  !SkillRule.RefusedWhilePlanted(skill.Kind, Planted) &&
                                  (cohort.TimesTheSkills ? Timed(skill, out hx, out hy, out boss) : OnCooldown(skill, out hx, out hy));
                    if (!moment)
                    {
                        _skillSince[i] = float.NaN;
                        continue;
                    }
                    if (float.IsNaN(_skillSince[i]))
                        _skillSince[i] = _seconds;
                    if (_realism != null &&
                        !Perceived(_skillSince[i], boss ? _realism.MarkReaction : _realism.FoeReaction))
                        continue;
                    _skillSince[i] = float.NaN;
                    UseSkill(i, hx, hy);
                }
            }

            // The careful pilot's moments (docs/57 section 3).
            private bool Timed(AbilityRuntime skill, out float hx, out float hy, out bool boss)
            {
                hx = hy = 0f;
                boss = false;
                float health = _heroHealth.Current, maximum = _heroHealth.Maximum;
                bool blow = _seconds - _lastBlowAt <= SkillFootwork.BlowMemory;
                switch (skill.Kind)
                {
                    case AbilityKind.Guard:
                        if (BlowComing(skill.Duration))
                            return boss = true;
                        return blow && SkillFootwork.GuardsTheBlow(_seconds - _fightOpenedAt <= SkillFootwork.BlowMemory,
                            CountWithin(SkillFootwork.CrowdReach), health, maximum);
                    case AbilityKind.Ward:
                        if (BlowComing(skill.Duration))
                            return boss = true;
                        return GateBoss == null && blow && SkillFootwork.WardsTheBlow(health, maximum);
                    case AbilityKind.Sigil:
                    {
                        Foe gate = GateBoss;
                        bool beside = gate != null && IsValid(gate) && SkillRule.Within(gate.X, gate.Y, HeroX, HeroY, skill.Radius);
                        return SkillFootwork.DrawsTheSigil(CountWithin(skill.Radius), beside);
                    }
                    case AbilityKind.Rush:
                        _rushEscape = false;
                        return RushEscape(skill, out hx, out hy) || RushEngage(skill, out hx, out hy);
                    // docs/69's skills 2 and 3 (DevelopmentAutopilot.Timed reads the same bodies).
                    case AbilityKind.Groundbreak:
                        return SkillFootwork.Groundbreaks(CountWithin(skill.Radius), HeavyWithin(skill.Radius));
                    case AbilityKind.ScatterShot:
                        return SkillFootwork.Scatters(CountWithin(skill.Radius), CountWithin(SkillFootwork.EscapeReach), health, maximum);
                    case AbilityKind.HaloCast:
                    case AbilityKind.PiercingVolley:
                    {
                        Foe heavy = HeavyBeyond(SkillFootwork.ThrowInner(skill.Kind, _loadout.Primary != null ? _loadout.Primary.TargetReach : 0f),
                            skill.Amount);
                        if (heavy == null)
                            return false;
                        hx = heavy.X - HeroX;
                        hy = heavy.Y - HeroY;
                        return true;
                    }
                    // docs/46's skills 2 and 3 of the Riftblade (DevelopmentAutopilot.Timed reads the same bodies): Quicksilver
                    // Flurry with an elite or the gate boss within the Daggers' reach; Mirror Riposte as the gate boss's blow
                    // comes due on the hero within its window (a realistic pilot a mark's reaction after it), or after a blow
                    // that left the hero low.
                    case AbilityKind.QuicksilverFlurry:
                    {
                        float reach = StrideReach();
                        return SkillFootwork.Flurries(reach, reach > 0f && HeavyWithin(reach));
                    }
                    case AbilityKind.MirrorRiposte:
                        if (BlowComing(skill.Duration))
                            return boss = true;
                        return SkillFootwork.Ripostes(false, blow, health, maximum);
                    // docs/69's skills 2 and 3 of the Voltwright (DevelopmentAutopilot.Timed reads the same bodies): the Barrage
                    // with a crowd at the densest point within the Mortar's reach, the Coil Anchor with a crowd or the gate
                    // boss within its reach.
                    case AbilityKind.Barrage:
                        return BarrageTimed();
                    case AbilityKind.CoilAnchor:
                    {
                        Foe gate = GateBoss;
                        bool beside = gate != null && IsValid(gate) && SkillRule.Within(gate.X, gate.Y, HeroX, HeroY, skill.Radius);
                        return SkillFootwork.Anchors(CountWithin(skill.Radius), beside);
                    }
                    default:
                        return false;
                }
            }

            // The reach of the weapon that carries Quicksilver Stride as the run has it (CombatSetup.DaggersReach): the
            // Daggers'; 0 without them.
            private float StrideReach()
            {
                WeaponRuntime daggers = DaggersRuntime();
                return daggers != null ? daggers.Range : 0f;
            }

            // The gate boss's blow on its way to the hero and due within window: the Warden's mark (or the Regent's lanes)
            // round the hero, the telegraph far enough on - the escape has not cleared the hero out of it yet.
            private bool BlowComing(float window)
            {
                Foe boss = _slamBoss;
                if (boss == null || !boss.IsAlive || !GateMarked ||
                    !SkillFootwork.BlowDueWithin(GateTelegraphProgress, GateTelegraph, window, Step))
                    return false;
                if (IsRegent(boss))
                    return _regentLanes != null && _regentLanes.Holds(HeroX, HeroY, 0f);
                // Myrr's snare erupts over its own ring, not the Warden's circle (as the scene's autopilot reads it).
                float radius = IsMyrr(boss) && _snare != null ? _snare.Radius
                    : _nine != null ? _nineLevers.DownbeatRadius
                    : _lens != null ? _astroLevers.SpotRadius
                    : WardenRule.SlamRadius;
                return SkillRule.Within(HeroX, HeroY, _markX, _markY, radius);
            }

            // Out of a surround: the kite's heading, unless it crosses a glowing band the cohort keeps out of.
            private bool RushEscape(AbilityRuntime skill, out float hx, out float hy)
            {
                hx = hy = 0f;
                float x = HeroX, y = HeroY;
                if (!SkillFootwork.Surrounded(CountWithin(SkillFootwork.EscapeReach), _heroHealth.Current, _heroHealth.Maximum))
                    return false;
                AutopilotCohort cohort = _levers.Cohort;
                bool glowing = GlowSeen();
                if (!Threat(cohort, x, y, out float tx, out float ty) || !KiteHeading(cohort, x, y, tx, ty, glowing, out hx, out hy))
                    return false;
                Normalize(ref hx, ref hy);
                if (cohort.Guards(glowing) && FootworkRule.StepsIntoBand(x, y, x + hx * skill.Amount, y + hy * skill.Amount))
                    return false;
                _rushEscape = true;
                return true;
            }

            private bool _rushEscape;

            // Onto a lone target: the elite room's Captain, or the gate boss in the window after its blow, beyond the first
            // weapon's reach and within the Rush's length, nothing else within LoneClear of the hero.
            private bool RushEngage(AbilityRuntime skill, out float hx, out float hy)
            {
                hx = hy = 0f;
                Foe target = null;
                Foe gate = GateBoss;
                if (gate != null && IsValid(gate) && _runLevers.RushEngagesTheGateBoss && !GateMarked &&
                    GateHoldsWeaponFor(_levers.WardenRecoverySeconds))
                    target = gate;
                else if (_eliteWave && _elites.Count > 0 && IsValid(_elites[0]))
                    target = _elites[0];
                if (target == null)
                    return false;
                float x = HeroX, y = HeroY;
                float distance = (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(target.X, target.Y, x, y));
                float reach = _loadout.Primary != null ? _loadout.Primary.Range : 0f;
                if (!SkillFootwork.WorthTheRush(distance, reach, skill.Amount))
                    return false;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe other = TargetAt(i);
                    if (ReferenceEquals(other, target) || !IsValid(other))
                        continue;
                    if (SkillRule.Within(other.X, other.Y, x, y, SkillFootwork.LoneClear))
                        return false;
                }
                hx = target.X - x;
                hy = target.Y - y;
                return true;
            }

            // The clumsy pilot: on cooldown whenever an enemy stands within the skill's reach; the Rush and docs/69's throws
            // toward the nearest.
            private bool OnCooldown(AbilityRuntime skill, out float hx, out float hy)
            {
                hx = hy = 0f;
                // Quicksilver Flurry reads the Daggers' reach as the run has them (the stride's weapon), the Barrage the Mortar's.
                float reach = SkillFootwork.ReachOf(skill, skill.Kind == AbilityKind.QuicksilverFlurry ? StrideReach()
                    : skill.Kind == AbilityKind.Barrage ? BarrageReach() : 0f);
                if (!SkillFootwork.PressesOnCooldown(CountWithin(reach)))
                    return false;
                if (!SkillRule.IsAimed(skill.Kind))
                    return true;
                Foe nearest = Acquire(reach);
                if (nearest == null)
                    return false;
                hx = nearest.X - HeroX;
                hy = nearest.Y - HeroY;
                return true;
            }

            // The living enemies within radius of the hero (DevelopmentAutopilot counts the encounter's standing enemies the
            // same way).
            private int CountWithin(float radius)
            {
                int count = 0;
                float x = HeroX, y = HeroY;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && SkillRule.Within(foe.X, foe.Y, x, y, radius))
                        count++;
                }
                return count;
            }

            // AbilityController.TryUse for slot index + 2: refused, as there, for the Rush while the roots plant the hero.
            private void UseSkill(int index, float hx, float hy)
            {
                AbilityRuntime skill = _skills[index];
                bool escape = _rushEscape;
                _rushEscape = false;
                if (SkillRule.RefusedWhilePlanted(skill.Kind, Planted) || !skill.TrySpend())
                    return;
                _result.SkillUses[index]++;
                if (_trace != null)
                    Emit($"skill_used slot={index + 2} kind={skill.Kind} room={_roomIndex + 1} hp={N(_heroHealth.Current)}");
                switch (skill.Kind)
                {
                    case AbilityKind.Guard:
                        _heroStats.SetGuardArmor(skill.Amount);
                        break;
                    case AbilityKind.Ward:
                        _heroHealth.RaiseWard(SkillRule.WardOf(_heroHealth.Maximum, skill.Amount));
                        break;
                    case AbilityKind.Sigil:
                        _sigil ??= new SigilZone();
                        _sigil.Begin(HeroX, HeroY, skill.Radius, skill.Duration, skill.Amount);
                        break;
                    case AbilityKind.Rush:
                        if (escape)
                            _result.RushEscapes++;
                        Rush(index, skill, hx, hy);
                        break;
                    // docs/69's skills 2 and 3 (DescentSimulation.NewHeroes.cs).
                    case AbilityKind.Groundbreak:
                        Slam(index, skill);
                        break;
                    case AbilityKind.ScatterShot:
                        Scatter(index, skill);
                        break;
                    case AbilityKind.HaloCast:
                    case AbilityKind.PiercingVolley:
                        Throw(index, skill, hx, hy);
                        break;
                    // docs/46's skills 2 and 3 of the Riftblade: their seconds are the work (the stride and the walk step
                    // read them); counted here as the research counted its presses.
                    case AbilityKind.QuicksilverFlurry:
                        _result.FlurryUses++;
                        break;
                    case AbilityKind.MirrorRiposte:
                        _result.RiposteUses++;
                        break;
                    // docs/69's skills 2 and 3 of the Voltwright (DescentSimulation.Barrage.cs).
                    case AbilityKind.Barrage:
                        FireBarrage(index, skill);
                        break;
                    case AbilityKind.CoilAnchor:
                        LayAnchor(index, skill);
                        break;
                }
            }

            // Shield Rush at the press: the strike along the path the dash will take (one capsule), each enemy on it struck
            // for the damage scaled by the first weapon and dazed (a gate boss never); the dash itself begins at the next walk
            // step.
            private void Rush(int index, AbilityRuntime skill, float hx, float hy)
            {
                Normalize(ref hx, ref hy);
                if (hx == 0f && hy == 0f)
                    hy = -1f;
                _rushPressed = true;
                _rushX = hx;
                _rushY = hy;
                _rushUnits = skill.Amount;
                float x = HeroX, y = HeroY;
                float toX = x + hx * skill.Amount, toY = y + hy * skill.Amount;
                WeaponRuntime first = _loadout.Primary;
                float damage = first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
                _abilityTargets.Clear();
                float impact = float.PositiveInfinity;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !SkillRule.OnPath(foe.X, foe.Y, x, y, toX, toY, skill.Radius))
                        continue;
                    _abilityTargets.Add(foe);
                    // Only what stands ahead stops it; what stands beside the hero as it sets off is struck in passing.
                    float along = SkillRule.Along(foe.X, foe.Y, x, y, hx, hy);
                    if (along > 0f)
                        impact = Math.Min(impact, along);
                }
                // On impact (research): the dash halts short of the first enemy on its path and strikes only up to it.
                if (_runLevers.RushStopsOnImpact && !float.IsPositiveInfinity(impact))
                {
                    _rushUnits = SkillRule.ImpactTravel(impact, skill.Amount);
                    float reachX = x + hx * Math.Max(0f, impact), reachY = y + hy * Math.Max(0f, impact);
                    for (int i = _abilityTargets.Count - 1; i >= 0; i--)
                    {
                        var foe = (Foe)_abilityTargets[i];
                        if (!SkillRule.OnPath(foe.X, foe.Y, x, y, reachX, reachY, skill.Radius))
                            _abilityTargets.RemoveAt(i);
                    }
                }
                _source = DamageSource.Skill;
                _skillSlot = index;
                for (int i = 0; i < _abilityTargets.Count; i++)
                {
                    var foe = (Foe)_abilityTargets[i];
                    if (!foe.IsAlive)
                        continue;
                    _result.RushStruck++;
                    foe.ApplyDamage(new DamageContext(damage, _hero));
                    if (foe.IsAlive && !foe.GateBoss)
                    {
                        Touch(foe).Daze(SkillRule.DazeSeconds);
                        _result.RushDazed++;
                    }
                }
                _abilityTargets.Clear();
            }

            // The skill's damage landing (FoeDamaged's Skill).
            private void SkillDealt(Foe foe, float dealt)
            {
                _result.SkillDealt[_skillSlot] += dealt;
                if (foe.GateBoss)
                    _result.WardenFromSkills += dealt;
            }
        }

        internal sealed partial class FoundryResult
        {
            // What the skills took off the gate boss (the Rush's strikes).
            public float WardenFromSkills;
        }
    }
}
