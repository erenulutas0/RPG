using System;
using System.Collections.Generic;
using Cryptforge.Art;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The floors' decor as planned (FloorDecorPlan) and the court's outline it is cut to (CourtFaces). Engine-free: also run by
    // Tools/CombatChecks.
    public sealed class FloorDecorTests
    {
        private static FloorDecorPiece Piece(FloorDecorLayer layer, float x, float y, float width, float height, float flicker = 0f, float spin = 0f) =>
            new FloorDecorPiece
            {
                Layer = layer, X = x, Y = y, Left = -width * .5f, Bottom = -height * .5f, Width = width, Height = height,
                U0 = .25f, V0 = .5f, U1 = .75f, V1 = 1f, R = 255, G = 255, B = 255, A = 200, Flicker = flicker, Spin = spin
            };

        private static float Area(OpenMapGreyboxMesh mesh)
        {
            float area = 0f;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                int a = mesh.Triangles[i], b = mesh.Triangles[i + 1], c = mesh.Triangles[i + 2];
                area += Math.Abs((mesh.X[b] - mesh.X[a]) * (mesh.Y[c] - mesh.Y[a]) - (mesh.X[c] - mesh.X[a]) * (mesh.Y[b] - mesh.Y[a])) * .5f;
            }
            return area;
        }

        [Test]
        public void TheCourtsFacesCoverItsFloorOnceAndNothingElse()
        {
            int on = 0, off = 0;
            // Off the unit lines, where a point could lie on two faces' shared edge.
            for (float u = -47.93f; u < 34f; u += .37f)
                for (float v = -47.89f; v < 34f; v += .41f)
                {
                    FoundryMap.ToFloor(u, v, out float x, out float y);
                    int holding = CourtFaces.Holding(x, y * .5f + FoundryMap.RampHeight(u));
                    // The rule's own edges are inclusive: leave out points within a hair of one.
                    bool floor = FoundryMap.SurfaceContains(x, y, 0f);
                    if (floor != FoundryMap.SurfaceContains(x, y, .02f) || floor != FoundryMap.SurfaceContains(x + .02f, y, 0f) ||
                        floor != FoundryMap.SurfaceContains(x - .02f, y, 0f) || floor != FoundryMap.SurfaceContains(x, y + .02f, 0f) ||
                        floor != FoundryMap.SurfaceContains(x, y - .02f, 0f))
                        continue;
                    Assert.That(holding, Is.EqualTo(floor ? 1 : 0), "design " + u + ", " + v);
                    if (floor)
                        on++;
                    else
                        off++;
                }
            Assert.That(on, Is.GreaterThan(5000));
            Assert.That(off, Is.GreaterThan(5000));
        }

        [Test]
        public void APictureWhollyOnTheCourtStaysOneQuadEvenAcrossTwoRooms()
        {
            FoundryMap.ToFloor(-4f, -6f, out float x, out float y);
            var plan = FloorDecorPlan.Build(new[] { Piece(FloorDecorLayer.Ground, x, y, 6f, 3f) }, true);
            Assert.That(plan.Ground.VertexCount, Is.EqualTo(4));
            Assert.That(Area(plan.Ground), Is.EqualTo(18f).Within(1e-3f));
        }

        [Test]
        public void ThePitAndTheVoidAreCutOutOfAGroundPicture()
        {
            // Over the pit's south corner, and over the court's south rim.
            foreach (var at in new[] { (U: -10f, V: 2f), (U: -2f, V: -18f), (U: 14f, V: -3f), (U: -31f, V: -10f) })
            {
                FoundryMap.ToFloor(at.U, at.V, out float x, out float y);
                var plan = FloorDecorPlan.Build(new[] { Piece(FloorDecorLayer.Ground, x, y, 5f, 2.5f) }, true);
                float area = Area(plan.Ground);
                Assert.That(area, Is.GreaterThan(.5f).And.LessThan(12f), at.ToString());
                int inside = 0, samples = 0;
                for (int i = 0; i < 60; i++)
                    for (int k = 0; k < 60; k++)
                    {
                        samples++;
                        if (CourtFaces.Holding(x - 2.5f + (i + .5f) / 12f, y * .5f - 1.25f + (k + .5f) / 24f) > 0)
                            inside++;
                    }
                Assert.That(area, Is.EqualTo(12.5f * inside / samples).Within(.25f), at.ToString());
                for (int i = 0; i < plan.Ground.VertexCount; i++)
                {
                    // The picture is not stretched: each corner's texture place follows from where it lies.
                    Assert.That(plan.Ground.U[i], Is.EqualTo(.25f + .5f * (plan.Ground.X[i] - x + 2.5f) / 5f).Within(1e-4f));
                    Assert.That(plan.Ground.V[i], Is.EqualTo(.5f + .5f * (plan.Ground.Y[i] - y * .5f + 1.25f) / 2.5f).Within(1e-4f));
                }
            }
        }

        [Test]
        public void APictureOffTheFloorDrawsNothing()
        {
            FoundryMap.ToFloor(-10f, 8f, out float x, out float y);
            Assert.That(FloorDecorPlan.Build(new[] { Piece(FloorDecorLayer.Ground, x, y, 1f, .5f) }, true).Ground.IsEmpty, Is.True, "in the pit");
            Assert.That(FloorDecorPlan.Build(new[] { Piece(FloorDecorLayer.Ground, 60f, 0f, 2f, 1f) }, true).Ground.IsEmpty, Is.True, "in the void");
            Assert.That(FloorDecorPlan.Build(new[] { Piece(FloorDecorLayer.Ground, 60f, 0f, 2f, 1f) }, false).Ground.VertexCount, Is.EqualTo(4), "an enclosed floor's walls hide it instead");
        }

        [Test]
        public void EveryLayerGoesToItsOwnMeshInTheListsOrder()
        {
            var pieces = new List<FloorDecorPiece>
            {
                Piece(FloorDecorLayer.Glow, 1f, 0f, 1f, 1f), Piece(FloorDecorLayer.Ground, 2f, 0f, 1f, 1f), Piece(FloorDecorLayer.Glow, 3f, 0f, 1f, 1f, .4f),
                Piece(FloorDecorLayer.Far, 4f, 0f, 1f, 1f), Piece(FloorDecorLayer.Far, 5f, 0f, 1f, 1f, 0f, 6f), Piece(FloorDecorLayer.Wall, 6f, 0f, 1f, 1f),
                Piece(FloorDecorLayer.Standing, 7f, 0f, 1f, 1f), Piece(FloorDecorLayer.Rim, 8f, 0f, 1f, 1f), Piece(FloorDecorLayer.Over, 9f, 0f, 1f, 1f),
                Piece(FloorDecorLayer.Glow, 10f, 0f, 1f, 1f, .2f)
            };
            var plan = FloorDecorPlan.Build(pieces, false);
            Assert.That(plan.Ground.VertexCount, Is.EqualTo(8));
            Assert.That(plan.Ground.X[0], Is.EqualTo(1.5f), "the ground's shape first");
            Assert.That(plan.Ground.X[4], Is.EqualTo(.5f), "then the still pool of light");
            Assert.That(plan.FlameOwners, Is.EqualTo(new[] { 2, 2, 2, 2, 9, 9, 9, 9 }));
            Assert.That(plan.Flame.VertexCount, Is.EqualTo(8));
            Assert.That(plan.Turning, Is.EqualTo(new[] { 4 }));
            Assert.That(plan.Standing, Is.EqualTo(new[] { 6 }));
            Assert.That(new[] { plan.Far.VertexCount, plan.Wall.VertexCount, plan.Rim.VertexCount, plan.Over.VertexCount }, Is.EqualTo(new[] { 4, 4, 4, 4 }));
            Assert.That(plan.VertexCount, Is.EqualTo(32));
        }

        [Test]
        public void AFlickeringLightNeverGoesOutNorPastItsFullest()
        {
            float least = 1f, most = 0f;
            for (int piece = 0; piece < 12; piece++)
                for (float t = 0f; t < 30f; t += .05f)
                {
                    float breath = FloorDecorPlan.Breath(.4f, piece, t);
                    least = Math.Min(least, breath);
                    most = Math.Max(most, breath);
                }
            Assert.That(least, Is.GreaterThanOrEqualTo(.6f - 1e-4f).And.LessThan(.68f));
            Assert.That(most, Is.LessThanOrEqualTo(1f + 1e-4f).And.GreaterThan(.92f));
            Assert.That(FloorDecorPlan.Breath(0f, 3, 1.7f), Is.EqualTo(1f));
        }
    }
}
