using System;
using System.Runtime.CompilerServices;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // docs/66 step M0: a floor's sites authored on an open map (IFloorSites), so a floor's rooms play on the map's own
    // grid. Read from the layout's markers (OpenMapLayout's legend), each at its stand (OpenMapSite.X, Y: its cell's
    // centre, or the nearest point within a unit where a spawn's margin fits on its level):
    //   E   the entry: where the floor starts (exactly one);
    //   D1, D2 ... the halls' districts in the round's order (none, or 1..n with no gap);
    //   F   the Forge: its room waits there, marked as a hall, until the hero walks into RoomSiteRadius of it (at most one;
    //       none and the forge opens where the hero stands, as the court's);
    //   Y1, Y2 ... the altars (none, or 1..n with no gap);
    //   G   the gate (exactly one): the gate boss's spot and the landing the hero holds still on to leave the floor.
    // The constructor throws where a marker the floor needs is missing, doubled, out of order or without a stand, so a
    // layout whose sites build plays every room.
    //
    // The rules beside the markers, each its own body here (the scene and the simulation both call it):
    //   - the round: a floor on its own map takes its districts in order from D1 - the hall after the floor's first at D1,
    //     the next at D2, round again past the last - whatever the floors above opened (the court's round runs across the
    //     climb, FoundryMap.RoomSite; a new map's route is its author's);
    //   - a district's and the Forge's radius RoomRadius, the court's 1.6;
    //   - the gate's wave: the boss at G's stand, an escort alternately west and east of it along the floor's x (across a
    //     north gate's axis) EscortSpacing further out each pair, as the court's escort alternates across its door; where
    //     that spot lacks a spawn's margin of floor or a straight walk from the boss, the same spot EscortSpacing further
    //     south, up to EscortRows rows; none, and PlaceAtGate throws (the layout's apron is too small);
    //   - the centre's hazard: none, or the floor's own rule's kind given here (never the court's pit, whose band is the
    //     court's own);
    //   - a room's chest (docs/66 M1, ChestSpot): ChestRule's ring round the map's middle where it stands on floor, each of
    //     its four turns carried outward along its own direction off solid ground (the Choir's bell dais) - ChestRing.
    // Pure, immutable once built; it reads its map's ground (Contains, Segment) and never its navigation, so one sites
    // object may serve the map it was built on for one run.
    public sealed class OpenMapSites : IFloorSites
    {
        // A district's and the Forge's radius: the court's (FoundryMap.RoomSiteRadius).
        public const float RoomRadius = FoundryMap.RoomSiteRadius;
        // The gate's escort, along the floor's x then south: the court's spacing (FoundryMap.GateBossSpacing).
        public const float EscortSpacing = FoundryMap.GateBossSpacing;
        public const int EscortRows = 4;
        // The room chest's ring (ChestRing): ChestRule.PreferredDistance in tenths of a unit, and how many tenths a turn may
        // be carried outward (20 units: past any solid centre a layout may hold).
        public const int ChestTenths = 18;
        public const int ChestStepLimit = 200;

        private readonly OpenMap _map;
        private readonly float _entryX;
        private readonly float _entryY;
        private readonly float[] _roomX;
        private readonly float[] _roomY;
        private readonly bool _hasForge;
        private readonly float _forgeX;
        private readonly float _forgeY;
        private readonly float[] _altarX;
        private readonly float[] _altarY;
        private readonly float _gateX;
        private readonly float _gateY;
        private readonly float[] _chestX = new float[4];
        private readonly float[] _chestY = new float[4];

        public OpenMapSites(OpenMap map, FloorHazard hazard = FloorHazard.None)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            if (hazard == FloorHazard.PitEruption)
                throw new ArgumentException("The pit's eruption is the court's: its band is the court's pit (PitEruptionRule).",
                    nameof(hazard));
            Hazard = hazard;
            if (map.SiteCount(OpenMapSiteKind.Entry) != 1)
                throw new InvalidOperationException(map.Name + ": a floor's map has one entry (E).");
            if (map.SiteCount(OpenMapSiteKind.Gate) != 1)
                throw new InvalidOperationException(map.Name + ": a floor's map has one gate (G).");
            if (map.SiteCount(OpenMapSiteKind.Forge) > 1)
                throw new InvalidOperationException(map.Name + ": a floor's map has one Forge (F) at most.");
            StandOf(OpenMapSiteKind.Entry, 1, out _entryX, out _entryY);
            StandOf(OpenMapSiteKind.Gate, 1, out _gateX, out _gateY);
            _hasForge = map.SiteCount(OpenMapSiteKind.Forge) == 1;
            if (_hasForge)
                StandOf(OpenMapSiteKind.Forge, 1, out _forgeX, out _forgeY);
            Numbered(OpenMapSiteKind.HallDistrict, out _roomX, out _roomY);
            Numbered(OpenMapSiteKind.Altar, out _altarX, out _altarY);
            ChestRing(map, _chestX, _chestY);
        }

        // The map the sites stand on.
        public OpenMap Map => _map;

        // The map and these sites as the floor in play (ArenaGeometry), framed as the simulation frames an open map: its
        // rows from the origin, half its columns either side (ChestRule's ring stands round the framing's middle row).
        public ArenaGeometry Geometry() =>
            new ArenaGeometry(_map.OriginY, _map.OriginY + _map.Rows, _map.Columns / 2f, _map, this);

        // ---- IFloorSites ----------------------------------------------------------------------------------------------

        public void Entry(out float x, out float y)
        {
            x = _entryX;
            y = _entryY;
        }

        public int RoomSiteCount => _roomX.Length;
        public float RoomSiteRadius => RoomRadius;

        // The round from D1 (above): hallsBefore is checked as the court checks it, and not read.
        public void RoomSite(int hallsBefore, int ordinal, out float x, out float y)
        {
            if (hallsBefore < 0)
                throw new ArgumentOutOfRangeException(nameof(hallsBefore));
            if (ordinal < 1)
                throw new ArgumentOutOfRangeException(nameof(ordinal));
            if (_roomX.Length == 0)
                throw new InvalidOperationException(_map.Name + " has no hall district (D1...).");
            int i = (ordinal - 1) % _roomX.Length;
            x = _roomX[i];
            y = _roomY[i];
        }

        public bool ForgeSite(out float x, out float y)
        {
            x = _forgeX;
            y = _forgeY;
            return _hasForge;
        }

        public int AltarCount => _altarX.Length;

        public void AltarSite(int altar, out float x, out float y)
        {
            x = _altarX[altar];
            y = _altarY[altar];
        }

        public void GateExitSpot(out float x, out float y)
        {
            x = _gateX;
            y = _gateY;
        }

        public void PlaceAtGate(int count, EntryPlacement[] output)
        {
            if (output == null)
                throw new ArgumentNullException(nameof(output));
            if (count < 0 || count > output.Length)
                throw new ArgumentOutOfRangeException(nameof(count));
            for (int slot = 0; slot < count; slot++)
            {
                if (!GateSpot(slot, out float x, out float y))
                    throw new InvalidOperationException(_map.Name + "'s gate has too little floor round it for its wave's slot " +
                                                        slot + ".");
                output[slot] = new EntryPlacement(EntrySide.Far, 0, x, y);
            }
        }

        public FloorHazard Hazard { get; }

        // ChestRing's spot for the room's turn (roomIndex mod 4, ChestRule.SpotFor's order: east, north, west, south); false
        // for a turn ChestRing found no floor for (a corridor of a test's layout), whose chest stands on ChestRule's own ring.
        public bool ChestSpot(int roomIndex, out float x, out float y)
        {
            if (roomIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(roomIndex));
            int turn = roomIndex % 4;
            x = _chestX[turn];
            y = _chestY[turn];
            if (!float.IsNaN(x))
                return true;
            x = y = 0f;
            return false;
        }

        // docs/66 M1, the room chest's ring on an open map: ChestRule's - ChestRule.PreferredDistance east, north, west and
        // south of the map's middle, floor (0, OriginY + Rows / 2), the framing's middle row in the scene
        // (OpenMapView.Framing) and the simulation (Geometry) alike, both wide enough that ChestRule never shortens the ring -
        // each turn where a spawn's margin of floor stands (OpenMap.SpawnMargin, as a site's stand), else carried outward
        // along its own direction a tenth of a unit at a time to the first point that has it. So a ring on floor stands where
        // ChestRule always stood it, to the bit (the Observatory's, M0's test hall's), and one over solid ground - the Choir's
        // bell dais - stands just off its rim, between the dais and the pillars. A turn with no floor within ChestStepLimit
        // tenths is NaN: ChestSpot leaves it to ChestRule's own ring. One body for the scene and the simulation, never
        // inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ChestRing(OpenMap map, float[] x, float[] y)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            if (x == null || y == null || x.Length < 4 || y.Length < 4)
                throw new ArgumentException("The ring has four turns.");
            float middle = (float)(map.OriginY + (float)(map.Rows * .5f));
            for (int turn = 0; turn < 4; turn++)
            {
                bool found = false;
                for (int step = 0; step <= ChestStepLimit; step++)
                {
                    float distance = step == 0 ? ChestRule.PreferredDistance : (ChestTenths + step) / 10f;
                    float sx = turn == 0 ? distance : turn == 2 ? -distance : 0f;
                    float sy = turn == 1 ? (float)(middle + distance) : turn == 3 ? (float)(middle - distance) : middle;
                    if (!map.Contains(sx, sy, OpenMap.SpawnMargin))
                        continue;
                    x[turn] = sx;
                    y[turn] = sy;
                    found = true;
                    break;
                }
                if (!found)
                    x[turn] = y[turn] = float.NaN;
            }
        }

        // The gate wave's slot's spot (above): the boss at the gate's stand, an escort beside it, south where it must be.
        // One body, never inlined, for the scene and the simulation (docs/66 section 4).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool GateSpot(int slot, out float x, out float y)
        {
            if (slot < 0)
                throw new ArgumentOutOfRangeException(nameof(slot));
            x = _gateX;
            y = _gateY;
            if (slot == 0)
                return true;
            float across = (float)(((slot + 1) / 2) * (slot % 2 == 1 ? -EscortSpacing : EscortSpacing));
            for (int row = 0; row <= EscortRows; row++)
            {
                float sx = _gateX + across, sy = _gateY - (float)(row * EscortSpacing);
                if (!_map.Contains(sx, sy, OpenMap.SpawnMargin) || !_map.Segment(_gateX, _gateY, sx, sy, HeroMotion.EdgeMargin))
                    continue;
                x = sx;
                y = sy;
                return true;
            }
            return false;
        }

        // ---- The markers ----------------------------------------------------------------------------------------------

        private void StandOf(OpenMapSiteKind kind, int ordinal, out float x, out float y)
        {
            int index = _map.SiteIndex(kind, ordinal);
            if (index < 0)
                throw new InvalidOperationException(_map.Name + " has no " + kind + " " + ordinal + ".");
            OpenMapSite site = _map.Sites[index];
            if (float.IsNaN(site.X) || float.IsNaN(site.Y))
                throw new InvalidOperationException(_map.Name + "'s " + site + " has no stand: no spawn's margin of floor " +
                                                    "within a unit of its cell.");
            x = site.X;
            y = site.Y;
        }

        // A kind numbered 1..n with no gap and no double, in its numbers' order.
        private void Numbered(OpenMapSiteKind kind, out float[] x, out float[] y)
        {
            int count = _map.SiteCount(kind);
            x = new float[count];
            y = new float[count];
            for (int ordinal = 1; ordinal <= count; ordinal++)
            {
                int seen = 0;
                foreach (OpenMapSite site in _map.Sites)
                    if (site.Kind == kind && site.Ordinal == ordinal)
                        seen++;
                if (seen != 1)
                    throw new InvalidOperationException(_map.Name + ": its " + kind + " sites are not numbered 1.." + count +
                                                        " once each (" + ordinal + " is there " + seen + " times).");
                StandOf(kind, ordinal, out x[ordinal - 1], out y[ordinal - 1]);
            }
        }
    }
}
