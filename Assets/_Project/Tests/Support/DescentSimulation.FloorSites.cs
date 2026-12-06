using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // docs/66 step M0: a floor's sites on any map in the foundry simulation. A floor names its map (FoundryFloor.Layout:
    // an open map's layout, or null for the court); the run plays it - its map built fresh for the run, its sites from the
    // layout's markers (OpenMapSites) - and every room and fixture of the floor reads the sites the map in play carries
    // (ArenaGeometry.Sites, the scene's ArenaView.Geometry.Sites): the hero starts at the entry, a hall after the first
    // opens at its district, the forge room waits at the Forge's place where the sites give one, the gate boss walks out of
    // the gate and the opened gate is left from its landing, the altars stand at the sites' own, and the pit erupts only
    // where the sites' hazard is the pit's. The three floors (FoundryFloorOne, Two, Three) name no layout and play the
    // court as before, to the bit: the court's sites are FoundryMap's statics (FoundryMap.Court as IFloorSites).
    internal static partial class DescentSimulation
    {
        internal sealed partial class FoundryFloor
        {
            // The open map's layout the floor plays on (docs/66 M0), null for the court. A run builds its own map from it.
            public OpenMapLayout Layout;
        }

        internal sealed partial class FoundryResult
        {
            // docs/66 M0's readings (every run; no report reads them): where the floor began, each room's marked site (its
            // district or the Forge's place; NaN where it opened round the hero) and the hero's spot as it was reached, and
            // where the gate boss walked out (NaN where it never did).
            public float StartX = float.NaN;
            public float StartY = float.NaN;
            public float[] SiteX;
            public float[] SiteY;
            public float[] ReachedX;
            public float[] ReachedY;
            public float GateBossX = float.NaN;
            public float GateBossY = float.NaN;
        }

        private sealed partial class FoundryRun
        {
            // The radius the marked room's site is entered at (IFloorSites.RoomSiteRadius, read as the site is marked).
            private float _siteRadius = FoundryMap.RoomSiteRadius;

            // The floor's sites: the map in play's (ArenaGeometry.Sites) - the court's on the court, an open map's layout's on
            // a floor played there; the court's through docs/65's open phase (a phase on the court's floor 1).
            private IFloorSites Sites => _map.Sites;

            // The map and sites the floor plays (FoundryFloor.Layout): its layout's, built fresh for the run - the map
            // keeps its hero's field, one run's - or the court's. True when the map in play changed (the caller stands the
            // hero at the new entry and builds the floor's altars); a court floor after a court floor changes nothing.
            private bool EnterFloorMap(FoundryFloor floor)
            {
                if (floor.Layout == null)
                {
                    if (ReferenceEquals(_map.Map, FoundryMap.Court) && ReferenceEquals(_map.Sites, FoundryMap.Court))
                        return false;
                    _map = ArenaGeometry.Foundry;
                    return true;
                }
                _map = new OpenMapSites(floor.Layout.Build()).Geometry();
                if (_trace != null)
                    Emit($"floor_map layout={floor.Layout.Key} rooms={Sites.RoomSiteCount} altars={Sites.AltarCount}");
                return true;
            }

            // AltarService.Initialize: the floor's altars at its sites.
            private static AltarField AltarsOn(IFloorSites sites)
            {
                var x = new float[sites.AltarCount];
                var y = new float[sites.AltarCount];
                for (int i = 0; i < x.Length; i++)
                    sites.AltarSite(i, out x[i], out y[i]);
                return new AltarField(x, y);
            }

            // EncounterController.TryForgeSite: the forge room waits at the Forge's place where the sites give one.
            private bool TryForgeSite()
            {
                if (!Sites.ForgeSite(out float x, out float y))
                    return false;
                _siteX = x;
                _siteY = y;
                _siteRadius = Sites.RoomSiteRadius;
                return true;
            }

            // EncounterController.MarkRoomSite: a forge before it is behind the hero, and the walk is the horde's.
            private void MarkRoomSite(FloorStep step)
            {
                ReleaseWave();
                _nonCombat = false;
                _siteStep = step;
                _roomSiteOpen = true;
                _siteWait = 0f;
                _result.SiteX[step.RoomIndex] = _siteX;
                _result.SiteY[step.RoomIndex] = _siteY;
            }

            private void NoteFloorStart()
            {
                _result.StartX = HeroX;
                _result.StartY = HeroY;
            }

            private void NoteSiteReached(int roomIndex)
            {
                _result.ReachedX[roomIndex] = HeroX;
                _result.ReachedY[roomIndex] = HeroY;
            }

            private void NoteGateBoss(EntryPlacement boss)
            {
                _result.GateBossX = boss.X;
                _result.GateBossY = boss.Y;
            }
        }
    }
}
