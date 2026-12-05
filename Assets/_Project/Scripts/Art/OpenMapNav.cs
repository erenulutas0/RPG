using System;
using System.Collections.Generic;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // A distance field on an open map's walkers' lattice (docs/65 section 3.2, option A): each clear node's walking cost to
    // the field's goal node, in tenths of a floor unit - 10 a straight step, 14 a diagonal - or Unreached. Integers only:
    // the scene and the simulation build the same field from the same goal node, bit for bit, whatever order they ask in.
    public sealed class OpenMapField
    {
        public const int Unreached = int.MaxValue;
        public const int Unit = 10;
        public const int DiagonalUnit = 14;

        internal readonly int[] Cost;

        public OpenMapField(int nodeCount)
        {
            if (nodeCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(nodeCount));
            Cost = new int[nodeCount];
            for (int i = 0; i < nodeCount; i++)
                Cost[i] = Unreached;
        }

        // The goal node (-1 before the first build) and its floor point.
        public int Goal { get; internal set; } = -1;
        public float GoalX { get; internal set; }
        public float GoalY { get; internal set; }
        // The cost past which the build stopped (Unreached: none); nodes beyond it read Unreached.
        public int Bound { get; internal set; } = Unreached;
        public int NodeCount => Cost.Length;

        public int this[int node] => node >= 0 && node < Cost.Length ? Cost[node] : Unreached;

        // A node's cost in floor units, infinity where unreached.
        public float Units(int node)
        {
            int cost = this[node];
            return cost == Unreached ? float.PositiveInfinity : cost / (float)Unit;
        }

        // docs/65 V11: a layout's fields are pinned by this (FNV-1a over the costs).
        public uint Checksum()
        {
            uint hash = 2166136261;
            foreach (int cost in Cost)
            {
                hash = OpenMap.Mix(hash, (byte)cost);
                hash = OpenMap.Mix(hash, (byte)(cost >> 8));
                hash = OpenMap.Mix(hash, (byte)(cost >> 16));
                hash = OpenMap.Mix(hash, (byte)(cost >> 24));
            }
            return hash;
        }
    }

    // docs/65 section 3's navigation on an OpenMap (B1 of section 8.1), pure and shared by the scene and the simulation; the
    // map's seam members (IFloorMap: NewPursuit, Leashed, HordeSpot) answer from it:
    //
    // - fields toward goal nodes, a few kept at once (Field): the hero's, rebuilt only when the hero's node changes
    //   (TrackHero, at most 3.5 rebuilds a second at the hero's walk), and a pilot's objective's beside it, so the hero
    //   and a pilot never rebuild each other's; every query that needs the hero's field tracks the hero itself;
    // - a static field a site (SiteField: the stair, the anvils, the chests, the Keeper's stops, the start, the mouths),
    //   built once a layout - all at once at load by PrepareSiteFields;
    // - the pursuit (OpenMapPursuit, the seam's IPursuit, one a pack or a pilot as FoundryPursuit is): a walker that sees
    //   its point walks straight at it, else down its goal's field to the farthest of the next Lookahead nodes it sees -
    //   round by the ramps, never off a ledge and never by a jump, which the lattice does not have;
    // - the spawn ring by path (HordeSpot): every enemy walks 0.9-3.0 units a second against the hero's 3.5 (docs/65
    //   section 1.2, row 2), so a spawn's distance is the walk to the hero, not the line;
    // - the leash (Leashed, StepLeash): an enemy farther than LeashUnits of walk for LeashSeconds retires.
    //
    // The fields are integers on a fixed neighbour order (OpenMap.DirectionX) and each is a function of its goal alone, so
    // which fields are kept changes only the work, never an answer. Floats enter at the node a point rounds to
    // (OpenMap.NodeOf, one body) and at the sight checks a step aims by. Nothing allocates once the map is built but
    // NewPursuit and a site's field the first time it is asked for (PrepareSiteFields builds them all at load).
    public sealed class OpenMapNav
    {
        // docs/65 3.4: the leash (docs/62 3.3 proposed 18; a ledge's detour of 9-16 stays inside 20).
        public const float LeashUnits = 20f;
        public const float LeashSeconds = 2f;
        // docs/65 3.4: the ring's band by path, 7-12 units, up to 16 where the map is narrow.
        public const float SpawnNear = 7f;
        public const float SpawnFar = 12f;
        public const float SpawnFarthest = 16f;
        // The view (docs/65 1.1; the owner's level design): 9 units across, 25-30 up, so 4.5 to each side of the hero and
        // up to 15 above and below it; a spawn waits outside that rectangle grown by a unit each side.
        public const float CameraHalfWidth = 4.5f;
        public const float CameraHalfHeight = 15f;
        public const float CameraSlack = 1f;
        // The pursuit's look down the field: the farthest of the next nodes in sight (docs/65 3.2: up to four checks).
        public const int Lookahead = 4;
        // The seam's HordeSpotAttempts, FoundryMap's: the attempts a spawn's caller walks through.
        public const int HordeSpotAttempts = 96;
        // The ring's tiers, in the order HordeSpot offers them: an edge mouth off the screen 7-12 units of walk away, one
        // 12-16 away, plain floor off the screen's sides 7-12 away, 12-16 away, then the nearest mouths beyond 16 (the
        // owner's group that sets out early from a far mouth).
        public const int SpawnTiers = 5;
        // The goal fields kept at once: the hero's, a pilot's objective's and two to spare.
        public const int FieldSlots = 4;
        // Dial's buckets: more than the dearest step's cost (14), a power of two.
        private const int Buckets = 16;

        private readonly OpenMap _map;
        private readonly OpenMapField[] _slots = new OpenMapField[FieldSlots];
        private readonly long[] _slotUsed = new long[FieldSlots];
        private long _uses;
        private OpenMapField _hero;
        private int _heroGoal = -1;
        private readonly OpenMapField[] _siteFields;
        private readonly int[] _head = new int[Buckets];
        private readonly int[] _next;
        private readonly int[] _previous;
        private readonly int[] _ring;
        private readonly float[] _ringX;
        private readonly float[] _ringY;
        private readonly int[] _ringCost;
        private readonly int[] _tierStart = new int[SpawnTiers + 1];
        private int _ringGoal = -1;
        private int _ringBound;
        private bool _ringFloor;

        public OpenMapNav(OpenMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            for (int s = 0; s < FieldSlots; s++)
                _slots[s] = new OpenMapField(map.NodeCount);
            _hero = _slots[0];
            _siteFields = new OpenMapField[map.Sites.Count];
            _next = new int[map.NodeCount];
            _previous = new int[map.NodeCount];
            int capacity = map.NodeCount + map.Sites.Count;
            _ring = new int[capacity];
            _ringX = new float[capacity];
            _ringY = new float[capacity];
            _ringCost = new int[capacity];
        }

        public OpenMap Map => _map;
        // The field toward the hero's node as last tracked (all Unreached before the first track).
        public OpenMapField HeroField => _hero;
        // How many goal fields were built (the hero's and the pilots').
        public int Rebuilds { get; private set; }
        // Bounds every goal field (docs/65 3.5: to the leash's 24 units of walk if the rebuild's p99 passes 1 ms):
        // Unreached builds them whole. Changing it rebuilds each field on its next use.
        public int FieldBound { get; set; } = OpenMapField.Unreached;
        // Plain floor off the screen's sides joins the ring (docs/65 3.4); off, only the edge mouths spawn (the owner's
        // level design: "a group walks in only from an H outside the camera rectangle").
        public bool SpawnOnFloor { get; set; } = true;

        // ---- Fields ------------------------------------------------------------------------------------------------

        // Builds a field toward a goal node: Dijkstra over the lattice's valid moves with a bucket queue (Dial), stopping
        // past bound. The costs are the shortest walks whatever order the queue pops in, so the field is a function of the
        // goal alone.
        public void Build(OpenMapField field, int goal, int bound = OpenMapField.Unreached)
        {
            if (field == null || field.NodeCount != _map.NodeCount)
                throw new ArgumentException("The field belongs to another map.", nameof(field));
            int[] cost = field.Cost;
            for (int i = 0; i < cost.Length; i++)
                cost[i] = OpenMapField.Unreached;
            field.Goal = goal;
            field.Bound = bound;
            if (!_map.Clear(goal))
            {
                field.GoalX = field.GoalY = float.NaN;
                return;
            }
            field.GoalX = _map.NodeX(goal);
            field.GoalY = _map.NodeY(goal);
            for (int b = 0; b < Buckets; b++)
                _head[b] = -1;
            cost[goal] = 0;
            Link(goal, 0);
            int pending = 1;
            for (int current = 0; pending > 0; current++)
            {
                int bucket = current & (Buckets - 1);
                while (_head[bucket] >= 0)
                {
                    int node = _head[bucket];
                    Unlink(node, bucket);
                    pending--;
                    if (current > bound)
                    {
                        cost[node] = OpenMapField.Unreached;
                        continue;
                    }
                    int moves = _map.Moves(node);
                    for (int d = 0; d < OpenMap.Directions; d++)
                    {
                        if ((moves & (1 << d)) == 0)
                            continue;
                        int next = _map.Step(node, d);
                        int reach = current + OpenMap.StepCost(d);
                        int known = cost[next];
                        if (reach >= known)
                            continue;
                        if (known == OpenMapField.Unreached)
                            pending++;
                        else
                            Unlink(next, known & (Buckets - 1));
                        cost[next] = reach;
                        Link(next, reach & (Buckets - 1));
                    }
                }
            }
        }

        // The field toward a goal node: a kept one when it is there, else built into the field used longest ago - never
        // the hero's, which stays until the hero moves on.
        public OpenMapField Field(int goal)
        {
            int oldest = -1;
            for (int s = 0; s < FieldSlots; s++)
            {
                OpenMapField field = _slots[s];
                if (field.Goal == goal && field.Bound == FieldBound)
                {
                    _slotUsed[s] = ++_uses;
                    return field;
                }
                if (field == _hero && _heroGoal >= 0)
                    continue;
                if (oldest < 0 || _slotUsed[s] < _slotUsed[oldest])
                    oldest = s;
            }
            Build(_slots[oldest], goal, FieldBound);
            Rebuilds++;
            _slotUsed[oldest] = ++_uses;
            return _slots[oldest];
        }

        // A new field toward the node a floor point stands at (its entry node), the caller's own.
        public OpenMapField BuildField(float x, float y, int bound = OpenMapField.Unreached)
        {
            var field = new OpenMapField(_map.NodeCount);
            Build(field, _map.EntryNode(x, y), bound);
            return field;
        }

        // The static field toward a site's stand, built on first use and kept (docs/65 3.2: one a site, once a layout).
        public OpenMapField SiteField(int site)
        {
            if (site < 0 || site >= _siteFields.Length)
                throw new ArgumentOutOfRangeException(nameof(site));
            if (_siteFields[site] == null)
            {
                OpenMapSite s = _map.Sites[site];
                _siteFields[site] = BuildField(s.X, s.Y);
            }
            return _siteFields[site];
        }

        // Every walkable site's field at once, for a load that wants no build later.
        public void PrepareSiteFields()
        {
            for (int s = 0; s < _siteFields.Length; s++)
                if (_map.Sites[s].Kind != OpenMapSiteKind.Landmark)
                    SiteField(s);
        }

        // Points the hero's field at the hero's node, building it when no kept field has it. The hero off the lattice
        // (mid-air over a gap) keeps the node it stood at last. True when a field was built.
        public bool TrackHero(float heroX, float heroY)
        {
            int node = _map.EntryNode(heroX, heroY);
            if (node < 0)
                node = _heroGoal;
            if (node < 0)
                return false;
            int built = Rebuilds;
            _hero = Field(node);
            _heroGoal = node;
            return Rebuilds != built;
        }

        // The neighbour a walker at the node steps to down the field: the cheapest of its valid moves, strictly below the
        // node's own cost, the first in the fixed order on a tie; -1 at the goal or off the field.
        public int Downhill(OpenMapField field, int node)
        {
            int here = field[node];
            if (here == OpenMapField.Unreached || here == 0)
                return -1;
            int moves = _map.Moves(node);
            int best = -1, bestCost = here;
            for (int d = 0; d < OpenMap.Directions; d++)
            {
                if ((moves & (1 << d)) == 0)
                    continue;
                int next = _map.Step(node, d);
                int cost = field[next];
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = next;
                }
            }
            return best;
        }

        // ---- The hero's field --------------------------------------------------------------------------------------

        // The walk from a floor point to the hero, in field cost (Unreached where none).
        public int PathCost(float x, float y, float heroX, float heroY)
        {
            TrackHero(heroX, heroY);
            return _hero[_map.EntryNode(x, y)];
        }

        public float PathUnits(float x, float y, float heroX, float heroY)
        {
            int cost = PathCost(x, y, heroX, heroY);
            return cost == OpenMapField.Unreached ? float.PositiveInfinity : cost / (float)OpenMapField.Unit;
        }

        // The seam's Leashed, docs/65 3.4: farther than LeashUnits of walk from the hero, or cut off from it (or past the
        // fields' bound).
        public bool Leashed(float x, float y, float heroX, float heroY)
        {
            int cost = PathCost(x, y, heroX, heroY);
            return cost == OpenMapField.Unreached || cost > LeashUnits * OpenMapField.Unit;
        }

        // One frame of an enemy's leash for its caller: its seconds leashed run on while it stays leashed and fall to zero
        // once it is not; true once they reach LeashSeconds - the enemy retires to the body pool and the director fills its
        // place.
        public bool StepLeash(ref float seconds, float x, float y, float heroX, float heroY, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!Leashed(x, y, heroX, heroY))
            {
                seconds = 0f;
                return false;
            }
            seconds += deltaTime;
            return seconds >= LeashSeconds;
        }

        // ---- The spawn ring ----------------------------------------------------------------------------------------

        // docs/65 3.4's ring by path: the attempt-th spot of the ring round the hero, in SpawnTiers' order, each tier
        // turned by the spawn's ordinal so successive spawns come from different places (the far mouths stay nearest
        // first). Never plain floor in view; never a mouth in view (the owner's mouth that a corner shows waits). Every
        // spot stands a spawn's margin (OpenMap.SpawnMargin). False once the ring has fewer spots than the attempt. The
        // caller walks the attempts for one a body clear of the horde, as EncounterController.TryHordeSpot does.
        public bool HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y)
        {
            if (attempt < 0 || attempt >= HordeSpotAttempts)
                throw new ArgumentOutOfRangeException(nameof(attempt));
            TrackHero(heroX, heroY);
            EnsureRing();
            if (attempt >= _tierStart[SpawnTiers])
            {
                x = y = 0f;
                return false;
            }
            int tier = 0;
            while (attempt >= _tierStart[tier + 1])
                tier++;
            int start = _tierStart[tier], count = _tierStart[tier + 1] - start;
            int turn = tier == SpawnTiers - 1 ? 0 : tier < 2 ? ordinal : ordinal * 37;
            int k = start + (int)(((long)turn % count + count + (attempt - start)) % count);
            x = _ringX[k];
            y = _ringY[k];
            return true;
        }

        // The ring's size by tier round the hero's node as last tracked (the validator's V6, the tests).
        public int RingCount(int tier)
        {
            EnsureRing();
            return _tierStart[tier + 1] - _tierStart[tier];
        }

        // The tier and the walk to the hero of the ring's index-th spot, unturned (the validator, the tests).
        public void RingSpot(int index, out int tier, out int cost)
        {
            EnsureRing();
            if (index < 0 || index >= _tierStart[SpawnTiers])
                throw new ArgumentOutOfRangeException(nameof(index));
            tier = 0;
            while (index >= _tierStart[tier + 1])
                tier++;
            cost = _ringCost[index];
        }

        // Whether a floor point lies inside the view round the hero grown by the slack.
        public static bool InView(float heroX, float heroY, float x, float y) =>
            Math.Abs(x - heroX) <= CameraHalfWidth + CameraSlack && Math.Abs(y - heroY) <= CameraHalfHeight + CameraSlack;

        public OpenMapPursuit NewPursuit() => new OpenMapPursuit(this);

        // ---- Walks -------------------------------------------------------------------------------------------------

        // The walk from a floor point to a field's goal as a walker of this margin takes it: down the field, pulled
        // straight wherever the walker sees past a node (Segment at the margin). Its length in floor units (infinity when
        // the field does not reach the point); the corners into polyline (floor x, y pairs) when one is given.
        public float WalkLength(OpenMapField field, float fromX, float fromY, float margin, List<float> polyline = null)
        {
            if (field == null)
                throw new ArgumentNullException(nameof(field));
            int node = _map.EntryNode(fromX, fromY);
            if (field[node] == OpenMapField.Unreached)
                return float.PositiveInfinity;
            float anchorX = fromX, anchorY = fromY, lastX = fromX, lastY = fromY, length = 0f;
            polyline?.Add(fromX);
            polyline?.Add(fromY);
            for (int at = node; ; )
            {
                bool goal = at < 0;
                float px = goal ? field.GoalX : _map.NodeX(at), py = goal ? field.GoalY : _map.NodeY(at);
                if (!_map.Segment(anchorX, anchorY, px, py, margin) && (lastX != anchorX || lastY != anchorY))
                {
                    length += Distance(anchorX, anchorY, lastX, lastY);
                    anchorX = lastX;
                    anchorY = lastY;
                    polyline?.Add(anchorX);
                    polyline?.Add(anchorY);
                }
                lastX = px;
                lastY = py;
                if (goal)
                    break;
                int next = Downhill(field, at);
                at = next >= 0 ? next : -1;
            }
            length += Distance(anchorX, anchorY, lastX, lastY);
            polyline?.Add(lastX);
            polyline?.Add(lastY);
            return length;
        }

        // ---- Inside ------------------------------------------------------------------------------------------------

        private void Link(int node, int bucket)
        {
            int head = _head[bucket];
            _next[node] = head;
            _previous[node] = -1;
            if (head >= 0)
                _previous[head] = node;
            _head[bucket] = node;
        }

        private void Unlink(int node, int bucket)
        {
            int previous = _previous[node], next = _next[node];
            if (previous >= 0)
                _next[previous] = next;
            else
                _head[bucket] = next;
            if (next >= 0)
                _previous[next] = previous;
        }

        // The ring's spots round the hero field's goal, tier by tier.
        private void EnsureRing()
        {
            if (_ringGoal == _hero.Goal && _ringBound == _hero.Bound && _ringFloor == SpawnOnFloor)
                return;
            _ringGoal = _hero.Goal;
            _ringBound = _hero.Bound;
            _ringFloor = SpawnOnFloor;
            int count = 0;
            if (_hero.Goal < 0 || !_map.Clear(_hero.Goal))
            {
                for (int t = 0; t <= SpawnTiers; t++)
                    _tierStart[t] = 0;
                return;
            }
            float hx = _hero.GoalX, hy = _hero.GoalY;
            const int near = (int)(SpawnNear * OpenMapField.Unit), far = (int)(SpawnFar * OpenMapField.Unit);
            const int farthest = (int)(SpawnFarthest * OpenMapField.Unit);
            for (int tier = 0; tier < SpawnTiers; tier++)
            {
                _tierStart[tier] = count;
                if (tier == 2 || tier == 3)
                {
                    if (!SpawnOnFloor)
                        continue;
                    int low = tier == 2 ? near : far + 1, high = tier == 2 ? far : farthest;
                    for (int node = 0; node < _map.NodeCount; node++)
                    {
                        int cost = _hero[node];
                        if (cost < low || cost > high)
                            continue;
                        float x = _map.NodeX(node), y = _map.NodeY(node);
                        if (Math.Abs(x - hx) <= CameraHalfWidth + CameraSlack)
                            continue;
                        _ring[count] = node;
                        _ringX[count] = x;
                        _ringY[count] = y;
                        _ringCost[count] = cost;
                        count++;
                    }
                    continue;
                }
                int first = count;
                for (int s = 0; s < _map.Sites.Count; s++)
                {
                    OpenMapSite site = _map.Sites[s];
                    if (site.Kind != OpenMapSiteKind.Mouth || float.IsNaN(site.X))
                        continue;
                    if (InView(hx, hy, site.X, site.Y))
                        continue;
                    int cost = _hero[_map.EntryNode(site.X, site.Y)];
                    bool inTier = tier == 0 ? cost >= near && cost <= far
                        : tier == 1 ? cost > far && cost <= farthest
                        : cost > farthest && cost != OpenMapField.Unreached;
                    if (!inTier)
                        continue;
                    _ring[count] = s;
                    _ringX[count] = site.X;
                    _ringY[count] = site.Y;
                    _ringCost[count] = cost;
                    count++;
                }
                if (tier == SpawnTiers - 1)
                    SortByCost(first, count);
            }
            _tierStart[SpawnTiers] = count;
        }

        // Insertion sort, stable: the far mouths nearest first, the site order on a tie.
        private void SortByCost(int first, int end)
        {
            for (int i = first + 1; i < end; i++)
            {
                int ring = _ring[i], cost = _ringCost[i];
                float x = _ringX[i], y = _ringY[i];
                int j = i - 1;
                while (j >= first && _ringCost[j] > cost)
                {
                    _ring[j + 1] = _ring[j];
                    _ringX[j + 1] = _ringX[j];
                    _ringY[j + 1] = _ringY[j];
                    _ringCost[j + 1] = _ringCost[j];
                    j--;
                }
                _ring[j + 1] = ring;
                _ringX[j + 1] = x;
                _ringY[j + 1] = y;
                _ringCost[j + 1] = cost;
            }
        }

        private static float Distance(float ax, float ay, float bx, float by) =>
            (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(ax, ay, bx, by));
    }

    // One pack's or one pilot's pursuit on the open map, FoundryPursuit's successor behind the seam (IPursuit, docs/65
    // 3.3 and 3.7): it changes a walker's target only when the walker cannot walk straight at it, and then to the farthest
    // of the next Lookahead nodes down its goal's field that the walker sees, so it rounds ledges by the ramps. The goal
    // is the hero for an enemy (the nav's kept hero field) or an objective for a pilot (a field of its own among the
    // nav's kept ones), and a goal off the lattice (the hero mid-air) keeps the last node it stood at. No allocation a step.
    public sealed class OpenMapPursuit : IPursuit
    {
        private readonly OpenMapNav _nav;
        private readonly int[] _chain = new int[OpenMapNav.Lookahead];
        private int _goal = -1;

        internal OpenMapPursuit(OpenMapNav nav)
        {
            _nav = nav;
        }

        public void Target(float x, float y, float goalX, float goalY, ref float targetX, ref float targetY)
        {
            OpenMap map = _nav.Map;
            if (map.Segment(x, y, targetX, targetY, HeroMotion.EdgeMargin))
                return;
            int goal = map.EntryNode(goalX, goalY);
            if (goal >= 0)
                _goal = goal;
            int node = map.EntryNode(x, y);
            OpenMapField field = _goal >= 0 ? _nav.Field(_goal) : null;
            if (field == null || field[node] == OpenMapField.Unreached)
            {
                // Off the lattice or cut off from the goal: no way, so the walker waits where it is.
                targetX = x;
                targetY = y;
                return;
            }
            int count = 0;
            for (int at = node; count < OpenMapNav.Lookahead; )
            {
                int next = _nav.Downhill(field, at);
                if (next < 0)
                    break;
                _chain[count++] = next;
                at = next;
            }
            for (int k = count - 1; k >= 0; k--)
            {
                float nx = map.NodeX(_chain[k]), ny = map.NodeY(_chain[k]);
                if (map.Segment(x, y, nx, ny, HeroMotion.EdgeMargin))
                {
                    targetX = nx;
                    targetY = ny;
                    return;
                }
            }
            // Its own node when it sees that (a walker standing a little off the lattice's line); else it waits.
            float ox = map.NodeX(node), oy = map.NodeY(node);
            bool home = map.Segment(x, y, ox, oy, HeroMotion.EdgeMargin);
            targetX = home ? ox : x;
            targetY = home ? oy : y;
        }
    }
}
