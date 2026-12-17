using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // A floor's walkable ground and how enemies cross it: the seam between the rules that walk, place and chase actors
    // (HeroMotion, PackMotion, EntrySides, the horde's spawns, the autopilot's footwork, the Descent simulation) and the map
    // they walk on (docs/65 section 3.3, step B0). The foundry court is one (FoundryMap.Court); the open map's cell grid is
    // the next (docs/65 B1). ArenaGeometry carries its floor's map, and every caller asks the map of the moment - the
    // scene's ArenaView.Geometry, the simulation's run - so a floor swaps its map without a caller changing.
    //
    // Coordinates are floor units, the floor's origin where a run starts (ArenaFloor: a point draws at x, y * 0.5). Every
    // answer is deterministic - the same arguments, and for the members that take the hero the same hero, give the same
    // answer on every runtime - so the scene and the simulation agree to the last bit. A map's floats come from its own
    // bodies only: no caller repeats a map's arithmetic (the lesson of ArenaFloor.FloorDistanceSquared, docs/21). Nothing
    // allocates once the map is built but NewPursuit. A map may keep state about the hero (the open map's distance field,
    // rebuilt when a query names the hero in another cell): such a map serves one run, and the simulation gives each run its
    // own. The court keeps none and is shared by every run.
    public interface IFloorMap
    {
        // True when a walker can stand at (x, y) with margin floor units of ground round it: the square of half-side margin
        // centred there, along the map's own axes, lies wholly on walkable ground of one piece - no void, gap or wall under
        // it and, on a map with levels, no ledge across it. Margin 0 asks for the point alone. Callers pass
        // HeroMotion.EdgeMargin for anyone standing, HeroMotion.EdgeMargin + 0.02 for a spawn.
        bool Contains(float x, float y, float margin);

        // True when a walker with that margin can walk the straight line from (x, y) to (tx, ty): the square swept along it
        // stays on walkable ground and crosses no wall and no ledge - a walker changes level only along a ramp. Both ends
        // count; touching a boundary blocks. Not promised symmetric to the last bit: callers ask in the direction they walk.
        bool Segment(float x, float y, float tx, float ty, float margin);

        // Walks a walker standing at (x, y) by up to (dx, dy), and says whether it moved: in max(1, ceil(max(|dx|, |dy|) /
        // 0.15)) equal sub-steps, each taken straight where Segment allows it, else split along the map's two axes, each
        // part taken where Segment allows it - a slide along a wall. A walker that starts on the ground ends on it.
        bool Move(ref float x, ref float y, float dx, float dy, float margin);

        // Presentation only: the ground's height at (x, y) in screen units, added to the drawn y (a point draws at
        // x, y * 0.5 + Height). No rule, navigation or simulation reads it.
        float Height(float x, float y);

        // Whether a jump taking off at (fromX, fromY) may land at (toX, toY), with no side effect: the landing is
        // Contains(to, HeroMotion.EdgeMargin), on a level no higher than the take-off's, and the straight track crosses no
        // wall (gaps, void and lower ground may be flown over). The range, the heading's correction, the landing assist
        // and "no landing: stay, spend no charge" are the caller's.
        bool CanLand(float fromX, float fromY, float toX, float toY);

        // Whether an enemy may stop at (x, y) to strike a hero at (heroX, heroY): Contains(x, y, margin) and, on a map
        // with levels, a straight walk between the hero and the point (Segment with the margin), so no ledge or wall
        // stands between a striker and its target. PackMotion turns each enemy's point round the hero until this holds.
        bool IsStoppingPoint(float x, float y, float heroX, float heroY, float margin);

        // A fresh pursuit for one pack or one pilot (PackMotion makes one when it is made). It may cache work for its
        // walkers, so it is never shared between packs or runs. Called when a pack is made, never a frame.
        IPursuit NewPursuit();

        // Whether an enemy at (x, y) stands beyond the map's leash from a hero at (heroX, heroY) by walking distance. The
        // caller counts how long it stays leashed before it retires the enemy. A map without a leash never leashes.
        bool Leashed(float x, float y, float heroX, float heroY);

        // How many candidate spots HordeSpot offers a spawn; fixed for the map's life.
        int HordeSpotAttempts { get; }

        // The attempt-th candidate spot (0 .. HordeSpotAttempts - 1, the map's preferred first) for the horde's
        // ordinal-th spawn round a hero at (heroX, heroY): true with the spot when a walker stands there with
        // HeroMotion.EdgeMargin + 0.02 round it, false when it does not and the caller tries the next attempt. No random
        // draw: the ordinal turns the choice, so successive spawns come from all round. The caller refuses a spot within
        // a body's spacing of a living horde enemy and takes the first that passes.
        bool HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y);

        // Lays a wave of count enemies (1 .. PackLayout.MaxPackSize, at most output.Length) round a hero at (heroX, heroY)
        // into output[0 .. count): each spot Contains(spot, HeroMotion.EdgeMargin + 0.02), a straight walk from the hero
        // (Segment with HeroMotion.EdgeMargin) and at least separation from the wave's earlier spots
        // (ArenaFloor.FloorDistanceSquared), its side EntrySides.SideOf(ordinal, slot) and its lateral 0. Where the
        // ground round the hero cannot hold the wave so, the court throws InvalidOperationException; the open map draws the
        // slot in toward the hero, still in sight (OpenMap.PlacePack), and never throws for it.
        void PlacePack(int ordinal, int count, float heroX, float heroY, float separation, EntryPlacement[] output);
    }

    // How a walker gets round what stands between it and its goal (IFloorMap.NewPursuit): one a pack, one a pilot.
    public interface IPursuit
    {
        // A walker at (x, y) heads for (targetX, targetY), a point at or beside its goal (goalX, goalY) - an enemy's
        // stopping point beside the hero, a pilot's objective itself. Where the walker reaches the target in a straight
        // walk (Segment with HeroMotion.EdgeMargin) the target stays; otherwise it becomes the next point to walk to on a
        // way to the goal, one the walker reaches in a straight walk; with no way at all, the walker's own spot (it waits).
        // Called for every walker every step: it allocates nothing. The goal may move between calls; the pursuit may redo
        // its work when it does.
        void Target(float x, float y, float goalX, float goalY, ref float targetX, ref float targetY);
    }
}
