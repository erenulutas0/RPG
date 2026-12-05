using Cryptforge.Art;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation height only. Combat, navigation and saves continue to use FoundryMap's
    // orthonormal floor coordinates. All ground contacts use this one projection.
    //   docs/65 step B4a: while a run plays on the open map (ArenaView.ShowOpenMap), the floor in play is that map, and
    // Lift - what the camera, every actor, effect and number, and the views that follow them read - is its height
    // (IFloorMap.Height: a level's lift, a ramp's along its run). The court's own features placed once from the court's
    // ramp (the altars' sigils, the pit's band) read CourtLift, whatever floor is in play. The map is set and cleared by
    // the scene's ArenaView that shows it, and by no other: a restart's new scene may begin before the old one goes (as the
    // Outworks channel's owner knows).
    internal static class FoundrySurface
    {
        // The ramp is the court map's: FoundryMap.RampHeight, the one body IFloorMap.Height answers with too.
        internal const float RampStart = FoundryMap.RampStart, RampEnd = FoundryMap.RampEnd, Rise = FoundryMap.RampRise;
        internal static float Height(float u) => FoundryMap.RampHeight(u);
        internal static Vector3 Project(float u, float v)
        {
            FoundryMap.ToFloor(u, v, out float x, out float y);
            return new Vector3(x, y * .5f + Height(u), 0);
        }
        // The lift of the floor in play at a flat world point: the open map's height while it is shown, the court's ramp
        // otherwise.
        internal static float Lift(Vector3 flatWorld, Vector3 region) => _openMap != null
            ? _openMap.Height(flatWorld.x - region.x, (flatWorld.y - region.y) * 2)
            : CourtLift(flatWorld, region);
        // The court's ramp at a flat world point, whatever floor is in play.
        internal static float CourtLift(Vector3 flatWorld, Vector3 region) =>
            FoundryMap.Height(flatWorld.x - region.x, (flatWorld.y - region.y) * 2);

        private static IFloorMap _openMap;
        private static object _openMapOwner;

        // Whether the floor in play is an open map (its depth needs no court's projection or silhouettes), and which.
        internal static bool IsOpenMapInPlay => _openMap != null;
        internal static IFloorMap OpenMapInPlay => _openMap;

        // The owner's open map becomes the floor in play.
        internal static void ShowOpenMap(IFloorMap map, object owner)
        {
            _openMap = map ?? throw new System.ArgumentNullException(nameof(map));
            _openMapOwner = owner ?? throw new System.ArgumentNullException(nameof(owner));
        }

        // The owner's open map leaves play (its scene goes, or B4b's stair hands the floor to the court); another owner's
        // stays.
        internal static void HideOpenMap(object owner)
        {
            if (!ReferenceEquals(_openMapOwner, owner))
                return;
            _openMap = null;
            _openMapOwner = null;
        }

        // An open map another scene left in play goes as this scene's arena wakes (a restart's new scene begins before the
        // old one's OnDestroy).
        internal static void ForgetOtherOwners(object owner)
        {
            if (_openMapOwner != null && !ReferenceEquals(_openMapOwner, owner))
            {
                _openMap = null;
                _openMapOwner = null;
            }
        }
        // Invert the continuous piecewise-linear surface; never infer floor coordinates
        // from an elevated point with the old flat inverse (lighting and clipping would drift).
        internal static void ToDesign(float x, float projectedY, out float u, out float v)
        {
            float q = (x + projectedY * 2) * FoundryMap.Axis;
            float gain = 2 * FoundryMap.Axis;
            float slope = Rise / (RampEnd - RampStart);
            u = q <= RampStart ? q : q >= RampEnd + gain * Rise ? q - gain * Rise
                : (q + gain * slope * RampStart) / (1 + gain * slope);
            v = u - x / FoundryMap.Axis;
        }
    }
}
