using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // The hazard a floor plays at its centre, beside its rooms. The court's is its furnace pit's eruption
    // (PitEruptionRule: the band round the court's pit, so only the court plays it); a floor on another map plays its own
    // rule's or none (docs/66 M1: the Choir of Gears' bell, BellRule; the Ashen Observatory's ash tide, AshTideRule). Each
    // hazard's service runs only while the floor in play's sites name its kind (PitEruptionService, BellService,
    // AshTideService).
    public enum FloorHazard : byte
    {
        None = 0,
        PitEruption = 1,
        Bell = 2,
        AshTide = 3
    }

    // Where a floor's rooms and fixtures stand on its map (docs/66 step M0): the entry, the halls' districts, the Forge,
    // the altars, the gate (its landing, the boss's spot and its escort) and the centre's hazard. The walk's seam is
    // IFloorMap (docs/65 3.7); this is the rooms' seam beside it, so a floor's rooms play on any map. ArenaGeometry carries
    // a floor's sites with its map - the scene's ArenaView.Geometry, the simulation's FoundryRun map - and every rule that
    // places a room or a fixture asks them: EncounterController (the districts, the Forge's walk, the gate), AltarService,
    // PitEruptionService, the views and the autopilot that read a district's radius, and the Descent simulation's mirror of
    // each. The court is one (FoundryMap.Court, its statics to the bit); an open map's layout authors another
    // (OpenMapSites, from the layout's markers - E the entry, D1... the districts, F the Forge, Y1... the altars, G the
    // gate). The horde's ring is the map's (IFloorMap.HordeSpot), not a site.
    //
    // Floor units, the floor's origin where a run starts, as IFloorMap's. Deterministic: the same arguments give the same
    // answer on every runtime, each from the sites' own body, so the scene and the simulation agree to the bit and no
    // caller repeats the arithmetic (docs/21's lesson). Nothing allocates once the sites are built.
    public interface IFloorSites
    {
        // Where a floor on this map starts: the hero stands here as its first room begins (the court's origin).
        void Entry(out float x, out float y);

        // The halls' districts: how many, the radius a hero walks into to begin a marked hall (ExitRule.IsWithinReach), and
        // the district of a floor's combat or elite room by its order among the floor's halls (ordinal 1 the second hall:
        // the first is fought where the floor begins) after hallsBefore, the halls the run's earlier floors added to the
        // round (EncounterController.LaterHalls). With no district (RoomSiteCount 0) every hall opens where the hero stands
        // and RoomSite is never asked.
        int RoomSiteCount { get; }
        float RoomSiteRadius { get; }
        void RoomSite(int hallsBefore, int ordinal, out float x, out float y);

        // The Forge's place: true with the point a floor's forge room waits at, marked as a hall is, until the hero walks
        // into RoomSiteRadius of it; false where the forge opens where the hero stands (the court).
        bool ForgeSite(out float x, out float y);

        // The floor's altars (AltarRule, AltarField): how many, and each one's point.
        int AltarCount { get; }
        void AltarSite(int altar, out float x, out float y);

        // The gate: the opened gate's landing the hero holds still on to leave the floor (ExitRule.GateRadius), and the gate
        // boss's wave walking out of it - count (1 .. PackLayout.MaxPackSize, at most output.Length) spots into
        // output[0 .. count), the boss first on the door's axis, any escort beside it; each EntrySide.Far, lateral 0. The
        // wave then marches on the hero (EncounterController.GateMarchFactor).
        void GateExitSpot(out float x, out float y);
        void PlaceAtGate(int count, EntryPlacement[] output);

        // The hazard the floor plays at its centre (FloorHazard): the court's pit eruption, an open map's own rule, or none.
        FloorHazard Hazard { get; }

        // Where a room's chest stands on this map (docs/66 M1; ChestRule.SpotFor asks first, for the scene's ChestSpawner and
        // the simulation alike): false where ChestRule's own ring round the framing's middle row is the map's - the court's,
        // to the bit - and true with the spot of the room's index (its ring's turn, roomIndex mod 4) where the sites stand it
        // themselves (OpenMapSites: the ring kept off a solid centre such as the Choir's bell dais).
        bool ChestSpot(int roomIndex, out float x, out float y);
    }
}
