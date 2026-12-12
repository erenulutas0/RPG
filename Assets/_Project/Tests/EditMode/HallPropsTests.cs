using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The enclosed floors' objects as HallProps places them: each on the solid cells the map has for it and on no cell
    // anybody walks, every pillar, telescope and the dome covered, and the bell's swing meeting its toll. Pure: run by
    // Tools/CombatChecks and Unity's EditMode alike.
    public sealed class HallPropsTests
    {
        private const string Choir = NewFloorStart.Choir, Observatory = NewFloorStart.Observatory;

        // A footprint lies on solid ground alone: the picture never stands where the hero could walk into it.
        [TestCase(Choir, 11)]
        [TestCase(Observatory, 6)]
        public void EveryObjectStandsOnItsOwnSolidCells(string key, int count)
        {
            OpenMap map = NewFloorStart.Build(key);
            IReadOnlyList<HallProp> props = HallProps.For(key, map);
            Assert.That(props.Count, Is.EqualTo(count));
            foreach (HallProp prop in props)
            {
                int solid = 0;
                for (int r = 0; r < map.Rows; r++)
                    for (int c = 0; c < map.Columns; c++)
                    {
                        if (!prop.Covers(map.CentreX(c), map.CentreY(r)))
                            continue;
                        // The dome's front corners are cut: floor stands inside its box there.
                        if (OpenMap.IsWalkable(map.Cell(c, r)))
                            Assert.That(prop.Name, Is.EqualTo(HallProps.Dome), $"{prop.Name} over the floor at ({c}, {r}).");
                        else
                            solid++;
                    }
                if (prop.Name == HallProps.ChoirGate)
                    Assert.That(solid, Is.Zero, "The gate is let into the wall.");
                else
                    Assert.That(solid, Is.GreaterThanOrEqualTo(4), prop.Name);
            }
        }

        // Under the objects the stone is drawn as floor: of the Observatory's blocks only the stairs' posts are left, and of
        // the Choir's none.
        [Test]
        public void NoPlainBlockIsLeftUnderAnObject()
        {
            OpenMap choir = NewFloorStart.Build(Choir), observatory = NewFloorStart.Build(Observatory);
            int[] under = HallProps.CoveredLevels(choir, HallProps.For(Choir, choir));
            for (int k = 0; k < ChoirOfGearsLayout.PillarCount; k++)
                Assert.That(under[(ChoirOfGearsLayout.BellRow + ChoirOfGearsLayout.PillarOffsetJ(k)) * choir.Columns +
                    ChoirOfGearsLayout.BellColumn + ChoirOfGearsLayout.PillarOffsetI(k)], Is.Zero, "Pillar " + k);
            Assert.That(under[ChoirOfGearsLayout.BellRow * choir.Columns + ChoirOfGearsLayout.BellColumn], Is.Zero, "The dais.");
            under = HallProps.CoveredLevels(observatory, HallProps.For(Observatory, observatory));
            for (int y = 9; y <= 37; y++)
                for (int x = 1; x <= AshenObservatoryLayout.Columns; x++)
                {
                    string name = null;
                    foreach (ObservatoryFeature feature in AshenObservatoryLayout.Features)
                        if (feature.Holds(x, y))
                            name = feature.Name;
                    int level = under[(AshenObservatoryLayout.Rows - y) * observatory.Columns + x - 1];
                    if (name == null || name == "stair post")
                        Assert.That(level, Is.EqualTo(-1), $"({x}, {y}) {name}");
                    else
                        Assert.That(level, Is.EqualTo(y < 20 ? 2 : 1), $"({x}, {y}) {name} on its terrace.");
                }
        }

        // The stone under the objects still hides no walkable ground, and the north wall runs on behind the dome.
        [Test]
        public void TheNorthWallRunsOnBehindTheDome()
        {
            OpenMap map = NewFloorStart.Build(Observatory);
            HallSurface plain = HallSurface.Build(map);
            HallSurface stone = HallSurface.Build(map, HallProps.CoveredLevels(map, HallProps.For(Observatory, map)));
            Assert.That(stone.Wall.VertexCount, Is.LessThan(plain.Wall.VertexCount));
            float foot = OpenMapGreybox.DrawnY(AshenObservatoryLayout.NorthY, 2f * OpenMap.LevelLift);
            bool found = false;
            for (int i = 0; i < stone.Wall.VertexCount; i++)
                found |= stone.Wall.X[i] == 0f && System.Math.Abs(stone.Wall.Y[i] - foot) < 1e-3f;
            Assert.That(found, Is.True, "The wall's foot at the middle of the north wall.");
            Assert.That(stone.Inlay.IsEmpty, Is.True);
            stone.LayInlay(HallProps.InlayOf(Observatory, map));
            Assert.That(stone.Inlay.VertexCount, Is.EqualTo(4));
        }

        // Each inlay lies on one level's open floor: its corners, and for the Observatory's every cell of it but the armillary's.
        [TestCase(Choir)]
        [TestCase(Observatory)]
        public void TheInlayLiesOnItsOwnLevel(string key)
        {
            OpenMap map = NewFloorStart.Build(key);
            HallProp inlay = HallProps.InlayOf(key, map);
            for (int r = 0; r < map.Rows; r++)
                for (int c = 0; c < map.Columns; c++)
                    if (inlay.Covers(map.CentreX(c), map.CentreY(r)) && OpenMap.IsWalkable(map.Cell(c, r)))
                    {
                        Assert.That(OpenMap.KindOf(map.Cell(c, r)), Is.EqualTo(OpenMapCell.Floor), $"({c}, {r})");
                        Assert.That(OpenMap.LevelOf(map.Cell(c, r)), Is.EqualTo(inlay.Level), $"({c}, {r})");
                    }
        }

        // Through the warning the bell swings wider, it stands at its full swing as it tolls, and it dies away to rest.
        [Test]
        public void TheBellMeetsItsTollAtTheFullSwingAndComesToRest()
        {
            Assert.That(BellSwing.FrameAt(-1f, 0f, float.PositiveInfinity), Is.Zero, "At rest before any toll.");
            Assert.That(BellSwing.FrameAt(1f, 0f, float.PositiveInfinity), Is.EqualTo(BellSwing.Full));
            Assert.That(BellSwing.FrameAt(-1f, 0f, 0f), Is.EqualTo(BellSwing.Full), "The toll goes on from there.");
            Assert.That(BellSwing.FrameAt(-1f, 0f, BellSwing.SwingSeconds * .5f), Is.EqualTo(-BellSwing.Full));
            int early = 0, late = 0;
            for (float toToll = BellRule.WarningSeconds; toToll > 0f; toToll -= .02f)
            {
                int reach = System.Math.Abs(BellSwing.FrameAt(1f - toToll / BellRule.WarningSeconds, toToll, float.PositiveInfinity));
                if (toToll > BellRule.WarningSeconds * .75f)
                    early = System.Math.Max(early, reach);
                else
                    late = System.Math.Max(late, reach);
            }
            Assert.That((early, late), Is.EqualTo((1, 2)), "Wider and wider.");
            for (float after = BellSwing.RestSeconds - .3f; after < 10f; after += .05f)
                Assert.That(BellSwing.FrameAt(-1f, 0f, after), Is.Zero, "At rest after " + after);
        }
    }
}
