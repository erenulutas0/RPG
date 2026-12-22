using System;
using Cryptforge.Combat;

namespace Cryptforge.Sound
{
    // Every cue's clip, level and limits (docs/85 section 3's table is this one). Pure.
    public static class SoundBook
    {
        public const string Folder = "Sound/";

        public static readonly int CueCount = Enum.GetValues(typeof(SoundCue)).Length;
        public const int CategoryCount = 5;

        // The voices each category owns, whatever the others do. The crowd's five are the horde's whole share of the ear.
        private static readonly int[] Voices = { 5, 3, 4, 4, 3 };
        private static readonly int[] First = { 0, 5, 8, 12, 16 };
        public const int VoiceCount = 19;

        public static int VoicesOf(SoundCategory category) => Voices[(int)category];
        public static int FirstVoiceOf(SoundCategory category) => First[(int)category];

        // The share of a duck's depth each category takes: the crowd all of it, a danger and the player's own tap none.
        private static readonly float[] Shares = { 1f, .6f, .3f, 0f, 0f };
        public static float DuckShare(SoundCategory category) => Shares[(int)category];

        // The floor's loop under everything, and how far a frozen run takes it down.
        public const float AmbientDb = -19f;
        public const float AmbientFrozenDb = -8f;

        private static readonly SoundSpec[] Specs = Build();

        public static SoundSpec Of(SoundCue cue) => Specs[(int)cue];

        private static SoundSpec[] Build()
        {
            var specs = new SoundSpec[CueCount];
            void Add(SoundCue cue, SoundCategory category, string clip, float level, int priority, float gap, int voices = 1,
                int variants = 1, float pitch = 0f, float jitter = 0f, float duck = 0f, float duckSeconds = 0f, bool freezes = false) =>
                specs[(int)cue] = new SoundSpec
                {
                    Cue = cue, Category = category, Clip = clip, LevelDb = level, Priority = priority, Gap = gap, MaxVoices = voices,
                    Variants = variants, PitchJitter = pitch, LevelJitterDb = jitter, DuckDb = duck, DuckSeconds = duckSeconds,
                    FreezesWithRun = freezes
                };

            const SoundCategory crowd = SoundCategory.Crowd, reward = SoundCategory.Reward, hero = SoundCategory.Hero,
                danger = SoundCategory.Danger, ui = SoundCategory.Interface;

            Add(SoundCue.HitBlade, crowd, "hit_blade", -11f, 1, .07f, 2, 4, 1.5f, 2f);
            Add(SoundCue.HitHeavy, crowd, "hit_heavy", -10f, 1, .09f, 2, 3, 1.5f, 2f);
            Add(SoundCue.HitEmber, crowd, "hit_ember", -11f, 1, .09f, 2, 3, 1.5f, 2f);
            Add(SoundCue.Kill, crowd, "kill", -9f, 2, .055f, 3, 4, 2f, 2f);
            Add(SoundCue.Crit, crowd, "crit", -8f, 3, .11f, 2, 3, 1f, 1f);
            Add(SoundCue.KillBurst, crowd, "kill_burst", -7.5f, 4, .28f, 1, 3, 1f, 1f);

            Add(SoundCue.Coin, reward, "coin", -13f, 1, .06f, 2, 2);
            Add(SoundCue.Shard, reward, "shard", -14f, 1, .06f, 2, 2);
            Add(SoundCue.CardPick, reward, "card_pick", -7f, 3, .12f);
            Add(SoundCue.Chest, reward, "chest", -6f, 3, .2f);
            Add(SoundCue.NewWeapon, reward, "new_weapon", -6f, 4, .2f);
            Add(SoundCue.GateOpen, reward, "gate_open", -5f, 5, .5f, duck: -4f, duckSeconds: 1.4f);
            Add(SoundCue.LevelUp, reward, "level_up", -5f, 6, .5f, duck: -5f, duckSeconds: .8f);

            Add(SoundCue.SkillReady, hero, "skill_ready", -13f, 1, .15f);
            Add(SoundCue.HeroHurt, hero, "hero_hurt", -5f, 3, .13f, 2, 3, 1f, 1f, -3f, .15f);
            Add(SoundCue.LowHealth, hero, "low_health", -3f, 4, 4f, duck: -4f, duckSeconds: 1.2f);
            void Cast(SoundCue cue, string clip, float level) => Add(cue, hero, clip, level, 2, .05f, 1, 1, .4f, 0f, -3f, .25f);
            Cast(SoundCue.CastBurst, "cast_burst", -4f);
            Cast(SoundCue.CastGuard, "cast_guard", -6f);
            Cast(SoundCue.CastRush, "cast_rush", -6f);
            Cast(SoundCue.CastVent, "cast_vent", -5f);
            Cast(SoundCue.CastSigil, "cast_sigil", -7f);
            Cast(SoundCue.CastWard, "cast_ward", -7f);
            Cast(SoundCue.CastDash, "cast_dash", -8f);
            Cast(SoundCue.CastFlurry, "cast_flurry", -7f);
            Cast(SoundCue.CastRiposte, "cast_riposte", -7f);
            Cast(SoundCue.CastOverclock, "cast_overclock", -7f);
            Cast(SoundCue.CastBarrage, "cast_barrage", -4f);
            Cast(SoundCue.CastAnchor, "cast_anchor", -6f);
            Cast(SoundCue.CastGroundbreak, "cast_groundbreak", -4f);
            Cast(SoundCue.CastHalo, "cast_halo", -6f);
            Cast(SoundCue.CastFlare, "cast_flare", -5f);
            Cast(SoundCue.CastVolley, "cast_volley", -6f);
            Cast(SoundCue.CastScatter, "cast_scatter", -6f);

            // No gap and no jitter: a tell is never refused, and it ends with its blow.
            void Tell(SoundCue cue, string clip, float level) => Add(cue, danger, clip, level, 9, 0f, duck: -9f, freezes: true);
            Tell(SoundCue.TellWarden, "tell_warden", -1f);
            Tell(SoundCue.TellRegent, "tell_regent", -1f);
            Tell(SoundCue.TellMyrr, "tell_myrr", -1f);
            Tell(SoundCue.TellAstronomer, "tell_astronomer", -1f);
            Tell(SoundCue.TellNine, "tell_nine", -1f);
            Tell(SoundCue.TellBell, "tell_bell", -1f);
            Tell(SoundCue.TellNineBreath, "tell_nine_breath", 0f);
            Tell(SoundCue.TellAsh, "tell_ash", -3f);
            Tell(SoundCue.TellPit, "tell_pit", -3f);
            void Blow(SoundCue cue, string clip, float level, int priority = 6, float seconds = .3f) =>
                Add(cue, danger, clip, level, priority, 0f, 1, 1, 0f, 0f, -8f, seconds, true);
            Blow(SoundCue.SlamWarden, "slam_warden", 0f);
            Blow(SoundCue.SlamRegent, "slam_regent", 0f);
            Blow(SoundCue.SlamMyrr, "slam_myrr", 0f);
            Blow(SoundCue.SlamAstronomer, "slam_astronomer", 0f);
            Blow(SoundCue.SlamNine, "slam_nine", 0f);
            Blow(SoundCue.BellToll, "bell_toll", 0f, 7, .8f);
            Blow(SoundCue.PitErupt, "pit_erupt", -2f, 5);
            Blow(SoundCue.BossReveal, "boss_reveal", 0f, 8, 1.2f);
            Blow(SoundCue.BossEnrage, "boss_enrage", -1f, 8, .6f);
            Blow(SoundCue.BossFall, "boss_fall", 0f, 8, 1.2f);

            Add(SoundCue.Tap, ui, "ui_tap", -12f, 1, .04f);
            Add(SoundCue.AnvilHold, ui, "anvil_hold", -9f, 2, 0f);
            Add(SoundCue.AnvilStrike, ui, "anvil_strike", -5f, 3, 0f);
            Add(SoundCue.AnvilSuccess, ui, "anvil_success", -5f, 4, 0f);
            Add(SoundCue.AnvilMiss, ui, "anvil_miss", -6f, 4, 0f);
            Add(SoundCue.Defeat, ui, "defeat", -3f, 9, 0f, duck: -9f, duckSeconds: 2.4f);
            Add(SoundCue.Victory, ui, "victory", -3f, 9, 0f, duck: -9f, duckSeconds: 2.4f);
            return specs;
        }

        // A strike's sound by what the weapon does (a daggers' cut, a mortar's blow, a staff's or a saw's embers).
        public static SoundCue HitOf(WeaponBehavior behavior)
        {
            switch (behavior)
            {
                case WeaponBehavior.Area:
                case WeaponBehavior.Aura: return SoundCue.HitEmber;
                case WeaponBehavior.Pierce:
                case WeaponBehavior.Mines: return SoundCue.HitHeavy;
                default: return SoundCue.HitBlade;
            }
        }

        public static SoundCue CastOf(AbilityKind kind)
        {
            switch (kind)
            {
                case AbilityKind.Burst: return SoundCue.CastBurst;
                case AbilityKind.Vent: return SoundCue.CastVent;
                case AbilityKind.Guard: return SoundCue.CastGuard;
                case AbilityKind.Rush: return SoundCue.CastRush;
                case AbilityKind.Sigil: return SoundCue.CastSigil;
                case AbilityKind.Ward: return SoundCue.CastWard;
                case AbilityKind.Dash: return SoundCue.CastDash;
                case AbilityKind.Overclock: return SoundCue.CastOverclock;
                case AbilityKind.Flare: return SoundCue.CastFlare;
                case AbilityKind.Groundbreak: return SoundCue.CastGroundbreak;
                case AbilityKind.HaloCast: return SoundCue.CastHalo;
                case AbilityKind.PiercingVolley: return SoundCue.CastVolley;
                case AbilityKind.ScatterShot: return SoundCue.CastScatter;
                case AbilityKind.QuicksilverFlurry: return SoundCue.CastFlurry;
                case AbilityKind.MirrorRiposte: return SoundCue.CastRiposte;
                case AbilityKind.Barrage: return SoundCue.CastBarrage;
                case AbilityKind.CoilAnchor: return SoundCue.CastAnchor;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        // The floor's loop (Resources/Sound), by the floor's id; null for a floor without one.
        public static string AmbientOf(string floorId)
        {
            switch (floorId)
            {
                case "floor_ember_halls": return Folder + "floor_foundry_1";
                case "floor_quicksilver_vaults": return Folder + "floor_vaults_1";
                case "floor_gloam_gardens": return Folder + "floor_gardens_1";
                case "floor_choir_of_gears": return Folder + "floor_choir_1";
                case "floor_ashen_observatory": return Folder + "floor_observatory_1";
                default: return null;
            }
        }

        public static float Gain(float decibels) => (float)Math.Pow(10.0, decibels / 20.0);
    }
}
