using Cryptforge.Art;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;

namespace Cryptforge.Tests
{
    // The five floors' shipped decor (Resources/Decor): one page each, every picture inside it, nothing that stands on a cell
    // a hero can walk, and the budget of docs/87.
    public sealed class FloorDecorSetTests
    {
        private static readonly string[] Floors = { "foundry", "ice", "gloam", NewFloorStart.Choir, NewFloorStart.Observatory };

        private static OpenMap HallOf(string key) => key == NewFloorStart.Choir || key == NewFloorStart.Observatory ? NewFloorStart.Build(key) : null;

        [Test]
        public void EveryFloorHasItsDecorOnOnePage([ValueSource(nameof(Floors))] string key)
        {
            FloorDecorSet set = FloorDecorView.Load(key);
            Assert.That(set, Is.Not.Null, key);
            Assert.That(set.Page.width, Is.LessThanOrEqualTo(2048));
            Assert.That(set.Page.height, Is.LessThanOrEqualTo(2048));
            Assert.That(set.Page.mipmapCount, Is.EqualTo(1));
            Assert.That(set.Page.isReadable, Is.False);
            bool hall = HallOf(key) != null;
            Assert.That(set.Far != null, Is.EqualTo(hall), "a far plate behind the enclosed floors only");
            for (int i = 0; i < set.Pieces.Count; i++)
            {
                FloorDecorPiece piece = set.Pieces[i];
                string name = key + " piece " + i;
                Assert.That(piece.Width > 0f && piece.Height > 0f && piece.A > 0, Is.True, name);
                Assert.That(Mathf.Min(piece.U0, piece.U1) >= 0f && Mathf.Max(piece.U0, piece.U1) <= 1f && piece.V0 >= 0f && piece.V1 <= 1f && piece.V0 < piece.V1, Is.True, name);
                bool hallsOnly = piece.Layer == FloorDecorLayer.Far || piece.Layer == FloorDecorLayer.Wall || piece.Layer == FloorDecorLayer.Standing;
                Assert.That(hall ? piece.Layer != FloorDecorLayer.Rim : !hallsOnly, Is.True, name + " on " + piece.Layer);
                // No page room wasted: a phone shows about 120 texels a unit; two small wheels of the choir are placed at 320.
                Assert.That(Mathf.Abs(piece.U1 - piece.U0) * set.Page.width / piece.Width, Is.LessThanOrEqualTo(330f), name);
            }
        }

        [Test]
        public void NothingStandsWhereAHeroWalks([ValueSource(nameof(Floors))] string key)
        {
            FloorDecorSet set = FloorDecorView.Load(key);
            OpenMap hall = HallOf(key);
            for (int i = 0; i < set.Pieces.Count; i++)
            {
                FloorDecorPiece piece = set.Pieces[i];
                if (piece.Layer != FloorDecorLayer.Standing && piece.Layer != FloorDecorLayer.Rim && piece.Layer != FloorDecorLayer.Over)
                    continue;
                bool walked = hall != null ? hall.Contains(piece.X, piece.Y, 0f) : FoundryMap.SurfaceContains(piece.X, piece.Y, 0f);
                Assert.That(walked, Is.False, key + " piece " + i + " (" + piece.Layer + ") at " + piece.X + ", " + piece.Y);
            }
        }

        [Test]
        public void TheDecorStaysInItsBudget([ValueSource(nameof(Floors))] string key)
        {
            FloorDecorSet set = FloorDecorView.Load(key);
            FloorDecorPlan plan = FloorDecorPlan.Build(set.Pieces, HallOf(key) == null);
            Assert.That(plan.VertexCount, Is.LessThanOrEqualTo(4000));
            Assert.That(plan.Turning.Count, Is.LessThanOrEqualTo(8));
            Assert.That(plan.Standing.Count, Is.LessThanOrEqualTo(40));
            Assert.That(plan.FlameOwners.Count, Is.LessThanOrEqualTo(600));
        }

        [Test]
        public void AnObjectTheDecorReplacesHasItsPictureOnItsFootprint()
        {
            foreach (string key in new[] { NewFloorStart.Choir, NewFloorStart.Observatory })
            {
                FloorDecorSet set = FloorDecorView.Load(key);
                foreach (HallProp prop in HallProps.For(key, NewFloorStart.Build(key)))
                    if (set.Replaces(prop.Name))
                        Assert.That(set.StandingAt(prop.X, prop.Y), Is.GreaterThanOrEqualTo(0), prop.Name + " at " + prop.X + ", " + prop.Y);
            }
        }
    }
}
