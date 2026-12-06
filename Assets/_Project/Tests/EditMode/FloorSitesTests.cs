using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step M0: a floor's sites on any map (IFloorSites). The court's are FoundryMap's statics to the bit; an open
    // map's layout authors its own (OpenMapSites, from the markers E, D1..., F, Y1..., G); ArenaGeometry carries them with
    // the map; and in the foundry simulation a floor naming a layout (FoundryFloor.Layout) plays its rooms - the halls at
    // their districts, the Forge at its place, the elites, the gate boss out of its gate - from its entry to the boss's
    // fall, while the three floors play the court as before. CombatChecks and EditMode alike.
    public sealed class FloorSitesTests
    {
        private static IFloorSites Court => FoundryMap.Court;

        private static OpenMapSite Site(OpenMap map, OpenMapSiteKind kind, int ordinal)
        {
            int index = map.SiteIndex(kind, ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), kind + " " + ordinal);
            return map.Sites[index];
        }

        // ---- The court ------------------------------------------------------------------------------------------------

        [Test]
        public void TheCourtsSitesAreFoundryMapsStaticsToTheBit()
        {
            Court.Entry(out float entryX, out float entryY);
            Assert.That(entryX, Is.EqualTo(0f));
            Assert.That(entryY, Is.EqualTo(0f), "a run starts at the court's origin");
            Assert.That(Court.RoomSiteCount, Is.EqualTo(FoundryMap.RoomSiteCount));
            Assert.That(Court.RoomSiteRadius, Is.EqualTo(FoundryMap.RoomSiteRadius));
            for (int hallsBefore = 0; hallsBefore <= 12; hallsBefore++)
                for (int ordinal = 1; ordinal <= 12; ordinal++)
                {
                    Court.RoomSite(hallsBefore, ordinal, out float x, out float y);
                    FoundryMap.RoomSite(hallsBefore, ordinal, out float sx, out float sy);
                    Assert.That(BitConverter.SingleToInt32Bits(x), Is.EqualTo(BitConverter.SingleToInt32Bits(sx)));
                    Assert.That(BitConverter.SingleToInt32Bits(y), Is.EqualTo(BitConverter.SingleToInt32Bits(sy)));
                }
            Assert.Throws<ArgumentOutOfRangeException>(() => Court.RoomSite(-1, 1, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => Court.RoomSite(0, 0, out _, out _));
            Assert.That(Court.ForgeSite(out _, out _), Is.False, "the court's forge opens where the hero stands");
            Assert.That(Court.AltarCount, Is.EqualTo(FoundryMap.AltarCount));
            for (int altar = 0; altar < Court.AltarCount; altar++)
            {
                Court.AltarSite(altar, out float x, out float y);
                FoundryMap.AltarSite(altar, out float sx, out float sy);
                Assert.That(BitConverter.SingleToInt32Bits(x), Is.EqualTo(BitConverter.SingleToInt32Bits(sx)));
                Assert.That(BitConverter.SingleToInt32Bits(y), Is.EqualTo(BitConverter.SingleToInt32Bits(sy)));
            }
            Court.GateExitSpot(out float exitX, out float exitY);
            FoundryMap.GateExitSpot(out float staticX, out float staticY);
            Assert.That(BitConverter.SingleToInt32Bits(exitX), Is.EqualTo(BitConverter.SingleToInt32Bits(staticX)));
            Assert.That(BitConverter.SingleToInt32Bits(exitY), Is.EqualTo(BitConverter.SingleToInt32Bits(staticY)));
            for (int count = 1; count <= 6; count++)
            {
                var seam = new EntryPlacement[count];
                var statics = new EntryPlacement[count];
                Court.PlaceAtGate(count, seam);
                FoundryMap.PlaceAtGate(count, statics);
                for (int slot = 0; slot < count; slot++)
                {
                    Assert.That(seam[slot].Side, Is.EqualTo(statics[slot].Side));
                    Assert.That(seam[slot].Lateral, Is.EqualTo(statics[slot].Lateral));
                    Assert.That(BitConverter.SingleToInt32Bits(seam[slot].X), Is.EqualTo(BitConverter.SingleToInt32Bits(statics[slot].X)));
                    Assert.That(BitConverter.SingleToInt32Bits(seam[slot].Y), Is.EqualTo(BitConverter.SingleToInt32Bits(statics[slot].Y)));
                }
            }
            Assert.That(Court.Hazard, Is.EqualTo(FloorHazard.PitEruption), "the court's pit erupts");
        }

        [Test]
        public void TheArenaGeometryCarriesTheFloorsSitesWithItsMap()
        {
            Assert.That(ArenaGeometry.Foundry.Sites, Is.SameAs(FoundryMap.Court), "the court's map and sites together");
            Assert.That(ArenaGeometry.Foundry.Map, Is.SameAs(FoundryMap.Court));
            Assert.That(new ArenaGeometry(-6f, 6f, 6f).Sites, Is.Null, "a hall's plain rhombus has none: its rooms open round the hero");
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            ArenaGeometry geometry = sites.Geometry();
            Assert.That(geometry.Map, Is.SameAs(map));
            Assert.That(geometry.Sites, Is.SameAs(sites));
            Assert.That(geometry.Middle, Is.EqualTo(map.OriginY + map.Rows / 2f), "framed as the simulation frames an open map");
            Assert.That(new ArenaGeometry(-6f, 6f, 6f, map, sites).Sites, Is.SameAs(sites));
        }

        [Test]
        public void TheRoomsAfterTheOpenMapsStairReadTheCourtsSites()
        {
            RoomKind[] kinds =
            {
                RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Elite, RoomKind.Boss
            };
            for (int hallsBefore = 0; hallsBefore <= 6; hallsBefore++)
                for (int index = 0; index < kinds.Length; index++)
                {
                    bool seam = OpenMapRun.SiteAfterSwap(kinds, index, hallsBefore, Court, out float x, out float y);
                    bool court = OpenMapRun.SiteAfterSwap(kinds, index, hallsBefore, out float cx, out float cy);
                    Assert.That(seam, Is.EqualTo(court));
                    Assert.That(x, Is.EqualTo(cx));
                    Assert.That(y, Is.EqualTo(cy));
                }
            var none = new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2)).Build());
            Assert.That(OpenMapRun.SiteAfterSwap(kinds, 4, 0, none, out _, out _), Is.False, "no district: round the hero");
            Assert.Throws<ArgumentNullException>(() => OpenMapRun.SiteAfterSwap(kinds, 4, 0, null, out _, out _));
        }

        // ---- An open map's layout -------------------------------------------------------------------------------------

        [Test]
        public void TheLayoutReadsTheFloorsMarkers()
        {
            Assert.That(OpenMapLayout.KindOf("D3"), Is.EqualTo(OpenMapSiteKind.HallDistrict));
            Assert.That(OpenMapLayout.KindOf("F"), Is.EqualTo(OpenMapSiteKind.Forge));
            Assert.That(OpenMapLayout.KindOf("G"), Is.EqualTo(OpenMapSiteKind.Gate));
            Assert.That(OpenMapLayout.KindOf("Y2"), Is.EqualTo(OpenMapSiteKind.Altar));
            Assert.That(OpenMapLayout.OrdinalOf("D3"), Is.EqualTo(3));
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            Assert.That(map.Columns, Is.EqualTo(40));
            Assert.That(map.Rows, Is.EqualTo(40));
            Assert.That(map.SiteCount(OpenMapSiteKind.HallDistrict), Is.EqualTo(4));
            Assert.That(map.SiteCount(OpenMapSiteKind.Forge), Is.EqualTo(1));
            Assert.That(map.SiteCount(OpenMapSiteKind.Gate), Is.EqualTo(1));
            Assert.That(map.SiteCount(OpenMapSiteKind.Altar), Is.EqualTo(2));
            Assert.That(map.SiteCount(OpenMapSiteKind.Mouth), Is.EqualTo(2));
            // A marker hides floor at its table's level, as every object does.
            OpenMapSite d1 = Site(map, OpenMapSiteKind.HallDistrict, 1);
            Assert.That(OpenMap.KindOf(map.Cell(d1.Column, d1.Row)), Is.EqualTo(OpenMapCell.Floor));
            Assert.That(OpenMapGreybox.LabelOf(d1), Is.EqualTo("D1"));
            Assert.That(OpenMapGreybox.LabelOf(Site(map, OpenMapSiteKind.Gate, 1)), Is.EqualTo("G"));
            Assert.That(OpenMapGreybox.LabelOf(Site(map, OpenMapSiteKind.Forge, 1)), Is.EqualTo("F"));
            Assert.That(OpenMapGreybox.LabelOf(Site(map, OpenMapSiteKind.Altar, 2)), Is.EqualTo("Y2"));
            // A marker in the grid needs its table row, and a table row its marker.
            Assert.Throws<InvalidOperationException>(() => new OpenMapLayout("x", "x",
                new[] { "#####", "#.D.#", "#...#", "#####" }, new OpenMapLayoutObject[0], null, null, null).Build());
        }

        [Test]
        public void ALayoutAuthorsAFloorsSitesAtItsMarkersStands()
        {
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            sites.Entry(out float entryX, out float entryY);
            OpenMapLayout.ToFloor(map, 20, 37, out float ownerX, out float ownerY);
            Assert.That(entryX, Is.EqualTo(ownerX));
            Assert.That(entryY, Is.EqualTo(ownerY), "E's stand, its cell's centre: (20; 37) is floor (-0.5, 3.5)");
            Assert.That(entryX, Is.EqualTo(-.5f));
            Assert.That(entryY, Is.EqualTo(3.5f));

            Assert.That(sites.RoomSiteCount, Is.EqualTo(4));
            Assert.That(sites.RoomSiteRadius, Is.EqualTo(FoundryMap.RoomSiteRadius), "the court's 1.6");
            for (int ordinal = 1; ordinal <= 9; ordinal++)
                for (int hallsBefore = 0; hallsBefore <= 7; hallsBefore += 7)
                {
                    sites.RoomSite(hallsBefore, ordinal, out float x, out float y);
                    OpenMapSite district = Site(map, OpenMapSiteKind.HallDistrict, (ordinal - 1) % 4 + 1);
                    Assert.That(x, Is.EqualTo(district.X), "the round from D1, whatever the floors above opened");
                    Assert.That(y, Is.EqualTo(district.Y));
                }
            Assert.Throws<ArgumentOutOfRangeException>(() => sites.RoomSite(-1, 1, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => sites.RoomSite(0, 0, out _, out _));

            Assert.That(sites.ForgeSite(out float forgeX, out float forgeY), Is.True);
            Assert.That(forgeX, Is.EqualTo(Site(map, OpenMapSiteKind.Forge, 1).X));
            Assert.That(forgeY, Is.EqualTo(Site(map, OpenMapSiteKind.Forge, 1).Y));
            Assert.That(sites.AltarCount, Is.EqualTo(2));
            for (int altar = 0; altar < 2; altar++)
            {
                sites.AltarSite(altar, out float x, out float y);
                Assert.That(x, Is.EqualTo(Site(map, OpenMapSiteKind.Altar, altar + 1).X));
                Assert.That(y, Is.EqualTo(Site(map, OpenMapSiteKind.Altar, altar + 1).Y));
            }
            OpenMapSite gate = Site(map, OpenMapSiteKind.Gate, 1);
            sites.GateExitSpot(out float exitX, out float exitY);
            Assert.That(exitX, Is.EqualTo(gate.X));
            Assert.That(exitY, Is.EqualTo(gate.Y));
            // G stands in the north wall's recess: the spawn's margin does not fit at its cell's centre against the wall,
            // so its stand is the nearest point south of it that does.
            Assert.That(gate.X, Is.EqualTo(map.CentreX(gate.Column)));
            Assert.That(gate.Y, Is.LessThan(map.CentreY(gate.Row)));
            Assert.That(gate.Y, Is.GreaterThan(map.CentreY(gate.Row) - 1f));
            Assert.That(map.Contains(gate.X, gate.Y, OpenMap.SpawnMargin), Is.True);
            Assert.That(sites.Hazard, Is.EqualTo(FloorHazard.None), "no hazard at the centre until the floor's own rule");
            Assert.That(sites.Map, Is.SameAs(map));
        }

        [Test]
        public void TheGatesWaveWalksOutOfTheGateOnTheFloor()
        {
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            sites.GateExitSpot(out float gateX, out float gateY);
            const int count = 9;
            var spots = new EntryPlacement[count];
            sites.PlaceAtGate(count, spots);
            Assert.That(spots[0].X, Is.EqualTo(gateX), "the boss at the gate's stand");
            Assert.That(spots[0].Y, Is.EqualTo(gateY));
            for (int slot = 0; slot < count; slot++)
            {
                Assert.That(spots[slot].Side, Is.EqualTo(EntrySide.Far));
                Assert.That(spots[slot].Lateral, Is.EqualTo(0f));
                Assert.That(map.Contains(spots[slot].X, spots[slot].Y, OpenMap.SpawnMargin), Is.True, "slot " + slot);
                Assert.That(map.Segment(gateX, gateY, spots[slot].X, spots[slot].Y, HeroMotion.EdgeMargin), Is.True, "slot " + slot);
                for (int other = 0; other < slot; other++)
                    Assert.That(ArenaFloor.FloorDistanceSquared(spots[slot].X, spots[slot].Y, spots[other].X, spots[other].Y),
                        Is.GreaterThan(1f), slot + " apart from " + other);
                if (slot > 0)
                    Assert.That(Math.Sign(spots[slot].X - gateX), Is.EqualTo(slot % 2 == 1 ? -1 : 1), "west, then east");
            }
            // The recess holds the first pair on the gate's row; the next steps south out of it.
            Assert.That(spots[1].Y, Is.EqualTo(gateY));
            Assert.That(spots[2].Y, Is.EqualTo(gateY));
            Assert.That(spots[3].Y, Is.LessThan(gateY));
            // The same call twice, the same spots: one body for the scene and the simulation.
            var again = new EntryPlacement[count];
            sites.PlaceAtGate(count, again);
            for (int slot = 0; slot < count; slot++)
            {
                Assert.That(again[slot].X, Is.EqualTo(spots[slot].X));
                Assert.That(again[slot].Y, Is.EqualTo(spots[slot].Y));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => sites.PlaceAtGate(count + 1, spots));
            // A gate with no floor round it for its escort refuses the wave rather than place it in a wall.
            var cramped = new OpenMapSites(new OpenMapLayout("x", "Cramped", new[]
            {
                "########", "###G.###", "###..###", "###..###", "###..###", "###E.###", "########"
            }, new[] { new OpenMapLayoutObject("G", 4, 2, 0), new OpenMapLayoutObject("E", 4, 6, 0) }, null, null, null).Build());
            Assert.DoesNotThrow(() => cramped.PlaceAtGate(1, new EntryPlacement[1]), "the boss alone stands in the corridor");
            Assert.Throws<InvalidOperationException>(() => cramped.PlaceAtGate(2, new EntryPlacement[2]));
        }

        [Test]
        public void AFloorsSitesNeedOneEntryOneGateAndNumberedMarkers()
        {
            Assert.DoesNotThrow(() => new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2)).Build()));
            var bare = new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2)).Build());
            Assert.That(bare.RoomSiteCount, Is.Zero);
            Assert.That(bare.AltarCount, Is.Zero);
            Assert.That(bare.ForgeSite(out _, out _), Is.False, "no F: the forge opens where the hero stands");
            Assert.Throws<InvalidOperationException>(() => bare.RoomSite(0, 1, out _, out _));
            Assert.Throws<InvalidOperationException>(() => new OpenMapSites(Small(("G", 5, 2)).Build()), "no entry");
            Assert.Throws<InvalidOperationException>(() => new OpenMapSites(Small(("E", 5, 5)).Build()), "no gate");
            Assert.Throws<InvalidOperationException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 3, 2), ("G", 7, 2)).Build()), "two gates");
            Assert.Throws<InvalidOperationException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2), ("F", 2, 4), ("F", 8, 4)).Build()), "two Forges");
            Assert.Throws<InvalidOperationException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2), ("D1", 2, 4), ("D3", 8, 4)).Build()), "D2 missing");
            Assert.Throws<InvalidOperationException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2), ("D1", 2, 4), ("D1", 8, 4)).Build()), "D1 twice");
            Assert.Throws<InvalidOperationException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2), ("Y2", 2, 4)).Build()), "Y1 missing");
            Assert.Throws<ArgumentException>(() =>
                new OpenMapSites(Small(("E", 5, 5), ("G", 5, 2)).Build(), FloorHazard.PitEruption), "the pit is the court's");
            Assert.Throws<ArgumentNullException>(() => new OpenMapSites(null));
        }

        // A 9 x 7 walled room with the markers given (label, owner x, owner y) on its level-0 floor.
        private static OpenMapLayout Small(params (string Label, int X, int Y)[] markers)
        {
            char[][] rows =
            {
                "#########".ToCharArray(), "#.......#".ToCharArray(), "#.......#".ToCharArray(), "#.......#".ToCharArray(),
                "#.......#".ToCharArray(), "#.......#".ToCharArray(), "#########".ToCharArray()
            };
            var objects = new List<OpenMapLayoutObject>();
            foreach ((string label, int x, int y) in markers)
            {
                rows[y - 1][x - 1] = label[0];
                objects.Add(new OpenMapLayoutObject(label, x, y, 0));
            }
            return new OpenMapLayout("small", "Small", rows.Select(r => new string(r)).ToArray(), objects.ToArray(), null, null,
                null);
        }

        // ---- The test floor in the simulation -------------------------------------------------------------------------

        private static DescentSimulation.FoundryFloor TestFloor()
        {
            DescentSimulation.FoundryFloor floor = DescentSimulation.FoundryFloorOne();
            floor.Layout = FloorSitesTestLayout.Hall;
            return floor;
        }

        [Test]
        public void TheThreeFloorsNameNoLayoutAndPlayTheCourtsSites()
        {
            for (DescentSimulation.FoundryFloor floor = DescentSimulation.FoundryFloorOne(); floor != null; floor = floor.Next)
                Assert.That(floor.Layout, Is.Null, floor.Id);
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11);
            Assert.That(run.StartX, Is.EqualTo(0f));
            Assert.That(run.StartY, Is.EqualTo(0f), "the court's origin");
            Assert.That(run.Kinds.Length, Is.EqualTo(7));
            for (int room = 0; room < run.Kinds.Length; room++)
            {
                if (float.IsNaN(run.SiteX[room]))
                    continue;
                Assert.That(run.Kinds[room], Is.EqualTo(RoomKind.Combat).Or.EqualTo(RoomKind.Elite), "only halls are marked on the court");
                FoundryMap.RoomSite(0, run.Kinds.Take(room).Count(k => k == RoomKind.Combat || k == RoomKind.Elite), out float x, out float y);
                Assert.That(run.SiteX[room], Is.EqualTo(x));
                Assert.That(run.SiteY[room], Is.EqualTo(y));
            }
            Assert.That(float.IsNaN(run.SiteX[3]), Is.True, "the court's Forge opens where the hero stands");
            if (run.LevelAtGate >= 0)
            {
                var gate = new EntryPlacement[1];
                FoundryMap.PlaceAtGate(1, gate);
                Assert.That(run.GateBossX, Is.EqualTo(gate[0].X));
                Assert.That(run.GateBossY, Is.EqualTo(gate[0].Y));
            }
        }

        [Test]
        public void TheTestFloorPlaysItsRoomsAtItsLayoutsSitesFromItsEntryToTheBossFall()
        {
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            var sites = new OpenMapSites(map);
            var lines = new List<string>();
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 3, null, TestFloor(),
                lines.Add);

            sites.Entry(out float entryX, out float entryY);
            Assert.That(run.StartX, Is.EqualTo(entryX));
            Assert.That(run.StartY, Is.EqualTo(entryY), "the floor begins at E");
            Assert.That(lines.Any(l => l.Contains("floor_map layout=M0 rooms=4 altars=2")), Is.True);
            Assert.That(run.Kinds, Is.EqualTo(new[]
            {
                RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Elite, RoomKind.Boss
            }), "floor 1's rooms as the foundry plays them: three halls, the Forge, the Captain's post and its copy, the gate");

            // The first hall is fought where the floor begins; the halls after it go round the districts from D1, the
            // Forge waits at F, the boss walks out of G.
            Assert.That(float.IsNaN(run.SiteX[0]), Is.True);
            void At(int room, OpenMapSiteKind kind, int ordinal)
            {
                OpenMapSite site = Site(map, kind, ordinal);
                Assert.That(run.SiteX[room], Is.EqualTo(site.X), "room " + (room + 1) + " at " + kind + " " + ordinal);
                Assert.That(run.SiteY[room], Is.EqualTo(site.Y), "room " + (room + 1) + " at " + kind + " " + ordinal);
                Assert.That(run.WalkSeconds[room], Is.GreaterThan(0f), "the hero walked to room " + (room + 1));
                Assert.That(ArenaFloor.FloorDistanceSquared(run.ReachedX[room], run.ReachedY[room], site.X, site.Y),
                    Is.LessThanOrEqualTo(sites.RoomSiteRadius * sites.RoomSiteRadius), "reached within the radius");
            }
            At(1, OpenMapSiteKind.HallDistrict, 1);
            At(2, OpenMapSiteKind.HallDistrict, 2);
            At(3, OpenMapSiteKind.Forge, 1);
            At(4, OpenMapSiteKind.HallDistrict, 3);
            At(5, OpenMapSiteKind.HallDistrict, 4);
            Assert.That(float.IsNaN(run.SiteX[6]), Is.True, "the gate's room walks out of the gate");
            OpenMapSite gate = Site(map, OpenMapSiteKind.Gate, 1);
            Assert.That(run.GateBossX, Is.EqualTo(gate.X));
            Assert.That(run.GateBossY, Is.EqualTo(gate.Y), "the Warden walked out of G");

            // The Forge opened only once the hero reached it, its room begun and the walk the horde's.
            int forgeStart = lines.FindIndex(l => l.Contains("room_start room=4 kind=Forge"));
            int forgeReached = lines.FindIndex(forgeStart + 1, l => l.Contains(" hall_reached "));
            int forgeOpened = lines.FindIndex(l => l.Contains(" forge_opened "));
            Assert.That(forgeStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(forgeReached, Is.GreaterThan(forgeStart));
            Assert.That(forgeOpened, Is.GreaterThan(forgeReached));

            // To the boss's fall: the Warden's wave cleared, and the gate held at G's landing.
            Assert.That(run.LevelAtGate, Is.GreaterThanOrEqualTo(0), "the Warden walked out");
            Assert.That(run.BossSeconds, Is.GreaterThan(0f), "the Warden fell");
            Assert.That(run.Outcome, Is.EqualTo(DescentSimulation.FoundryOutcome.Cleared), "the gate was held at G");
            Assert.That(run.Eruptions, Is.Zero, "no pit on a floor whose sites play none");
            Assert.That(run.AltarsTaken, Is.InRange(0, 2), "the layout's two altars at most");
            Assert.That(run.HordeSpawned, Is.GreaterThan(0), "the horde walked in on the map's ring");
            for (int room = 0; room < run.Kinds.Length; room++)
                TestContext.Out.WriteLine(FormattableString.Invariant(
                    $"room {room + 1} {run.Kinds[room]}: site ({run.SiteX[room]}, {run.SiteY[room]}) walk {run.WalkSeconds[room]:0.0} s, reached ({run.ReachedX[room]:0.0}, {run.ReachedY[room]:0.0})"));
            TestContext.Out.WriteLine(FormattableString.Invariant(
                $"floor {run.FloorSeconds:0.0} s, level {run.Level}, the Warden out at ({run.GateBossX}, {run.GateBossY}), fell after {run.BossSeconds:0.0} s; altars {run.AltarsTaken}, horde {run.HordeSpawned}"));
        }

        [Test]
        public void TheTestFloorPlaysTheSameWayEveryTime()
        {
            DescentSimulation.FoundryResult first = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 5, null, TestFloor());
            DescentSimulation.FoundryResult second = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 5, null, TestFloor());
            Assert.That(second.FloorSeconds, Is.EqualTo(first.FloorSeconds));
            Assert.That(second.Level, Is.EqualTo(first.Level));
            Assert.That(second.HeroHealth, Is.EqualTo(first.HeroHealth));
            Assert.That(second.WalkSeconds, Is.EqualTo(first.WalkSeconds));
            Assert.That(second.ReachedX, Is.EqualTo(first.ReachedX));
        }

        [Test]
        public void AFloorOnAnotherMapBelowTheCourtStartsAtItsEntry()
        {
            // Floor 1 on the court, floor 2 named onto the test hall: the descent stands the hero at the hall's entry, its
            // rooms at the hall's sites; the court's altars and pit stay above.
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            one.Next.Layout = FloorSitesTestLayout.Hall;
            var levers = new DescentSimulation.FoundryLevers { Floors = 2 };
            DescentSimulation.FoundryResult run = null;
            for (int seed = 1; seed <= 6 && (run == null || run.NextFloor == null); seed++)
                run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers, one);
            Assert.That(run.NextFloor, Is.Not.Null, "a seed of six clears floor 1");
            new OpenMapSites(FloorSitesTestLayout.Hall.Build()).Entry(out float entryX, out float entryY);
            Assert.That(run.NextFloor.StartX, Is.EqualTo(entryX));
            Assert.That(run.NextFloor.StartY, Is.EqualTo(entryY));
            OpenMap map = FloorSitesTestLayout.Hall.Build();
            int marked = 0;
            for (int room = 0; room < run.NextFloor.Kinds.Length; room++)
            {
                if (float.IsNaN(run.NextFloor.SiteX[room]))
                    continue;
                marked++;
                Assert.That(map.Sites.Any(s => (s.Kind == OpenMapSiteKind.HallDistrict || s.Kind == OpenMapSiteKind.Forge) &&
                                               s.X == run.NextFloor.SiteX[room] && s.Y == run.NextFloor.SiteY[room]), Is.True,
                    "room " + (room + 1) + " at one of the hall's sites");
            }
            Assert.That(marked, Is.GreaterThan(0));
        }
    }
}
