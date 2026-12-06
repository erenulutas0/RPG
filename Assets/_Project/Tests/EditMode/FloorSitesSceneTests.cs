using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // docs/66 step M0 in the scene's code (Unity only: EncounterController, PitEruptionService and OpenMapView do not compile
    // under .NET): the scene's readings of a floor's sites through IFloorSites - the districts EncounterController opens the
    // climb's halls at, on the court's sites as before and on a map's own; the pit erupting only where the sites' hazard is
    // the pit's; the open map's framing carrying the sites it is given. FloorSitesTests (CombatChecks and EditMode) holds the
    // court's sites to FoundryMap's statics and the simulation's test floor.
    public sealed class FloorSitesSceneTests
    {
        private const string FirstFloor = "Assets/_Project/Data/Floors/Floor_EmberHalls.asset";

        [Test]
        public void TheClimbsHallsOpenAtTheCourtsSitesAsBefore()
        {
            var floor = AssetDatabase.LoadAssetAtPath<FloorDefinition>(FirstFloor);
            Assert.That(floor, Is.Not.Null);
            int hallsBefore = 0;
            for (; floor != null; floor = floor.NextFloor)
            {
                RoomDefinition[] rooms = EncounterController.FoundryRooms(floor);
                for (int i = 0; i < rooms.Length; i++)
                {
                    bool court = EncounterController.TryRoomSite(rooms, i, hallsBefore, out float x, out float y);
                    bool seam = EncounterController.TryRoomSite(rooms, i, hallsBefore, FoundryMap.Court, out float sx, out float sy);
                    Assert.That(seam, Is.EqualTo(court), floor.Id + " room " + i);
                    Assert.That(sx, Is.EqualTo(x));
                    Assert.That(sy, Is.EqualTo(y));
                }
                hallsBefore += EncounterController.LaterHalls(floor);
            }
        }

        [Test]
        public void TheClimbsHallsOpenAtAMapsOwnDistricts()
        {
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            RoomDefinition[] rooms = EncounterController.FoundryRooms(AssetDatabase.LoadAssetAtPath<FloorDefinition>(FirstFloor));
            int ordinal = 0;
            for (int i = 0; i < rooms.Length; i++)
            {
                bool hall = rooms[i].Kind == RoomKind.Combat || rooms[i].Kind == RoomKind.Elite;
                bool marked = EncounterController.TryRoomSite(rooms, i, 9, sites, out float x, out float y);
                Assert.That(marked, Is.EqualTo(hall && ordinal > 0), "room " + i);
                if (marked)
                {
                    sites.RoomSite(0, ordinal, out float dx, out float dy);
                    Assert.That((x, y), Is.EqualTo((dx, dy)), "the round from D1 on the map's own districts");
                }
                if (hall)
                    ordinal++;
            }
            var bare = new OpenMapSites(new OpenMapLayout("bare", "Bare", new[] { "#######", "#..G..#", "#.....#", "#..E..#", "#######" },
                new[] { new OpenMapLayoutObject("G", 4, 2, 0), new OpenMapLayoutObject("E", 4, 4, 0) }, null, null, null).Build());
            for (int i = 0; i < rooms.Length; i++)
                Assert.That(EncounterController.TryRoomSite(rooms, i, 0, bare, out _, out _), Is.False,
                    "no district: every hall opens where the hero stands");
        }

        [Test]
        public void OnlyTheCourtsSitesErupt()
        {
            Assert.That(PitEruptionService.Erupts(ArenaGeometry.Foundry), Is.True, "the court's pit");
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            Assert.That(PitEruptionService.Erupts(sites.Geometry()), Is.False, "a map whose sites play no hazard");
            Assert.That(PitEruptionService.Erupts(new ArenaGeometry(-6f, 6f, 6f)), Is.False, "a hall's rhombus");
            // docs/65's open phase keeps the court's sites while its map is shown (ArenaView.ShowOpenMap without sites); the
            // pit holds then by the arena's IsOpenMapShown, as before.
            Assert.That(OpenMapView.Framing(map, FoundryMap.Court).Sites, Is.SameAs(FoundryMap.Court));
            Assert.That(OpenMapView.Framing(map, sites).Sites, Is.SameAs(sites));
            Assert.That(OpenMapView.Framing(map).Sites, Is.Null);
            Assert.That(OpenMapView.Framing(map, sites).Map, Is.SameAs(map));
        }
    }
}
