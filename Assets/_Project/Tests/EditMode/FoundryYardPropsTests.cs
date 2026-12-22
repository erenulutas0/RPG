using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Cryptforge.Content;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;

namespace Cryptforge.Tests
{
    // The yard's objects of floors 2 and 3 (FoundryRegionYardProps.cs, docs/87 section 7), the parts that need no scene: the
    // atlas' table, the stretches a theme leaves empty, the cards on their slots, and the depth cover they are laid on.
    public sealed class FoundryYardPropsTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type Region = typeof(FoundryRegionView);

        private static object Get(object of, string field) => of.GetType().GetField(field, Any).GetValue(of);
        private static void Set(object of, string field, object value) => of.GetType().GetField(field, Any).SetValue(of, value);
        private static object New(string nested) => Activator.CreateInstance(Region.GetNestedType(nested, Any), true);

        private static object Call(string method, params object[] arguments) => Region.GetMethod(method, Any).Invoke(null, arguments);

        private static List<Rect> Cells()
        {
            var cells = new List<Rect>();
            void Add(FoundryRegionView.YardCell c, float pad = 0f)
            {
                cells.Add(new Rect(c.X - pad, c.Y, c.Width + 2f * pad, c.Height));
                Assert.That(c.AnchorX, Is.InRange(0f, c.Width));
                Assert.That(c.AnchorY, Is.InRange(0f, c.Height));
            }
            Add(FoundryRegionView.YardPressCell);
            Add(FoundryRegionView.YardTableCell);
            Add(FoundryRegionView.YardVesselCell);
            Add(FoundryRegionView.YardVesselDeepCell);
            Add(FoundryRegionView.YardStandingCell);
            Add(FoundryRegionView.YardLanternCell);
            Add(FoundryRegionView.YardJointCell);
            Add(FoundryRegionView.YardPipeCell, FoundryRegionView.YardPipePad);
            foreach (FoundryRegionView.YardCell c in FoundryRegionView.YardLampCells)
                Add(c);
            foreach (FoundryRegionView.YardCell c in FoundryRegionView.YardLightCells)
                Add(c);
            return cells;
        }

        [Test]
        public void TheAtlasCellsLieOnThePageApartFromEachOther()
        {
            List<Rect> cells = Cells();
            for (int i = 0; i < cells.Count; i++)
            {
                Assert.That(cells[i].xMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(cells[i].yMin, Is.GreaterThanOrEqualTo(0f));
                Assert.That(cells[i].xMax, Is.LessThanOrEqualTo(FoundryRegionView.YardAtlasWidth));
                Assert.That(cells[i].yMax, Is.LessThanOrEqualTo(FoundryRegionView.YardAtlasHeight));
                for (int j = i + 1; j < cells.Count; j++)
                    Assert.That(cells[i].Overlaps(cells[j]), Is.False, cells[i] + " and " + cells[j]);
            }
        }

        [Test]
        public void OnlyTheStretchesOfTheThemeOnShowAreEmptied()
        {
            Type vertex = Region.GetNestedType("StreamVertex", Any);
            var stretches = new[]
            {
                new FoundryRegionView.YardStretch(1, 3, FoundryRegionView.YardThemes.Both),
                new FoundryRegionView.YardStretch(4, 6, FoundryRegionView.YardThemes.Ice)
            };
            foreach (FloorTheme theme in new[] { FloorTheme.Foundry, FloorTheme.Ice, FloorTheme.Gloam })
            {
                var colours = new Color[7];
                Array stream = Array.CreateInstance(vertex, 7);
                for (int i = 0; i < 7; i++)
                {
                    colours[i] = new Color(.5f, .6f, .7f, 1f);
                    object v = Activator.CreateInstance(vertex);
                    Set(v, "Position", new Vector3(i, i * 2f, 3f));
                    Set(v, "Colour", colours[i]);
                    stream.SetValue(v, i);
                }
                object own = Call("YardThemeOf", theme);
                Call("EmptyStretches", stretches, own, colours, stream);
                for (int i = 0; i < 7; i++)
                {
                    bool gone = theme != FloorTheme.Foundry && i >= 1 && i < 3 || theme == FloorTheme.Ice && i >= 4 && i < 6;
                    int at = !gone ? i : i < 3 ? 1 : 4;
                    Assert.That(colours[i].a, Is.EqualTo(gone ? 0f : 1f), theme + " " + i);
                    Assert.That(((Color)Get(stream.GetValue(i), "Colour")).a, Is.EqualTo(gone ? 0f : 1f), theme + " " + i);
                    Assert.That(((Vector3)Get(stream.GetValue(i), "Position")).x, Is.EqualTo((float)at), theme + " " + i);
                }
            }
        }

        // A slot 4 wide on a footprint 2 wide, sloping: the card is cut at the footprint's ends, owns its depth all along and
        // shows the whole cell once.
        [Test]
        public void ACardKeepsTheFootprintsDepthAndShowsItsCellOnce([Values(false, true)] bool mirrored)
        {
            object footprint = New("DepthFootprint");
            Set(footprint, "Left", new Vector3(-1f, 2f));
            Set(footprint, "Right", new Vector3(1f, 3f));
            Set(footprint, "Front", new Vector3(0f, 1.5f));
            Set(footprint, "Back", new Vector3(0f, 3.5f));
            Set(footprint, "Fade", true);
            object slot = New("YardSlot");
            Set(slot, "Footprint", footprint);
            object geometry = New("PropGeometry");
            FoundryRegionView.YardCell cell = FoundryRegionView.YardPressCell;
            Call("YardCard", geometry, slot, cell, new Vector3(0f, 2.5f), mirrored);
            var points = (List<Vector3>)Get(geometry, "V");
            var uv = (List<Vector2>)Get(geometry, "U");
            var flags = (List<Vector2>)Get(geometry, "F");
            var triangles = (List<int>)Get(geometry, "T");
            Assert.That(points.Count, Is.EqualTo(12), "Cut in three at the footprint's ends.");
            Assert.That(triangles.Count, Is.EqualTo(18));
            float area = 0f, shown = 0f;
            for (int t = 0; t < triangles.Count; t += 3)
            {
                Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                Vector2 p = uv[triangles[t]], q = uv[triangles[t + 1]], r = uv[triangles[t + 2]];
                area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * .5f;
                shown += Mathf.Abs((q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y)) * .5f;
            }
            float size = cell.Width * cell.Height;
            Assert.That(area, Is.EqualTo(size / (FoundryRegionView.YardPixels * FoundryRegionView.YardPixels)).Within(.001f));
            Assert.That(shown, Is.EqualTo(size / (FoundryRegionView.YardAtlasWidth * FoundryRegionView.YardAtlasHeight)).Within(1e-5f));
            for (int i = 0; i < points.Count; i++)
            {
                Assert.That(flags[i], Is.EqualTo(new Vector2(1f, 1f)), "It writes depth and may thin before the hero.");
                float ground = Mathf.Lerp(2f, 3f, Mathf.InverseLerp(-1f, 1f, points[i].x));
                Assert.That(points[i].z, Is.EqualTo(FoundryDepth.Z(ground)).Within(1e-4f));
            }
        }

        [Test]
        public void APipeMeetsItselfFromEndToEnd()
        {
            object slot = New("YardSlot");
            Set(slot, "At", new Vector3(8f, 4f));
            Set(slot, "To", new Vector3(0f, 0f));
            object geometry = New("PropGeometry");
            Call("YardPipeRun", geometry, slot);
            var points = (List<Vector3>)Get(geometry, "V");
            Assert.That(points.Count % 4, Is.Zero);
            Assert.That(points.Count / 4, Is.EqualTo(Mathf.RoundToInt(Mathf.Sqrt(80f) / (FoundryRegionView.YardPipeCell.Width / FoundryRegionView.YardPixels))));
            for (int i = 4; i < points.Count; i += 4)
            {
                Assert.That(Vector3.Distance(points[i], points[i - 3]), Is.LessThan(1e-4f), "The lower edge goes on.");
                Assert.That(Vector3.Distance(points[i + 3], points[i - 2]), Is.LessThan(1e-4f), "The upper edge goes on.");
            }
            Assert.That(points[0].x, Is.LessThan(points[1].x), "Left to right, however the run was given.");
            Assert.That(points[3].y, Is.GreaterThan(points[0].y));
        }

        // The cover with a theme's cards laid on answers as if they had been added for good; lifted, it is what it was.
        [Test]
        public void TheDepthCoverTakesTheCardsOnAndLetsThemGoAgain()
        {
            var random = new System.Random(11);
            float Next(float low, float high) => low + (float)random.NextDouble() * (high - low);
            for (int trial = 0; trial < 60; trial++)
            {
                Vector2 low = new Vector2(-6f, -6f), high = new Vector2(6f, 6f);
                FoundryDepthCover cover = new FoundryDepthCover(low, high), before = new FoundryDepthCover(low, high), added = new FoundryDepthCover(low, high);
                Vector3 Corner() => new Vector3(Next(-6.5f, 6.5f), Next(-6.5f, 6.5f), Next(10f, 90f));
                for (int i = 0; i < 5; i++)
                {
                    Vector3 a = Corner(), b = Corner(), c = Corner();
                    foreach (FoundryDepthCover each in new[] { cover, before, added })
                        each.AddTriangle(a, b, c);
                }
                var cards = new List<Vector3>();
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = Corner(), b = Corner(), c = Corner();
                    cards.AddRange(new[] { a, b, c });
                    added.AddTriangle(a, b, c);
                }
                FoundryDepthCover.Marks marks = cover.MarksOf(cards, 0f);
                void Same(FoundryDepthCover other, bool atMost)
                {
                    for (float x = -5.9f; x < 6f; x += .25f)
                        for (float y = -5.9f; y < 6f; y += .25f)
                            if (atMost)
                                Assert.That(cover.NearestAt(new Vector2(x, y)), Is.LessThanOrEqualTo(other.NearestAt(new Vector2(x, y))));
                            else
                                Assert.That(cover.NearestAt(new Vector2(x, y)), Is.EqualTo(other.NearestAt(new Vector2(x, y))));
                }
                Same(before, false);
                cover.Lay(marks);
                cover.Lay(marks);
                Same(added, false);
                cover.Lift(marks);
                cover.Lift(marks);
                Same(before, false);
                FoundryDepthCover.Marks wide = cover.MarksOf(cards, .4f);
                cover.Lay(wide);
                Same(added, true);
                cover.Lift(wide);
                Same(before, false);
            }
        }
    }
}
