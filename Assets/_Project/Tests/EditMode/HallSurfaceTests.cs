using Cryptforge.Art;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The enclosed floors' painted stone as HallSurface plans it from the two maps: no stone hides the ground somebody stands
    // on, every wall that can be tall is, the slanted walls run straight, and the whole floor weighs a few thousand vertices.
    // Pure: run by Tools/CombatChecks and Unity's EditMode alike.
    public sealed class HallSurfaceTests
    {
        private const string Choir = NewFloorStart.Choir, Observatory = NewFloorStart.Observatory;

        private static OpenMapGreyboxMesh[] Opaque(HallSurface stone) => new[] { stone.Under, stone.Floor, stone.Step, stone.Lip, stone.Wall, stone.Trim };

        [TestCase(Choir)]
        [TestCase(Observatory)]
        public void TheStoneIsAFewThousandVerticesOfWholeTriangles(string key)
        {
            HallSurface stone = HallSurface.Build(NewFloorStart.Build(key));
            int total = stone.Ink.VertexCount;
            foreach (OpenMapGreyboxMesh mesh in Opaque(stone))
            {
                Assert.That(mesh.IsEmpty, Is.EqualTo(key == Choir && (mesh == stone.Step || mesh == stone.Lip)), "Only the Observatory has terraces.");
                Assert.That(mesh.Triangles.Count % 3, Is.Zero);
                foreach (int index in mesh.Triangles)
                    Assert.That(index, Is.InRange(0, mesh.VertexCount - 1));
                total += mesh.VertexCount;
            }
            Assert.That(stone.VertexCount, Is.EqualTo(total));
            TestContext.Out.WriteLine($"{key}: {total} vertices");
            Assert.That(total, Is.InRange(2000, 16000));
        }

        // At every walkable cell's centre the paving is what is seen: no wall, cap or ink in front of it - but for a terrace's
        // lip, whose capping stones lie on the floor and are walked on.
        [TestCase(Choir)]
        [TestCase(Observatory)]
        public void NoStoneHidesTheGroundAWalkerStandsOn(string key)
        {
            OpenMap map = NewFloorStart.Build(key);
            HallSurface stone = HallSurface.Build(map);
            int cells = 0, lips = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    float x = map.CentreX(column) + .013f, y = map.CentreY(row) + .017f;
                    float drawn = OpenMapGreybox.DrawnY(y, map.Height(x, y));
                    bool lip = OpenMap.IsWalkable(map.Cell(column, row - 1)) &&
                               map.Height(x, row + .01f) - map.Height(x, row - .01f) > .5f;
                    Assert.That(Covers(stone.Floor, x, drawn), Is.True, $"({column}, {row}) is paved.");
                    Assert.That(Covers(stone.Wall, x, drawn), Is.False, $"({column}, {row}): no wall before it.");
                    Assert.That(Covers(stone.Step, x, drawn), Is.False, $"({column}, {row}): no step before it.");
                    Assert.That(Covers(stone.Trim, x, drawn), Is.False, $"({column}, {row}): no cap before it.");
                    Assert.That(Covers(stone.Lip, x, drawn), Is.EqualTo(lip), $"({column}, {row}): capping stones on a lip alone.");
                    Assert.That(CoversOpaque(stone.Ink, x, drawn), Is.False, $"({column}, {row}): no ink before it.");
                    cells++;
                    lips += lip ? 1 : 0;
                }
            Assert.That(cells, Is.GreaterThan(1500));
            Assert.That(lips, key == Observatory ? Is.GreaterThan(20) : Is.Zero, "Only the Observatory has terraces.");
        }

        // The north wall behind the gate stands three courses high; a pillar and a telescope's block stay low enough that the
        // ground behind them shows.
        [Test]
        public void TheNorthWallsStandFullAndTheBlocksOnTheFloorLow()
        {
            OpenMap choir = NewFloorStart.Build(Choir);
            HallSurface stone = HallSurface.Build(choir);
            float x = choir.CentreX(ChoirOfGearsLayout.BellColumn) + .013f;
            float foot = OpenMapGreybox.DrawnY(ChoirOfGearsLayout.BellRow + 25f, 0f);
            Assert.That(Covers(stone.Wall, x, foot + HallSurface.FullWall - .05f), Is.True, "The gate's wall to its full height...");
            Assert.That(Covers(stone.Wall, x, foot + HallSurface.FullWall + .05f), Is.False, "...and no more.");
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
            {
                float px = ChoirOfGearsLayout.FloorX(choir, ChoirOfGearsLayout.PillarOffsetI(k)) + .013f;
                float south = OpenMapGreybox.DrawnY(ChoirOfGearsLayout.FloorY(choir, ChoirOfGearsLayout.PillarOffsetJ(k)) - 1.5f, 0f);
                Assert.That(Covers(stone.Wall, px, south + HallSurface.IslandWall - .05f), Is.True, "Pillar " + k + "'s face...");
                Assert.That(Covers(stone.Wall, px, south + HallSurface.IslandWall + .05f), Is.False, "...is low.");
                Assert.That(Covers(stone.Trim, px, south + 1.5f + OpenMapGreybox.BlockRaise - .05f), Is.True, "Its cap to its back edge...");
                Assert.That(Covers(stone.Trim, px, south + 1.5f + OpenMapGreybox.BlockRaise + .05f), Is.False, "...hides no more behind it.");
            }
        }

        // The Choir's walls off its four winds are stairs of cells drawn as straight slants; nothing on the square Observatory
        // is, nor a pillar's corner.
        [Test]
        public void OnlyTheChoirsSlantedWallsAreCutAcross()
        {
            OpenMap choir = NewFloorStart.Build(Choir), observatory = NewFloorStart.Build(Observatory);
            Assert.That(Slants(HallSurface.Build(observatory), observatory), Is.Zero);
            HallSurface stone = HallSurface.Build(choir);
            Assert.That(Slants(stone, choir), Is.GreaterThan(40));
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
                for (int dy = -1; dy <= 1; dy += 2)
                    for (int dx = -1; dx <= 1; dx += 2)
                        Assert.That(stone.IsDiagonal(ChoirOfGearsLayout.BellColumn + ChoirOfGearsLayout.PillarOffsetI(k) + dx,
                            ChoirOfGearsLayout.BellRow + ChoirOfGearsLayout.PillarOffsetJ(k) + dy, dx, dy), Is.False);
        }

        // Under the stone the greybox draws only the Forge's and the gate's marks, and no letters.
        [TestCase(Choir)]
        [TestCase(Observatory)]
        public void UnderTheStoneTheGreyboxKeepsOnlyTheForgeAndTheGate(string key)
        {
            OpenMap map = NewFloorStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map, true);
            Assert.That(box.Labels, Is.Empty);
            int marked = 0;
            foreach (OpenMapGreyboxChunk chunk in box.Chunks)
            {
                Assert.That((chunk.Terrain.IsEmpty, chunk.Lava.IsEmpty), Is.EqualTo((true, true)));
                marked += chunk.Markers.IsEmpty ? 0 : 1;
            }
            Assert.That(marked, Is.InRange(1, 2));
        }

        private static int Slants(HallSurface stone, OpenMap map)
        {
            int count = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                    for (int dy = -1; dy <= 1; dy += 2)
                        for (int dx = -1; dx <= 1; dx += 2)
                            count += stone.IsDiagonal(column, row, dx, dy) ? 1 : 0;
            return count;
        }

        private static bool Covers(OpenMapGreyboxMesh mesh, float x, float y) => Covers(mesh, x, y, 0);

        // The shade at a wall's foot is see-through: only a triangle opaque throughout counts.
        private static bool CoversOpaque(OpenMapGreyboxMesh mesh, float x, float y) => Covers(mesh, x, y, 255);

        private static bool Covers(OpenMapGreyboxMesh mesh, float x, float y, byte least)
        {
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                int a = mesh.Triangles[i], b = mesh.Triangles[i + 1], c = mesh.Triangles[i + 2];
                if (mesh.Colours[a].A < least || mesh.Colours[b].A < least || mesh.Colours[c].A < least)
                    continue;
                float ab = Side(mesh, a, b, x, y), bc = Side(mesh, b, c, x, y), ca = Side(mesh, c, a, x, y);
                if (ab > 0f && bc > 0f && ca > 0f || ab < 0f && bc < 0f && ca < 0f)
                    return true;
            }
            return false;
        }

        private static float Side(OpenMapGreyboxMesh mesh, int a, int b, float x, float y) =>
            (mesh.X[b] - mesh.X[a]) * (y - mesh.Y[a]) - (mesh.Y[b] - mesh.Y[a]) * (x - mesh.X[a]);
    }
}
