using System;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // The forge platform's top as a rhombus on the arena floor, in floor units with the hero at the origin: its near corner
    // behind the hero, its far corner beyond the deepest pack slot, and its half-width at the side corners. Floor depth
    // shows at half length on screen (ArenaFloor.WorldY), so the rhombus is taller than it is wide on the floor and looks
    // like a tall diamond on a portrait screen.
    //
    // A floor with a map of its own (IFloorMap, docs/65 section 3.7: the foundry court, the open map to come) carries
    // it: standing, walking, pursuit and arrivals on it are the map's, and the rhombus is only its framing extent. It
    // carries the floor's sites beside it (IFloorSites, docs/66 M0): where the floor's rooms and fixtures stand - the
    // court's on the court, an open map's layout's on a floor played there - so the map in play names both.
    public readonly struct ArenaGeometry
    {
        public readonly float NearCorner;
        public readonly float FarCorner;
        public readonly float HalfWidth;
        // The floor's map; null on a hall's plain rhombus, which the corners alone describe.
        public readonly IFloorMap Map;
        // The floor's sites; null on a hall's plain rhombus, whose rooms open round the hero.
        public readonly IFloorSites Sites;
        public static ArenaGeometry Foundry => new ArenaGeometry(-38,40,38,FoundryMap.Court,FoundryMap.Court);

        public ArenaGeometry(float nearCorner, float farCorner, float halfWidth, IFloorMap map = null, IFloorSites sites = null)
        {
            if (!(farCorner > nearCorner) || float.IsInfinity(farCorner) || float.IsInfinity(nearCorner))
                throw new ArgumentOutOfRangeException(nameof(farCorner), "The far corner must lie beyond the near corner.");
            if (!(halfWidth > 0f) || float.IsInfinity(halfWidth))
                throw new ArgumentOutOfRangeException(nameof(halfWidth));

            NearCorner = nearCorner;
            FarCorner = farCorner;
            HalfWidth = halfWidth;
            Map = map;
            Sites = sites;
        }

        // Whether the floor's map is the foundry court (what the court's backdrop reads); the rules ask Map itself.
        public bool IsFoundry => Map is FoundryMap;

        public float Middle => (NearCorner + FarCorner) / 2f;
        public float HalfDepth => (FarCorner - NearCorner) / 2f;

        // The top's extent in world units: x from -HalfWidth to +HalfWidth, y from the near to the far corner on screen.
        public float WorldBottom => ArenaFloor.WorldY(NearCorner);
        public float WorldTop => ArenaFloor.WorldY(FarCorner);
        public float WorldMiddle => ArenaFloor.WorldY(Middle);

        public bool IsOnPlatform(float floorX, float floorY) =>
            Map != null ? Map.Contains(floorX,floorY,0) : Math.Abs(floorX) / HalfWidth + Math.Abs(floorY - Middle) / HalfDepth <= 1f;

        // True when the floor point lies on the top at least margin floor units inside its rim (on a map,
        // IFloorMap.Contains).
        public bool IsOnPlatform(float floorX, float floorY, float margin)
        {
            if (float.IsNaN(margin) || margin < 0f)
                throw new ArgumentOutOfRangeException(nameof(margin));
            if (Map != null) return Map.Contains(floorX,floorY,margin);
            float halfWidth = HalfWidth - margin;
            float halfDepth = HalfDepth - margin;
            if (halfWidth <= 0f || halfDepth <= 0f)
                return false;
            return Math.Abs(floorX) / halfWidth + Math.Abs(floorY - Middle) / halfDepth <= 1f;
        }

        // Whether an enemy may stop at the floor point to strike a hero at (heroX, heroY): on a map,
        // IFloorMap.IsStoppingPoint (on the court, the point on the floor); on a plain rhombus, the point on the top
        // margin inside its rim.
        public bool IsStoppingPoint(float floorX, float floorY, float heroX, float heroY, float margin)
        {
            if (Map == null)
                return IsOnPlatform(floorX, floorY, margin);
            if (float.IsNaN(margin) || margin < 0f)
                throw new ArgumentOutOfRangeException(nameof(margin));
            return Map.IsStoppingPoint(floorX, floorY, heroX, heroY, margin);
        }

        // A point on the top by rhombus coordinates: s runs from the near corner toward the right corner, t toward the
        // left corner, both 0..1; (1, 1) is the far corner. Returned in world units.
        public void TopPoint(float s, float t, out float worldX, out float worldY)
        {
            worldX = (s - t) * HalfWidth;
            worldY = ArenaFloor.WorldY(NearCorner + (s + t) * (Middle - NearCorner));
        }

        // The rhombus coordinates of a floor point; outside the top they fall outside 0..1.
        public void RhombusCoordinates(float floorX, float floorY, out float s, out float t)
        {
            float along = (floorY - NearCorner) / (Middle - NearCorner);
            float across = floorX / HalfWidth;
            s = (along + across) / 2f;
            t = (along - across) / 2f;
        }
    }
}
