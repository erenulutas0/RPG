using System;
using System.Collections.Generic;

namespace Cryptforge.Arena
{
    // The duel's fixed frame (docs/55 sections 2.2 and 3.2): integers only - health and damage in milli-points, distances
    // in milli-units, 60 ticks a second, chances per mille. Every value here can move a result, so every one is in
    // ArenaRules.Hash.
    public static class DuelRules
    {
        public const int TicksPerSecond = 60;
        // The arena's health stretch for both sides: a run's hero dies to a level-1 foe in 5 s, no duel should.
        public const int HealthScale = 8;
        public const int LimitTicks = 90 * TicksPerSecond;
        // A straight lane, the walls at +-6 units, the fighters entering at +-4.
        public const int Wall = 6_000;
        public const int Entry = 4_000;
        // A kiting weapon steps back once the foe is this much inside its reach.
        public const int KiteSlack = 400;
        // Every hero starts with a 10 % crit so two equal builds are not decided by who swings first; crits strike x2.
        public const int BaseCritPermille = 100;
        public const int CritPercent = 200;
        // BurnRule in the duel's units: 5 stacks at most, a tick every 0.5 s of 3 points a second a stack, every stack's
        // 3 s refreshed by a new one. Flat: it scales with the hero's coefficient and the burn line, not the weapon.
        public const int BurnMaxStacks = 5;
        public const int BurnTickTicks = 30;
        public const int BurnTickMilli = 1_500;
        public const int BurnTicks = 3 * TicksPerSecond;
        // A rank's step on a skill's own number (docs/57 section 4.3).
        public const int RankStepPermille = 60;
        public const int SkillSlots = 3;
        // The careful policy: the Vent waits for this many stacks on the foe; the guard and the ward wait for health under
        // this share with the foe at hand (within its reach plus AtHand).
        public const int VentStacks = 4;
        public const int CarefulHealthPermille = 700;
        public const int AtHand = 500;
        // The Sigil is drawn as the foe comes on (careful: within the caster's reach plus this) or whenever the foe is in
        // the lane's half (bold).
        public const int SigilCarefulReach = 1_000;
        public const int SigilBoldReach = 6_000;
        // Best of three: up to five rounds while rounds draw; still level after five, a draw.
        public const int WinsNeeded = 2;
        public const int MaxRounds = 5;

        // docs/74's passives, read by the six-hero table only (and hashed only into it, SixHeroesHashInto).
        // Quicksilver Stride: after StrideMilli walked and StrideGapTicks since the last, the next strike is a crit x2.
        public const int StrideMilli = 2_500;
        public const int StrideGapTicks = 72;
        // The Bleed: a Daggers crit opens a wound of BleedPermille of its landing; the pool is paid in BleedPayments every
        // BleedEveryTicks, a new wound resetting the payments and keeping the clock (BleedState.Wound).
        public const int BleedPermille = 600;
        public const int BleedPayments = 6;
        public const int BleedEveryTicks = 30;
        // Retort: at RetortBankMilli prevented, the Saw's next strike adds the bank x RetortFlarePermille.
        public const int RetortBankMilli = 4_000;
        public const int RetortFlarePermille = 8_000;
        // The Beacon's kindle: up to KindleMaxStacks, each KindleStepPermille of the shot's landing.
        public const int KindleMaxStacks = 4;
        public const int KindleStepPermille = 150;
        // Phase Dash is pressed with the foe beyond the weapon's reach + DashGap.
        public const int DashGap = 1_000;

        // docs/74 section 11 (task 37), the shared weapons' table only (SharedWeaponsHashInto). The Gravity Anvil's pin: 0.25 s,
        // then the foe is immune to it for 1.8 s (docs/73 task 41, the lead's: GravityAnvilRule.DazeSeconds' 0.8 s on every
        // blow stun-locked a lone foe, and the game never pins a gate boss). Ember Mines (EmberMineRule): a mine at the foe's
        // place (task 41: the lane's "step on it"; the game's ring 1.6 from the wielder never met a kiting foe), armed in
        // 0.3 s, bursting with the foe within 0.8, lying at most 6 s, eight at once.
        public const int PinDazeTicks = 15;
        public const int PinImmuneTicks = 108;
        public const int MineArmTicks = 18;
        public const int MineTriggerMilli = 800;
        public const int MineLifeTicks = 360;
        public const int MineCap = 8;

        internal static void HashInto(ref ulong hash)
        {
            foreach (int value in new[]
                     {
                         TicksPerSecond, HealthScale, LimitTicks, Wall, Entry, KiteSlack, BaseCritPermille, CritPercent,
                         BurnMaxStacks, BurnTickTicks, BurnTickMilli, BurnTicks, RankStepPermille, SkillSlots, VentStacks,
                         CarefulHealthPermille, AtHand, SigilCarefulReach, SigilBoldReach, WinsNeeded, MaxRounds
                     })
                hash = ArenaHash.Mix(hash, value);
        }

        internal static void SixHeroesHashInto(ref ulong hash)
        {
            foreach (int value in new[]
                     {
                         StrideMilli, StrideGapTicks, BleedPermille, BleedPayments, BleedEveryTicks, RetortBankMilli,
                         RetortFlarePermille, KindleMaxStacks, KindleStepPermille, DashGap
                     })
                hash = ArenaHash.Mix(hash, value);
        }

        internal static void SharedWeaponsHashInto(ref ulong hash)
        {
            foreach (int value in new[] { PinDazeTicks, PinImmuneTicks, MineArmTicks, MineTriggerMilli, MineLifeTicks, MineCap })
                hash = ArenaHash.Mix(hash, value);
        }
    }

    // The arena's tunable table: the heroes with their coefficients, the weapons, the six skills, the ranked
    // normalisation (the common + level, the number of lines, each line type's value) and the boons. Versioned and hashed
    // (docs/55 section 3.6): Version is bumped by any change that can move a result; a match stores (Version, Hash), and
    // ArenaBuildTests pins both, so a change made without a bump fails. Current is the shipped table; research makes
    // variants with the With* methods, which keep the version and change the hash.
    public sealed class ArenaRules
    {
        // 1: P0's core (2026-11-18). 2: the training rivals' rung handicaps and the open offers' chance table (docs/55
        // section 10.10, 2026-11-19); no fight between unhandicapped builds moved.
        public const int ShippedVersion = 2;

        public const string Vanguard = "hero_vanguard";
        public const string Ilya = "hero_cinder_arcanist";
        public const string Sword = "weapon_sword";
        public const string Staff = "weapon_staff";
        public const string Daggers = "weapon_daggers";
        public const string ForgeBurst = "ability_forge_burst";
        public const string IronResolve = "ability_iron_resolve";
        public const string ShieldRush = "ability_shield_rush";
        public const string CrucibleVent = "ability_crucible_vent";
        public const string FlameSigil = "ability_flame_sigil";
        public const string CinderWard = "ability_cinder_ward";

        public static readonly ArenaRules Current = Shipped();

        // docs/74: the six heroes' first table, sealed beside Current and kept for what was fought under it; the arena that
        // ships is FirstRelease.
        public const int SixHeroesVersion = 3;
        // docs/74 section 11 (task 37): the six heroes with docs/70's three shared weapons, each hero carrying them.
        public const int SharedWeaponsVersion = 4;
        public const string Riftblade = "hero_riftblade";
        public const string Bastion = "hero_bastion";
        public const string Voltwright = "hero_voltwright";
        public const string Beaconkeeper = "hero_beaconkeeper";
        public const string CinderSaw = "weapon_cinder_saw";
        public const string MagmaMortar = "weapon_magma_mortar";
        public const string ForgeBow = "weapon_forge_bow";
        public const string PhaseDash = "ability_phase_dash";
        public const string QuicksilverFlurry = "ability_quicksilver_flurry";
        public const string MirrorRiposte = "ability_mirror_riposte";
        public const string MoltenGuard = "ability_molten_guard";
        public const string Groundbreak = "ability_groundbreak";
        public const string HaloCast = "ability_halo_cast";
        public const string Overclock = "ability_overclock";
        public const string Barrage = "ability_barrage";
        public const string CoilAnchor = "ability_coil_anchor";
        public const string SignalFlare = "ability_signal_flare";
        public const string PiercingVolley = "ability_piercing_volley";
        public const string ScatterShot = "ability_scatter_shot";

        public static readonly ArenaRules SixHeroes = SixHeroTable();
        public static readonly ArenaRules SharedWeapons = SharedWeaponsTable();

        // docs/80 h6: version 2's fights to the letter, with the open offers' power index counting every line the lane reads.
        // Nothing asks for it but tests and research until the owner takes it; Current stays version 2, so an old save or
        // log reads as it did.
        public const int FullIndexVersion = 5;
        public static readonly ArenaRules FullIndex = FullIndexTable();

        // docs/95 decisions 17, 21 and 24, docs/74 section 15: the arena of the first release - the six heroes, each with its own
        // weapons, the Gravity Anvil and the Searing Lance, a second damage coefficient for each hero on those two, and no Ember
        // Mines until they have a rule of their own here.
        public const int FirstReleaseVersion = 6;
        public static readonly ArenaRules FirstRelease = FirstReleaseTable();

        private ArenaHero[] _heroes;
        private ArenaWeapon[] _weapons;
        private ArenaSkill[] _skills;
        private int[] _rankedLineValues;
        private ArenaBoon[] _boons;
        private int[] _trainingHandicap;
        private int[] _openChance;
        private ArenaPowerWorth[] _powerWorths = new ArenaPowerWorth[0];

        public int Version { get; private set; }
        // The rank every skill plays at, in both modes (docs/57 decision 8: ranked at rank III; ranks are not built yet).
        public int SkillRank { get; private set; }
        // Ranked: every slot's + level, the same for both sides.
        public int RankedLevel { get; private set; }
        // Ranked: how many efsun line types a build picks (distinct types).
        public int RankedLines { get; private set; }
        // Boons dealt to each side every round.
        public int BoonsDealt { get; private set; }
        // A kiting weapon backs off at this share of its speed, per mille: a caster stepping back while it casts is slower
        // than a melee hero coming on, so a kite buys distance, not a whole lane of free strikes.
        public int BackpedalPermille { get; private set; }
        // Ember Memory's burn grows with the build's output bonus (DuelCore's burn tick); false is the run's flat burn,
        // kept as a research variant to show why the arena does not use it.
        public bool BurnScales { get; private set; }
        // The open offers' expected chance (docs/55 section 10.10): per mille, for a gear power ahead of the rival's by 0,
        // OpenChanceStep, 2 x OpenChanceStep ... (a ratio gap in hundredths of a percent: (1 + mine) / (1 + theirs) - 1); a
        // logistic fitted to the open arena's measured curve (ArenaBalanceResearch.OpenOffers), read between the steps.
        public const int OpenChanceStep = 50;
        public ulong Hash { get; private set; }
        // The Conductive stand-in (docs/74 section 6): an arc of this share of a shell's landing on the foe after each shell,
        // one more under Overclock. The six-hero table's only; 0 is no arc.
        public int ArcPermille { get; private set; }
        // docs/74 section 13, research only (no shipped table sets them): what sets an armed mine off, and how near the foe
        // bursts it.
        public MineBurst MinesBurst { get; private set; }
        public int MineTriggerMilli { get; private set; } = DuelRules.MineTriggerMilli;
        // docs/74 section 15: Retort's bank fills on the Bastion's own weapon alone, so with a shared one no flare rides on a
        // strike (as before) and Groundbreak has nothing to cash. The first release's; the older tables fill it on any weapon.
        public bool BankNeedsOwnWeapon { get; private set; }
        // The six heroes' mechanics and fields: version 3 and the tables built on it.
        public bool IsSixHeroes => Version == SixHeroesVersion || IsSharedWeapons;
        public bool IsSharedWeapons => Version == SharedWeaponsVersion || Version == FirstReleaseVersion;
        // Whether these rules know the shared weapons and leave the Ember Mines out (docs/95 decision 21).
        public bool LeavesOutTheMines => IsSharedWeapons && Weapon(EmberMines) == null;
        // docs/73 task 41: a blow turned away (Phase Dash's guard, Mirror Riposte) neither pins, nor dazes, nor slows - the
        // lead's decision, docs/74's "turned away" read as the rule. The six heroes' table (version 3) keeps its own
        // behaviour, a turned Shield Rush or Groundbreak still dazing and a turned Scatter Shot or zone still slowing, so
        // its pins hold. Read from the version, so it needs no hash of its own.
        public bool TurnedBlowsControl => Version == SixHeroesVersion;

        private ArenaRules()
        {
        }

        private void Seal()
        {
            if (RankedLevel < 0 || RankedLevel > ArenaGearTable.MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(RankedLevel));
            if (RankedLines < 0 || RankedLines > ArenaGearTable.MaxLines)
                throw new ArgumentOutOfRangeException(nameof(RankedLines));
            if (BoonsDealt < 0 || BoonsDealt > _boons.Length)
                throw new ArgumentOutOfRangeException(nameof(BoonsDealt));
            if (BackpedalPermille < 0 || BackpedalPermille > 1000)
                throw new ArgumentOutOfRangeException(nameof(BackpedalPermille));
            if (_trainingHandicap.Length == 0 ||
                Array.Exists(_trainingHandicap, h => h < ArenaBuild.MinHandicap || h > ArenaBuild.NoHandicap))
                throw new ArgumentOutOfRangeException(nameof(TrainingHandicap));
            if (ArcPermille < 0 || ArcPermille > 1000)
                throw new ArgumentOutOfRangeException(nameof(ArcPermille));
            if (!IsSixHeroes && (ArcPermille != 0 || Array.Exists(_heroes, h => h.Passive != ArenaPassive.None || h.ReachBonus != 0 || h.PlatePoints != 0)))
                throw new ArgumentException("docs/74's hero fields belong to the six-hero table.", nameof(Heroes));
            if (_openChance.Length < 2 || _openChance[0] != 500)
                throw new ArgumentException("The open chance starts at an even 500.", nameof(OpenChance));
            for (int i = 1; i < _openChance.Length; i++)
            {
                if (_openChance[i] < _openChance[i - 1] || _openChance[i] > 1000)
                    throw new ArgumentException("The open chance rises with the gap, to 1000 at most.", nameof(OpenChance));
            }
            Hash = ComputeHash();
        }

        // A research variant: this table with one change, the same version, its own hash.
        private ArenaRules With(Action<ArenaRules> change)
        {
            var copy = (ArenaRules)MemberwiseClone();
            change(copy);
            copy.Seal();
            return copy;
        }

        // The coefficients (Ilya's damage x0.859, the Staff's x1.023, the Daggers' x0.784; the Vanguard and the Sword the
        // reference) and the ranked line values are the settled medians of ArenaBalanceResearch.Normalisation's
        // calibration loop (docs/55 section 10): each identity even against the field, each line type's carriers even with
        // its non-carriers. An auto-duel is steep - ten per mille of a coefficient moves an identity five to eight points -
        // so they are kept to the per mille.
        private static ArenaRules Shipped()
        {
            var heroes = new[]
            {
                // Hero_Vanguard: 100 health; the Sword to start, the Staff and the Daggers from the Forge.
                new ArenaHero(Vanguard, "Vanguard", 100_000, 50, false, 1000, 1000,
                    new[] { ForgeBurst, IronResolve, ShieldRush }, new[] { Sword, Staff, Daggers }),
                // Hero_CinderArcanist: 90 health, Ember Memory, the Staff only (WeaponShop.OnlyStartingWeapon).
                new ArenaHero(Ilya, "Ilya", 90_000, 50, true, 859, 1000,
                    new[] { CrucibleVent, FlameSigil, CinderWard }, new[] { Staff })
            };
            var weapons = new[]
            {
                // Weapon_*.asset's category numbers: the Sword 18 every 0.8 s at 2.1, cleaving; the Staff 24 every 1.1 s at
                // 2.4, blasting, ranged; the Daggers 7 every 0.3 s at 1.8, every third strike a crit x2.
                new ArenaWeapon(Sword, "Sword", 18_000, 48, 2_100, false, ArenaWeaponPattern.Cleave, 0, 0, 1000),
                new ArenaWeapon(Staff, "Staff", 24_000, 66, 2_400, true, ArenaWeaponPattern.Area, 0, 0, 1023),
                new ArenaWeapon(Daggers, "Daggers", 7_000, 18, 1_800, false, ArenaWeaponPattern.DirectHit, 3, 200, 784)
            };
            var skills = new[]
            {
                // docs/57 section 3, rank I.
                new ArenaSkill(ForgeBurst, "Forge Burst", ArenaSkillKind.Burst, ArenaEffect.ForgeBurst, 20_000, 8, radius: 2_500),
                new ArenaSkill(IronResolve, "Iron Resolve", ArenaSkillKind.Guard, ArenaEffect.IronResolve, 500, 20, durationTicks: 240),
                new ArenaSkill(ShieldRush, "Shield Rush", ArenaSkillKind.Rush, ArenaEffect.ShieldRush, 15_000, 12, radius: 4_000,
                    stunTicks: 30),
                new ArenaSkill(CrucibleVent, "Crucible Vent", ArenaSkillKind.Vent, ArenaEffect.CrucibleVent, 8_000, 14, radius: 3_000),
                new ArenaSkill(FlameSigil, "Flame Sigil", ArenaSkillKind.Sigil, ArenaEffect.FlameSigil, 1_000, 20, radius: 2_500,
                    durationTicks: 300, slowPermille: 400),
                new ArenaSkill(CinderWard, "Cinder Ward", ArenaSkillKind.Ward, ArenaEffect.CinderWard, 200, 20, durationTicks: 120,
                    stacks: 2)
            };
            // The ranked pool, in the gear's hundredths: each line type's common value (damage the reference, the rest
            // calibrated against it); 0 keeps a stat out of the ranked pool. Move speed is out: a chaser keeps up with a
            // kiter by design, so speed buys nothing in the lane (measured: a move-speed line wins under a quarter against a
            // damage line at any value). The ability-cooldown line is out (docs/57 decision 8), and so are the lines with
            // nothing to act on one to one (damage vs elites, area, pickup radius, healing, luck).
            var lines = new int[ArenaGearTable.StatCount];
            lines[(int)ArenaStat.Damage] = 300;
            lines[(int)ArenaStat.AttackSpeed] = 300;
            lines[(int)ArenaStat.CritChance] = 325;
            lines[(int)ArenaStat.MaxHealth] = 300;
            lines[(int)ArenaStat.Armour] = 275;
            lines[(int)ArenaStat.BurnDamage] = 900;
            // Boons of one quality (about one line and a half each), one dealt to each side a round.
            var boons = new[]
            {
                new ArenaBoon("boon_force", "Force", ArenaStat.Damage, 600),
                new ArenaBoon("boon_tempo", "Tempo", ArenaStat.AttackSpeed, 600),
                new ArenaBoon("boon_vitality", "Vitality", ArenaStat.MaxHealth, 600),
                new ArenaBoon("boon_keen", "Keen", ArenaStat.CritChance, 300)
            };
            var rules = new ArenaRules
            {
                Version = ShippedVersion,
                _heroes = heroes,
                _weapons = weapons,
                _skills = skills,
                _rankedLineValues = lines,
                _boons = boons,
                SkillRank = 3,
                RankedLevel = 5,
                RankedLines = 3,
                BoonsDealt = 1,
                BackpedalPermille = 600,
                BurnScales = true,
                _trainingHandicap = TrainingTable(),
                _openChance = OpenChanceTable()
            };
            rules.Seal();
            return rules;
        }

        // docs/74 sections 2-5: the shipped table's heroes, weapons and skills as they are, and the four new heroes with
        // the game's own numbers. Their damage coefficients are 23c's calibration loop's (docs/74 section 10), Nix's turned
        // again since her bleed keeps its clock (section 14): Nix 1.044,
        // Orr 0.175, Tess 0.922, Sable 0.619 - the goals are not all met there; section 10 says by how much.
        private static ArenaRules SixHeroTable()
        {
            ArenaRules shipped = Shipped();
            var heroes = new List<ArenaHero>(shipped._heroes)
            {
                // Nix Vane: 85 health, the Daggers with +0.4 reach, Quicksilver Stride and the Bleed.
                new ArenaHero(Riftblade, "Riftblade", 85_000, 50, false, 1044, 1000,
                    new[] { PhaseDash, QuicksilverFlurry, MirrorRiposte }, new[] { Daggers }, reachBonus: 400,
                    passive: ArenaPassive.Stride),
                // Orr Bramm: 130 health, walks at 0.85 (42.5 has no integer: 42), plate 11, Retort.
                new ArenaHero(Bastion, "Bastion", 130_000, 42, false, 175, 1000,
                    new[] { MoltenGuard, Groundbreak, HaloCast }, new[] { CinderSaw }, platePoints: 11,
                    passive: ArenaPassive.Retort),
                // Tess Coil: 80 health, Conductive (its stand-in).
                new ArenaHero(Voltwright, "Voltwright", 80_000, 50, false, 922, 1000,
                    new[] { Overclock, Barrage, CoilAnchor }, new[] { MagmaMortar }, passive: ArenaPassive.Conductive),
                // Sable Quill: 90 health, the Beacon's kindle.
                new ArenaHero(Beaconkeeper, "Beaconkeeper", 90_000, 50, false, 619, 1000,
                    new[] { SignalFlare, PiercingVolley, ScatterShot }, new[] { ForgeBow }, passive: ArenaPassive.Kindle)
            };
            var weapons = new List<ArenaWeapon>(shipped._weapons)
            {
                // Weapon_CinderSaw: 8 every 0.2 s at 2.0, an aura.
                new ArenaWeapon(CinderSaw, "Cinder Saw", 8_000, 12, 2_000, false, ArenaWeaponPattern.Aura, 0, 0, 1000),
                // Weapon_MagmaMortar: 34 every 1.8 s at 4, a blast; it kites.
                new ArenaWeapon(MagmaMortar, "Magma Mortar", 34_000, 108, 4_000, true, ArenaWeaponPattern.Area, 0, 0, 1000),
                // Weapon_ForgeBow: 25 every 1.2 s at 5, every 4th shot x2; it kites.
                new ArenaWeapon(ForgeBow, "Forge Bow", 25_000, 72, 5_000, true, ArenaWeaponPattern.DirectHit, 4, 200, 1000)
            };
            var skills = new List<ArenaSkill>(shipped._skills)
            {
                // Phase Dash: 3 u in 0.2 s toward the foe, a 0.3 s guard that turns every blow away (StunTicks: the guard).
                new ArenaSkill(PhaseDash, "Phase Dash", ArenaSkillKind.Dash, ArenaEffect.PhaseDash, 0, 9, radius: 3_000,
                    durationTicks: 12, stunTicks: 18),
                new ArenaSkill(QuicksilverFlurry, "Quicksilver Flurry", ArenaSkillKind.Flurry, ArenaEffect.QuicksilverFlurry, 0, 20,
                    radius: 2_200, durationTicks: 180),
                // Mirror Riposte: 1.2 s of every blow turned away, each opening a wound of 60 % on its striker.
                new ArenaSkill(MirrorRiposte, "Mirror Riposte", ArenaSkillKind.Riposte, ArenaEffect.MirrorRiposte, 600, 18,
                    durationTicks: 72),
                // Molten Guard: +200 armour for 3 s.
                new ArenaSkill(MoltenGuard, "Molten Guard", ArenaSkillKind.ArmourGuard, ArenaEffect.MoltenGuard, 200, 12,
                    durationTicks: 180),
                new ArenaSkill(Groundbreak, "Groundbreak", ArenaSkillKind.Groundbreak, ArenaEffect.Groundbreak, 15_000, 16,
                    radius: 2_500, stunTicks: 60),
                new ArenaSkill(HaloCast, "Halo Cast", ArenaSkillKind.Line, ArenaEffect.HaloCast, 32_000, 14, radius: 5_000),
                // Overclock: the weapon's clock x1.6 for 4 s.
                new ArenaSkill(Overclock, "Overclock", ArenaSkillKind.Overclock, ArenaEffect.Overclock, 1_600, 16,
                    radius: 4_000, durationTicks: 240),
                new ArenaSkill(Barrage, "Barrage", ArenaSkillKind.Barrage, ArenaEffect.Barrage, 34_000, 12, radius: 4_000, stacks: 3),
                // Coil Anchor: 2.5 u at her feet for 5 s; every 0.5 s a foe inside is slowed 35 % and takes 4.
                new ArenaSkill(CoilAnchor, "Coil Anchor", ArenaSkillKind.Zone, ArenaEffect.CoilAnchor, 4_000, 20, radius: 2_500,
                    durationTicks: 300, slowPermille: 350),
                // Signal Flare: 25 and a mark for 5 s: her strikes and kindles on it deal +30 % (Stacks: 1300 per mille).
                new ArenaSkill(SignalFlare, "Signal Flare", ArenaSkillKind.Flare, ArenaEffect.SignalFlare, 25_000, 12, radius: 7_000,
                    durationTicks: 300, stacks: 1_300),
                new ArenaSkill(PiercingVolley, "Piercing Volley", ArenaSkillKind.Line, ArenaEffect.PiercingVolley, 62_500, 14,
                    radius: 7_000),
                new ArenaSkill(ScatterShot, "Scatter Shot", ArenaSkillKind.Scatter, ArenaEffect.ScatterShot, 25_000, 16,
                    radius: 3_000, durationTicks: 120, slowPermille: 500)
            };
            var rules = (ArenaRules)shipped.MemberwiseClone();
            rules.Version = SixHeroesVersion;
            rules._heroes = heroes.ToArray();
            rules._weapons = weapons.ToArray();
            rules._skills = skills.ToArray();
            rules.ArcPermille = 250;
            rules.Seal();
            return rules;
        }

        // The worths are ArenaBalanceResearch.OpenWorths' fit (docs/55 section 10.10): the Vanguard's skills gain from a
        // shorter cooldown, Ilya's strikes from the burn; her cooldown line came out at zero within its noise.
        private static ArenaRules FullIndexTable()
        {
            var rules = (ArenaRules)Shipped().MemberwiseClone();
            rules.Version = FullIndexVersion;
            rules._powerWorths = new[]
            {
                new ArenaPowerWorth(Vanguard, 0, 437),
                new ArenaPowerWorth(Ilya, 324, 0)
            };
            rules.Seal();
            return rules;
        }

        public const string GravityAnvil = "weapon_gravity_anvil";
        public const string EmberMines = "weapon_ember_mines";
        public const string SearingLance = "weapon_searing_lance";

        // docs/74 section 11: the six-hero table with docs/70's three shared weapons, which every hero carries beside its
        // own. In the lane: the Anvil a blast that pins (48 every 1.8 s at 3.5); the Mines a field on the lane (34 a burst,
        // a mine every 1.0 s with the foe within 2.4); the Lance a heavy blow at 4 (40 every 1.6 s; it kites) - its line
        // and its +50 % on elites have nothing to strike with one foe and no elite, so the lane plays its blow alone.
        // The coefficients are task 41's calibration over the 26 identities (ArenaSixHeroesResearch.CalibrateTheSharedWeapons,
        // docs/74 section 11): the new heroes' damage (Nix 0.999, turned again in section 14; Tess 0.960, Sable 0.649), Orr's damage
        // set to 0.500 and his health turned to 0.356, and the weapons' damage (the Anvil 0.958, the Mines 1.048, the Lance 1.078). Not every
        // goal is met; the section says by how much.
        private static ArenaRules SharedWeaponsTable()
        {
            ArenaRules six = SixHeroTable();
            var weapons = new List<ArenaWeapon>(six._weapons)
            {
                new ArenaWeapon(GravityAnvil, "Gravity Anvil", 48_000, 108, 3_500, false, ArenaWeaponPattern.Pin, 0, 0, 958, shared: true),
                new ArenaWeapon(EmberMines, "Ember Mines", 34_000, 60, 2_400, false, ArenaWeaponPattern.Mines, 0, 0, 1048, shared: true),
                new ArenaWeapon(SearingLance, "Searing Lance", 40_000, 96, 4_000, true, ArenaWeaponPattern.DirectHit, 0, 0, 1078, shared: true)
            };
            var coefficients = new Dictionary<string, (int damage, int health)>
            {
                { Riftblade, (999, 1000) },
                { Bastion, (500, 356) },
                { Voltwright, (960, 1000) },
                { Beaconkeeper, (649, 1000) }
            };
            var heroes = new List<ArenaHero>();
            foreach (ArenaHero h in six._heroes)
            {
                var carried = new List<string>(h.WeaponIds) { GravityAnvil, EmberMines, SearingLance };
                (int damage, int health) = coefficients.TryGetValue(h.Id, out (int damage, int health) c) ? c : (h.DamagePermille, h.HealthPermille);
                heroes.Add(new ArenaHero(h.Id, h.Name, h.Health, h.SpeedPerTick, h.BurnOnHit, damage, health,
                    new List<string>(h.SkillIds).ToArray(), carried.ToArray(), h.ReachBonus, h.PlatePoints, h.Passive));
            }
            var rules = (ArenaRules)six.MemberwiseClone();
            rules.Version = SharedWeaponsVersion;
            rules._heroes = heroes.ToArray();
            rules._weapons = weapons.ToArray();
            rules.Seal();
            return rules;
        }

        // docs/74 section 15: the shared weapons' table without the Ember Mines, and the second coefficients. Every number is the
        // calibration's of 2026-12-23 (ArenaSixHeroesResearch.TheOpenProposals, "six+nomines+ownbank"): each knob's identities
        // within 0.7 points of even on its seeds. Orr's damage is held at 0.500.
        private static ArenaRules FirstReleaseTable()
        {
            ArenaRules shared = SharedWeaponsTable();
            var coefficients = new Dictionary<string, (int damage, int health, int withShared)>
            {
                { Vanguard, (1000, 1000, 868) },
                { Ilya, (859, 1000, 787) },
                { Riftblade, (1035, 1000, 1120) },
                { Bastion, (500, 365, 1550) },
                { Voltwright, (926, 1000, 884) },
                { Beaconkeeper, (631, 1000, 862) }
            };
            var heroes = new List<ArenaHero>();
            foreach (ArenaHero h in shared._heroes)
            {
                var carried = new List<string>(h.WeaponIds);
                carried.Remove(EmberMines);
                (int damage, int health, int withShared) = coefficients[h.Id];
                heroes.Add(new ArenaHero(h.Id, h.Name, h.Health, h.SpeedPerTick, h.BurnOnHit, damage, health,
                    new List<string>(h.SkillIds).ToArray(), carried.ToArray(), h.ReachBonus, h.PlatePoints, h.Passive, withShared));
            }
            var weapons = new List<ArenaWeapon>();
            foreach (ArenaWeapon w in shared._weapons)
            {
                if (w.Id != EmberMines)
                    weapons.Add(w.Id == GravityAnvil ? w.WithCoefficient(930) : w.Id == SearingLance ? w.WithCoefficient(1050) : w);
            }
            var rules = (ArenaRules)shared.MemberwiseClone();
            rules.Version = FirstReleaseVersion;
            rules.BankNeedsOwnWeapon = true;
            rules._heroes = heroes.ToArray();
            rules._weapons = weapons.ToArray();
            rules.Seal();
            return rules;
        }

        public IReadOnlyList<ArenaHero> Heroes => _heroes;
        public IReadOnlyList<ArenaWeapon> Weapons => _weapons;
        public IReadOnlyList<ArenaSkill> Skills => _skills;
        public IReadOnlyList<ArenaBoon> Boons => _boons;

        // ---- Training rivals and open offers (docs/55 section 10.10) ----

        // The training rivals' handicap by rung, per mille of their damage, bottom rung first: set so that a careful player
        // of a middle build wins about 75 % against the bottom rung, falling to 50 % at the top (no handicap). The shape is
        // even in log-odds - each rung the same step in Elo terms, as the rivals' ratings step evenly by rung - and the
        // measured slope (about 0.037 logits a per mille near even, ArenaBalanceResearch.TrainingRivals) turns it into
        // almost even per mille: 970 at the bottom, 1000 at the top.
        private static int[] TrainingTable() => new[]
        {
            970, 971, 972, 973, 974, 975, 976, 977, 978, 979, 980, 981, 982, 983, 984,
            985, 986, 988, 989, 990, 991, 992, 993, 994, 995, 996, 997, 998, 999, 1000
        };

        // The open offers' expected chance at gaps 0, 0.5 %, ... 10 % (OpenChanceStep); beyond, the last. A logistic,
        // logit = 0.374 x the ratio gap in per cent, fitted to 36 measured cells (four base powers, gaps to 8 %, any identity
        // on either side; ArenaBalanceResearch.OpenOffers): a 2 % gap is about two fights in three.
        private static int[] OpenChanceTable() => new[]
        {
            500, 547, 592, 637, 679, 718, 754, 787, 817, 843, 866, 886, 904, 919, 932, 943, 952, 960, 967, 972, 977
        };

        public int TrainingRungs => _trainingHandicap.Length;

        // A training rival's handicap at a rung (0 the bottom); past the table's ends, its nearest end.
        public int TrainingHandicap(int rung) => _trainingHandicap[Math.Max(0, Math.Min(_trainingHandicap.Length - 1, rung))];

        // The expected chance per mille that a side of gear power `mine` beats one of `theirs` (the gear's power index in
        // hundredths of a percent) in the open arena: the table read at the ratio gap, linear between its steps, mirrored
        // below zero.
        public int OpenChance(int mine, int theirs)
        {
            long gap = (10000L + mine) * 10000 / (10000L + theirs) - 10000;
            bool behind = gap < 0;
            long g = Math.Abs(gap);
            int last = _openChance.Length - 1;
            int chance;
            if (g >= (long)last * OpenChanceStep)
            {
                chance = _openChance[last];
            }
            else
            {
                int step = (int)(g / OpenChanceStep);
                int within = (int)(g % OpenChanceStep);
                chance = _openChance[step] + (_openChance[step + 1] - _openChance[step]) * within / OpenChanceStep;
            }
            return behind ? 1000 - chance : chance;
        }

        // A hero's gear power under these rules, hundredths of a percent: the gear's index, and where the table prices the lines
        // it leaves out, each line's worth to this hero on top.
        public int GearPower(ArenaHero hero, int[] totals)
        {
            int power = ArenaGearTable.Power(totals);
            ArenaPowerWorth worth = Array.Find(_powerWorths, w => w.HeroId == hero.Id);
            if (worth == null)
                return power;
            const long one = 10000;
            long full = one + power;
            full = full * (one + (long)totals[(int)ArenaStat.BurnDamage] * worth.BurnPermille / 1000) / one;
            full = full * (one + (long)totals[(int)ArenaStat.AbilityCooldown] * worth.CooldownPermille / 1000) / one;
            return (int)(full - one);
        }

        public ArenaHero Hero(string id) => Array.Find(_heroes, h => h.Id == id);
        public ArenaWeapon Weapon(string id) => Array.Find(_weapons, w => w.Id == id);
        public ArenaSkill Skill(string id) => Array.Find(_skills, s => s.Id == id);

        // A line type's ranked value in the gear's hundredths; 0 when the type is not in the ranked pool.
        public int RankedLineValue(ArenaStat stat) => _rankedLineValues[(int)stat];

        // Whether a hero may pick this line type in ranked: in the pool, and doing something for it (the burn line only
        // for a hero that burns).
        public bool InRankedPool(ArenaStat stat, ArenaHero hero) =>
            (int)stat >= 0 && (int)stat < ArenaGearTable.StatCount && _rankedLineValues[(int)stat] > 0 &&
            (stat != ArenaStat.BurnDamage || (hero != null && hero.BurnOnHit));

        // The ranked pool for a hero, in the stats' order.
        public List<ArenaStat> RankedPool(ArenaHero hero)
        {
            var pool = new List<ArenaStat>();
            for (int i = 0; i < ArenaGearTable.StatCount; i++)
            {
                if (InRankedPool((ArenaStat)i, hero))
                    pool.Add((ArenaStat)i);
            }
            return pool;
        }

        // What the duel reads of the gear. Damage vs elites, area, pickup radius, healing and luck have nothing to act on
        // in a one-on-one lane; the ability-cooldown line counts only in the open arena (docs/57 decision 8).
        public static bool ArenaReads(ArenaStat stat, ArenaMode mode)
        {
            switch (stat)
            {
                case ArenaStat.Damage:
                case ArenaStat.AttackSpeed:
                case ArenaStat.CritChance:
                case ArenaStat.MaxHealth:
                case ArenaStat.Armour:
                case ArenaStat.BurnDamage:
                case ArenaStat.MoveSpeed:
                    return true;
                case ArenaStat.AbilityCooldown:
                    return mode == ArenaMode.Open;
                default:
                    return false;
            }
        }

        // ---- Research variants: the same version, another hash. ----

        public ArenaRules WithHero(ArenaHero hero) => With(r => r._heroes = Replace(_heroes, hero, h => h.Id == hero.Id));

        public ArenaRules WithWeapon(ArenaWeapon weapon) => With(r => r._weapons = Replace(_weapons, weapon, w => w.Id == weapon.Id));

        public ArenaRules WithRankedLineValue(ArenaStat stat, int hundredths) => With(r =>
        {
            r._rankedLineValues = (int[])_rankedLineValues.Clone();
            r._rankedLineValues[(int)stat] = hundredths;
        });

        public ArenaRules WithRanked(int level, int lines) => With(r =>
        {
            r.RankedLevel = level;
            r.RankedLines = lines;
        });

        public ArenaRules WithBoonsDealt(int boons) => With(r => r.BoonsDealt = boons);

        public ArenaRules WithSkillRank(int rank) => With(r => r.SkillRank = rank);

        public ArenaRules WithBackpedal(int permille) => With(r => r.BackpedalPermille = permille);

        public ArenaRules WithBurnScaling(bool scales) => With(r => r.BurnScales = scales);

        public ArenaRules WithTrainingHandicaps(int[] perRung) => With(r => r._trainingHandicap = (int[])perRung.Clone());

        public ArenaRules WithOpenChance(int[] perStep) => With(r => r._openChance = (int[])perStep.Clone());

        public ArenaRules WithArcPermille(int permille) => With(r => r.ArcPermille = permille);

        public ArenaRules WithMines(MineBurst burst, int triggerMilli) => With(r =>
        {
            if (triggerMilli <= 0)
                throw new ArgumentOutOfRangeException(nameof(triggerMilli));
            r.MinesBurst = burst;
            r.MineTriggerMilli = triggerMilli;
        });

        public ArenaRules WithBankOnOwnWeaponAlone() => With(r => r.BankNeedsOwnWeapon = true);

        private static T[] Replace<T>(T[] items, T item, Predicate<T> match)
        {
            var copy = (T[])items.Clone();
            int index = Array.FindIndex(copy, match);
            if (index < 0)
                throw new ArgumentException("No such entry to replace.", nameof(item));
            copy[index] = item;
            return copy;
        }

        private ulong ComputeHash()
        {
            ulong hash = ArenaHash.Seed;
            hash = ArenaHash.Mix(hash, Version);
            DuelRules.HashInto(ref hash);
            ArenaGearTable.HashInto(ref hash);
            foreach (ArenaHero h in _heroes)
            {
                hash = ArenaHash.Mix(hash, h.Id);
                hash = ArenaHash.Mix(hash, h.Health);
                hash = ArenaHash.Mix(hash, h.SpeedPerTick);
                hash = ArenaHash.Mix(hash, h.BurnOnHit ? 1 : 0);
                hash = ArenaHash.Mix(hash, h.DamagePermille);
                hash = ArenaHash.Mix(hash, h.HealthPermille);
                foreach (string id in h.SkillIds)
                    hash = ArenaHash.Mix(hash, id);
                foreach (string id in h.WeaponIds)
                    hash = ArenaHash.Mix(hash, id);
            }
            foreach (ArenaWeapon w in _weapons)
            {
                hash = ArenaHash.Mix(hash, w.Id);
                foreach (int value in new[] { w.Damage, w.IntervalTicks, w.Reach, w.Kites ? 1 : 0, (int)w.Pattern, w.CritEvery, w.RhythmPercent, w.DamagePermille })
                    hash = ArenaHash.Mix(hash, value);
            }
            foreach (ArenaSkill s in _skills)
            {
                hash = ArenaHash.Mix(hash, s.Id);
                foreach (int value in new[] { (int)s.Kind, (int)s.Effect, s.Power, s.CooldownTicks, s.Radius, s.DurationTicks, s.Stacks, s.SlowPermille, s.StunTicks })
                    hash = ArenaHash.Mix(hash, value);
            }
            foreach (int value in _rankedLineValues)
                hash = ArenaHash.Mix(hash, value);
            foreach (ArenaBoon b in _boons)
            {
                hash = ArenaHash.Mix(hash, b.Id);
                hash = ArenaHash.Mix(hash, (int)b.Stat);
                hash = ArenaHash.Mix(hash, b.Hundredths);
            }
            hash = ArenaHash.Mix(hash, SkillRank);
            hash = ArenaHash.Mix(hash, RankedLevel);
            hash = ArenaHash.Mix(hash, RankedLines);
            hash = ArenaHash.Mix(hash, BoonsDealt);
            hash = ArenaHash.Mix(hash, BackpedalPermille);
            hash = ArenaHash.Mix(hash, BurnScales ? 1 : 0);
            foreach (int value in _trainingHandicap)
                hash = ArenaHash.Mix(hash, value);
            hash = ArenaHash.Mix(hash, OpenChanceStep);
            foreach (int value in _openChance)
                hash = ArenaHash.Mix(hash, value);
            // docs/74: the six-hero table's own fields, mixed in for it alone, so version 2's hash input is today's.
            if (IsSixHeroes)
            {
                DuelRules.SixHeroesHashInto(ref hash);
                // docs/74 section 11: the shared weapons' constants, mixed in for their table alone, so version 3's input stands.
                if (IsSharedWeapons)
                {
                    DuelRules.SharedWeaponsHashInto(ref hash);
                    foreach (ArenaWeapon w in _weapons)
                        hash = ArenaHash.Mix(hash, w.Shared ? 1 : 0);
                }
                foreach (ArenaHero h in _heroes)
                {
                    hash = ArenaHash.Mix(hash, h.ReachBonus);
                    hash = ArenaHash.Mix(hash, h.PlatePoints);
                    hash = ArenaHash.Mix(hash, (int)h.Passive);
                }
                hash = ArenaHash.Mix(hash, ArcPermille);
            }
            // docs/80 h6: the offers' worths, where a table has them.
            foreach (ArenaPowerWorth w in _powerWorths)
            {
                hash = ArenaHash.Mix(hash, w.HeroId);
                hash = ArenaHash.Mix(hash, w.BurnPermille);
                hash = ArenaHash.Mix(hash, w.CooldownPermille);
            }
            if (BankNeedsOwnWeapon)
                hash = ArenaHash.Mix(hash, 7415);
            // docs/74 sections 13 and 15: the second coefficients (the first release's table) and the research options, mixed in
            // only where one is set, so every older table's input stands.
            foreach (ArenaHero h in _heroes)
            {
                if (h.SharedDamagePermille == 0 && h.SharedHealthPermille == 0)
                    continue;
                hash = ArenaHash.Mix(hash, h.Id);
                hash = ArenaHash.Mix(hash, h.SharedDamagePermille);
                hash = ArenaHash.Mix(hash, h.SharedHealthPermille);
            }
            if (MinesBurst != MineBurst.Near || MineTriggerMilli != DuelRules.MineTriggerMilli)
            {
                hash = ArenaHash.Mix(hash, (int)MinesBurst);
                hash = ArenaHash.Mix(hash, MineTriggerMilli);
            }
            return hash;
        }
    }
}
