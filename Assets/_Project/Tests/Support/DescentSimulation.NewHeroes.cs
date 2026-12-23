using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes in the foundry simulation (2026-12-06): the Bastion Orr Bramm (the Cinder Saw), the
    // Voltwright Tess Coil (the Magma Mortar) and the Beaconkeeper Sable Quill (the Forge Bow), each a FoundryHero with a
    // NewHeroKit, played through the pure bodies the scene build will call (BastionRule and RetortState, VoltwrightRule,
    // BeaconkeeperRule and KindleState; HeroStats' guard armour, AbilityRuntime, SlowState, SigilZone, HeroDash). Research
    // only: no batch, gate or cohort report plays them unless asked by name (NewHeroesResearch). Every hook in the frame
    // reads _kit, null for the Vanguard, Ilya and the Riftblade, whose runs it leaves as they were - the default batch is
    // byte-identical (docs/69 section 6).
    //
    // What each hero does, in the frame's order (docs/69 sections 2-4):
    // - the body at the run's start: the kit's walk (BastionRule.Walk) and its plate on HeroStats' armour pool;
    // - the walk step: a research skill's dash (Ground Out) travels there, as the Rush's does;
    // - the hero's attacks: the Forge Bow of the Beaconkeeper aims at the heaviest enemy in reach (Beacon); Overclock ticks
    //   every weapon faster; after a strike of the signature weapon, its passive - the Saw's retort flare onto every enemy
    //   in its circle, the Mortar's arcs to the nearest enemies outside its blast, the Bow's kindling on a target it keeps -
    //   lands as the weapon's own work (no landing of its own, KitLand), and a flare-marked enemy takes Signal Flare's share
    //   more from every weapon's landing, the extra the ability's work (FoeDamaged, as Sever's mark);
    // - a hit on the hero: what its armour kept off is banked in the Bastion's halo (HeroDamaged);
    // - the ability's place: skill 1's effect ending (Molten Guard's armour off), the research skills' clocks, the slows and
    //   dazes they laid;
    // - the pilot: skill 1 pressed by its hero's rule (PilotKit; every cohort that uses the ability, a realistic pilot a
    //   reaction after its moment), the research skills 2 and 3 by docs/57's manner (timed, or on cooldown for the clumsy),
    //   and the Bastion holding its ground in the crowd rather than kiting while its health holds (KitHoldsGround).
    internal static partial class DescentSimulation
    {
        // The Bastion, Orr Bramm: 130 health, the slowest walk, a plate of 25 armour, the Cinder Saw, Molten Guard in skill
        // 1's slot and Retort on the Saw (BastionRule).
        public static FoundryHero Bastion() => new FoundryHero
        {
            Id = BastionRule.HeroId, Name = "Orr", MaximumHealth = BastionRule.MaximumHealth, Weapon = CinderSaw(),
            Ability = MoltenGuard(), Kit = NewHeroKit.ForBastion()
        };

        // The Voltwright, Tess Coil: 80 health, the Magma Mortar, Overclock in skill 1's slot and Conductive on the Mortar
        // (VoltwrightRule).
        public static FoundryHero Voltwright() => new FoundryHero
        {
            Id = VoltwrightRule.HeroId, Name = "Tess", MaximumHealth = VoltwrightRule.MaximumHealth, Weapon = MagmaMortar(),
            Ability = Overclock(), Kit = NewHeroKit.ForVoltwright()
        };

        // The Beaconkeeper, Sable Quill: 90 health, the Forge Bow, Signal Flare in skill 1's slot and Beacon on the Bow
        // (BeaconkeeperRule).
        public static FoundryHero Beaconkeeper() => new FoundryHero
        {
            Id = BeaconkeeperRule.HeroId, Name = "Sable", MaximumHealth = BeaconkeeperRule.MaximumHealth, Weapon = ForgeBow(),
            Ability = SignalFlare(), Kit = NewHeroKit.ForBeaconkeeper()
        };

        // The three as the research names them, in docs/69's order.
        public static FoundryHero[] NewHeroes() => new[] { Bastion(), Voltwright(), Beaconkeeper() };

        // Molten Guard (the Bastion's skill 1): AbilityKind.Guard, the Iron Resolve body - armour for its seconds.
        public static HeroAbility MoltenGuard() => new HeroAbility
        {
            Kind = AbilityKind.Guard, Damage = 0f, Radius = BastionRule.MoltenGuardReach, Cooldown = BastionRule.MoltenGuardCooldown,
            Duration = BastionRule.MoltenGuardSeconds, Amount = BastionRule.MoltenGuardArmor
        };

        // Overclock (the Voltwright's skill 1): every weapon readies Amount faster for its seconds; Radius its pilot's reach.
        public static HeroAbility Overclock() => new HeroAbility
        {
            Kind = AbilityKind.Overclock, Damage = 0f, Radius = VoltwrightRule.OverclockReach, Cooldown = VoltwrightRule.OverclockCooldown,
            Duration = VoltwrightRule.OverclockSeconds, Amount = VoltwrightRule.OverclockSpeed
        };

        // Signal Flare (the Beaconkeeper's skill 1): Damage on the heaviest enemy within Radius, its mark of Amount for its
        // seconds.
        public static HeroAbility SignalFlare() => new HeroAbility
        {
            Kind = AbilityKind.Flare, Damage = BeaconkeeperRule.FlareDamage, Radius = BeaconkeeperRule.FlareReach,
            Cooldown = BeaconkeeperRule.FlareCooldown, Duration = BeaconkeeperRule.FlareMarkSeconds, Amount = BeaconkeeperRule.FlareMarkShare
        };

        internal enum NewHero
        {
            Bastion,
            Voltwright,
            Beaconkeeper
        }

        // The Beaconkeeper's Bow's aim (Beacon): an elite or the gate boss within reach first, else the nearest (the design);
        // the nearest always; or the heaviest enemy of any kind (the research's first reading, 2026-12-06).
        internal enum BeaconAim
        {
            Heavy,
            Nearest,
            Heaviest
        }

        // docs/69's proposed skill 3 of the Voltwright that failed (docs/69 5.8; research only, off; no AbilityKind carries
        // it): Ground Out, kept for the record behind NewHeroesResearch's groundout word. Every other proposal was a research
        // lever here until it was built as an AbilityKind and moved onto docs/57's path (SkillsOf, FoundryLevers.Skills;
        // DescentSimulation.HeroSkills.cs), its bodies with it: the Bastion's and the Beaconkeeper's on 2026-12-08 (docs/69
        // section 12), the Voltwright's Barrage and Coil Anchor on 2026-12-09 (docs/69 section 14; DescentSimulation.Barrage.cs).
        internal enum KitSkillKind
        {
            None,
            // A leap Reach units in Seconds along the kite's heading; every enemy within Radius of where it began dazed Daze
            // seconds and shocked for Damage (scaled).
            GroundOut
        }

        internal sealed partial class KitSkill
        {
            public KitSkillKind Kind;
            public float Damage;
            public float Radius;
            public float Reach;
            public float Cooldown;
            public float Seconds;
            public float Daze;

            public KitSkill Copy() => (KitSkill)MemberwiseClone();
        }

        // The Voltwright's failed proposal, at its first numbers (docs/69 section 3.3). Coil Anchor is built (docs/69 section
        // 14: DescentSimulation.CoilAnchor, VoltwrightRule's numbers, unchanged).
        public static KitSkill GroundOut() => new KitSkill
            { Kind = KitSkillKind.GroundOut, Damage = 8f, Radius = 1.8f, Reach = 3.5f, Seconds = .25f, Daze = .8f, Cooldown = 14f };

        // docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper (built 2026-12-08, docs/69 section 12): the assets'
        // numbers as the simulation restates them (BastionRule, BeaconkeeperRule; FoundrySimulationSceneValueTests pins each
        // to its asset), carried where FoundryLevers.Skills says so (SkillsOf), as docs/57's four are.
        // Data/Abilities/Ability_Groundbreak.asset: 15 (scaled) and the halo's bank x 8 to every enemy within 2.5, dazed 1 s,
        // every 16 s.
        public static HeroAbility Groundbreak() => new HeroAbility
        {
            Kind = AbilityKind.Groundbreak, Damage = BastionRule.GroundbreakDamage, Radius = BastionRule.GroundbreakReach,
            Cooldown = BastionRule.GroundbreakCooldown, Duration = BastionRule.GroundbreakDaze, Amount = BastionRule.RetortShare
        };

        // Data/Abilities/Ability_HaloCast.asset: 32 (scaled) within 0.9 of a 5-unit line, every 14 s.
        public static HeroAbility HaloCast() => new HeroAbility
        {
            Kind = AbilityKind.HaloCast, Damage = BastionRule.HaloCastDamage, Radius = BastionRule.HaloCastWidth,
            Cooldown = BastionRule.HaloCastCooldown, Duration = 0f, Amount = BastionRule.HaloCastLength
        };

        // Data/Abilities/Ability_PiercingVolley.asset: 62.5 (scaled) within 0.6 of a 7-unit line, every 14 s.
        public static HeroAbility PiercingVolley() => new HeroAbility
        {
            Kind = AbilityKind.PiercingVolley, Damage = BeaconkeeperRule.VolleyDamage, Radius = BeaconkeeperRule.VolleyWidth,
            Cooldown = BeaconkeeperRule.VolleyCooldown, Duration = 0f, Amount = BeaconkeeperRule.VolleyLength
        };

        // Data/Abilities/Ability_ScatterShot.asset: 25 (scaled) to every enemy within 3, each 50 % slower for 2 s, every 16 s.
        public static HeroAbility ScatterShot() => new HeroAbility
        {
            Kind = AbilityKind.ScatterShot, Damage = BeaconkeeperRule.ScatterDamage, Radius = BeaconkeeperRule.ScatterReach,
            Cooldown = BeaconkeeperRule.ScatterCooldown, Duration = BeaconkeeperRule.ScatterSeconds, Amount = BeaconkeeperRule.ScatterSlow
        };

        // A new hero's kit and its research levers, each default the design's (docs/69). Read by the simulation alone.
        internal sealed class NewHeroKit
        {
            public NewHero Hero;
            // The body: the walk against the foundry's (1 for none) and the plate on HeroStats' armour pool.
            public float WalkFactor = 1f;
            public float Armor;
            // The passive on its signature weapon (the design), on every weapon the hero carries (the research's lever), or
            // off (the hero without it).
            public bool PassiveOnEveryWeapon;
            public bool PassiveOff;
            // The Bastion: Retort's threshold and share, and the pilot holding its ground (no kite) while its health is at
            // least HoldShare of its maximum.
            public float RetortThreshold = BastionRule.RetortThreshold;
            public float RetortShare = BastionRule.RetortShare;
            public bool HoldsGround;
            public float HoldShare = BastionRule.HoldShare;
            // Research: the Bastion holds its ground at the gate boss too (the design kites it).
            public bool HoldsAtTheGateBoss;
            // What a gate boss takes of the passive's extra (each hero's own rule's: half), and of Signal Flare's mark (the
            // Beaconkeeper's BossShare as built; apart since docs/70 section 17's research: the "boss" word sets both).
            public float BossShare = .5f;
            public float MarkBossShare = .5f;
            // docs/82: what a gate boss takes of the hero's signature - handed to it as the loadout hands every weapon its own
            // share (the Sword's 1.5, WardenRule.GateBossShareOf), so each of its landings and what the passive reads from a
            // landing (the kindling, the mark) carry it - and of the damage of its skills 1-3 (skill 1's and skills 2-3's own
            // strikes, in the run's one damage path). At 1 nothing is read: every hero's but the Beaconkeeper's, whose two are
            // BeaconkeeperRule's.
            public float SignatureBossShare = 1f;
            public float SkillsBossShare = 1f;
            // The Voltwright: Conductive's jumps, reach and share, and the jumps Overclock adds.
            public int ArcJumps = VoltwrightRule.ArcJumps;
            public float ArcReach = VoltwrightRule.ArcReach;
            public float ArcShare = VoltwrightRule.ArcShare;
            public int OverclockJumps = VoltwrightRule.OverclockJumps;
            // The Beaconkeeper: Beacon's aim, its kindling's cap and share, and Signal Flare's splash.
            public BeaconAim Aim = BeaconAim.Heavy;
            public int KindleStacks = BeaconkeeperRule.KindleStacks;
            public float KindleShare = BeaconkeeperRule.KindleShare;
            public float FlareSplash = BeaconkeeperRule.FlareSplash;
            public float FlareSplashDamage = BeaconkeeperRule.FlareSplashDamage;
            // A research skill in skill 2's or 3's slot (null as designed: Ground Out alone is left, docs/69 5.8), played from the
            // run's start as if forged, as docs/57's phase 2 read its six. Every hero's built skills 2 and 3 are AbilityKinds
            // carried by FoundryLevers.Skills (SkillsOf): the Bastion's and the Beaconkeeper's since 2026-12-08, the Voltwright's
            // since 2026-12-09.
            public KitSkill Skill2;
            public KitSkill Skill3;

            public static NewHeroKit ForBastion() => new NewHeroKit
            {
                Hero = NewHero.Bastion, WalkFactor = BastionRule.WalkFactor, Armor = BastionRule.PlateArmor, HoldsGround = true,
                BossShare = BastionRule.RetortBossShare
            };

            public static NewHeroKit ForVoltwright() => new NewHeroKit { Hero = NewHero.Voltwright, BossShare = VoltwrightRule.ArcBossShare };

            public static NewHeroKit ForBeaconkeeper() => new NewHeroKit
            {
                Hero = NewHero.Beaconkeeper, BossShare = BeaconkeeperRule.KindleBossShare, MarkBossShare = BeaconkeeperRule.MarkBossShare,
                SignatureBossShare = BeaconkeeperRule.SignatureBossShare, SkillsBossShare = BeaconkeeperRule.SkillsBossShare
            };

            // The hero's walk: the foundry's pace, or its share of it through BastionRule.Walk's one body.
            public float Pace(float pace) => WalkFactor == 1f ? pace : BastionRule.Walk(pace, WalkFactor);

            public NewHeroKit Copy()
            {
                var copy = (NewHeroKit)MemberwiseClone();
                copy.Skill2 = Skill2?.Copy();
                copy.Skill3 = Skill3?.Copy();
                return copy;
            }
        }

        internal sealed partial class FoundryHero
        {
            // docs/69's new heroes' kit; null for the Vanguard, Ilya and the Riftblade, whose runs it leaves as they were.
            public NewHeroKit Kit;
        }

        internal sealed partial class FoundryLevers
        {
            // docs/69's roster interplay (research, off): the new heroes standing on the roster beside the shipped two (and
            // the Riftblade with RiftbladeOnRoster), by FoundryHero.Id - their signatures leave every other hero's cards
            // (RosterSignaturesFor, WeaponRoster.Signatures' one body). Null, none: the default batch reads nothing new.
            public string[] NewHeroesOnRoster;

            // docs/70 section 17's research (2026-12-10): what a gate boss takes of the Beaconkeeper's Piercing Volley and
            // Scatter Shot, each in place of her kit's one share of her skills (NewHeroKit.SkillsBossShare; null keeps it),
            // through BeaconkeeperRule.OnGateBoss's one body. Read only by a run carrying her skills 2 and 3.
            public float? VolleyBossShare;
            public float? ScatterBossShare;
        }

        // The roster heroes the research names, in the scene's order: the shipped two, the Riftblade, then the new heroes it
        // names (docs/69).
        public static FoundryHero[] RosterHeroes(bool riftblade, string[] newHeroes)
        {
            var heroes = new List<FoundryHero>(RosterHeroes(riftblade));
            if (newHeroes != null)
                foreach (FoundryHero hero in NewHeroes())
                    if (Array.IndexOf(newHeroes, hero.Id) >= 0)
                        heroes.Add(hero);
            return heroes.ToArray();
        }

        internal sealed partial class FoundryResult
        {
            // docs/69's new heroes on this floor (0 for every other hero). What the hero's armour kept off (all of it, and
            // Molten Guard's share of it); the retort's bank, flares and their damage; the arcs and theirs; the kindled shots
            // and their extra; Signal Flare's own damage, its mark's extra, and the enemies felled while marked; the
            // enemies the passives' extra landings felled; Overclock's seconds and Molten Guard's.
            public float ArmorPrevented;
            public float GuardKitPrevented;
            public float RetortBanked;
            public int RetortFlares;
            public float RetortDealt;
            public int ArcJumps;
            public float ArcDealt;
            public int KindledShots;
            public float KindleDealt;
            public float FlareDealt;
            public float MarkDealt;
            public int MarkedKills;
            public int PassiveKills;
            public float OverclockSeconds;
            public float GuardKitSeconds;
            // The research skills 2 and 3: the enemies they dazed and slowed (an enemy a press or a tick each). Groundbreak's
            // too, and the halo's bank it cashed (docs/69 section 12).
            public int KitDazed;
            public int KitSlowed;
            public float RetortCashed;
        }

        private sealed partial class Foe
        {
            // Signal Flare's mark (docs/69): the run second it ends.
            public float BeaconUntil = float.NegativeInfinity;
        }

        private sealed partial class FoundryRun
        {
            // The kit (null for every other hero) and its state: the halo's bank, the Bow's kindling a slot, Molten Guard's
            // armour on, the research skills' clocks, the pilot's notice of each moment, Ground Out's dash, a passive landing in
            // progress (no landing of its weapon's own) and the chain's struck enemies.
            private NewHeroKit _kit;
            private RetortState _retort;
            private KindleState[] _kindles;
            private bool _kitGuardOn;
            private KitSkill[] _kitSkills;
            private ActiveClock[] _kitClocks;
            private float[] _kitSkillSince;
            private float _kitSince = float.NaN;
            private HeroDash _kitDash;
            private bool _kitDashPressed;
            private float _kitDashX;
            private float _kitDashY;
            private bool _kitTick;
            private readonly List<Foe> _arcStruck = new List<Foe>(8);
            private readonly List<float> _arcX = new List<float>(8);
            private readonly List<float> _arcY = new List<float>(8);
            private readonly List<IDamageable> _kitTargets = new List<IDamageable>();

            // CombatSetup for a kit hero, after the skills: its passive's state and its research skills. Nothing for any
            // other hero.
            private void BuildKit()
            {
                _kit = _heroDefinition.Kit;
                if (_kit == null)
                    return;
                if (_kit.Hero == NewHero.Bastion)
                    _retort = new RetortState(_kit.RetortThreshold);
                if (_kit.Hero == NewHero.Beaconkeeper)
                    _kindles = new KindleState[WeaponLoadout.MaxSlots];
                // docs/82's share of the signature on a gate boss, after the gear handed every weapon its shares
                // (GearStats.Apply), through the loadout's one body, as the scene's BeaconkeeperKit.TakeUp; at 1 nothing is
                // touched.
                if (_kit.SignatureBossShare != 1f)
                    _loadout.Primary.GateBossShare = WeaponLoadout.ShareOf(_loadout.Primary.GateBossShare, _kit.SignatureBossShare);
                if (_kit.Skill2 == null && _kit.Skill3 == null)
                    return;
                _kitSkills = new[] { _kit.Skill2, _kit.Skill3 };
                _kitClocks = new ActiveClock[2];
                _kitSkillSince = new[] { float.NaN, float.NaN };
                for (int i = 0; i < 2; i++)
                {
                    if (_kitSkills[i] == null || _kitSkills[i].Kind == KitSkillKind.None)
                    {
                        _kitSkills[i] = null;
                        continue;
                    }
                    _kitClocks[i] = new ActiveClock(_kitSkills[i].Cooldown);
                    if (_kitSkills[i].Kind == KitSkillKind.GroundOut)
                        _kitDash = new HeroDash(_kitSkills[i].Reach, _kitSkills[i].Seconds);
                }
            }

            // Whether the kit's passive rides on the weapon in this slot: the signature (slot 0, the hero's own) as designed,
            // every weapon with the research's lever, none with it off.
            private bool PassiveOn(int slot) =>
                _kit != null && !_kit.PassiveOff && (_kit.PassiveOnEveryWeapon || _loadout.At(slot).WeaponId == _heroDefinition.Weapon.Id);

            // A weapon's target (AttackController's Acquire): the nearest within reach - or, for the Beaconkeeper's Bow
            // (Beacon), the heaviest elite or gate boss within it while one stands there (the research's lever: the heaviest
            // enemy of any kind), else the nearest.
            private Foe KitAcquire(int slot, float reach)
            {
                if (_kit.Hero != NewHero.Beaconkeeper || _kit.Aim == BeaconAim.Nearest || !PassiveOn(slot))
                    return Acquire(reach);
                if (_kit.Aim == BeaconAim.Heaviest)
                    return AcquireHeaviest(reach);
                return HeavyBeyond(0f, reach) ?? Acquire(reach);
            }

            // A weapon's cooldown step: Overclock's faster tick while it holds, the frame's otherwise.
            private float KitWeaponStep()
            {
                if (_ability == null || _ability.Kind != AbilityKind.Overclock || !_ability.IsActive)
                    return Step;
                return VoltwrightRule.OverclockStep(Step, _ability.Amount);
            }

            // What a hit's armour keeps off it, read before it lands: the Bastion's alone (its bank).
            private float KitPrevented(DamageContext context) =>
                _retort != null && !_heroHealth.Guarded ? BastionRule.Prevented(context.Amount, _heroHealth.DamageReduction) : 0f;

            // The hit landed: what its armour kept off goes to the halo's bank, Molten Guard's share counted apart.
            private void BankRetort(DamageContext context, float prevented)
            {
                _result.ArmorPrevented += prevented;
                if (_kitGuardOn && _heroStats.GuardArmor > 0f)
                {
                    float armour = _heroStats.Armor;
                    _result.GuardKitPrevented += prevented - BastionRule.Prevented(context.Amount, armour / (armour + HeroStats.ArmorSoftness));
                }
                if (_kit.PassiveOff)
                    return;
                _retort.Add(prevented);
                _result.RetortBanked += prevented;
            }

            // After a strike of a weapon its passive rides on (HeroAttacks): the retort's flare, the arcs, the kindling.
            // targetX, targetY: where the strike's target stood as it was struck.
            private void KitStruck(int slot, WeaponRuntime weapon, Foe target, float targetX, float targetY)
            {
                if (!PassiveOn(slot))
                    return;
                switch (_kit.Hero)
                {
                    case NewHero.Bastion:
                        if (!_retort.IsReady)
                            return;
                        float flare = BastionRule.FlareDamage(_retort.Release(), _kit.RetortShare);
                        _result.RetortFlares++;
                        _result.RetortDealt += KitLand(target, BastionRule.OnGateBoss(flare, target.GateBoss, _kit.BossShare));
                        for (int i = 0; i < _nearby.Count; i++)
                        {
                            var foe = (Foe)_nearby[i];
                            if (!ReferenceEquals(foe, target))
                                _result.RetortDealt += KitLand(foe, BastionRule.OnGateBoss(flare, foe.GateBoss, _kit.BossShare));
                        }
                        return;
                    case NewHero.Voltwright:
                        Arcs(weapon, target, targetX, targetY);
                        return;
                    case NewHero.Beaconkeeper:
                        if (_kindles[slot] == null)
                            _kindles[slot] = new KindleState(_kit.KindleStacks);
                        int stacks = _kindles[slot].Shot(target);
                        if (stacks <= 0)
                            return;
                        _result.KindledShots++;
                        _result.KindleDealt += KitLand(target, BeaconkeeperRule.OnGateBoss(
                            BeaconkeeperRule.KindleExtra(weapon.LastLanding, stacks, _kit.KindleShare), target.GateBoss, _kit.BossShare));
                        return;
                }
            }

            // Conductive: the shell's target and every enemy its blast struck conduct; each jump takes the living enemy
            // nearest any conductor within the arc's reach, the earlier on a tie, never one struck by the shell or an arc of
            // it, which conducts in turn; each takes its share of the shell's landing. Overclock adds its jumps.
            private void Arcs(WeaponRuntime weapon, Foe target, float fromX, float fromY)
            {
                int jumps = _kit.ArcJumps;
                if (_ability != null && _ability.Kind == AbilityKind.Overclock && _ability.IsActive)
                    jumps += _kit.OverclockJumps;
                if (jumps <= 0)
                    return;
                float damage = VoltwrightRule.ArcDamage(weapon.LastLanding, _kit.ArcShare);
                if (damage <= 0f)
                    return;
                // The conductors: the shell's target where it stood, and every enemy its blast struck where it stands; each
                // arc's enemy joins them. An arc jumps from the nearest conductor.
                _arcStruck.Clear();
                _arcX.Clear();
                _arcY.Clear();
                _arcStruck.Add(target);
                _arcX.Add(fromX);
                _arcY.Add(fromY);
                for (int i = 0; i < _nearby.Count; i++)
                {
                    var struck = (Foe)_nearby[i];
                    if (ReferenceEquals(struck, target))
                        continue;
                    _arcStruck.Add(struck);
                    _arcX.Add(struck.X);
                    _arcY.Add(struck.Y);
                }
                for (int j = 0; j < jumps; j++)
                {
                    Foe next = null;
                    float best = 0f;
                    for (int i = 0; i < TargetCount; i++)
                    {
                        Foe candidate = TargetAt(i);
                        if (!IsValid(candidate) || _arcStruck.Contains(candidate))
                            continue;
                        float d = float.PositiveInfinity;
                        for (int k = 0; k < _arcX.Count; k++)
                            d = Math.Min(d, ArenaFloor.FloorDistanceSquared(candidate.X, candidate.Y, _arcX[k], _arcY[k]));
                        if (!VoltwrightRule.WithinArc(d, _kit.ArcReach))
                            continue;
                        if (next == null || d < best)
                        {
                            next = candidate;
                            best = d;
                        }
                    }
                    if (next == null)
                        return;
                    _arcStruck.Add(next);
                    _arcX.Add(next.X);
                    _arcY.Add(next.Y);
                    _result.ArcJumps++;
                    _result.ArcDealt += KitLand(next, VoltwrightRule.OnGateBoss(damage, next.GateBoss, _kit.BossShare));
                }
            }

            // A passive's extra landing, as the striking weapon's work but no landing of its own (Attribute reads _kitTick),
            // no proc's: what it took off the enemy.
            private float KitLand(Foe foe, float amount)
            {
                if (amount <= 0f || !IsValid(foe))
                    return 0f;
                WeaponRuntime striking = _strikingWeapon;
                _strikingWeapon = null;
                _kitTick = true;
                _source = DamageSource.Weapon;
                float before = foe.Health.Current;
                foe.ApplyDamage(new DamageContext(amount, _hero));
                _kitTick = false;
                _strikingWeapon = striking;
                return before - foe.Health.Current;
            }

            // Signal Flare's mark on a landing of the hero's weapons (FoeDamaged, where Sever's is read): its share more, and
            // that share of what lands the ability's work (severShare's split).
            private DamageContext BeaconMarked(Foe foe, DamageContext context, out float share)
            {
                float marked = BeaconkeeperRule.MarkedDamage(context.Amount,
                    BeaconkeeperRule.OnGateBoss(_ability.Amount, foe.GateBoss, _kit.MarkBossShare));
                share = marked > 0f ? (marked - context.Amount) / marked : 0f;
                return new DamageContext(marked, context.Source, context.IsCritical);
            }

            // The ability's place in the frame (after its cooldown ticked): Molten Guard's armour off as its seconds run out,
            // the seconds each effect held, the research skills' clocks, and the slows and dazes they laid.
            private void TickKit()
            {
                bool held = _revealHold;
                if (_ability != null && _ability.IsActive && !held)
                {
                    if (_ability.Kind == AbilityKind.Overclock)
                        _result.OverclockSeconds += Step;
                    else if (_ability.Kind == AbilityKind.Guard)
                        _result.GuardKitSeconds += Step;
                }
                if (_kitGuardOn && (_ability == null || !_ability.IsActive))
                {
                    _kitGuardOn = false;
                    _heroStats.SetGuardArmor(0f);
                }
                if (_kitSkills == null)
                    return;
                if (!held)
                    for (int i = 0; i < 2; i++)
                        _kitClocks[i]?.Tick(Step);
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

            // An enemy fell (FoeDied): to a passive's extra landing, or while Signal Flare's mark held on it.
            private void KitFoeFell(Foe foe)
            {
                if (_kitTick)
                    _result.PassiveKills++;
                if (foe.BeaconUntil > _seconds)
                    _result.MarkedKills++;
            }

            // The research's Ground Out at the walk step, as the Rush's: a press begins along its heading and, while it
            // travels, moves the hero its step. False when the walk is the stick's (every other hero, always).
            private bool KitWalk()
            {
                if (_kitDash == null)
                    return false;
                if (_kitDashPressed)
                {
                    _kitDashPressed = false;
                    _kitDash.Begin(_kitDashX, _kitDashY);
                }
                if (!_kitDash.IsDashing)
                    return false;
                _kitDash.Move(_heroMotion, Map, Step);
                return true;
            }

            private void KitStopDash()
            {
                _kitDashPressed = false;
                _kitDash.Stop();
            }

            // The Bastion holds its ground in the crowd - no kite - while its health holds (BastionRule.HoldsGround).
            private bool KitHoldsGround() =>
                _kit != null && _kit.HoldsGround &&
                BastionRule.HoldsGround(_heroHealth.Current, _heroHealth.Maximum, _kit.HoldShare, !_kit.HoldsAtTheGateBoss && GateBoss != null);

            // ---------------------------------------------------------------------------------------------------------
            // The pilot's presses
            // ---------------------------------------------------------------------------------------------------------

            // Skill 1 by its hero's rule, for every cohort that uses the ability (as the Forge Burst's), and the research
            // skills 2 and 3 in docs/57's manner. A realistic pilot presses a reaction after the moment came; never while the
            // boss's reveal holds the fight.
            private void PilotKit()
            {
                if (_kitSkills != null)
                    PilotKitSkills();
                if (_ability == null || !_ability.IsReady || !_heroHealth.IsAlive || _revealHold)
                {
                    _kitSince = float.NaN;
                    return;
                }
                bool boss = false;
                bool moment;
                switch (_ability.Kind)
                {
                    case AbilityKind.Guard:
                        bool blowDue = BlowComing(_ability.Duration);
                        boss = blowDue;
                        moment = BastionRule.GuardsNow(CountWithin(_ability.Radius), _seconds - _lastHeroHit <= SkillFootwork.BlowMemory,
                            _heroHealth.Current, _heroHealth.Maximum, blowDue);
                        break;
                    case AbilityKind.Overclock:
                    {
                        float reach = _loadout.Primary != null ? _loadout.Primary.TargetReach : _ability.Radius;
                        Foe gate = GateBoss;
                        moment = VoltwrightRule.OverclocksNow(CountWithin(reach),
                            gate != null && IsValid(gate) && SkillRule.Within(gate.X, gate.Y, HeroX, HeroY, reach));
                        break;
                    }
                    case AbilityKind.Flare:
                        moment = BeaconkeeperRule.FlaresNow(HeavyWithin(_ability.Radius), CountWithin(_ability.Radius));
                        break;
                    default:
                        moment = false;
                        break;
                }
                if (!moment)
                {
                    _kitSince = float.NaN;
                    return;
                }
                if (float.IsNaN(_kitSince))
                    _kitSince = _seconds;
                if (_realism != null && !Perceived(_kitSince, boss ? _realism.MarkReaction : _realism.FoeReaction))
                    return;
                _kitSince = float.NaN;
                UseKitAbility();
            }

            // An elite or the gate boss standing within reach of the hero.
            private bool HeavyWithin(float reach)
            {
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && (foe.Elite || foe.GateBoss) && SkillRule.Within(foe.X, foe.Y, HeroX, HeroY, reach))
                        return true;
                }
                return false;
            }

            // AbilityController.TryUse for a kit hero's skill 1.
            private void UseKitAbility()
            {
                if (!_ability.TrySpend())
                    return;
                _result.AbilityUses++;
                if (_trace != null)
                    Emit($"ability_used room={_roomIndex + 1} kind={_ability.Kind} hp={N(_heroHealth.Current)}");
                switch (_ability.Kind)
                {
                    case AbilityKind.Guard:
                        _kitGuardOn = true;
                        _heroStats.SetGuardArmor(_ability.Amount);
                        break;
                    case AbilityKind.Flare:
                        Flare();
                        break;
                }
            }

            // Signal Flare: the heaviest enemy within its reach takes its damage (scaled by the hero's first weapon) and the
            // enemies within its splash of it the splash's, all the ability's work; then it is marked for the flare's seconds.
            private void Flare()
            {
                Foe target = AcquireHeaviest(_ability.Radius);
                if (target == null)
                    return;
                WeaponRuntime first = _loadout.Primary;
                float scale = first != null ? SkillRule.Scaled(1f, first.Damage, first.BaseDamage) : 1f;
                CollectNear(target, _kit.FlareSplash, _kitTargets);
                _source = DamageSource.Ability;
                float before = target.Health.Current;
                target.ApplyDamage(new DamageContext(SkillRule.Scaled(_ability.Damage, first != null ? first.Damage : 1f,
                    first != null ? first.BaseDamage : 1f), _hero));
                _result.FlareDealt += before - target.Health.Current;
                for (int i = 0; i < _kitTargets.Count; i++)
                {
                    var foe = (Foe)_kitTargets[i];
                    if (!IsValid(foe))
                        continue;
                    float was = foe.Health.Current;
                    _source = DamageSource.Ability;
                    foe.ApplyDamage(new DamageContext(BeaconkeeperRule.Splash(_kit.FlareSplashDamage, scale), _hero));
                    _result.FlareDealt += was - foe.Health.Current;
                }
                _kitTargets.Clear();
                if (IsValid(target))
                    target.BeaconUntil = _seconds + _ability.Duration;
            }

            // The research skills 2 and 3, each pressed at its moment: a cohort that times the skills by its kind's rule, the
            // clumsy one on cooldown with an enemy within its reach.
            private void PilotKitSkills()
            {
                bool hold = !_heroHealth.IsAlive || _revealHold;
                AutopilotCohort cohort = _levers.Cohort;
                for (int i = 0; i < 2; i++)
                {
                    KitSkill skill = _kitSkills[i];
                    if (skill == null)
                        continue;
                    float hx = 0f, hy = 0f;
                    bool boss = false;
                    bool dash = skill.Kind == KitSkillKind.GroundOut;
                    bool moment = !hold && _kitClocks[i].IsReady && !(dash && (_kitDash.IsDashing || _kitDashPressed || Planted)) &&
                                  (cohort.TimesTheSkills ? KitTimed(skill, out hx, out hy, out boss) : KitOnCooldown(skill, out hx, out hy));
                    if (!moment)
                    {
                        _kitSkillSince[i] = float.NaN;
                        continue;
                    }
                    if (float.IsNaN(_kitSkillSince[i]))
                        _kitSkillSince[i] = _seconds;
                    if (_realism != null && !Perceived(_kitSkillSince[i], boss ? _realism.MarkReaction : _realism.FoeReaction))
                        continue;
                    _kitSkillSince[i] = float.NaN;
                    UseKitSkill(i, hx, hy);
                }
            }

            // The timing cohorts' moments (docs/69's proposals): a crowd or an elite in reach for the slams and the ring; a
            // heavy target beyond the halo's circle for the throws; out of a surround for the leap.
            private bool KitTimed(KitSkill skill, out float hx, out float hy, out bool boss)
            {
                hx = hy = 0f;
                boss = false;
                switch (skill.Kind)
                {
                    case KitSkillKind.GroundOut:
                    {
                        float x = HeroX, y = HeroY;
                        if (!SkillFootwork.Surrounded(CountWithin(SkillFootwork.EscapeReach), _heroHealth.Current, _heroHealth.Maximum))
                            return false;
                        AutopilotCohort cohort = _levers.Cohort;
                        bool glowing = GlowSeen();
                        return Threat(cohort, x, y, out float tx, out float ty) && KiteHeading(cohort, x, y, tx, ty, glowing, out hx, out hy);
                    }
                    default:
                        return false;
                }
            }

            // An elite or the gate boss between inner and reach of the hero (SkillRule.WithinBand): the heaviest, the nearest on
            // a tie. The Beacon's aim and the throws' target (docs/69's Halo Cast and Piercing Volley; AbilityController's
            // Throw and DevelopmentAutopilot read the same bodies).
            private Foe HeavyBeyond(float inner, float reach)
            {
                Foe best = null;
                float bestDistance = 0f;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !(foe.Elite || foe.GateBoss))
                        continue;
                    float d = ArenaFloor.FloorDistanceSquared(foe.X, foe.Y, HeroX, HeroY);
                    if (!SkillRule.WithinBand(d, inner, reach))
                        continue;
                    if (BeaconkeeperRule.Heavier(foe.Health.Maximum, d, best != null, best != null ? best.Health.Maximum : 0f, bestDistance))
                    {
                        best = foe;
                        bestDistance = d;
                    }
                }
                return best;
            }

            // The clumsy pilot: on cooldown with an enemy within the skill's reach - the leap away from the nearest.
            private bool KitOnCooldown(KitSkill skill, out float hx, out float hy)
            {
                hx = hy = 0f;
                float reach = skill.Kind == KitSkillKind.GroundOut ? SkillFootwork.EscapeReach : skill.Radius;
                Foe nearest = Acquire(reach);
                if (nearest == null)
                    return false;
                hx = nearest.X - HeroX;
                hy = nearest.Y - HeroY;
                if (skill.Kind == KitSkillKind.GroundOut)
                {
                    hx = -hx;
                    hy = -hy;
                }
                return true;
            }

            private void UseKitSkill(int index, float hx, float hy)
            {
                KitSkill skill = _kitSkills[index];
                if (!_kitClocks[index].TrySpend())
                    return;
                _result.SkillUses[index]++;
                WeaponRuntime first = _loadout.Primary;
                float damage = first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
                float x = HeroX, y = HeroY;
                switch (skill.Kind)
                {
                    case KitSkillKind.GroundOut:
                        CollectNear(null, x, y, skill.Radius, _kitTargets);
                        for (int i = 0; i < _kitTargets.Count; i++)
                        {
                            var foe = (Foe)_kitTargets[i];
                            KitSkillHit(index, foe, damage);
                            if (IsValid(foe) && !foe.GateBoss)
                            {
                                Touch(foe).Daze(skill.Daze);
                                _result.KitDazed++;
                            }
                        }
                        Normalize(ref hx, ref hy);
                        if (hx == 0f && hy == 0f)
                            hy = -1f;
                        _kitDashPressed = true;
                        _kitDashX = hx;
                        _kitDashY = hy;
                        break;
                }
                _kitTargets.Clear();
            }

            // ---------------------------------------------------------------------------------------------------------
            // docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper at the press (UseSkill; built 2026-12-08, the
            // research's bodies of 2026-12-06 moved onto docs/57's path): the scene's AbilityController strikes through the
            // same rules (SkillRule, BastionRule.GroundbreakStrike, RetortState.Cash, SlowState).
            // ---------------------------------------------------------------------------------------------------------

            // The skill's damage at the press: its base scaled by the first weapon's build (SkillRule.Scaled).
            private float SkillDamage(AbilityRuntime skill)
            {
                WeaponRuntime first = _loadout.Primary;
                return first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
            }

            // Groundbreak: the halo's bank cashed (RetortState.Cash; nothing with the research's passive off), and every enemy
            // within its reach struck for the scaled damage plus the bank times the skill's amount, then dazed - a gate boss
            // never.
            private void Slam(int index, AbilityRuntime skill)
            {
                float bank = _retort != null && !_kit.PassiveOff ? _retort.Cash() : 0f;
                _result.RetortCashed += bank;
                float strike = BastionRule.GroundbreakStrike(SkillDamage(skill), bank, skill.Amount);
                CollectNear(null, HeroX, HeroY, skill.Radius, _kitTargets);
                for (int i = 0; i < _kitTargets.Count; i++)
                {
                    var foe = (Foe)_kitTargets[i];
                    KitSkillHit(index, foe, strike);
                    if (IsValid(foe) && !foe.GateBoss)
                    {
                        Touch(foe).Daze(skill.Duration);
                        _result.KitDazed++;
                    }
                }
                _kitTargets.Clear();
            }

            // Scatter Shot: every enemy within its reach struck for the scaled damage (a gate boss its share of it, FoeDamaged,
            // or FoundryLevers.ScatterBossShare's), then slowed by its share for its seconds (half on a gate boss,
            // SkillRule.SlowOn).
            private void Scatter(int index, AbilityRuntime skill)
            {
                float damage = SkillDamage(skill);
                CollectNear(null, HeroX, HeroY, skill.Radius, _kitTargets);
                for (int i = 0; i < _kitTargets.Count; i++)
                {
                    var foe = (Foe)_kitTargets[i];
                    KitSkillHit(index, foe, damage, _runLevers.ScatterBossShare);
                    if (IsValid(foe))
                    {
                        Touch(foe).ApplySlow(SkillRule.SlowOn(skill.Amount, foe.GateBoss), skill.Duration);
                        _result.KitSlowed++;
                    }
                }
                _kitTargets.Clear();
            }

            // Halo Cast, Piercing Volley: one capsule at the press along the heading (SkillRule.Heading, LineEnd, OnPath), its
            // length the skill's amount, its half-width its radius; every enemy on it struck for the scaled damage - a gate
            // boss, of Piercing Volley's, its share (FoeDamaged, or FoundryLevers.VolleyBossShare's).
            private void Throw(int index, AbilityRuntime skill, float hx, float hy)
            {
                float damage = SkillDamage(skill);
                float x = HeroX, y = HeroY;
                SkillRule.Heading(hx, hy, out float ux, out float uy);
                float toX = SkillRule.LineEnd(x, ux, skill.Amount), toY = SkillRule.LineEnd(y, uy, skill.Amount);
                _kitTargets.Clear();
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe) && SkillRule.OnPath(foe.X, foe.Y, x, y, toX, toY, skill.Radius))
                        _kitTargets.Add(foe);
                }
                bool volley = skill.Kind == AbilityKind.PiercingVolley;
                for (int i = 0; i < _kitTargets.Count; i++)
                {
                    var foe = (Foe)_kitTargets[i];
                    KitSkillHit(index, foe, damage, volley ? _runLevers.VolleyBossShare : null);
                }
                _kitTargets.Clear();
            }

            // A skill's damage on an enemy: the skill's work (FoeDamaged's Skill, its slot). ownShare: what a gate boss takes of
            // it in place of the kit's share (research), null for the kit's.
            private void KitSkillHit(int index, Foe foe, float damage, float? ownShare = null)
            {
                if (ownShare.HasValue)
                    damage = BeaconkeeperRule.OnGateBoss(damage, foe.GateBoss, ownShare.Value);
                if (!IsValid(foe) || damage <= 0f)
                    return;
                _source = DamageSource.Skill;
                _skillSlot = index;
                _kitSkillShareTaken = ownShare.HasValue;
                foe.ApplyDamage(new DamageContext(damage, _hero));
            }

            // Whether the strike landing now has already taken a share of its own for the gate boss (KitSkillHit).
            private bool _kitSkillShareTaken;
        }
    }
}
