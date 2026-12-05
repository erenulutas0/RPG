using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cryptforge.Art;
using Cryptforge.Progression;

namespace Cryptforge.Combat
{
    // docs/65 step B3: the pure rules of the open map's objectives, read from its layout (OpenMap.Sites) - the successor of
    // P0a's OutworksRule on the court. The design is docs/research/2026-12-05_acik_harita_tasarim_temelleri_TR.md (A the
    // floor's flow and the Bell, D the objectives and the crowd, E the stair; "the design" below), the level design
    // docs/research/2026-12-05_dokumhane_dis_avlulari_gri_kutu_TR.md, and docs/65 sections 3.4 and 5. Every number is a named
    // constant with the design's sweep range beside it, in parentheses; a number the design does not give says so and is a
    // starting value for B6's exploration (docs/65 7.2). OpenPhaseLevers carries each one, so the simulation sweeps them
    // without touching the rule; the scene plays the defaults.
    //
    // Nothing in the shipped game reads any of it yet: the scene takes it in B4, the simulation in B5. Pure: no UnityEngine;
    // Tools/CombatChecks compiles it. Distances go through OutworksRule.Within, one body never inlined; walks through the
    // open map's integer fields (OpenMapNav), so the scene and the simulation cannot part on them.
    public static class OpenPhaseRule
    {
        // ---- The clock (the design's section A) ----------------------------------------------------------------------

        // The Bell rings this long into the phase (its clock: active seconds, frozen through choices as P0a's): the stair
        // opens for everyone, a Keeper still standing withdraws, a running hall wave withdraws, and the swarm rises
        // (OutworksRule's ladder, SwarmDirector). P0a's 1:45 was for the small court. docs/65 B6: 2:55, the sweep's top - the
        // floor's length (4:10-4:50) is out of reach inside the sweep with parity held, and this is its longest (7.5).
        public const float BellSeconds = 175f; // 2:55 (2:25-2:55; B3's 2:40)
        // The horde's state by the phase's clock, as P0a's (no halls are cleared): the introduction, then the middle, then
        // the pressure that holds to the Bell and through it. The design's flow: 0:00-0:30 the introduction (20-35 s),
        // 0:30-1:30 the first card and the Keeper (a middle of 45-70 s), 1:30-2:40 the second loop.
        public const float HordeFrom = 30f; // 0:30 (0:20-0:35)
        public const float PressureFrom = 90f; // 1:30 (1:15-1:45: the introduction and a middle of 45-70 s)

        public static HordeState HordeStateAt(float seconds, float hordeFrom = HordeFrom, float pressureFrom = PressureFrom)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            return seconds < hordeFrom ? HordeState.Ramp : seconds < pressureFrom ? HordeState.Horde : HordeState.Pressure;
        }

        // The horde's experience while the phase runs (docs/65 7.2's first lever; the design's section A: "first the horde's
        // experience share, then the anvils' and chests' count"): a horde enemy - the Bell's swarm too - pays this share of its
        // authored experience (HordeRule.Experience's shape through TunedHordeExperience). The starting value is the shipped
        // horde's own, nothing tuned: P0a's 40 % (OutworksRule.HordeExperienceShare) was for a phase the halls still
        // followed, which the open floor does not have (the design, section A). docs/65 B6 fitted it at 0.3: the Bell's
        // pilots (standing, clumsy) meet the Warden at shipped's picks with the Bell at 2:55. On floor 1 the share pays in
        // steps - a Grunt's or a Runner's 10 rounds to 2 at 0.2, 3 at 0.25-0.34, 4 at 0.35-0.44, 5 at 0.45-0.54; a Cinder
        // Mite's 1 stays 1 - so 0.35 and 0.4 play the same floor (7.5). docs/65 B6b refitted it at 0.2, the shipped horde's
        // own, with the Captain's post after the Forge (7.6): the post and the walk to it under the horde's Pressure pay what
        // 0.3 bought, and at 0.3 the Bell's pilots met the Warden three or four picks over shipped's; at 0.2 every cohort
        // meets it at shipped's picks (the first-card pilot one over).
        public const float HordeExperienceShare = .2f; // (0.2-0.5, docs/65 7.2; B5's 0.2, B6's 0.3)

        // docs/65 B6, the lead's call (c) on farming in place: the horde and the Bell's swarm stop paying experience this long
        // after the Bell (OpenPhase.HordePays). An enemy walking in from then on pays nothing, and the caller takes the pay off
        // those still standing (OpenPhaseEvent.HordePayEnded), so no kill pays from then on; drops already on the ground still
        // count. B5's probe: the camper, standing 90 s past the Bell, earned 1.8 times the careful pilot's experience a minute.
        // B6 fitted 10 s: the Bell's escape (P50 7-17 s) is paid for its first seconds; 0, 10 and 20 move a playing
        // cohort's picks by one at most, and at 10 the camper earns 0.6 of the careful pilot's experience a minute (7.5).
        public const float HordePaysAfterBellSeconds = 10f; // (0-20, the lead's call)

        // ---- The key's route against the Bell's (docs/65 B6, the lead's call (b)) ---------------------------------------

        // Leaving by the stair before the Bell (the Keeper's key) pays this much experience a second of the phase left to the
        // Bell, granted with the swap (BossSwap.TopUpExperience) after the open map's drops are swept: the early exit keeps
        // the time it saves - its reward - and no longer costs the power the Bell's route farms in those seconds. 0 pays
        // nothing (B5). B5's probe: one horde share could not fit both routes - at 0.5 the Bell's pilots met the Warden at
        // parity while the key's were still five or six picks short.
        // B6 fitted 10: the key's pilots (careful, first-card) meet the Warden within a pick of shipped (-1, +1), about
        // 250-340 experience for the 25-35 s they leave before the Bell (7.5). B6b refitted 8 with the share at 0.2 and the
        // Captain's post in (7.6): the careful pilot at shipped's picks, the first-card one a pick over (7 put the careful
        // one a pick under, 9 moved no P50).
        public const float StairTopUpPerSecond = 8f; // experience a second (0-15, B6's sweep; B5's none, B6's 10)

        // The experience the stair's top-up pays for leaving secondsToBell before the Bell at perSecond: rounded, nothing for
        // no time left. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int StairTopUp(float secondsToBell, float perSecond)
        {
            if (float.IsNaN(secondsToBell) || float.IsInfinity(secondsToBell))
                throw new ArgumentOutOfRangeException(nameof(secondsToBell));
            if (float.IsNaN(perSecond) || float.IsInfinity(perSecond) || perSecond < 0f)
                throw new ArgumentOutOfRangeException(nameof(perSecond));
            return secondsToBell > 0f && perSecond > 0f ? (int)((float)(secondsToBell * perSecond) + .5f) : 0;
        }

        // ---- The health the hero brings to the Warden (docs/65 B6, the lead's call (a)) ---------------------------------

        // On an open-map run the court's Forge stands right before the Warden, so Forge_Mend's 40 % put every cohort at full
        // health there (B5's probe: +12 to +44 points against shipped, whose two elite rooms come after the Forge). On the open
        // floor - floor 1 of an open-map run, its Forge after the swap; nowhere else - a Forge's heal option heals this share
        // of the hero's maximum instead (ForgeOptionOnOpenFloor). The Forge stays in the court.
        // B6 fitted 0.1: the key's pilots reach the stair at 0.66-0.71 of their health and meet the Warden within 4 points
        // of shipped's (careful -2 to -3, first-card +2 to +4). The Bell's pilots reach the stair at 0.97-0.99 and meet it
        // at full health whatever the Forge heals: no Mend in (0, 1] brings them to shipped's 0.56-0.88 (7.5). The owner
        // accepted 10 % (2026-12-05), to be refitted only if the health at the Warden left its band with the elite room in:
        // with the Captain's post after the Forge and the share at 0.2 the careful pilot met the Warden 7-8 points under
        // shipped's at 0.1, so B6b refitted 0.15 - careful -4 / -2, first-card +1 / +3 (0.12 left careful at -7 / -5, 0.18
        // put first-card at +4 / +5; 7.6). The card reads "Restore 15%".
        public const float ForgeMendFraction = .15f; // (0.05-0.4, B6's sweep; Forge_Mend's 0.4 shipped, B6's 0.1)
        // The open map's chests' heals (heal, gold, heal by their order): this share of the hero's maximum, where a hall's
        // chest heals ChestRule.HealFraction. The call's second lever, kept at a hall chest's: the chests open early, on a
        // hero at full health - 0.1 against 0.25 changed 8 runs of 2,000, 0 moved the health at the stair 0.006 (7.5).
        public const float ChestHealFraction = ChestRule.HealFraction; // (0-0.25, B6's sweep; a hall chest's 0.25)

        // The Forge's option as the open floor's Forge offers it: a heal option heals mendFraction of the maximum (its id,
        // name and text kept, so the card reads the new share); any other option as authored. One body for the scene's Forge
        // (EncounterController.EnterForge) and the simulation's, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static ForgeOption ForgeOptionOnOpenFloor(ForgeOption option, float mendFraction)
        {
            if (option == null)
                throw new ArgumentNullException(nameof(option));
            if (!(mendFraction > 0f && mendFraction <= 1f))
                throw new ArgumentOutOfRangeException(nameof(mendFraction), "A heal is a fraction in (0, 1].");
            if (option.Effect != ForgeEffect.Heal || option.Amount == mendFraction)
                return option;
            return new ForgeOption(option.Id, option.DisplayName, option.DescriptionFormat, ForgeEffect.Heal, mendFraction);
        }

        // ---- The Keeper (the design's section D; docs/65 section 1.2 row 5 and owner question 2) ------------------------

        // The lead's call on owner question 2 (b): the Keeper first walks on at 1:30, so its key saves only the last 30-45 s
        // and the Bell's swarm - about 1:55 with its 20 s fight (the design's 14-26 s) - and nobody meets the Warden at
        // level 9 (P0a's key at 1:26-1:31, docs/62 12.4). The design's own 0:45 (35-60 s) was for a stair that led to the
        // halls. docs/65 B6: 1:45, the sweep's top, with the Bell at 2:55 - the key still saves the last 40 s or so, and its
        // phase's P10 is 2:16 against 7.2's 2:00 (7.5).
        public const float KeeperSeconds = 105f; // 1:45 (1:15-1:45; B3's 1:30)
        // P0a's aggro (docs/62 2.4: 7 units or struck), read on the open map by walk - the hero's field at the Keeper's node
        // - since a hero across a ledge 7 units off by the line may be 20 off on foot. On flat ground the same.
        public const float KeeperAggroRadius = OutworksRule.KeeperAggroRadius; // 7 (no range in the design)
        // P0a's patrol pace and pay, its Captain at 12 times its health (the design's fight of 20 s, 14-26).
        public const float KeeperPatrolShare = OutworksRule.KeeperPatrolShare; // 0.7 (docs/62 2.4)
        public const float KeeperHealthShare = OutworksRule.KeeperHealthShare; // 12 (P0a's; B6 fits it to the 14-26 s fight)
        // What its Captain pays, times its authored experience (OutworksRule.KeeperExperience): docs/65 B6's second lever of
        // the lead's call (b), since the key's pilots kill it and the Bell's seldom do. P0a's Outworks keeps its own 3.
        public const float KeeperExperienceShare = OutworksRule.KeeperExperienceShare; // 3 (P0a's; 3-15, B6's sweep)
        public const float KeeperGoldShare = OutworksRule.KeeperGoldShare; // 2 (P0a's)
        // A stop counts as reached within this (P0a's waypoint reach: the Captain stops at its reach, 1.6, short of a goal).
        public const float KeeperStopReach = OutworksRule.KeeperWaypointReach; // 2.2
        // The leash: a hunting Keeper the hero has left more than this far behind on foot, for this long, gives up and walks
        // back to the nearest stop of its loop - the open map's horde leash (docs/65 3.4), where the horde retires instead.
        // P0a's small court never left it behind; the open map's hero walks 3.5 against its Captain's 1.4.
        public const float KeeperLeashUnits = OpenMapNav.LeashUnits; // 20 (docs/62 3.3 proposed 18)
        public const float KeeperLeashSeconds = OpenMapNav.LeashSeconds; // 2

        // ---- The Tithe Anvils (the design's section D) ------------------------------------------------------------------

        // Four at the layout's A sites (the design: 4, 3-6). A capture is today's card pick (RunState.GrantBonusUpgrade),
        // as P0a's anvils give; moving inside the ring is allowed; outside it the charge drains at the decay share of the
        // fill rate.
        public const float AnvilRadius = 2.2f; // (1.8-2.5)
        public const float AnvilChargeSeconds = 5f; // (4-6)
        public const float AnvilDecayShare = .5f; // (0.35-0.65)

        // ---- The chests (the design's section D; docs/65 section 5) -----------------------------------------------------

        // Three at the layout's C sites (the design: 3, 2-4), free. One opens once the hero has stayed within ChestReach of
        // it for ChestOpenSeconds; walking inside the reach is fine (the altars' lesson of 2026-10-24: standing still read as
        // nothing happening), stepping out starts it again. What it holds is ChestRule's by the order the phase's chests
        // open (heal, gold, heal - the three halls' chests it replaces) and the run's chest ordinal (the book's draw).
        public const float ChestOpenSeconds = .65f; // (0.4-0.9)
        public const float ChestReach = ChestRule.PickupRadius; // 0.75: a hall chest's reach (no range in the design)

        // ---- The crates and the secret (the design's section D: 8 crates, 5-12; 1 secret, 0-2) --------------------------

        // A crate breaks the frame the hero's feet come within CrateRadius (docs/65 5: walked over, no targeting change) and
        // leaves a small cluster of drops round its centre, each paying a little experience and gold. The design gives the
        // split, not the amounts: exploration (the crates and the secret) 10 % (5-15) of the three halls' experience, and
        // "sweeping crates must never pay better than walking to the boss". These are starting values for B6's fit.
        public const float CrateRadius = .6f; // docs/65 5 (no range in the design)
        public const int CrateDrops = 3; // a crate's cluster (not in the design; 2-4)
        public const int CrateExperience = 2; // a drop's (not in the design; 1-3): 6 a crate, 48 the map's eight
        // docs/65 B6b (the owner's answer 3, 7.6): the floor's checkpoint gold was 64-97 % of shipped's with the Captain's
        // post in, so the crates' gold is a fitted lever (OpenPhaseLevers.CrateGold): 3 a drop puts the first-card and clumsy
        // pilots inside 90-110 % and misses the careful (113 %) and standing (84 %) ones least - no cache lever closes their
        // 29-point gap, which is the chests', the Keeper's and the challenge's gold the standing pilot leaves.
        public const int CrateGold = 3; // a drop's (not in the design; B3's 1 of 0-2, B6b's sweep 1-3): 9 a crate, 72 the map's eight
        // The secret ("a cooled slag niche, opened by walking"): walked onto as a crate is, a larger cluster.
        public const float SecretRadius = .6f; // as a crate's (no range in the design)
        public const int SecretDrops = 5; // (not in the design; 3-8)
        public const int SecretExperience = 2; // a drop's (not in the design; 1-3): 10 the secret
        public const int SecretGold = 3; // a drop's (not in the design; 1-5): 15 the secret (B6b's sweep 3-5: kept)
        // How far round its centre a cluster's drops lie: inside a spawn's margin, so every drop lies on the ground the
        // cache stands on, and inside the drops' pickup reach (DropRule.PickupRadius, 1).
        public const float ClusterScatter = .35f;

        // The cluster's directions, a drop each in turn (the ninth repeats the first): unit offsets as float literals, so
        // no trigonometry runs and the scene and the simulation place every drop to the bit.
        private static readonly float[] ClusterX = { 1f, 0f, -1f, 0f, .70710678f, -.70710678f, -.70710678f, .70710678f };
        private static readonly float[] ClusterY = { 0f, 1f, 0f, -1f, .70710678f, .70710678f, -.70710678f, -.70710678f };

        // Where a cache's drop-th drop lies, round (x, y). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ClusterSpot(float x, float y, int drop, out float dropX, out float dropY)
        {
            if (drop < 0)
                throw new ArgumentOutOfRangeException(nameof(drop));
            int k = drop % ClusterX.Length;
            dropX = x + ClusterX[k] * ClusterScatter;
            dropY = y + ClusterY[k] * ClusterScatter;
        }

        // ---- The hall-wave challenge (the design's section D: 1, 0-2; docs/65 section 5 and section 1.2 row 12) ---------

        // The layout's W: the hero staying in its ring for ChallengeStartSeconds starts one of the floor's hall waves there
        // (walking through never does: at 3.5 units a second the ring's 3.2 across takes 0.9 s); the clear pays the reward.
        // Sealed while the Keeper's pack stands or is due and after the Bell (docs/65 row 12: one wave pack at a time), so the
        // Keeper waits while the challenge runs.
        public const float ChallengeRadius = FoundryMap.RoomSiteRadius; // 1.6: a hall's site (no range in the design)
        public const float ChallengeStartSeconds = 1.5f; // docs/65 5 (not in the design; 1-2)
        // The wave: the floor's ChallengeHall-th combat room's ChallengeWave-th wave - on floor 1 the Slag Gate's first, a
        // Grunt, a Runner and two Cinder Mites at the hall's full strength and pay. The design: "the player starts the wave;
        // it gives a chest or an alternative card".
        public const int ChallengeHall = 2; // floor 1's third combat hall (0-2)
        public const int ChallengeWave = 0; // its first wave
        public const ChallengeReward ChallengeRewardKind = ChallengeReward.Chest; // docs/65 5 (the design: chest or card)

        // ---- The pad (the design's section B; the layout's P) ------------------------------------------------------------

        // P0a's leap (HeroLeap) from the layout's launch to its landing: standing still on the centre (OutworksRule's 0.35)
        // for PadDwellSeconds carries the hero, at P0a's flight time, PadCarry units along the layout's direction - the
        // layout's own data, checked against it. A walk across never launches; the pad stays open through the Bell.
        public const float PadDwellSeconds = .3f; // (0.22-0.40)
        public const float PadCarry = 7f; // (6-9): the layout's (OpenMapLayoutPad.Carry)
        public const float PadSeconds = OutworksRule.PadSeconds; // 0.9 (P0a's; no range in the design)

        // The open map's pads as a HeroLeap flies them: each OpenMapPad from its launch site's stand to its landing site's.
        public static PadSet PadsOf(OpenMap map, float dwellSeconds = PadDwellSeconds)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            int count = map.Pads.Count;
            float[] lx = new float[count], ly = new float[count], tx = new float[count], ty = new float[count];
            for (int pad = 0; pad < count; pad++)
            {
                OpenMapSite launch = map.Sites[map.Pads[pad].Launch], landing = map.Sites[map.Pads[pad].Landing];
                lx[pad] = launch.X;
                ly[pad] = launch.Y;
                tx[pad] = landing.X;
                ty[pad] = landing.Y;
            }
            return new PadSet(lx, ly, tx, ty, dwellSeconds, PadSeconds);
        }

        // ---- The Ascent Stair (the design's section E) -------------------------------------------------------------------

        // Opened by the Keeper's key or the Bell; held by standing still on it (P0a's ExitDwell: moving or stepping off starts
        // it again) for StairHoldSeconds, the mark filling first so no one leaves by accident. Held, the phase ends and the
        // swap to the boss room follows (BossSwap).
        public const float StairHoldSeconds = .7f; // (0.5-1.0)
        public const float StairRadius = ExitRule.GateRadius; // 1.3: P0a's (the opened gate's, a phone's thumb; no range)

        // ---- Spawns (the design's section D; docs/65 section 3.4) ---------------------------------------------------------

        // The horde enters off the screen by walk (OpenMapNav.HordeSpot: the edge mouths first, never anything in view).
        // SpawnOnFloor on: any off-screen floor 7-16 units of walk from the hero joins the ring after the mouths; off, the
        // owner's mouths only (most of the floor has no mouth within 16 of walk, docs/65 4.4's V6).
        public const bool SpawnOnFloor = true;
        // The Bell: this share of its spawns, by their ordinals, come first from the ring's cells nearer the stair than the
        // hero is (by the stair's static field), so the escape meets some of the swarm head on.
        public const int BellStairSidePercent = 30; // (20-40)
        // After a landing - the jump's or the pad's - the ring skips cells nearer the hero by walk than its nearest living
        // follower for this long, so a spawn at the hero's feet never spends the seconds the jump bought (docs/65 3.4).
        public const float LandingGraceSeconds = 2f; // docs/65 3.4's lever (not in the design)

        // Whether a Bell spawn of this ordinal is one of the stair side's: percent of every hundred ordinals, spread evenly
        // (0, 4, 7, 10, 14 ... at 30). Integers only.
        public static bool StairSide(int ordinal, int percent = BellStairSidePercent)
        {
            if (percent < 0 || percent > 100)
                throw new ArgumentOutOfRangeException(nameof(percent));
            int k = ordinal % 100;
            if (k < 0)
                k += 100;
            return k * percent % 100 < percent;
        }

        // ---- The swap to the boss room (docs/65 sections 2.4 and 6.1) -----------------------------------------------------

        // Held, the stair swaps the open map for the court: the hero stands where every run begins today, the floor's origin
        // in the east court (the fight every shipped confirmation read), and the rooms are the Forge, the floor's first elite
        // room and the boss's, the gate's hold reading 0 (P0a's GateNotBeforeOn knob). The elite room is the owner's answer
        // of 2026-12-05 (docs/65 7.6): the Bell's route must not be easier than today's floor 1, so the court's own first
        // elite room - its Captain's post, at its district, paid and fought as today's floor 1 plays it
        // (OpenMapRun.RoomsAfterSwap) - stands between the Forge and the Warden, as it does on the shipped floor.
        public const float ArriveX = 0f;
        public const float ArriveY = 0f;
        public const float GateNotBeforeSeconds = 0f;
        private static readonly RoomKind[] RoomsAfterSwap = { RoomKind.Forge, RoomKind.Elite, RoomKind.Boss };
        public static int RoomsAfterCount => RoomsAfterSwap.Length;
        public static RoomKind RoomAfter(int index) => RoomsAfterSwap[index];

        // ---- Rewards --------------------------------------------------------------------------------------------------

        // What the phase's chest that opened opened-th (0 first) holds: ChestRule's by that order (heal, gold, heal) and the
        // run's chest ordinal for the book's draw, a heal at ChestHealFraction.
        public static ChestReward ChestRewardFor(int opened, int runChestIndex, int seed) =>
            ChestRewardFor(opened, runChestIndex, seed, ChestHealFraction);

        // The same at the phase's lever (OpenPhaseLevers.ChestHealFraction): a heal heals healFraction of the maximum, the
        // gold and the book as ChestRule's. One body for the scene's ChestSpawner and the simulation, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static ChestReward ChestRewardFor(int opened, int runChestIndex, int seed, float healFraction)
        {
            if (opened < 0)
                throw new ArgumentOutOfRangeException(nameof(opened));
            if (!(healFraction >= 0f && healFraction <= 1f))
                throw new ArgumentOutOfRangeException(nameof(healFraction));
            ChestReward reward = ChestRule.RewardFor(opened, runChestIndex, seed);
            return reward.Kind == ChestRewardKind.Heal && reward.HealFraction != healFraction
                ? new ChestReward(ChestRewardKind.Heal, healFraction, reward.Gold, reward.HoldsBook)
                : reward;
        }

        // What a horde enemy - the Bell's swarm too - pays while the open phase runs, from its authored reward: share
        // (OpenPhaseLevers.HordeExperienceShare) of it, rounded, at least one. At the shipped horde's own share (the default,
        // HordeRule.ExperienceShare) it is HordeRule.Experience itself, the one body the scene and the simulation's horde
        // both pay through; another share (B6's sweeps) the same arithmetic as the simulation's TunedHordeExperience. The
        // scene and the simulation call it through OpenPhase.HordeExperienceNow, which pays nothing once the pay has ended.
        [MethodImpl(MethodImplOptions.NoInlining)]
        // The product is cast to float before it is rounded: Unity's Mono reckons float arithmetic wider than .NET and IL2CPP
        // do, so 10 x 0.35f + 0.5f would be 3 in the Editor and 4 in CombatChecks and on the device; the cast makes all three
        // round the same single-precision product (the stair's top-up and OpenPhase.WithinWalk alike).
        public static int HordeExperience(int authored, float share)
        {
            if (share == HordeRule.ExperienceShare)
                return HordeRule.Experience(authored);
            if (authored < 0)
                throw new ArgumentOutOfRangeException(nameof(authored));
            if (float.IsNaN(share) || share < 0f)
                throw new ArgumentOutOfRangeException(nameof(share));
            return authored == 0 ? 0 : Math.Max(1, (int)((float)(authored * share) + 0.5f));
        }
    }

    // What the hall-wave challenge's clear pays (the design: "a chest or an alternative card").
    public enum ChallengeReward
    {
        // A chest at the challenge's ring, opened as the map's chests are.
        Chest = 0,
        // A level-up's offer of cards, as an anvil's capture.
        Card = 1
    }

    // Every number of the open phase, the scene's at OpenPhaseRule's defaults; the simulation's research sets them (docs/65
    // 7.2's exploration). Checked when a phase is made.
    public sealed class OpenPhaseLevers
    {
        public float BellSeconds = OpenPhaseRule.BellSeconds;
        public float HordeFrom = OpenPhaseRule.HordeFrom;
        public float PressureFrom = OpenPhaseRule.PressureFrom;
        public float KeeperSeconds = OpenPhaseRule.KeeperSeconds;
        public float KeeperAggroRadius = OpenPhaseRule.KeeperAggroRadius;
        public float KeeperLeashUnits = OpenPhaseRule.KeeperLeashUnits;
        public float KeeperLeashSeconds = OpenPhaseRule.KeeperLeashSeconds;
        public float AnvilRadius = OpenPhaseRule.AnvilRadius;
        public float AnvilChargeSeconds = OpenPhaseRule.AnvilChargeSeconds;
        public float AnvilDecayShare = OpenPhaseRule.AnvilDecayShare;
        // How many of the layout's anvils and chests play, the first by their numbers (A1 ...); -1 for all (docs/65 7.2's
        // 3 / 4 / 5 anvils and 2 / 3 / 4 chests, as far as the layout has them).
        public int AnvilCount = -1;
        public int ChestCount = -1;
        public float ChestOpenSeconds = OpenPhaseRule.ChestOpenSeconds;
        public int CrateDrops = OpenPhaseRule.CrateDrops;
        public int CrateExperience = OpenPhaseRule.CrateExperience;
        public int CrateGold = OpenPhaseRule.CrateGold;
        public int SecretDrops = OpenPhaseRule.SecretDrops;
        public int SecretExperience = OpenPhaseRule.SecretExperience;
        public int SecretGold = OpenPhaseRule.SecretGold;
        public float ChallengeStartSeconds = OpenPhaseRule.ChallengeStartSeconds;
        public ChallengeReward ChallengeReward = OpenPhaseRule.ChallengeRewardKind;
        public float PadDwellSeconds = OpenPhaseRule.PadDwellSeconds;
        public float StairHoldSeconds = OpenPhaseRule.StairHoldSeconds;
        public bool SpawnOnFloor = OpenPhaseRule.SpawnOnFloor;
        public int BellStairSidePercent = OpenPhaseRule.BellStairSidePercent;
        public float LandingGraceSeconds = OpenPhaseRule.LandingGraceSeconds;
        // The horde's (and the Bell's) experience share while the phase runs (docs/65 B5; the caller's spawns read it).
        public float HordeExperienceShare = OpenPhaseRule.HordeExperienceShare;
        // docs/65 B6, the lead's three calls: how long after the Bell the horde and the swarm still pay (c); the stair's
        // top-up a second before the Bell and the Keeper's pay (b); the open floor's Forge Mend and its chests' heals (a).
        public float HordePaysAfterBellSeconds = OpenPhaseRule.HordePaysAfterBellSeconds;
        public float StairTopUpPerSecond = OpenPhaseRule.StairTopUpPerSecond;
        public float KeeperExperienceShare = OpenPhaseRule.KeeperExperienceShare;
        public float ForgeMendFraction = OpenPhaseRule.ForgeMendFraction;
        public float ChestHealFraction = OpenPhaseRule.ChestHealFraction;

        public OpenPhaseLevers Copy() => (OpenPhaseLevers)MemberwiseClone();

        // Throws on a lever no phase can play: a time or a radius that is not positive, a share or count below zero.
        public void Check()
        {
            Positive(BellSeconds, nameof(BellSeconds));
            NotNegative(HordeFrom, nameof(HordeFrom));
            NotNegative(PressureFrom, nameof(PressureFrom));
            if (PressureFrom < HordeFrom)
                throw new ArgumentOutOfRangeException(nameof(PressureFrom), "The pressure follows the horde.");
            NotNegative(KeeperSeconds, nameof(KeeperSeconds));
            NotNegative(KeeperAggroRadius, nameof(KeeperAggroRadius));
            Positive(KeeperLeashUnits, nameof(KeeperLeashUnits));
            NotNegative(KeeperLeashSeconds, nameof(KeeperLeashSeconds));
            Positive(AnvilRadius, nameof(AnvilRadius));
            Positive(AnvilChargeSeconds, nameof(AnvilChargeSeconds));
            NotNegative(AnvilDecayShare, nameof(AnvilDecayShare));
            Positive(ChestOpenSeconds, nameof(ChestOpenSeconds));
            Positive(ChallengeStartSeconds, nameof(ChallengeStartSeconds));
            Positive(PadDwellSeconds, nameof(PadDwellSeconds));
            Positive(StairHoldSeconds, nameof(StairHoldSeconds));
            NotNegative(LandingGraceSeconds, nameof(LandingGraceSeconds));
            NotNegative(HordeExperienceShare, nameof(HordeExperienceShare));
            NotNegative(HordePaysAfterBellSeconds, nameof(HordePaysAfterBellSeconds));
            NotNegative(StairTopUpPerSecond, nameof(StairTopUpPerSecond));
            NotNegative(KeeperExperienceShare, nameof(KeeperExperienceShare));
            if (!(ForgeMendFraction > 0f && ForgeMendFraction <= 1f))
                throw new ArgumentOutOfRangeException(nameof(ForgeMendFraction), "A heal is a fraction in (0, 1].");
            if (!(ChestHealFraction >= 0f && ChestHealFraction <= 1f))
                throw new ArgumentOutOfRangeException(nameof(ChestHealFraction), "A heal is a fraction in [0, 1].");
            if (CrateDrops < 1 || SecretDrops < 1)
                throw new ArgumentOutOfRangeException(nameof(CrateDrops), "A cache leaves at least one drop.");
            if (CrateExperience < 0 || CrateGold < 0 || SecretExperience < 0 || SecretGold < 0)
                throw new ArgumentOutOfRangeException(nameof(CrateExperience), "A drop pays nothing below zero.");
            if (BellStairSidePercent < 0 || BellStairSidePercent > 100)
                throw new ArgumentOutOfRangeException(nameof(BellStairSidePercent));
            if (AnvilCount < -1 || ChestCount < -1)
                throw new ArgumentOutOfRangeException(nameof(AnvilCount), "-1 plays all.");
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }

        private static void NotNegative(float value, string name)
        {
            if (!(value >= 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }
    }

    // The open map's chests (docs/65 section 5): the layout's C sites at the phase's start and the hall-wave challenge's
    // reward chest when it is won. Free; each opens once the hero has stayed within the reach for the open time - walking
    // inside it is fine, stepping out starts it again. Pure.
    public sealed class ChestField
    {
        private readonly List<float> _x = new List<float>(4);
        private readonly List<float> _y = new List<float>(4);
        private readonly List<int> _order = new List<int>(4);
        private int _standing = -1;

        public ChestField(float reach, float openSeconds)
        {
            if (!(reach > 0f) || float.IsInfinity(reach))
                throw new ArgumentOutOfRangeException(nameof(reach));
            if (!(openSeconds > 0f) || float.IsInfinity(openSeconds))
                throw new ArgumentOutOfRangeException(nameof(openSeconds));
            Reach = reach;
            OpenSeconds = openSeconds;
        }

        public float Reach { get; }
        public float OpenSeconds { get; }
        public int Count => _x.Count;
        public float XOf(int chest) => _x[chest];
        public float YOf(int chest) => _y[chest];
        public bool IsOpen(int chest) => _order[chest] >= 0;
        // The order a chest opened in (0 the phase's first), -1 while it is shut: what it holds (OpenPhaseRule.ChestRewardFor).
        public int OrderOf(int chest) => _order[chest];
        public int Opened { get; private set; }
        // The shut chest the hero stays at (-1 for none), how long it has stayed, and that as a share of the opening.
        public int Standing => _standing;
        public float Held { get; private set; }
        public float HeldShare => _standing >= 0 ? Math.Min(1f, Held / OpenSeconds) : 0f;

        // A chest at the floor point; its index.
        public int Add(float x, float y)
        {
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            _x.Add(x);
            _y.Add(y);
            _order.Add(-1);
            return _x.Count - 1;
        }

        // One frame with the hero's feet at (heroX, heroY): the shut chest within the reach (the first by index) holds the
        // hero's stay; the chest opened this frame, or -1.
        public int Step(float heroX, float heroY, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            int on = -1;
            for (int i = 0; i < _x.Count; i++)
                if (_order[i] < 0 && OutworksRule.Within(heroX, heroY, _x[i], _y[i], Reach))
                {
                    on = i;
                    break;
                }
            if (on != _standing)
                Held = 0f;
            _standing = on;
            if (on < 0)
                return -1;
            Held += deltaTime;
            if (Held < OpenSeconds)
                return -1;
            _order[on] = Opened++;
            _standing = -1;
            Held = 0f;
            return on;
        }
    }

    // Walk-over caches (docs/65 section 5): the layout's crates (X) and its secret (?). A cache breaks the frame the hero's
    // feet come within its radius - no targeting change, the weapons never aim at one - and leaves Drops drops round its
    // centre (OpenPhaseRule.ClusterSpot), each paying Experience and Gold, which the scene and the simulation lay on the
    // ground as a kill's are (GroundDrops.Add). Pure.
    public sealed class CacheField
    {
        private readonly float[] _x;
        private readonly float[] _y;
        private readonly bool[] _broken;

        public CacheField(float[] x, float[] y, float radius, int drops, int experience, int gold)
        {
            if (x == null || y == null || x.Length != y.Length)
                throw new ArgumentException("Cache coordinates must pair up.");
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (drops < 1)
                throw new ArgumentOutOfRangeException(nameof(drops));
            if (experience < 0 || gold < 0)
                throw new ArgumentOutOfRangeException(nameof(experience));
            _x = (float[])x.Clone();
            _y = (float[])y.Clone();
            _broken = new bool[_x.Length];
            Radius = radius;
            Drops = drops;
            Experience = experience;
            Gold = gold;
        }

        public int Count => _x.Length;
        public float Radius { get; }
        // A cache's cluster: how many drops, and what each pays.
        public int Drops { get; }
        public int Experience { get; }
        public int Gold { get; }
        public float XOf(int cache) => _x[cache];
        public float YOf(int cache) => _y[cache];
        public bool IsBroken(int cache) => _broken[cache];
        public int Broken { get; private set; }

        // One frame with the hero's feet at (heroX, heroY): the cache broken this frame (the first by index within reach),
        // or -1. A second one within reach breaks the next frame.
        public int Step(float heroX, float heroY)
        {
            for (int i = 0; i < _x.Length; i++)
            {
                if (_broken[i] || !OutworksRule.Within(heroX, heroY, _x[i], _y[i], Radius))
                    continue;
                _broken[i] = true;
                Broken++;
                return i;
            }
            return -1;
        }

        // Where a broken cache's drop-th drop lies (0 to Drops - 1).
        public void Drop(int cache, int drop, out float x, out float y)
        {
            if (drop < 0 || drop >= Drops)
                throw new ArgumentOutOfRangeException(nameof(drop));
            OpenPhaseRule.ClusterSpot(_x[cache], _y[cache], drop, out x, out y);
        }
    }

    public enum ChallengeState
    {
        // Not started: it starts once the hero has stayed in its ring long enough while it is not sealed.
        Ready = 0,
        // Its hall wave stands.
        Running = 1,
        // Its wave fell: the reward was paid.
        Cleared = 2,
        // The Bell rang over its wave, which left with the Keeper's chance: no reward.
        Withdrawn = 3
    }

    // The open map's optional hall wave (docs/65 section 5): the layout's W ring. The hero staying in it for the start time
    // while it is not sealed starts the wave (the caller places the floor's hall wave round the ring, OpenPhaseRule's
    // ChallengeHall and ChallengeWave); the wave's fall clears it. Pure.
    public sealed class HallChallenge
    {
        public HallChallenge(float x, float y, float radius, float startSeconds)
        {
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (!(startSeconds > 0f) || float.IsInfinity(startSeconds))
                throw new ArgumentOutOfRangeException(nameof(startSeconds));
            X = x;
            Y = y;
            Radius = radius;
            StartSeconds = startSeconds;
        }

        public float X { get; }
        public float Y { get; }
        public float Radius { get; }
        public float StartSeconds { get; }
        public ChallengeState State { get; private set; }
        // How long the hero has stayed in the ring toward the start, and that as a share (the view's fill).
        public float Held { get; private set; }
        public float HeldShare => State == ChallengeState.Ready ? Math.Min(1f, Held / StartSeconds) : 0f;

        // One frame with the hero's feet at (heroX, heroY). A sealed ring counts nothing. True the frame the wave starts.
        public bool Step(float heroX, float heroY, float deltaTime, bool sealedNow)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (State != ChallengeState.Ready)
                return false;
            if (sealedNow || !OutworksRule.Within(heroX, heroY, X, Y, Radius))
            {
                Held = 0f;
                return false;
            }
            Held += deltaTime;
            if (Held < StartSeconds)
                return false;
            Held = 0f;
            State = ChallengeState.Running;
            return true;
        }

        // The wave fell. True when that cleared a running challenge.
        public bool Clear()
        {
            if (State != ChallengeState.Running)
                return false;
            State = ChallengeState.Cleared;
            return true;
        }

        // The Bell rang: a running wave leaves unrewarded. True when it was running.
        public bool Withdraw()
        {
            if (State != ChallengeState.Running)
                return false;
            State = ChallengeState.Withdrawn;
            return true;
        }
    }

    // The horde's and the Bell's spawn spots on the open map, one spawn at a time (docs/65 section 3.4): the ring by walk
    // (OpenMapNav.HordeSpot - the edge mouths off the screen first, then off-screen floor 7-16 units of walk away, never
    // anything in view), the Bell's stair share's cells nearer the stair first, and after a landing nothing nearer the hero
    // by walk than its nearest follower. Fill orders the candidates; the caller takes the first a body's spacing clear of
    // the living horde (EncounterController.TryHordeSpot's rule). Pure; no allocation once made.
    public sealed class OpenSpawns
    {
        private readonly OpenMap _map;
        private readonly int _stair;
        private readonly float[] _x = new float[OpenMapNav.HordeSpotAttempts];
        private readonly float[] _y = new float[OpenMapNav.HordeSpotAttempts];

        public OpenSpawns(OpenMap map, int stairSidePercent = OpenPhaseRule.BellStairSidePercent,
            float landingGraceSeconds = OpenPhaseRule.LandingGraceSeconds)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            if (stairSidePercent < 0 || stairSidePercent > 100)
                throw new ArgumentOutOfRangeException(nameof(stairSidePercent));
            if (!(landingGraceSeconds >= 0f) || float.IsInfinity(landingGraceSeconds))
                throw new ArgumentOutOfRangeException(nameof(landingGraceSeconds));
            _stair = map.SiteIndex(OpenMapSiteKind.Stair, 1);
            StairSidePercent = stairSidePercent;
            LandingGraceSeconds = landingGraceSeconds;
        }

        public int StairSidePercent { get; }
        public float LandingGraceSeconds { get; }
        // The candidates of the last Fill, in the order to try them.
        public int Count { get; private set; }
        // How many of them stand nearer the stair than the hero (a Bell spawn of the stair's side; 0 otherwise).
        public int StairSideCount { get; private set; }
        // Seconds left of the grace after a landing.
        public float Grace { get; private set; }
        public bool GraceActive => Grace > 0f;

        public void Spot(int candidate, out float x, out float y)
        {
            if (candidate < 0 || candidate >= Count)
                throw new ArgumentOutOfRangeException(nameof(candidate));
            x = _x[candidate];
            y = _y[candidate];
        }

        // The hero landed (a jump's or a pad's): the grace begins.
        public void Landed() => Grace = LandingGraceSeconds;

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            Grace = Math.Max(0f, Grace - deltaTime);
        }

        // The candidates for the horde's (or the Bell's) ordinal-th spawn round a hero at (heroX, heroY). nearestFollower is
        // the walk, in field cost (OpenMapNav.PathCost), from the hero to its nearest living follower - read only while the
        // grace runs, Unreached for none. Returns Count.
        public int Fill(int ordinal, float heroX, float heroY, bool bell, int nearestFollower = OpenMapField.Unreached)
        {
            OpenMapNav nav = _map.Nav;
            Count = 0;
            StairSideCount = 0;
            int floor = GraceActive && nearestFollower != OpenMapField.Unreached ? nearestFollower : 0;
            OpenMapField stair = _stair >= 0 && bell && OpenPhaseRule.StairSide(ordinal, StairSidePercent) ? nav.SiteField(_stair) : null;
            int heroToStair = OpenMapField.Unreached;
            if (stair != null)
            {
                nav.TrackHero(heroX, heroY);
                heroToStair = stair[_map.EntryNode(heroX, heroY)];
            }
            // The stair's side first, then the rest; each in the ring's own order.
            for (int pass = stair != null ? 0 : 1; pass < 2; pass++)
                for (int attempt = 0; attempt < OpenMapNav.HordeSpotAttempts; attempt++)
                {
                    if (!_map.HordeSpot(ordinal, attempt, heroX, heroY, out float x, out float y))
                        break;
                    int node = _map.EntryNode(x, y);
                    if (nav.HeroField[node] < floor)
                        continue;
                    bool nearer = stair != null && stair[node] < heroToStair;
                    if (nearer != (pass == 0))
                        continue;
                    _x[Count] = x;
                    _y[Count] = y;
                    Count++;
                    if (pass == 0)
                        StairSideCount++;
                }
            return Count;
        }
    }

    // The stair held: what the swap to the boss room carries (docs/65 sections 2.4 and 6.1) - the scene releases the horde,
    // the swarm and any wave, swaps the active map for the court, carries the hero to the arrival, snaps the camera, turns
    // the jump off and plays the rooms after it (OpenPhaseRule.RoomAfter: the Forge, the first elite room, the boss's); the simulation does the
    // same on FoundryMap.Court. The phase's account rides with it for the run's row and the telemetry.
    public readonly struct BossSwap
    {
        public readonly float Seconds;
        public readonly bool ByKey;
        public readonly bool BellRung;
        // From the Bell to the stair held, -1 without the Bell.
        public readonly float BellEscapeSeconds;
        public readonly int AnvilsCaptured;
        public readonly int ChestsOpened;
        public readonly int CratesBroken;
        public readonly bool SecretOpened;
        public readonly ChallengeState Challenge;
        public readonly KeeperState Keeper;
        // Where the hero stands in the boss room: the court's floor point (OpenPhaseRule.ArriveX, ArriveY).
        public readonly float ArriveX;
        public readonly float ArriveY;
        // The stair's top-up for leaving by the key before the Bell (OpenPhaseRule.StairTopUp, docs/65 B6): experience the
        // caller grants with the swap, after the open map's drops are swept. 0 by the Bell.
        public readonly int TopUpExperience;

        public BossSwap(float seconds, bool byKey, bool bellRung, float bellEscapeSeconds, int anvilsCaptured, int chestsOpened,
            int cratesBroken, bool secretOpened, ChallengeState challenge, KeeperState keeper, float arriveX, float arriveY,
            int topUpExperience = 0)
        {
            if (topUpExperience < 0)
                throw new ArgumentOutOfRangeException(nameof(topUpExperience));
            TopUpExperience = topUpExperience;
            Seconds = seconds;
            ByKey = byKey;
            BellRung = bellRung;
            BellEscapeSeconds = bellEscapeSeconds;
            AnvilsCaptured = anvilsCaptured;
            ChestsOpened = chestsOpened;
            CratesBroken = cratesBroken;
            SecretOpened = secretOpened;
            Challenge = challenge;
            Keeper = keeper;
            ArriveX = arriveX;
            ArriveY = arriveY;
        }
    }
}
