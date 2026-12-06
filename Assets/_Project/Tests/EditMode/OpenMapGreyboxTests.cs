using System;
using System.Collections.Generic;
using Cryptforge.Art;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B4a's greybox, as OpenMapGreybox plans it from the owner's three layouts - pure, so it is read here
    // without Unity (OpenMapView only copies it into meshes): 21 chunks of 12 x 12 cells; a few thousand vertices against
    // the court's 161-172,000; every walkable cell's centre drawn last by its own floor or ramp at its height, in the camera's
    // order (the chunks north first, each chunk's triangles in order) - so the painter's order hides no ground; every lava
    // cell under the lava; a dark face under every ledge facing the camera, a lit border along its top, the lip's in the
    // lip's gold; blocks no higher than the ground north of them allows; a mark and a label for every objective. Run by
    // Tools/CombatChecks and Unity's EditMode alike.
    public sealed class OpenMapGreyboxTests
    {
        private static IEnumerable<string> Keys() => new[] { "A", "B", "C" };

        [TestCaseSource(nameof(Keys))]
        public void TheMapIsCutIntoChunksAndWeighsAFewThousandVertices(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            Assert.That((box.ChunkColumns, box.ChunkRows, box.Chunks.Count), Is.EqualTo((3, 7, 21)));
            int terrain = 0, lava = 0, markers = 0;
            foreach (OpenMapGreyboxChunk chunk in box.Chunks)
            {
                Assert.That((chunk.Columns, chunk.Rows), Is.EqualTo((OpenMapGreybox.ChunkCells, OpenMapGreybox.ChunkCells)));
                terrain += chunk.Terrain.VertexCount;
                lava += chunk.Lava.VertexCount;
                markers += chunk.Markers.VertexCount;
                foreach (OpenMapGreyboxMesh mesh in new[] { chunk.Terrain, chunk.Lava, chunk.Markers })
                {
                    Assert.That(mesh.Triangles.Count % 3, Is.Zero);
                    foreach (int index in mesh.Triangles)
                        Assert.That(index, Is.InRange(0, mesh.VertexCount - 1));
                    Assert.That((mesh.U.Count, mesh.V.Count, mesh.Colours.Count), Is.EqualTo((mesh.VertexCount, mesh.VertexCount, mesh.VertexCount)));
                }
                // Tight bounds: a chunk's terrain and lava stand over its own columns, its faces at most a void drop below
                // its rows and its blocks a raise above them.
                if (!chunk.Terrain.IsEmpty)
                {
                    float west = chunk.FirstColumn + map.OriginX, east = west + chunk.Columns;
                    Assert.That(chunk.Terrain.MinX, Is.GreaterThanOrEqualTo(west - 1e-4f));
                    Assert.That(chunk.Terrain.MaxX, Is.LessThanOrEqualTo(east + 1e-4f));
                    float south = OpenMapGreybox.DrawnY(chunk.FirstRow, -OpenMapGreybox.VoidDrop - OpenMapGreybox.LavaDepth);
                    float north = OpenMapGreybox.DrawnY(chunk.FirstRow + chunk.Rows, OpenMap.MaxLevel * OpenMap.LevelLift + OpenMapGreybox.BlockRaise);
                    Assert.That(chunk.Terrain.MinY, Is.GreaterThanOrEqualTo(south - 1e-4f));
                    Assert.That(chunk.Terrain.MaxY, Is.LessThanOrEqualTo(north + 1e-4f));
                }
            }
            int total = box.VertexCount;
            TestContext.Out.WriteLine($"{key}: {total} vertices - terrain {terrain}, lava {lava}, markers {markers}");
            Assert.That(total, Is.EqualTo(terrain + lava + markers));
            Assert.That(total, Is.InRange(1000, 9000), "A greybox of a few thousand vertices (the court's floor: about 170,000).");
        }

        // The painter's order hides no ground: at every walkable cell's centre, drawn at its height, the last terrain triangle
        // the camera draws there is the cell's own floor (its level's colour) or ramp (its step colours).
        [TestCaseSource(nameof(Keys))]
        public void EveryWalkableCellIsDrawnLastByItsOwnGround(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            int cells = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    byte cell = map.Cell(column, row);
                    if (!OpenMap.IsWalkable(cell))
                        continue;
                    float x = map.CentreX(column), y = map.CentreY(row);
                    float drawnY = OpenMapGreybox.DrawnY(y, map.Height(x, y));
                    Assert.That(Topmost(box, column, x, drawnY, out Rgba colour), Is.True, $"({column}, {row}) is drawn.");
                    int level = OpenMap.LevelOf(cell);
                    if (OpenMap.KindOf(cell) == OpenMapCell.Floor)
                        Assert.That(colour, Is.EqualTo(OpenMapGreybox.FloorColours[level]), $"({column}, {row}): its floor is on top.");
                    else
                        Assert.That(colour.Equals(OpenMapGreybox.FloorColours[level]) || colour.Equals(OpenMapGreybox.FloorColours[level - 1]), Is.False,
                            $"({column}, {row}): its ramp's steps, not a floor.");
                    cells++;
                }
            Assert.That(cells, Is.GreaterThan(1500));
        }

        // Every lava cell lies under its chunk's lava, sunk under the floor.
        [TestCaseSource(nameof(Keys))]
        public void EveryLavaCellIsUnderTheLava(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            int lava = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (OpenMap.KindOf(map.Cell(column, row)) != OpenMapCell.Lava)
                        continue;
                    OpenMapGreyboxChunk chunk = box.ChunkOf(column, row);
                    float x = map.CentreX(column), y = OpenMapGreybox.DrawnY(map.CentreY(row), -OpenMapGreybox.LavaDepth);
                    Assert.That(Covered(chunk.Lava, x, y, out Rgba colour), Is.True, $"Lava at ({column}, {row}).");
                    Assert.That(colour, Is.EqualTo(OpenMapGreybox.LavaColour));
                    lava++;
                }
            Assert.That(lava, Is.GreaterThan(300));
        }

        // Under every edge whose high side faces the camera a dark face, ember-lit over lava; along its top a lit border on
        // the floor, the lip's own gold where the jump drops off it.
        [TestCaseSource(nameof(Keys))]
        public void LedgesFacingTheCameraShowAFaceUnderALitBorder(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            int faces = 0, lips = 0;
            var faceColours = new[] { OpenMapGreybox.FaceTop, OpenMapGreybox.FaceBottom, OpenMapGreybox.FaceLavaLit, OpenMapGreybox.FaceVoid };
            for (int row = 1; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    byte cell = map.Cell(column, row);
                    if (!OpenMap.IsWalkable(cell))
                        continue;
                    float x = map.CentreX(column);
                    float top = box.SurfaceAt(column, row, row), bottom = box.SurfaceAt(column, row - 1, row);
                    if (!(top > bottom + .01f))
                        continue;
                    faces++;
                    // Three quarters up the face: drawn by the face - a lip's teeth may hang over it, a block standing in front of
                    // it may hide it, as a wall in front hides a wall behind.
                    float faceY = OpenMapGreybox.DrawnY(row, bottom + (top - bottom) * .75f);
                    Assert.That(Topmost(box, column, x, faceY, out Rgba face), Is.True, $"A face under ({column}, {row}).");
                    bool lip = OpenMap.IsLip(cell);
                    Assert.That(Array.IndexOf(faceColours, face) >= 0 || IsBlock(face) || (lip && face.Equals(OpenMapGreybox.LipBorder)), Is.True,
                        $"({column}, {row})'s face is a wall's: {face.R},{face.G},{face.B}.");
                    // The border just above the edge, on the floor.
                    float borderY = OpenMapGreybox.DrawnY(row + OpenMapGreybox.BorderWidth * .5f, top);
                    Assert.That(Topmost(box, column, x, borderY, out Rgba border), Is.True);
                    bool overLava = OpenMap.KindOf(map.Cell(column, row - 1)) == OpenMapCell.Lava;
                    Rgba expected = lip ? OpenMapGreybox.LipBorder : overLava ? OpenMapGreybox.EmberBorder : OpenMapGreybox.LedgeBorder;
                    Assert.That(border, Is.EqualTo(expected), $"({column}, {row})'s border.");
                    if (lip)
                        lips++;
                }
            Assert.That(faces, Is.GreaterThan(20));
            Assert.That(lips, Is.EqualTo(5), "The owner's v: five cells of lip, each lit in gold.");
        }

        // A block's top stands BlockRaise over the ground beside it and never more than that over the walkable ground directly
        // north of it, so it hides 0.4 of a unit of that ground, less than a walker's margin of 0.6.
        [TestCaseSource(nameof(Keys))]
        public void BlocksHideLessGroundThanAWalkersMargin(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (OpenMap.KindOf(map.Cell(column, row)) != OpenMapCell.Solid)
                    {
                        Assert.That(box.BlockTop(column, row), Is.NaN);
                        continue;
                    }
                    float top = box.BlockTop(column, row);
                    Assert.That(top, Is.InRange(OpenMapGreybox.BlockRaise, OpenMap.MaxLevel * OpenMap.LevelLift + OpenMapGreybox.BlockRaise));
                    // What it hides of each walkable cell north of it: 2 x (its top - that ground) less the cells between.
                    for (int k = 1; row + k < map.Rows; k++)
                    {
                        byte north = map.Cell(column, row + k);
                        if (!OpenMap.IsWalkable(north))
                            continue;
                        float ground = box.SurfaceAt(column, row + k, row + k);
                        float hidden = 2f * (top - ground) - (k - 1);
                        Assert.That(hidden, Is.LessThan(HeroMargin), $"The block at ({column}, {row}) hides {hidden} of ({column}, {row + k}).");
                    }
                }
        }

        // A mark and a label for each of the owner's objectives - E, S, the four anvils, three chests, eight crates, the hall
        // wave, the secret, the pad and its landing, the six mouths - and the landmarks named; the Keeper's stops are B4b's.
        [TestCaseSource(nameof(Keys))]
        public void EveryObjectiveHasAMarkAndALabel(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            var labels = new HashSet<string>();
            foreach (OpenMapGreyboxLabel label in box.Labels)
            {
                Assert.That(labels.Add(label.Text), Is.True, label.Text + " once.");
                OpenMapSite site = map.Sites[label.Site];
                Assert.That(label.Kind, Is.EqualTo(site.Kind));
                Assert.That(label.Kind, Is.Not.EqualTo(OpenMapSiteKind.KeeperStop));
                Assert.That(Math.Abs(label.X - map.CentreX(site.Column)), Is.LessThan(1e-4f), label.Text + " over its cell.");
                if (site.Kind != OpenMapSiteKind.Landmark)
                    Assert.That(box.ChunkOf(site.Column, site.Row).Markers.IsEmpty, Is.False, label.Text + "'s chunk draws a mark.");
            }
            foreach (string name in new[] { "E", "S", "A1", "A2", "A3", "A4", "C1", "C2", "C3", "X1", "X8", "W", "?", "P", "P'", "H1", "H6", "T", "V", "B" })
                Assert.That(labels.Contains(name), Is.True, name);
            Assert.That(labels.Count, Is.EqualTo(map.Sites.Count - map.SiteCount(OpenMapSiteKind.KeeperStop)));
        }

        // docs/66 M1: the new floors' greyboxes (NewFloorStart's maps) as the scene builds them - a few thousand vertices; every
        // walkable cell's centre drawn last by its own floor or ramp (the Choir's one level, the Observatory's three terraces
        // and six stairways), so the painter's order hides no ground; blocks hiding less than a walker's margin; and a mark
        // and a label for every site - the entry, the halls' districts, the Forge, the gate, the altars, the openings.
        private static IEnumerable<string> NewFloors() => new[] { NewFloorStart.Choir, NewFloorStart.Observatory };

        [TestCaseSource(nameof(NewFloors))]
        public void TheNewFloorsGreyboxesDrawEveryCellAndMarkEverySite(string key)
        {
            OpenMap map = NewFloorStart.Build(key);
            OpenMapGreybox box = OpenMapGreybox.Build(map);
            TestContext.Out.WriteLine($"{key}: {box.VertexCount} vertices in {box.Chunks.Count} chunks");
            Assert.That(box.VertexCount, Is.InRange(1000, 20000), "A greybox of a few thousand vertices.");
            int cells = 0, ramps = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    byte cell = map.Cell(column, row);
                    if (OpenMap.KindOf(cell) == OpenMapCell.Solid)
                    {
                        float top = box.BlockTop(column, row);
                        for (int k = 1; row + k < map.Rows; k++)
                        {
                            if (!OpenMap.IsWalkable(map.Cell(column, row + k)))
                                continue;
                            float hidden = 2f * (top - box.SurfaceAt(column, row + k, row + k)) - (k - 1);
                            Assert.That(hidden, Is.LessThan(HeroMargin), $"The block at ({column}, {row}).");
                        }
                        continue;
                    }
                    if (!OpenMap.IsWalkable(cell))
                        continue;
                    float x = map.CentreX(column), y = map.CentreY(row);
                    float drawnY = OpenMapGreybox.DrawnY(y, map.Height(x, y));
                    Assert.That(Topmost(box, column, x, drawnY, out Rgba colour), Is.True, $"({column}, {row}) is drawn.");
                    int level = OpenMap.LevelOf(cell);
                    if (OpenMap.KindOf(cell) == OpenMapCell.Floor)
                        Assert.That(colour, Is.EqualTo(OpenMapGreybox.FloorColours[level]), $"({column}, {row}): its floor is on top.");
                    else
                        ramps++;
                    cells++;
                }
            Assert.That(cells, Is.GreaterThan(1500));
            Assert.That(ramps, Is.EqualTo(key == NewFloorStart.Observatory ? 6 * 6 * 3 : 0), "Six stairways of 6 x 3 on the Observatory.");

            var labels = new HashSet<string>();
            foreach (OpenMapGreyboxLabel label in box.Labels)
            {
                Assert.That(labels.Add(label.Text), Is.True, label.Text + " once.");
                OpenMapSite site = map.Sites[label.Site];
                if (site.Kind != OpenMapSiteKind.Landmark)
                    Assert.That(box.ChunkOf(site.Column, site.Row).Markers.IsEmpty, Is.False, label.Text + "'s chunk draws a mark.");
            }
            foreach (string name in new[] { "E", "G", "F", "D1", "D2", "D3", "D4", "Y1", "Y2", "H1", "H4" })
                Assert.That(labels.Contains(name), Is.True, name);
            Assert.That(labels.Count, Is.EqualTo(map.Sites.Count));
        }

        // The plan is the map's alone: built twice, the same vertices in the same order.
        [Test]
        public void ThePlanIsAFunctionOfTheMap()
        {
            OpenMapGreybox one = OpenMapGreybox.Build(OpenMapStart.Build("A"));
            OpenMapGreybox two = OpenMapGreybox.Build(OpenMapStart.Build("A"));
            Assert.That(two.VertexCount, Is.EqualTo(one.VertexCount));
            for (int c = 0; c < one.Chunks.Count; c++)
            {
                OpenMapGreyboxMesh a = one.Chunks[c].Terrain, b = two.Chunks[c].Terrain;
                Assert.That(b.X, Is.EqualTo(a.X));
                Assert.That(b.Y, Is.EqualTo(a.Y));
                Assert.That(b.Triangles, Is.EqualTo(a.Triangles));
            }
            Assert.Throws<ArgumentNullException>(() => OpenMapGreybox.Build(null));
        }

        // ---- Helpers -----------------------------------------------------------------------------------------------------

        private const float HeroMargin = Cryptforge.Combat.HeroMotion.EdgeMargin;

        // The colour of the last terrain triangle the camera draws over a drawn point in a cell column: the chunks of that
        // chunk column north first (the camera sorts along +y, a lower centre drawn later), each chunk's triangles in order.
        private static bool Topmost(OpenMapGreybox box, int column, float x, float y, out Rgba colour)
        {
            colour = default;
            bool found = false;
            int chunkColumn = column / OpenMapGreybox.ChunkCells;
            for (int row = box.ChunkRows - 1; row >= 0; row--)
            {
                OpenMapGreyboxMesh mesh = box.Chunks[row * box.ChunkColumns + chunkColumn].Terrain;
                if (Covered(mesh, x, y, out Rgba last))
                {
                    colour = last;
                    found = true;
                }
            }
            return found;
        }

        // The last triangle of a mesh holding a point, by its first vertex's colour.
        private static bool Covered(OpenMapGreyboxMesh mesh, float x, float y, out Rgba colour)
        {
            colour = default;
            bool found = false;
            if (mesh.IsEmpty || x < mesh.MinX || x > mesh.MaxX || y < mesh.MinY || y > mesh.MaxY)
                return false;
            List<int> t = mesh.Triangles;
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                if (!Inside(x, y, mesh.X[a], mesh.Y[a], mesh.X[b], mesh.Y[b], mesh.X[c], mesh.Y[c]))
                    continue;
                colour = mesh.Colours[a];
                found = true;
            }
            return found;
        }

        private static bool Inside(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
            float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
            float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
            bool negative = d1 < -1e-6f || d2 < -1e-6f || d3 < -1e-6f;
            bool positive = d1 > 1e-6f || d2 > 1e-6f || d3 > 1e-6f;
            return !(negative && positive);
        }

        private static bool IsBlock(Rgba colour) => colour.Equals(OpenMapGreybox.BlockColour) ||
            colour.Equals(OpenMapGreybox.BlockFaceTop) || colour.Equals(OpenMapGreybox.BlockFaceBottom);
    }
}
