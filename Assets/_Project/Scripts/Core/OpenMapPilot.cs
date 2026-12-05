using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Core
{
    // docs/65 step B5: how the development autopilot plays the open map's phase (OpenPhase), per cohort - OutworksPilot's
    // successor on the open map, one pure body for the foundry simulation (DescentSimulation.OpenMap.cs) and, later, the
    // scene's DevelopmentAutopilot. It chooses: the objective, the way there (a pad or the lip's jump where either saves walk,
    // a crate beside the way), when to press the jump (the chest's shortcut, an escape, the ledge camper's hop) and when to
    // leave. How the hero walks there stays with each pilot's own steer, as for a hall: the kite first, the map's pursuit
    // round a ledge (IFloorMap.NewPursuit), the drops beside the way. A human's dice - whether an off-screen objective is
    // noticed, whether a cohort takes a jump this time, a mistimed press - are the caller's (the simulation's realistic
    // pilot, on purposes of its own); the scene's autopilot notices everything and never mistimes.
    //
    // Objectives are priced by the layout's static fields (OpenMapNav.SiteField): the walk from the hero to a site is the
    // site's field read at the hero's lattice node, in tenths of a floor unit - integers, so the scene and the simulation
    // rank the same objective first - and in seconds at the hero's walk. Each cohort is a set of habits (docs/65 7.1's table,
    // read with the lead's brief of 2026-12-05; the probe's modelling, to be laid beside the owner's own run log):
    // - careful: the best value over cost among the anvils, the chests, the secret and the hall-wave challenge it can finish
    //   before the Bell; crates beside its way; hunts the Keeper when it is near on foot or nothing else is left; takes the
    //   pad and the lip's jump wherever they save walk; jumps out when the crowd stands on three sides; with the key it leaves
    //   once nothing it would take is left, and with nothing left and no key it waits on the stair for the Bell;
    // - standing: the nearest anvil or chest it can finish before the Bell, crates beside its way; never hunts, never jumps
    //   (the pad is a stand, not a jump: it takes it); with the key, leaves once done;
    // - first-card: the nearest anvil or chest whatever the clock says; hunts; half its jumps; leaves at once with the key;
    // - clumsy: wanders to the nearest anvil, chest, crate or secret it has noticed; never hunts, never takes the pad or the
    //   lip's shortcut; half its escapes, one press in ten mistimed (the caller's dice); leaves at once with the key;
    // - auto-farmer: stands where it starts and fights; leaves at the Bell (or at once with a key the Keeper brought it).
    // Every pilot leaves by the stair at the Bell before anything else. The exploit pilots (docs/65 7.1 item 6; reported,
    // never gated) play the careful cohort's fight with an objective rule of their own: the camper sweeps every objective
    // and stays CampSeconds past the Bell fighting the swarm; the stair waiter walks to the stair at once and waits there;
    // the ledge camper stands at the lip's take-off and drops into the pocket whenever a follower comes within HopReach on
    // foot, then walks back up by the ramp.
    public sealed class OpenMapPilot
    {
        public enum Objective
        {
            None = 0,
            Stair = 1,
            Keeper = 2,
            Anvil = 3,
            Chest = 4,
            Cache = 5,
            Challenge = 6,
            // Standing on the closed stair until it opens (the careful pilot with nothing left, the stair waiter).
            StairWait = 7,
            // The ledge camper's post at the lip's take-off.
            Ledge = 8,
            // The camper's stay after its sweep: hold where it stands and fight.
            Camp = 9
        }

        // The exploit pilots (docs/65 7.1 item 6): reported, not gated.
        public enum Exploit
        {
            None = 0,
            Camper = 1,
            StairWaiter = 2,
            LedgeCamper = 3
        }

        // How a pilot picks among the objectives it takes.
        public enum Choice
        {
            // The best value over cost (OpenMapPilot.ValueOf against the walk and the work, in seconds).
            ValueOverCost = 0,
            // The nearest on foot.
            Nearest = 1,
            // None: it stands where it is.
            Stands = 2
        }

        // The objectives a pilot goes for.
        [Flags]
        public enum Kinds
        {
            None = 0,
            Anvil = 1,
            Chest = 2,
            Crate = 4,
            Secret = 8,
            Challenge = 16
        }

        // The way to a goal: straight on foot (the pursuit's), by the pad, by the lip's jump, or through a crate beside it.
        public enum Way
        {
            Walk = 0,
            Pad = 1,
            Shortcut = 2,
            Cache = 3
        }

        public readonly struct Habits
        {
            public readonly Choice Choice;
            public readonly Kinds Takes;
            // Only what it can finish before the Bell (careful, standing).
            public readonly bool Affords;
            // Breaks a crate or the secret when it lies within CacheDetour of the way to its objective.
            public readonly bool SweepsBeside;
            public readonly bool HuntsKeeper;
            public readonly bool UsesPads;
            // With the key: leaves at once, or once nothing it would take is left.
            public readonly bool LeavesAtOnce;
            // With nothing left and no key, waits on the stair for the Bell.
            public readonly bool WaitsAtStair;
            // The share of the lip's shortcuts it takes where one saves walk, and of its escape jumps, and the share of its
            // presses it mistimes - the caller's dice read them.
            public readonly float ShortcutShare;
            public readonly float EscapeShare;
            public readonly float MistimeShare;

            public Habits(Choice choice, Kinds takes, bool affords, bool sweepsBeside, bool huntsKeeper, bool usesPads,
                bool leavesAtOnce, bool waitsAtStair, float shortcutShare, float escapeShare, float mistimeShare)
            {
                Choice = choice;
                Takes = takes;
                Affords = affords;
                SweepsBeside = sweepsBeside;
                HuntsKeeper = huntsKeeper;
                UsesPads = usesPads;
                LeavesAtOnce = leavesAtOnce;
                WaitsAtStair = waitsAtStair;
                ShortcutShare = shortcutShare;
                EscapeShare = escapeShare;
                MistimeShare = mistimeShare;
            }
        }

        // One of the lip's jumps (the owner's one-way drop south off a v cell): its take-off on the lip, the landing a jump of
        // JumpRule.Range due south makes from there (HeroJump.WouldLand), and the walk to the take-off.
        public sealed class LipJump
        {
            public float TakeOffX;
            public float TakeOffY;
            public float LandingX;
            public float LandingY;
            public float HeadingX;
            public float HeadingY;
            public int LandingNode;
            public OpenMapField Field;
        }

        // ---- Numbers ----------------------------------------------------------------------------------------------------

        // A realistic pilot notices an off-screen objective with this chance (drawn once an objective a run), and every
        // objective once it comes in view (OpenMapNav.InView): P0a's share (docs/62 7.3).
        public const float NoticeShare = OutworksPilot.NoticeShare;
        // A standing Keeper this near on foot is worth the walk with other objectives left (P0a's 12, by walk here).
        public const float KeeperHuntReach = OutworksPilot.KeeperHuntReach;
        // How near each goal the pilot stops: the stair's centre, an anvil's, a chest's (inside ChestReach), a cache's
        // (inside its radius), the challenge's ring (inside its radius), the Keeper's Captain (a weapon's reach), a pad's
        // centre (P0a's, well inside the trigger), the lip's take-off (inside its 0.2 band).
        public const float StairStop = OutworksPilot.StairStop;
        public const float AnvilStop = OutworksPilot.AnvilStop;
        public const float ChestStop = .3f;
        public const float CacheStop = .2f;
        public const float ChallengeStop = .5f;
        public const float KeeperStop = 1.4f;
        public const float PadStop = OutworksPilot.PadStop;
        public const float TakeOffStop = .08f;
        // A pad or the lip's jump is taken when it saves at least this much walk (P0a's pad rule, OutworksRule.PadShortcut).
        public const float Saving = 3f;
        // A crate or the secret is broken on the way when it lengthens the walk by at most this much.
        public const float CacheDetour = 4f;
        // The take-off stands this far north of the lip's south edge: the middle of the 0.2 band a straight jump of
        // JumpRule.Range lands from at the hero's margin (docs/65 4.4, V7).
        public const float TakeOffRise = HeroMotion.EdgeMargin + .1f;
        // The ledge camper drops off the lip once its nearest follower is this near on foot (docs/65 7.1's hopper: 3).
        public const float HopReach = 3f;
        // The camper's stay past the Bell.
        public const float CampSeconds = 90f;
        // The work an objective asks once reached, in seconds: an anvil's charge and a chest's opening are the phase's
        // levers; the challenge's wave is priced at about a hall wave's fight (an estimate, not a rule).
        public const float ChallengeWorkSeconds = 20f;
        // What each objective is worth against its seconds (ValueOverCost): a card, a chest's heal or gold or book, the
        // challenge's wave and chest, the secret's cluster, a crate's. Relative weights, the probe's modelling.
        public const float AnvilValue = 30f;
        public const float ChestValue = 15f;
        public const float ChallengeValue = 20f;
        public const float SecretValue = 6f;
        public const float CrateValue = 3f;
        // The surround an escape jump answers: enemies in reach on this many of the four quadrants round the hero.
        public const int SurroundQuadrants = 3;

        private readonly OpenPhase _phase;
        private readonly OpenMap _map;
        private readonly bool[] _noticed;
        private readonly int[] _anvilSites;
        private readonly int[] _chestSites;
        private readonly int[] _crateSites;
        private readonly int[] _secretSites;
        private readonly int _challengeSite;
        private readonly int _stairSite;
        private readonly int _padLaunchSite;
        private readonly int _padLandingSite;
        private readonly List<LipJump> _lips = new List<LipJump>();

        public OpenMapPilot(OpenPhase phase, Habits habits, Exploit exploit = Exploit.None)
        {
            _phase = phase ?? throw new ArgumentNullException(nameof(phase));
            _map = phase.Map;
            Habit = habits;
            Kind = exploit;
            _noticed = new bool[_map.Sites.Count];
            for (int i = 0; i < _noticed.Length; i++)
                _noticed[i] = true;
            _anvilSites = SitesOf(OpenMapSiteKind.Anvil, phase.Anvils.Count);
            _chestSites = SitesOf(OpenMapSiteKind.Chest, -1);
            _crateSites = SitesOf(OpenMapSiteKind.Crate, phase.Crates.Count);
            _secretSites = SitesOf(OpenMapSiteKind.Secret, phase.Secret.Count);
            _challengeSite = _map.SiteIndex(OpenMapSiteKind.HallWave, 1);
            _stairSite = _map.SiteIndex(OpenMapSiteKind.Stair, 1);
            _padLaunchSite = _map.Pads.Count > 0 ? _map.Pads[0].Launch : -1;
            _padLandingSite = _map.Pads.Count > 0 ? _map.Pads[0].Landing : -1;
            FindLips();
        }

        public Habits Habit { get; }
        public Exploit Kind { get; }
        public OpenPhase Phase => _phase;
        public IReadOnlyList<LipJump> Lips => _lips;
        public int StairSite => _stairSite;

        // ---- Cohorts ------------------------------------------------------------------------------------------------

        public static Habits Of(AutopilotCohort cohort)
        {
            if (cohort == null)
                throw new ArgumentNullException(nameof(cohort));
            switch (cohort.Name)
            {
                case "standing":
                    return new Habits(Choice.Nearest, Kinds.Anvil | Kinds.Chest, true, true, false, true, false, false, 0f, 0f, 0f);
                case "first-card":
                    return new Habits(Choice.Nearest, Kinds.Anvil | Kinds.Chest, false, true, true, true, true, false, .5f, .5f, 0f);
                case "clumsy":
                    return new Habits(Choice.Nearest, Kinds.Anvil | Kinds.Chest | Kinds.Crate | Kinds.Secret, false, false, false,
                        false, true, false, 0f, .5f, .1f);
                case "auto-farmer":
                    return new Habits(Choice.Stands, Kinds.None, false, false, false, false, true, false, 0f, 0f, 0f);
                default:
                    return new Habits(Choice.ValueOverCost, Kinds.Anvil | Kinds.Chest | Kinds.Secret | Kinds.Challenge, true, true,
                        true, true, false, true, 1f, 1f, 0f);
            }
        }

        // ---- Noticing -----------------------------------------------------------------------------------------------

        // The objective sites a realistic pilot may miss off the screen (anvils, chests, crates, the secret, the challenge),
        // in the map's site order: the caller draws each once a run and calls Miss for the ones it missed.
        public IEnumerable<int> NoticeSites()
        {
            for (int s = 0; s < _map.Sites.Count; s++)
                if (IsObjective(_map.Sites[s].Kind))
                    yield return s;
        }

        public void Miss(int site) => _noticed[site] = false;

        public bool Noticed(int site) => site < 0 || _noticed[site];

        // Every missed objective in view of a hero at (x, y) is noticed now.
        public void Notice(float x, float y)
        {
            for (int s = 0; s < _noticed.Length; s++)
                if (!_noticed[s] && OpenMapNav.InView(x, y, _map.Sites[s].X, _map.Sites[s].Y))
                    _noticed[s] = true;
        }

        // ---- Prices -------------------------------------------------------------------------------------------------

        // The walk from (x, y) to a site, in field cost (tenths of a unit), Unreached off the lattice or cut off.
        public int WalkCost(int site, float x, float y) => _map.Nav.SiteField(site)[_map.EntryNode(x, y)];

        // ...in seconds at the walk speed (infinity for none).
        public static float Seconds(int cost, float speed) =>
            cost == OpenMapField.Unreached ? float.PositiveInfinity : cost / (float)OpenMapField.Unit / speed;

        // ---- Leaving ------------------------------------------------------------------------------------------------

        // Whether the pilot leaves now: the stair before anything else, the kite included (P0a's rule). The Bell sends every
        // cohort; the key sends one that leaves at once, or one with nothing left it would take. The exploit pilots keep their
        // own rule: the camper stays CampSeconds past the Bell, the stair waiter and the ledge camper leave as the stair opens.
        public bool Leaving(float x, float y, float speed)
        {
            if (_phase.Left || !_phase.StairOpen)
                return false;
            switch (Kind)
            {
                case Exploit.Camper:
                    return _phase.BellRung && _phase.Seconds >= _phase.BellAt + CampSeconds;
                case Exploit.StairWaiter:
                case Exploit.LedgeCamper:
                    return true;
            }
            if (_phase.BellRung || Habit.LeavesAtOnce)
                return true;
            return Best(x, y, speed, out _, out _) < 0;
        }

        // ---- The objective ------------------------------------------------------------------------------------------

        // What the pilot goes for short of leaving, where and how near it stops, and the site behind it (-1 for the Keeper,
        // a hold in place or the ledge's post). keeperStands: the Keeper's Captain walks the map at (keeperX, keeperY).
        public Objective Choose(float x, float y, float speed, bool keeperStands, float keeperX, float keeperY,
            out float goalX, out float goalY, out float stop, out int site)
        {
            goalX = x;
            goalY = y;
            stop = OutworksPilot.AnvilStop;
            site = -1;
            if (_phase.Left)
                return Objective.None;
            switch (Kind)
            {
                case Exploit.StairWaiter:
                    return Goal(_stairSite, Objective.StairWait, StairStop, out goalX, out goalY, out stop, out site);
                case Exploit.LedgeCamper:
                    LipJump post = Post(x, y);
                    if (post == null)
                        return Objective.None;
                    goalX = post.TakeOffX;
                    goalY = post.TakeOffY;
                    stop = TakeOffStop;
                    return Objective.Ledge;
            }
            // A challenge wave standing is fought where it rose, by the pilot that went for it.
            if (_phase.Challenge != null && _phase.Challenge.State == ChallengeState.Running && Takes(Kinds.Challenge))
                return Goal(_challengeSite, Objective.Challenge, ChallengeStop, out goalX, out goalY, out stop, out site);
            if (Habit.Choice == Choice.Stands && Kind == Exploit.None)
                return Objective.None;
            int best = Best(x, y, speed, out Objective objective, out float bestStop);
            bool keeper = keeperStands && (Habit.HuntsKeeper && Kind == Exploit.None) &&
                          (best < 0 || WithinWalk(keeperX, keeperY, x, y, KeeperHuntReach));
            if (keeper)
            {
                goalX = keeperX;
                goalY = keeperY;
                stop = KeeperStop;
                return Objective.Keeper;
            }
            if (best >= 0)
            {
                site = best;
                goalX = _map.Sites[best].X;
                goalY = _map.Sites[best].Y;
                stop = bestStop;
                return objective;
            }
            if (Kind == Exploit.Camper)
                return Objective.Camp;
            if (Habit.WaitsAtStair && !_phase.BellRung && !_phase.KeyHeld)
                return Goal(_stairSite, Objective.StairWait, StairStop, out goalX, out goalY, out stop, out site);
            return Objective.None;
        }

        // The site of the objective the pilot would take now, -1 for none: the kinds it takes, noticed, not done, reached
        // on foot, within the clock where it affords (the camper ignores the clock and takes every kind), by its choice.
        public int Best(float x, float y, float speed, out Objective objective, out float stop)
        {
            objective = Objective.None;
            stop = AnvilStop;
            int node = _map.EntryNode(x, y);
            if (node < 0)
                return -1;
            bool camper = Kind == Exploit.Camper;
            Kinds takes = camper ? Kinds.Anvil | Kinds.Chest | Kinds.Crate | Kinds.Secret : Habit.Takes;
            Choice choice = camper ? Choice.Nearest : Habit.Choice;
            if (choice == Choice.Stands || takes == Kinds.None)
                return -1;
            float left = _phase.BellSeconds - _phase.Seconds;
            bool affords = Habit.Affords && !camper;
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int k = 0; k < 5; k++)
            {
                Kinds kind = (Kinds)(1 << k);
                if ((takes & kind) == 0)
                    continue;
                int count = CountOf(kind);
                for (int i = 0; i < count; i++)
                {
                    int site = SiteOf(kind, i);
                    if (site < 0 || !Open(kind, i) || !Noticed(site))
                        continue;
                    int cost = _map.Nav.SiteField(site)[node];
                    if (cost == OpenMapField.Unreached)
                        continue;
                    float seconds = Seconds(cost, speed) + WorkOf(kind);
                    if (affords && seconds > left)
                        continue;
                    float score = choice == Choice.Nearest ? -cost : ValueOf(kind) / (seconds + 2f);
                    if (score <= bestScore)
                        continue;
                    bestScore = score;
                    best = site;
                    objective = ObjectiveOf(kind);
                    stop = StopOf(kind);
                }
            }
            return best;
        }

        // ---- The way ------------------------------------------------------------------------------------------------

        // The way to the goal site from (x, y): the pad where the cohort takes pads and it saves Saving of walk, the lip's
        // jump where the caller's dice let this cohort take it (takesShortcut) and it saves as much, else a crate or the
        // secret within CacheDetour of the way where the cohort sweeps beside it; the goal moves to the pad's launch, the
        // lip's take-off or the cache. Walk (the goal as it is) otherwise, or for a goal with no site (the Keeper).
        public Way Route(float x, float y, int goalSite, bool takesShortcut, ref float goalX, ref float goalY, ref float stop,
            out LipJump lip)
        {
            lip = null;
            if (goalSite < 0)
                return Way.Walk;
            int node = _map.EntryNode(x, y);
            if (node < 0)
                return Way.Walk;
            OpenMapField goal = _map.Nav.SiteField(goalSite);
            int direct = goal[node];
            if (direct == OpenMapField.Unreached)
                return Way.Walk;
            int saving = (int)(Saving * OpenMapField.Unit + .5f);
            if (Habit.UsesPads && _padLaunchSite >= 0 && goalSite != _padLaunchSite)
            {
                int toLaunch = _map.Nav.SiteField(_padLaunchSite)[node];
                int fromLanding = goal[_map.EntryNode(_map.Sites[_padLandingSite].X, _map.Sites[_padLandingSite].Y)];
                if (toLaunch != OpenMapField.Unreached && fromLanding != OpenMapField.Unreached &&
                    (long)direct - toLaunch - fromLanding >= saving)
                {
                    goalX = _map.Sites[_padLaunchSite].X;
                    goalY = _map.Sites[_padLaunchSite].Y;
                    stop = PadStop;
                    return Way.Pad;
                }
            }
            if (takesShortcut)
            {
                LipJump best = null;
                long bestWalk = direct - (long)saving;
                foreach (LipJump candidate in _lips)
                {
                    int toTakeOff = candidate.Field[node];
                    int fromLanding = goal[candidate.LandingNode];
                    if (toTakeOff == OpenMapField.Unreached || fromLanding == OpenMapField.Unreached)
                        continue;
                    long walk = (long)toTakeOff + (int)(JumpRule.Range * OpenMapField.Unit + .5f) + fromLanding;
                    if (walk > bestWalk)
                        continue;
                    bestWalk = walk;
                    best = candidate;
                }
                if (best != null)
                {
                    lip = best;
                    goalX = best.TakeOffX;
                    goalY = best.TakeOffY;
                    stop = TakeOffStop;
                    return Way.Shortcut;
                }
            }
            if (Habit.SweepsBeside || Kind == Exploit.Camper)
            {
                int cache = CacheBeside(node, goal, direct);
                if (cache >= 0)
                {
                    goalX = _map.Sites[cache].X;
                    goalY = _map.Sites[cache].Y;
                    stop = CacheStop;
                    return Way.Cache;
                }
            }
            return Way.Walk;
        }

        // Whether the hero at (x, y) stands at the lip's take-off, ready to press the jump along its heading.
        public static bool AtTakeOff(LipJump lip, float x, float y) =>
            lip != null && OutworksRule.Within(x, y, lip.TakeOffX, lip.TakeOffY, TakeOffStop + .02f);

        // The ledge camper's hop: at its post's take-off with a follower within HopReach on foot (followerCost: the nearest
        // living follower's walk to the hero in field cost, Unreached for none).
        public bool Hop(float x, float y, int followerCost)
        {
            if (Kind != Exploit.LedgeCamper || followerCost == OpenMapField.Unreached)
                return false;
            LipJump post = Post(x, y);
            return post != null && AtTakeOff(post, x, y) && followerCost <= (int)(HopReach * OpenMapField.Unit + .5f);
        }

        // The lip's jump the ledge camper keeps its post at: the middle one of the lip's (every layout has one lip, its jumps
        // side by side), null for a map without a lip. The hero's place does not move it.
        public LipJump Post(float x, float y) => _lips.Count > 0 ? _lips[_lips.Count / 2] : null;

        // ---- Escapes ------------------------------------------------------------------------------------------------

        // The quadrant (0-3) an enemy at (dx, dy) from the hero stands in: east-north, north-west, west-south, south-east.
        public static int Quadrant(float dx, float dy) => dx >= 0f ? (dy >= 0f ? 0 : 3) : (dy >= 0f ? 1 : 2);

        // Whether enemies in reach on these quadrants (a bit each) surround the hero.
        public static bool Surrounded(int quadrants)
        {
            int count = 0;
            for (int q = 0; q < 4; q++)
                if ((quadrants & (1 << q)) != 0)
                    count++;
            return count >= SurroundQuadrants;
        }

        // An escape jump's heading from (x, y): the kite's push (pushX, pushY) where a jump that way lands, else turned 45 then
        // 90 degrees either side, the first that lands; false when none does. One body for the scene's autopilot and the
        // simulation; the landing is HeroJump.WouldLand's.
        public static bool EscapeHeading(IFloorMap map, float x, float y, float pushX, float pushY, out float headingX,
            out float headingY)
        {
            headingX = pushX;
            headingY = pushY;
            float length = (float)Math.Sqrt(pushX * pushX + pushY * pushY);
            if (!(length > 1e-4f))
                return false;
            float px = pushX / length, py = pushY / length;
            for (int k = 0; k < EscapeCos.Length; k++)
            {
                float c = EscapeCos[k], s = EscapeSin[k];
                float hx = px * c - py * s, hy = px * s + py * c;
                if (!HeroJump.WouldLand(map, x, y, hx, hy, out _, out _))
                    continue;
                headingX = hx;
                headingY = hy;
                return true;
            }
            return false;
        }

        // The escape's turns: none, then 45 and 90 degrees either side (0, 45, -45, 90, -90) - as float literals, no
        // trigonometry at run time.
        private static readonly float[] EscapeCos = { 1f, .70710678f, .70710678f, 0f, 0f };
        private static readonly float[] EscapeSin = { 0f, .70710678f, -.70710678f, 1f, -1f };

        // ---- Inside -------------------------------------------------------------------------------------------------

        private Objective Goal(int site, Objective objective, float goalStop, out float goalX, out float goalY, out float stop,
            out int goalSite)
        {
            goalSite = site;
            goalX = _map.Sites[site].X;
            goalY = _map.Sites[site].Y;
            stop = goalStop;
            return objective;
        }

        private bool WithinWalk(float x, float y, float heroX, float heroY, float reach)
        {
            int cost = _map.Nav.PathCost(x, y, heroX, heroY);
            return cost != OpenMapField.Unreached && cost <= (int)(reach * OpenMapField.Unit + .5f);
        }

        private bool Takes(Kinds kind) => (Habit.Takes & kind) != 0 || (Kind == Exploit.Camper && kind != Kinds.Challenge);

        private static bool IsObjective(OpenMapSiteKind kind) =>
            kind == OpenMapSiteKind.Anvil || kind == OpenMapSiteKind.Chest || kind == OpenMapSiteKind.Crate ||
            kind == OpenMapSiteKind.Secret || kind == OpenMapSiteKind.HallWave;

        private int CountOf(Kinds kind)
        {
            switch (kind)
            {
                case Kinds.Anvil: return _anvilSites.Length;
                // The layout's chests in play, then the challenge's reward chest once it stands at the ring.
                case Kinds.Chest: return _phase.Chests.Count;
                case Kinds.Crate: return _crateSites.Length;
                case Kinds.Secret: return _secretSites.Length;
                default: return _phase.Challenge != null && _challengeSite >= 0 ? 1 : 0;
            }
        }

        private int SiteOf(Kinds kind, int i)
        {
            switch (kind)
            {
                case Kinds.Anvil: return _anvilSites[i];
                case Kinds.Chest: return i < _chestSites.Length && i < _phase.Chests.Count - (_phase.ChallengeChest >= 0 ? 1 : 0)
                    ? _chestSites[i]
                    : i == _phase.ChallengeChest ? _challengeSite : -1;
                case Kinds.Crate: return _crateSites[i];
                case Kinds.Secret: return _secretSites[i];
                default: return _challengeSite;
            }
        }

        private bool Open(Kinds kind, int i)
        {
            switch (kind)
            {
                case Kinds.Anvil: return !_phase.Anvils.IsCaptured(i);
                case Kinds.Chest: return !_phase.Chests.IsOpen(i);
                case Kinds.Crate: return !_phase.Crates.IsBroken(i);
                case Kinds.Secret: return !_phase.Secret.IsBroken(i);
                default: return _phase.Challenge.State == ChallengeState.Ready && !_phase.ChallengeSealed;
            }
        }

        private float WorkOf(Kinds kind)
        {
            switch (kind)
            {
                case Kinds.Anvil: return _phase.Levers.AnvilChargeSeconds;
                case Kinds.Chest: return _phase.Levers.ChestOpenSeconds;
                case Kinds.Challenge: return _phase.Levers.ChallengeStartSeconds + ChallengeWorkSeconds;
                default: return 0f;
            }
        }

        private static float ValueOf(Kinds kind)
        {
            switch (kind)
            {
                case Kinds.Anvil: return AnvilValue;
                case Kinds.Chest: return ChestValue;
                case Kinds.Challenge: return ChallengeValue;
                case Kinds.Secret: return SecretValue;
                default: return CrateValue;
            }
        }

        private static Objective ObjectiveOf(Kinds kind)
        {
            switch (kind)
            {
                case Kinds.Anvil: return Objective.Anvil;
                case Kinds.Chest: return Objective.Chest;
                case Kinds.Challenge: return Objective.Challenge;
                default: return Objective.Cache;
            }
        }

        private static float StopOf(Kinds kind)
        {
            switch (kind)
            {
                case Kinds.Anvil: return AnvilStop;
                case Kinds.Chest: return ChestStop;
                case Kinds.Challenge: return ChallengeStop;
                default: return CacheStop;
            }
        }

        // The crate or the secret, unbroken and noticed, whose walk from the hero and on to the goal is at most CacheDetour
        // longer than the walk to the goal; the cheapest detour, the earlier site on a tie; -1 for none.
        private int CacheBeside(int node, OpenMapField goal, int direct)
        {
            int best = -1;
            long bestDetour = (int)(CacheDetour * OpenMapField.Unit + .5f);
            for (int pass = 0; pass < 2; pass++)
            {
                int[] sites = pass == 0 ? _crateSites : _secretSites;
                CacheField field = pass == 0 ? _phase.Crates : _phase.Secret;
                for (int i = 0; i < sites.Length; i++)
                {
                    if (field.IsBroken(i) || !Noticed(sites[i]))
                        continue;
                    OpenMapSite site = _map.Sites[sites[i]];
                    int to = _map.Nav.SiteField(sites[i])[node];
                    int on = goal[_map.EntryNode(site.X, site.Y)];
                    if (to == OpenMapField.Unreached || on == OpenMapField.Unreached)
                        continue;
                    long detour = (long)to + on - direct;
                    if (detour > bestDetour)
                        continue;
                    if (detour == bestDetour && best >= 0)
                        continue;
                    bestDetour = detour;
                    best = sites[i];
                }
            }
            return best;
        }

        private int[] SitesOf(OpenMapSiteKind kind, int count)
        {
            int have = _map.SiteCount(kind);
            int take = count < 0 ? have : Math.Min(count, have);
            var sites = new int[take];
            for (int k = 0; k < take; k++)
                sites[k] = _map.SiteIndex(kind, k + 1);
            return sites;
        }

        // The lip's jumps: from each lip cell (the owner's v), a take-off TakeOffRise north of its south edge at the cell's
        // middle and a jump of JumpRule.Range due south from there, kept where it lands (HeroJump.WouldLand) and the hero
        // stands at the take-off; each with its own field toward the take-off, built once a run.
        private void FindLips()
        {
            for (int row = 0; row < _map.Rows; row++)
                for (int column = 0; column < _map.Columns; column++)
                {
                    if (!OpenMap.IsLip(_map.Cell(column, row)))
                        continue;
                    float x = _map.CentreX(column), y = row + _map.OriginY + TakeOffRise;
                    if (!_map.Contains(x, y, HeroMotion.EdgeMargin) ||
                        !HeroJump.WouldLand(_map, x, y, 0f, -1f, out float landingX, out float landingY))
                        continue;
                    _lips.Add(new LipJump
                    {
                        TakeOffX = x, TakeOffY = y, LandingX = landingX, LandingY = landingY, HeadingX = 0f, HeadingY = -1f,
                        LandingNode = _map.EntryNode(landingX, landingY), Field = _map.Nav.BuildField(x, y)
                    });
                }
        }
    }
}
