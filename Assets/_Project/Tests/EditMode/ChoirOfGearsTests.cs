using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step C1: the Choir of Gears as an open map (ChoirOfGearsLayout) - its shape against the owner's drawing's
    // geometry, its markers and counts - and its validator (ChoirOfGearsValidator): every cell on foot, the chapels, the
    // Forge, the gate and the entry reached, a strip behind every pillar, and the shade's reach against the bell's warning.
    // What each reads is in docs/66 "C1 as built".
    public sealed class ChoirOfGearsTests
    {
        // The drawing's geometry, cell by cell, on offsets (i, j) from the bell's cell: what the grid must be.
        private static bool Hall(int i, int j) => Math.Abs(i) <= 21 && Math.Abs(j) <= 21 && Math.Abs(i) + Math.Abs(j) <= 30;
        private static bool Dais(int i, int j) => i * i + j * j <= 30.25f;

        private static bool Pillar(int i, int j)
        {
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
                if (Math.Abs(i - ChoirOfGearsLayout.PillarOffsetI(k)) <= 1 && Math.Abs(j - ChoirOfGearsLayout.PillarOffsetJ(k)) <= 1)
                    return true;
            return false;
        }

        private static bool Furnace(int i, int j) => i >= -17 && i <= -14 && j >= -16 && j <= -13;

        // A chapel turned 45 degrees against a diagonal wall (the north-west one; the north-east one mirrored), and its door.
        private static bool DiagonalChapel(int i, int j) => Math.Abs(-Math.Abs(i) + j) <= 5 && Math.Abs(i) + j >= 33 && Math.Abs(i) + j <= 43;
        private static bool DiagonalDoor(int i, int j) => Math.Abs(-Math.Abs(i) + j) <= 3 && Math.Abs(i) + j >= 31 && Math.Abs(i) + j <= 32;

        private static readonly int[,] Openings = { { -10, -21 }, { 10, -21 }, { 21, -10 }, { 21, 10 }, { 10, 21 }, { -10, 21 }, { -21, 10 }, { -21, -10 } };

        private static bool Opening(int i, int j)
        {
            for (int k = 0; k < Openings.GetLength(0); k++)
                if (Openings[k, 0] == i && Openings[k, 1] == j)
                    return true;
            return false;
        }

        private static bool Walkable(int i, int j)
        {
            if (Opening(i, j))
                return true;
            if (Hall(i, j))
                return !Dais(i, j) && !Pillar(i, j) && !Furnace(i, j);
            bool sideChapel = Math.Abs(i) >= 23 && Math.Abs(i) <= 29 && Math.Abs(j) <= 4;
            bool sideDoor = Math.Abs(i) == 22 && Math.Abs(j) <= 2;
            bool gate = Math.Abs(i) <= 4 && j >= 22 && j <= 24;
            bool entry = Math.Abs(i) <= 3 && j >= -29 && j <= -22;
            return sideChapel || sideDoor || DiagonalChapel(i, j) || DiagonalDoor(i, j) || gate || entry;
        }

        [Test]
        public void TheGridIsTheDrawingsGeometry()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            Assert.That(map.Columns, Is.EqualTo(61));
            Assert.That(map.Rows, Is.EqualTo(56));
            Assert.That(map.Columns, Is.LessThanOrEqualTo(OpenMap.MaxColumns));
            Assert.That(map.Columns * map.Rows, Is.LessThanOrEqualTo(42 * 96), "Within docs/65's cell budget.");
            // The bell's centre is its cell's: the map's middle column, floor (0, 30.5).
            Assert.That(ChoirOfGearsLayout.FloorX(map, 0), Is.EqualTo(0f));
            Assert.That(ChoirOfGearsLayout.FloorY(map, 0), Is.EqualTo(30.5f));
            int walkable = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    int i = column - ChoirOfGearsLayout.BellColumn, j = row - ChoirOfGearsLayout.BellRow;
                    byte cell = map.Cell(column, row);
                    bool walks = Walkable(i, j);
                    Assert.That(OpenMap.IsWalkable(cell), Is.EqualTo(walks), "(" + i + ", " + j + ")");
                    // One level: floor at 0 or solid, nothing else.
                    Assert.That(OpenMap.KindOf(cell), Is.EqualTo(walks ? OpenMapCell.Floor : OpenMapCell.Solid), "(" + i + ", " + j + ")");
                    Assert.That(OpenMap.LevelOf(cell), Is.EqualTo(0));
                    Assert.That(OpenMap.IsLip(cell), Is.False);
                    Assert.That(OpenMap.IsMouth(cell), Is.EqualTo(Opening(i, j)), "(" + i + ", " + j + ")");
                    if (walks)
                        walkable++;
                }
            Assert.That(walkable, Is.EqualTo(1721));
            Assert.That(map.RampCount, Is.EqualTo(0));
            // The octagon is 43 across its flats and its diagonals.
            Assert.That(ChoirOfGearsLayout.Apothem * 2f, Is.EqualTo(43f));
            Assert.That(map.Checksum(), Is.EqualTo(1660784416u), "The grid, pinned.");
        }

        [Test]
        public void ThePillarsStandOnTheRingEvenlyAndTheDaisIsSolid()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            var bearings = new List<double>();
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
            {
                int pi = ChoirOfGearsLayout.PillarOffsetI(k), pj = ChoirOfGearsLayout.PillarOffsetJ(k);
                Assert.That(pi * pi + pj * pj, Is.EqualTo(ChoirOfGearsLayout.PillarRing * ChoirOfGearsLayout.PillarRing), "A 5-12-13 triangle.");
                for (int di = -2; di <= 2; di++)
                    for (int dj = -2; dj <= 2; dj++)
                    {
                        byte cell = map.Cell(ChoirOfGearsLayout.BellColumn + pi + di, ChoirOfGearsLayout.BellRow + pj + dj);
                        bool inside = Math.Abs(di) <= 1 && Math.Abs(dj) <= 1;
                        // Three cells square and solid; walkable all round, so a walker circles it.
                        Assert.That(OpenMap.KindOf(cell), Is.EqualTo(inside ? OpenMapCell.Solid : OpenMapCell.Floor), "P" + (k + 1));
                    }
                bearings.Add(Math.Atan2(pj, pi) * 180.0 / Math.PI);
            }
            Assert.That(ChoirOfGearsLayout.PillarSide, Is.EqualTo(3));
            // Counter-clockwise, 44.8 and 45.2 degrees apart, the first 22.6 off east.
            Assert.That(bearings[0], Is.EqualTo(22.62).Within(.01));
            for (int k = 0; k < bearings.Count; k++)
            {
                double gap = (bearings[(k + 1) % bearings.Count] - bearings[k] + 360.0) % 360.0;
                Assert.That(gap, Is.EqualTo(45.0).Within(.25), "P" + (k + 1) + " to the next");
            }
            // The dais: every cell whose centre lies within 5.5 of the bell's is solid, its rim walkable.
            for (int i = -7; i <= 7; i++)
                for (int j = -7; j <= 7; j++)
                {
                    bool dais = i * i + j * j <= ChoirOfGearsLayout.DaisRadius * ChoirOfGearsLayout.DaisRadius;
                    Assert.That(OpenMap.IsWalkable(map.Cell(ChoirOfGearsLayout.BellColumn + i, ChoirOfGearsLayout.BellRow + j)), Is.EqualTo(!dais), "(" + i + ", " + j + ")");
                }
        }

        [Test]
        public void TheMarkersAreTheFloorsSites()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            // docs/66 M0's format: one E, one G, at most one F, D and Y numbered from 1; the openings and the landmarks.
            Assert.That(map.Sites.Count, Is.EqualTo(19));
            Assert.That(map.SiteCount(OpenMapSiteKind.Entry), Is.EqualTo(1));
            Assert.That(map.SiteCount(OpenMapSiteKind.Gate), Is.EqualTo(1));
            Assert.That(map.SiteCount(OpenMapSiteKind.Forge), Is.EqualTo(1));
            Assert.That(map.SiteCount(OpenMapSiteKind.HallDistrict), Is.EqualTo(4));
            Assert.That(map.SiteCount(OpenMapSiteKind.Altar), Is.EqualTo(2));
            Assert.That(map.SiteCount(OpenMapSiteKind.Mouth), Is.EqualTo(8));
            Assert.That(map.SiteCount(OpenMapSiteKind.Landmark), Is.EqualTo(2));
            Assert.That(map.SiteCount(OpenMapSiteKind.Stair) + map.SiteCount(OpenMapSiteKind.HallWave) + map.SiteCount(OpenMapSiteKind.Anvil),
                Is.EqualTo(0), "No open-phase objective: the Choir plays rooms.");
            // Each marker where docs/66 C1 as built lists it, by its offset from the bell's cell: the entry at the passage's
            // mouth, the gate in its alcove, the chapels clockwise round the bell from the west, the Forge before its furnace.
            Expect(map, OpenMapSiteKind.Entry, 1, 0, -22);
            Expect(map, OpenMapSiteKind.Gate, 1, 0, 24);
            Expect(map, OpenMapSiteKind.Forge, 1, -12, -12);
            Expect(map, OpenMapSiteKind.HallDistrict, 1, -26, 0);
            Expect(map, OpenMapSiteKind.HallDistrict, 2, -19, 19);
            Expect(map, OpenMapSiteKind.HallDistrict, 3, 19, 19);
            Expect(map, OpenMapSiteKind.HallDistrict, 4, 26, 0);
            Expect(map, OpenMapSiteKind.Altar, 1, 11, -11);
            Expect(map, OpenMapSiteKind.Altar, 2, -11, 11);
            for (int k = 0; k < Openings.GetLength(0); k++)
                Expect(map, OpenMapSiteKind.Mouth, k + 1, Openings[k, 0], Openings[k, 1]);
            Expect(map, OpenMapSiteKind.Landmark, 1, 0, 0);
            Expect(map, OpenMapSiteKind.Landmark, 3, -15, -14);
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            foreach (OpenMapSite site in map.Sites)
            {
                if (site.Kind == OpenMapSiteKind.Landmark)
                {
                    Assert.That(OpenMap.KindOf(map.Cell(site.Column, site.Row)), Is.EqualTo(OpenMapCell.Solid), site.ToString());
                    continue;
                }
                Assert.That(float.IsNaN(site.X), Is.False, site + " has a stand");
                Assert.That(map.Contains(site.X, site.Y, OpenMap.SpawnMargin), Is.True, site.ToString());
                // The chapels, the gate and the entry lie out of the bell's octagon; the altars and the Forge in it, in no
                // shadow.
                bool inHall = site.Kind == OpenMapSiteKind.Altar || site.Kind == OpenMapSiteKind.Forge;
                if (site.Kind != OpenMapSiteKind.Mouth)
                    Assert.That(hall.Contains(site.X, site.Y), Is.EqualTo(inHall), site.ToString());
                if (inHall)
                    Assert.That(hall.Shadow(site.X, site.Y), Is.EqualTo(-1), site.ToString());
            }
            // Every stand at its cell's centre but the openings' and the gate's, pulled off the wall behind them.
            foreach (OpenMapSite site in map.Sites)
            {
                bool shifted = site.Kind == OpenMapSiteKind.Mouth || site.Kind == OpenMapSiteKind.Gate;
                if (site.Kind == OpenMapSiteKind.Landmark || shifted)
                    continue;
                Assert.That(site.X, Is.EqualTo(map.CentreX(site.Column)), site.ToString());
                Assert.That(site.Y, Is.EqualTo(map.CentreY(site.Row)), site.ToString());
            }
            OpenMapSite g = map.Sites[map.SiteIndex(OpenMapSiteKind.Gate, 1)];
            Assert.That(g.X, Is.EqualTo(0f));
            Assert.That(g.Y, Is.EqualTo(54.3f).Within(1e-4f), "0.2 south of its cell's centre, off the gate's wall.");
            // The room chest's ring (ChestRule.SpotFor, 1.8 round the map's middle row) lies on the dais: M1 adds a chest spot.
            Assert.That(map.Contains(0f, map.OriginY + map.Rows / 2f, 0f), Is.False);
            // The furnace: the B landmark's block, solid in the hall's south-west corner.
            Assert.That(OpenMap.KindOf(map.Cell(ChoirOfGearsLayout.BellColumn - 14, ChoirOfGearsLayout.BellRow - 13)), Is.EqualTo(OpenMapCell.Solid));
        }

        // The wave's octagon is the hall's cells: every hall cell's centre in it, no chapel's, alcove's or passage's.
        [Test]
        public void TheBellsOctagonIsTheHallsCells()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            Assert.That(hall.CentreX, Is.EqualTo(0f));
            Assert.That(hall.CentreY, Is.EqualTo(30.5f));
            Assert.That(hall.Apothem, Is.EqualTo(21.5f));
            Assert.That(hall.EndRadius, Is.EqualTo(23.27f).Within(.01f));
            Assert.That(hall.PillarCount, Is.EqualTo(8));
            for (int k = 0; k < hall.PillarCount; k++)
                Assert.That(hall.PillarRadius(k), Is.EqualTo(13f));
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    int i = column - ChoirOfGearsLayout.BellColumn, j = row - ChoirOfGearsLayout.BellRow;
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    Assert.That(hall.Contains(map.CentreX(column), map.CentreY(row)), Is.EqualTo(Hall(i, j)), "(" + i + ", " + j + ")");
                }
            // Every walker node's point within the front's last reach.
            for (int node = 0; node < map.NodeCount; node++)
                if (map.Clear(node) && hall.Contains(map.NodeX(node), map.NodeY(node)))
                {
                    float dx = map.NodeX(node) - hall.CentreX, dy = map.NodeY(node) - hall.CentreY;
                    Assert.That(Math.Sqrt(dx * dx + dy * dy), Is.LessThan(hall.EndRadius));
                }
        }

        [Test]
        public void TheValidatorReadsTheChoir()
        {
            ChoirValidation v = ChoirOfGearsValidator.Validate();
            TestContext.Out.WriteLine(v.Report());
            Assert.That(v["C"].Passed, Is.True, v["C"].ToString());
            Assert.That(v["R1"].Passed, Is.True, v["R1"].ToString());
            Assert.That(v["R2"].Passed, Is.True, v["R2"].ToString());
            Assert.That(v["R3"].Passed, Is.True, v["R3"].ToString());
            // Floor 1's route, E - D1 - D2 - F - D3 - D4 - G, and the gate's wave of nine on its apron (docs/66 M0's
            // OpenMapSites.GateSpot: five in the alcove, four at its mouth).
            Assert.That(v.Route, Is.EqualTo(207.4f).Within(.05f));
            Assert.That(v.GateSlots, Is.EqualTo(ChoirOfGearsValidator.MaxGateSlots));
            // R4 is reported, not gated (the lead decides): the cells past each budget, pinned.
            Assert.That(v.HallCells, Is.EqualTo(1358));
            Assert.That(v.StripEntry, Is.EqualTo(15.18f).Within(.01f), "The strips' nearest walker node, past the pillars' far faces.");
            // At M2's fitted 2.0 s swing (docs/66 section 8; C1's 1.5 s left 370 and 68).
            Assert.That(v.WarningReach, Is.EqualTo(7f).Within(1e-4f), "2.0 s at 3.5 units a second.");
            Assert.That(v.FrontReach, Is.EqualTo(11.43f).Within(.01f), "(2.0 + 15.18 / 12) s at 3.5 units a second.");
            Assert.That(v.WorstToShade, Is.EqualTo(11.51f).Within(.01f));
            Assert.That(v.PastWarning.Count, Is.EqualTo(224));
            Assert.That(v.PastFront.Count, Is.EqualTo(4));
            Assert.That(v.ShelterPastWarning.Count, Is.EqualTo(224));
            Assert.That(v.ShelterPastFront.Count, Is.EqualTo(4));
            Assert.That(v["R4"].Passed, Is.False, "Reported: the lead's rule leaves 224 hall cells past the warning's walk.");
            // Every cell past the race with the front lies in the ring round the dais, inside the pillars'.
            foreach (int cell in v.PastFront)
            {
                float x = v.Map.CentreX(cell % v.Map.Columns) - v.Hall.CentreX, y = v.Map.CentreY(cell / v.Map.Columns) - v.Hall.CentreY;
                Assert.That(Math.Sqrt(x * x + y * y), Is.LessThan(ChoirOfGearsLayout.PillarRing), ChoirOfGearsValidator.Offset(v.Map, cell));
            }
            // The eight strips are the eight turns of one: the hall is symmetric under its eight mirrors.
            for (int k = 1; k < 8; k++)
            {
                Assert.That(v.StripCells[k], Is.EqualTo(v.StripCells[0]), "P" + (k + 1));
                Assert.That(v.StripNodes[k], Is.EqualTo(v.StripNodes[0]), "P" + (k + 1));
            }
        }

        // The validator's reading follows the levers: a longer warning or a slower wave buys the hero walk.
        [Test]
        public void TheShadesReachFollowsTheLevers()
        {
            ChoirValidation shipped = ChoirOfGearsValidator.Validate();
            ChoirValidation shortWarning = ChoirOfGearsValidator.Validate(new BellLevers { WarningSeconds = 1.5f });
            Assert.That(shortWarning.WarningReach, Is.EqualTo(5.25f).Within(1e-4f));
            Assert.That(shortWarning.PastWarning.Count, Is.EqualTo(370), "C1's 1.5 s swing");
            Assert.That(shortWarning.PastFront.Count, Is.EqualTo(68));
            ChoirValidation slowWave = ChoirOfGearsValidator.Validate(new BellLevers { WaveSpeed = 9f });
            Assert.That(slowWave.FrontReach, Is.GreaterThan(shipped.FrontReach));
            Assert.That(slowWave.PastFront.Count, Is.EqualTo(0));
            ChoirValidation wideShadow = ChoirOfGearsValidator.Validate(new BellLevers { ShadowHalfWidth = 2f });
            Assert.That(shipped.StripCells[0], Is.EqualTo(35));
            Assert.That(wideShadow.StripCells[0], Is.EqualTo(48));
            Assert.That(wideShadow.WorstToShade, Is.LessThanOrEqualTo(shipped.WorstToShade));
        }

        private static void Expect(OpenMap map, OpenMapSiteKind kind, int ordinal, int i, int j)
        {
            int index = map.SiteIndex(kind, ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), kind + " " + ordinal);
            OpenMapSite site = map.Sites[index];
            Assert.That(site.Column - ChoirOfGearsLayout.BellColumn, Is.EqualTo(i), site.ToString());
            Assert.That(site.Row - ChoirOfGearsLayout.BellRow, Is.EqualTo(j), site.ToString());
        }
    }
}
