using System;
using System.Runtime.CompilerServices;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // What one frame of the open phase did (OpenPhase.Step), for the scene and the simulation to answer in the same order.
    [Flags]
    public enum OpenPhaseEvent
    {
        None = 0,
        // The Bell rang: the stair opens for everyone and the swarm rises (SwarmDirector over OutworksRule's ladder, its
        // spawns placed by OpenSpawns with bell set).
        BellRang = 1 << 0,
        // The Bell rang while the Keeper stood: its pack leaves (released, no key).
        KeeperWithdrew = 1 << 1,
        // The Bell rang over the challenge's wave: the wave leaves, unrewarded.
        ChallengeWithdrew = 1 << 2,
        // The stair opened this frame, by the key or the Bell: its light.
        StairOpened = 1 << 3,
        // The Keeper is due (OpenPhase.KeeperDue): the caller walks its pack on at OpenPhase.KeeperStart's stop and answers
        // with KeeperArrived in the same frame.
        KeeperDue = 1 << 4,
        // An anvil was captured (OpenPhase.FrameAnvil): a level-up's offer of cards.
        AnvilCaptured = 1 << 5,
        // A chest opened (OpenPhase.FrameChest): OpenPhaseRule.ChestRewardFor by its order.
        ChestOpened = 1 << 6,
        // A crate broke (OpenPhase.FrameCrate): its cluster of drops (CacheField.Drop).
        CrateBroken = 1 << 7,
        // The secret opened: its cluster of drops.
        SecretOpened = 1 << 8,
        // The challenge started: the caller places the floor's hall wave (OpenPhaseRule.ChallengeHall, ChallengeWave) round
        // its ring and answers its fall with ChallengeCleared.
        ChallengeStarted = 1 << 9,
        // The stair was held: the phase is over and the swap to the boss room follows (OpenPhase.Swap, SwappedToBoss).
        SwapToBoss = 1 << 10,
        // docs/65 B6: the horde and the Bell's swarm stopped paying experience (OpenPhase.HordePays, HordePaysAfterBellSeconds
        // after the Bell): the caller takes the pay off every horde and swarm enemy still standing. Answered with the Bell's,
        // before the stair's light (its bit is the last only because it came last).
        HordePayEnded = 1 << 11
    }

    // docs/65 step B3: the open map's phase as one state, the successor of P0a's OutworksPhase on the court - its clock and
    // Bell, the four Tithe Anvils, the Keeper walking the layout's K stops, the chests, the crates and the secret, the
    // hall-wave challenge, the pad's set, the spawns' rule, the stair's hold and the swap to the boss room - read from an
    // open map's layout (OpenMap.Sites). The scene (B4) and the simulation (B5) step it the same way, frame by frame:
    //
    //   1. the walk step: the jump and the pad's leap (HeroLeap over Pads); a landing tells Spawns.Landed;
    //   2. the packs: the Keeper's pack walks to KeeperGoal's point (its patrol, the hero, or back to its loop);
    //   3. the horde, its state HordeState, its spawns by Spawns.Fill; the drops picked up;
    //   4. Step(deltaTime, the hero's feet), unless a choice is open (P0a's rule: nothing advances behind one), and the
    //      answers to its events in their bits' order - the Bell's swarm, the Keeper's walk-on, a card for an anvil, a
    //      chest's reward, a cache's drops, the challenge's wave, and last the swap.
    //
    // KeeperFell and ChallengeCleared are the caller's when those packs fall. Pure, no UnityEngine; every distance through
    // OutworksRule.Within or the map's integer fields. One phase a run, on the run's own map (OpenMapLayout.Build).
    public sealed class OpenPhase
    {
        private readonly int[] _stopSites;
        private readonly float[] _stopX;
        private readonly float[] _stopY;
        private int _stop;
        private int _strikesSeen;
        private float _leashed;
        private bool _stairWasOpen;
        private float _lastX = float.NaN;
        private float _lastY = float.NaN;
        private float _stairHeld;
        private bool _payEnded;

        public OpenPhase(OpenMap map) : this(map, null)
        {
        }

        // A phase on the map at the given levers (OpenPhaseRule's defaults when null). Throws when the layout lacks its
        // stair or numbers a kind's sites with a gap.
        public OpenPhase(OpenMap map, OpenPhaseLevers levers)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Levers = (levers ?? new OpenPhaseLevers()).Copy();
            Levers.Check();
            map.Nav.SpawnOnFloor = Levers.SpawnOnFloor;

            int stair = map.SiteIndex(OpenMapSiteKind.Stair, 1);
            if (stair < 0)
                throw new InvalidOperationException(map.Name + ": an open phase needs its stair.");
            StairX = map.Sites[stair].X;
            StairY = map.Sites[stair].Y;

            int[] anvils = Sites(map, OpenMapSiteKind.Anvil, Levers.AnvilCount);
            Anvils = new AnvilField(XOf(map, anvils), YOf(map, anvils), Levers.AnvilRadius, Levers.AnvilChargeSeconds,
                Levers.AnvilDecayShare);
            Chests = new ChestField(OpenPhaseRule.ChestReach, Levers.ChestOpenSeconds);
            foreach (int chest in Sites(map, OpenMapSiteKind.Chest, Levers.ChestCount))
                Chests.Add(map.Sites[chest].X, map.Sites[chest].Y);
            int[] crates = Sites(map, OpenMapSiteKind.Crate, -1);
            Crates = new CacheField(XOf(map, crates), YOf(map, crates), OpenPhaseRule.CrateRadius, Levers.CrateDrops,
                Levers.CrateExperience, Levers.CrateGold);
            int[] secrets = Sites(map, OpenMapSiteKind.Secret, -1);
            Secret = new CacheField(XOf(map, secrets), YOf(map, secrets), OpenPhaseRule.SecretRadius, Levers.SecretDrops,
                Levers.SecretExperience, Levers.SecretGold);
            int wave = map.SiteIndex(OpenMapSiteKind.HallWave, 1);
            if (wave >= 0)
                Challenge = new HallChallenge(map.Sites[wave].X, map.Sites[wave].Y, OpenPhaseRule.ChallengeRadius,
                    Levers.ChallengeStartSeconds);
            _stopSites = Sites(map, OpenMapSiteKind.KeeperStop, -1);
            _stopX = XOf(map, _stopSites);
            _stopY = YOf(map, _stopSites);
            Pads = OpenPhaseRule.PadsOf(map, Levers.PadDwellSeconds);
            Spawns = new OpenSpawns(map, Levers.BellStairSidePercent, Levers.LandingGraceSeconds);
            FrameAnvil = FrameChest = FrameCrate = -1;
        }

        public OpenMap Map { get; }
        public OpenPhaseLevers Levers { get; }
        // The phase's clock: active seconds, frozen through choices (the caller does not step it behind one).
        public float Seconds { get; private set; }
        public float BellSeconds => Levers.BellSeconds;
        public float KeeperSeconds => Levers.KeeperSeconds;
        public HordeState HordeState => BellRung
            ? HordeState.Pressure
            : OpenPhaseRule.HordeStateAt(Seconds, Levers.HordeFrom, Levers.PressureFrom);
        // docs/65 B6, the lead's call (c): the horde and the Bell's swarm pay experience until HordePaysAfterBellSeconds after
        // the Bell, nothing from then on (HordePayEnded). One body, never inlined: the scene and the simulation read it alike.
        public bool HordePays
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => !BellRung || Seconds < BellAt + Levers.HordePaysAfterBellSeconds;
        }

        // What a horde or swarm enemy walking in now pays, from its authored experience: OpenPhaseRule.HordeExperience at the
        // phase's share while the horde pays, nothing after. The scene's horde and Bell and the simulation's call it alike.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int HordeExperienceNow(int authored)
        {
            if (authored < 0)
                throw new ArgumentOutOfRangeException(nameof(authored));
            return HordePays ? OpenPhaseRule.HordeExperience(authored, Levers.HordeExperienceShare) : 0;
        }

        public AnvilField Anvils { get; }
        public ChestField Chests { get; }
        public CacheField Crates { get; }
        public CacheField Secret { get; }
        // The layout's hall-wave challenge (its W), null for a layout without one.
        public HallChallenge Challenge { get; }
        // The chest the challenge's clear left at its ring, -1 before.
        public int ChallengeChest { get; private set; } = -1;
        // The pads, for the run's HeroLeap (new HeroLeap(phase.Pads)).
        public PadSet Pads { get; }
        public OpenSpawns Spawns { get; }

        public bool KeyHeld { get; private set; }
        public bool BellRung { get; private set; }
        // When the key was taken and the Bell rang, on the phase's clock; -1 for neither yet.
        public float KeyAt { get; private set; } = -1f;
        public float BellAt { get; private set; } = -1f;
        // The stair: open with the key or for everyone at the Bell; its hold, as seconds and as the mark's fill.
        public float StairX { get; }
        public float StairY { get; }
        public bool StairOpen => KeyHeld || BellRung;
        public float StairHeld => _stairHeld;
        public float StairShare => Math.Min(1f, _stairHeld / Levers.StairHoldSeconds);
        // The stair was held: the phase is over (Step does nothing more) and Swap carries the swap.
        public bool Left { get; private set; }
        public BossSwap Swap { get; private set; }
        // Raised once, the frame the stair is held, after Step's events are set.
        public event Action<BossSwap> SwappedToBoss;

        // The last Step's events, and the anvil, chest and crate behind them (-1 for none).
        public OpenPhaseEvent Frame { get; private set; }
        public int FrameAnvil { get; private set; }
        public int FrameChest { get; private set; }
        public int FrameCrate { get; private set; }

        // ---- The Keeper ---------------------------------------------------------------------------------------------

        public KeeperState Keeper { get; private set; }
        // Its loop: the layout's K1, K2 ... in the patrol's order, the stop it heads for (0 is K1), how often it turned on
        // the hero and how often it gave the hunt up past the leash.
        public int KeeperStopCount => _stopSites.Length;
        public int KeeperStop => _stop;
        public int KeeperTurns { get; private set; }
        public int KeeperLeashes { get; private set; }

        public void KeeperStopSpot(int stop, out float x, out float y)
        {
            x = _stopX[stop];
            y = _stopY[stop];
        }

        // Whether the Keeper's pack stands on the map (patrolling or hunting).
        public bool KeeperStands => Keeper == KeeperState.Patrolling || Keeper == KeeperState.Hunting;

        // The Keeper is due: its time has come, the Bell has not rung and no challenge wave stands (one wave pack at a time,
        // docs/65 row 12). The caller walks its pack on at KeeperStart's stop and calls KeeperArrived in the same frame.
        public bool KeeperDue => Keeper == KeeperState.Waiting && _stopSites.Length > 0 && !Left && !BellRung &&
                                 Seconds >= Levers.KeeperSeconds &&
                                 (Challenge == null || Challenge.State != ChallengeState.Running);

        // The stop the Keeper walks on at: of the stops out of the hero's view (OpenMapNav.InView), the farthest from the
        // hero on foot (the hero's field); every stop in view, the farthest of them; the earlier on a tie; a stop the hero's
        // field does not reach (none, by the validator's V2) last.
        public int KeeperStart(float heroX, float heroY)
        {
            if (_stopSites.Length == 0)
                throw new InvalidOperationException(Map.Name + " has no Keeper stops.");
            OpenMapNav nav = Map.Nav;
            nav.TrackHero(heroX, heroY);
            int best = -1;
            long bestScore = long.MinValue;
            for (int k = 0; k < _stopSites.Length; k++)
            {
                int walk = nav.HeroField[Map.EntryNode(_stopX[k], _stopY[k])];
                long cost = walk == OpenMapField.Unreached ? -1L : walk;
                bool hidden = !OpenMapNav.InView(heroX, heroY, _stopX[k], _stopY[k]);
                long score = (hidden ? 1L << 40 : 0L) + cost;
                if (score > bestScore)
                {
                    best = k;
                    bestScore = score;
                }
            }
            return best;
        }

        // The Keeper's pack has walked on at a stop (KeeperStart's) and patrols on from it. Its pack's strikes count from 0.
        public void KeeperArrived(int stop)
        {
            if (Keeper != KeeperState.Waiting)
                throw new InvalidOperationException("The Keeper walks on once.");
            if (stop < 0 || stop >= _stopSites.Length)
                throw new ArgumentOutOfRangeException(nameof(stop));
            Keeper = KeeperState.Patrolling;
            _stop = stop;
            _strikesSeen = 0;
            _leashed = 0f;
        }

        // Where the Keeper's pack walks this frame, from its Captain at (keeperX, keeperY): on its loop while it patrols -
        // the next stop once this one is within KeeperStopReach - or at the hero once it has turned, which it does when the
        // hero comes within the aggro radius on foot or its pack takes a strike (strikes: the pack's strikes so far, since
        // it walked on; a rise turns it). A hunting Keeper the hero has left beyond the leash on foot for its seconds gives
        // the hunt up and walks back to the stop of its loop nearest it on foot - the caller sets its patrol pace again (the
        // state is back to Patrolling). True while the Keeper stands; the hero's point otherwise.
        public bool KeeperGoal(float keeperX, float keeperY, float heroX, float heroY, int strikes, float deltaTime,
            out float goalX, out float goalY)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            goalX = heroX;
            goalY = heroY;
            if (!KeeperStands)
                return false;
            bool struck = strikes > _strikesSeen;
            if (struck)
                _strikesSeen = strikes;
            if (Keeper == KeeperState.Patrolling && (struck || WithinWalk(keeperX, keeperY, heroX, heroY, Levers.KeeperAggroRadius)))
            {
                Keeper = KeeperState.Hunting;
                KeeperTurns++;
                _leashed = 0f;
            }
            if (Keeper == KeeperState.Hunting)
            {
                _leashed = !struck && !WithinWalk(keeperX, keeperY, heroX, heroY, Levers.KeeperLeashUnits) ? _leashed + deltaTime : 0f;
                if (_leashed < Levers.KeeperLeashSeconds || _leashed == 0f)
                    return true;
                Keeper = KeeperState.Patrolling;
                KeeperLeashes++;
                _leashed = 0f;
                _stop = NearestStop(keeperX, keeperY);
            }
            KeeperStopSpot(_stop, out goalX, out goalY);
            if (OutworksRule.Within(keeperX, keeperY, goalX, goalY, OpenPhaseRule.KeeperStopReach))
            {
                _stop = (_stop + 1) % _stopSites.Length;
                KeeperStopSpot(_stop, out goalX, out goalY);
            }
            return true;
        }

        // The Keeper's Captain fell: the Stair Key is the hero's, and the stair opens.
        public void KeeperFell()
        {
            if (!KeeperStands)
                return;
            Keeper = KeeperState.Fallen;
            KeyHeld = true;
            KeyAt = Seconds;
        }

        // ---- The challenge ------------------------------------------------------------------------------------------

        // Whether the challenge's ring is sealed now: the Keeper's pack stands or is due, the Bell has rung, or the phase is
        // over (docs/65 row 12).
        public bool ChallengeSealed => KeeperStands || KeeperDue || BellRung || Left;

        // The challenge's wave fell (the caller's count of its pack reached zero): its reward, the levers' - a chest at its
        // ring, added to Chests (ChallengeChest), or a card the caller grants as an anvil's capture. False, and nothing paid,
        // when no challenge was running.
        public bool ChallengeCleared(out ChallengeReward reward)
        {
            reward = Levers.ChallengeReward;
            if (Challenge == null || !Challenge.Clear())
                return false;
            if (reward == ChallengeReward.Chest)
                ChallengeChest = Chests.Add(Challenge.X, Challenge.Y);
            return true;
        }

        // ---- The frame ----------------------------------------------------------------------------------------------

        // One frame of the phase with the hero's feet at (heroX, heroY), the frame's last step (the order above): the clock
        // and the Bell, the stair's light, the Keeper due, the anvils, the chests, the caches, the challenge, the spawns'
        // grace and the stair's hold. Its events (also Frame); nothing once the phase is over.
        public OpenPhaseEvent Step(float deltaTime, float heroX, float heroY)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (float.IsNaN(heroX) || float.IsNaN(heroY))
                throw new ArgumentOutOfRangeException(nameof(heroX));
            FrameAnvil = FrameChest = FrameCrate = -1;
            Frame = OpenPhaseEvent.None;
            if (Left)
                return OpenPhaseEvent.None;
            OpenPhaseEvent events = OpenPhaseEvent.None;

            Seconds += deltaTime;
            if (!BellRung && Seconds >= Levers.BellSeconds)
            {
                BellRung = true;
                BellAt = Seconds;
                events |= OpenPhaseEvent.BellRang;
                if (KeeperStands)
                {
                    Keeper = KeeperState.Withdrawn;
                    events |= OpenPhaseEvent.KeeperWithdrew;
                }
                if (Challenge != null && Challenge.Withdraw())
                    events |= OpenPhaseEvent.ChallengeWithdrew;
            }
            if (BellRung && !_payEnded && !HordePays)
            {
                _payEnded = true;
                events |= OpenPhaseEvent.HordePayEnded;
            }
            if (StairOpen && !_stairWasOpen)
            {
                _stairWasOpen = true;
                events |= OpenPhaseEvent.StairOpened;
            }
            if (KeeperDue)
                events |= OpenPhaseEvent.KeeperDue;

            FrameAnvil = Anvils.Step(heroX, heroY, deltaTime);
            if (FrameAnvil >= 0)
                events |= OpenPhaseEvent.AnvilCaptured;
            FrameChest = Chests.Step(heroX, heroY, deltaTime);
            if (FrameChest >= 0)
                events |= OpenPhaseEvent.ChestOpened;
            FrameCrate = Crates.Step(heroX, heroY);
            if (FrameCrate >= 0)
                events |= OpenPhaseEvent.CrateBroken;
            if (Secret.Step(heroX, heroY) >= 0)
                events |= OpenPhaseEvent.SecretOpened;
            if (Challenge != null && Challenge.Step(heroX, heroY, deltaTime, ChallengeSealed))
                events |= OpenPhaseEvent.ChallengeStarted;
            Spawns.Tick(deltaTime);

            // The stair's hold: only while it is open and the hero stood still on it (P0a's ExitDwell).
            bool moved = heroX != _lastX || heroY != _lastY;
            _lastX = heroX;
            _lastY = heroY;
            bool holding = StairOpen && !moved && OutworksRule.Within(heroX, heroY, StairX, StairY, OpenPhaseRule.StairRadius);
            _stairHeld = holding ? _stairHeld + deltaTime : 0f;
            if (_stairHeld >= Levers.StairHoldSeconds)
            {
                Left = true;
                bool byKey = KeyHeld && !BellRung;
                // The stair's top-up (docs/65 B6): by the key, the seconds left to the Bell at the phase's rate.
                int topUp = byKey ? OpenPhaseRule.StairTopUp(Levers.BellSeconds - Seconds, Levers.StairTopUpPerSecond) : 0;
                Swap = new BossSwap(Seconds, byKey, BellRung, BellRung ? Seconds - BellAt : -1f, Anvils.Captured,
                    Chests.Opened, Crates.Broken, Secret.Broken > 0,
                    Challenge != null ? Challenge.State : ChallengeState.Ready, Keeper, OpenPhaseRule.ArriveX,
                    OpenPhaseRule.ArriveY, topUp);
                events |= OpenPhaseEvent.SwapToBoss;
            }
            Frame = events;
            if (Left)
                SwappedToBoss?.Invoke(Swap);
            return events;
        }

        // ---- Inside -------------------------------------------------------------------------------------------------

        // Whether (x, y) stands within radius of the hero on foot: the hero's field read at its node (OpenMapNav.PathCost),
        // integers against the radius in field cost.
        private bool WithinWalk(float x, float y, float heroX, float heroY, float radius)
        {
            int cost = Map.Nav.PathCost(x, y, heroX, heroY);
            return cost != OpenMapField.Unreached && cost <= (int)((float)(radius * OpenMapField.Unit) + .5f);
        }

        // The stop nearest (x, y) on foot, by the stops' static fields; the earlier on a tie, the one it headed for when no
        // stop's field reaches it.
        private int NearestStop(float x, float y)
        {
            int node = Map.EntryNode(x, y), best = _stop, bestCost = OpenMapField.Unreached;
            for (int k = 0; k < _stopSites.Length; k++)
            {
                int cost = Map.Nav.SiteField(_stopSites[k])[node];
                if (cost < bestCost)
                {
                    best = k;
                    bestCost = cost;
                }
            }
            return best;
        }

        // A kind's sites in their numbers' order (1, 2 ... count; all for -1): throws on a gap.
        private static int[] Sites(OpenMap map, OpenMapSiteKind kind, int count)
        {
            int have = map.SiteCount(kind);
            int take = count < 0 ? have : Math.Min(count, have);
            var sites = new int[take];
            for (int k = 0; k < take; k++)
            {
                sites[k] = map.SiteIndex(kind, k + 1);
                if (sites[k] < 0)
                    throw new InvalidOperationException(map.Name + ": its " + kind + " sites are not numbered 1 to " + have + ".");
            }
            return sites;
        }

        private static float[] XOf(OpenMap map, int[] sites)
        {
            var x = new float[sites.Length];
            for (int i = 0; i < sites.Length; i++)
                x[i] = map.Sites[sites[i]].X;
            return x;
        }

        private static float[] YOf(OpenMap map, int[] sites)
        {
            var y = new float[sites.Length];
            for (int i = 0; i < sites.Length; i++)
                y[i] = map.Sites[sites[i]].Y;
            return y;
        }
    }
}
