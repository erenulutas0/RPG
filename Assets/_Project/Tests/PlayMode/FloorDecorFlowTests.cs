using System.Collections;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Cryptforge.Tests
{
    // The floors' decor in the scene (FloorDecorView): the court wears its floor's own and changes it with the dress, an
    // enclosed floor brings its far plate and its own pillars, and a frame of it allocates nothing.
    public sealed class FloorDecorFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private static IEnumerator Load(string hall)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (hall != null)
                File.WriteAllText(DevelopmentStart.NewFloorPath, hall);
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Decor cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheCourtWearsEachFloorsDecorInTurn()
        {
            yield return Load(null);
            var arena = Object.FindFirstObjectByType<ArenaView>();
            Assert.That(arena.CourtDecor, NUnit.Framework.Is.Not.Null);
            foreach (var step in new[] { (FloorTheme.Foundry, "foundry"), (FloorTheme.Ice, "ice"), (FloorTheme.Gloam, "gloam"), (FloorTheme.Foundry, "foundry") })
            {
                if (arena.Theme != step.Item1)
                {
                    arena.PrepareFloorTheme(step.Item1);
                    for (int wait = 0; wait < 240 && !arena.IsFloorThemeReady(step.Item1); wait++)
                        yield return null;
                    arena.ApplyFloorTheme(step.Item1);
                }
                yield return null;
                FloorDecorView decor = arena.CourtDecor;
                Assert.That(decor.Set.name, NUnit.Framework.Is.EqualTo(step.Item2));
                Assert.That(decor.RendererCount, NUnit.Framework.Is.InRange(1, 5), step.Item2);
                Assert.That(decor.GetComponentsInChildren<MeshRenderer>().Length, NUnit.Framework.Is.EqualTo(decor.RendererCount), "nothing of the floor before is left");
                Assert.That(decor.Set.Page.width, NUnit.Framework.Is.GreaterThan(4), "its page is loaded");
                foreach (MeshRenderer renderer in decor.GetComponentsInChildren<MeshRenderer>())
                    Assert.That(new[] { FloorDecorView.CourtGroundOrder, FloorDecorView.RimOrder, FloorDecorView.OverOrder }, Does.Contain(renderer.sortingOrder));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator AnEnclosedFloorBringsItsFarPlateAndItsOwnObjects([Values("choir", "observatory")] string key)
        {
            yield return Load(key);
            var arena = Object.FindFirstObjectByType<ArenaView>();
            FloorDecorView decor = arena.OpenMapView.Decor;
            Assert.That(decor, NUnit.Framework.Is.Not.Null);
            Assert.That(decor.HasFarPlate, NUnit.Framework.Is.True);
            Assert.That(arena.OpenMapView.transform.Find("Stone under"), NUnit.Framework.Is.Null, "the plate lies where the ink was");
            Assert.That(arena.CourtDecor == null || !arena.CourtDecor.gameObject.activeSelf, NUnit.Framework.Is.True);
            HallPropsView props = arena.OpenMapView.Props;
            int replaced = 0;
            for (int i = 0; i < props.Count; i++)
                if (decor.Set.Replaces(props.PropOf(i).Name))
                {
                    replaced++;
                    Assert.That(props.PictureOf(i).sprite.texture, NUnit.Framework.Is.SameAs(decor.Set.Page), props.PropOf(i).Name);
                }
            foreach (SpriteRenderer standing in decor.GetComponentsInChildren<SpriteRenderer>())
                Assert.That(standing.sprite.texture, NUnit.Framework.Is.SameAs(decor.Set.Page));
            // Whoever stands behind a statue or a lamp is seen through it.
            if (decor.StoodCount > 0)
            {
                Vector2 at = decor.StoodAt(0);
                decor.Thin(at.x, at.y + .3f, 0f, 1f);
                Assert.That(decor.StoodAlpha(0), NUnit.Framework.Is.EqualTo(HallPropsView.ThinAlpha));
                decor.Thin(at.x, at.y - .3f, 0f, 1f);
                Assert.That(decor.StoodAlpha(0), NUnit.Framework.Is.EqualTo(1f));
            }
            Debug.Log("[Decor test] " + key + " replaces " + replaced + " objects; " + decor.RendererCount + " renderers, " + decor.VertexCount + " vertices");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator AFrameOfTheDecorAllocatesNothing()
        {
            yield return Load(null);
            FloorDecorView decor = Object.FindFirstObjectByType<ArenaView>().CourtDecor;
            for (int i = 0; i < 30; i++)
                yield return null;
            if (decor.FlameColours != null)
            {
                decor.Breathe(1f);
                Assert.That(() => decor.Breathe(1.5f), Is.Not.AllocatingGCMemory());
            }
            Assert.That(() => decor.Follow(), Is.Not.AllocatingGCMemory());
        }
    }
}
