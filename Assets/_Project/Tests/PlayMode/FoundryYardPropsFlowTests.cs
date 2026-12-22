using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // The yard's objects in the scene (FoundryRegionYardProps.cs, docs/87 section 7): floors 2 and 3 stand their own in the
    // places of the foundry's, they come and go with the dress, and floor 1 is afterwards what it was.
    public sealed class FoundryYardPropsFlowTests
    {
        private static readonly string[] Layers = { "Yard props, low", "Yard props, high", "Yard props, under the deck" };

        private static IEnumerator Load()
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Yard cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private static List<MeshRenderer> Shown(FoundryRegionView region)
        {
            var shown = new List<MeshRenderer>();
            foreach (MeshRenderer renderer in region.GetComponentsInChildren<MeshRenderer>())
                if (System.Array.IndexOf(Layers, renderer.name) >= 0)
                    shown.Add(renderer);
            return shown;
        }

        private static IEnumerator Change(ArenaView arena, FloorTheme theme)
        {
            arena.PrepareFloorTheme(theme);
            for (int wait = 0; wait < 600 && !arena.IsFloorThemeReady(theme); wait++)
                yield return null;
            arena.ApplyFloorTheme(theme);
            yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EachFloorStandsItsOwnObjectsInTheYardAndTheFoundryGetsItsOwnBack()
        {
            yield return Load();
            var arena = Object.FindFirstObjectByType<ArenaView>();
            FoundryRegionView region = arena.Region;
            Assert.That(Shown(region), Is.Empty, "Floor 1 keeps the foundry's.");
            var meshes = new List<Mesh>();
            var colours = new List<Color[]>();
            foreach (MeshFilter filter in region.GetComponentsInChildren<MeshFilter>())
            {
                meshes.Add(filter.sharedMesh);
                colours.Add(filter.sharedMesh.colors);
            }
            foreach (var step in new[] { (FloorTheme.Ice, 3), (FloorTheme.Gloam, 2), (FloorTheme.Foundry, 0), (FloorTheme.Ice, 3), (FloorTheme.Foundry, 0) })
            {
                yield return Change(arena, step.Item1);
                List<MeshRenderer> shown = Shown(region);
                Assert.That(shown.Count, Is.EqualTo(step.Item2), step.Item1.ToString());
                int vertices = 0;
                foreach (MeshRenderer renderer in shown)
                {
                    vertices += renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                    var block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    Texture atlas = block.GetTexture("_MainTex");
                    Assert.That(atlas, Is.SameAs(Resources.Load<Texture2D>(step.Item1 + "/YardProps")), renderer.name);
                    Assert.That(atlas.width, Is.EqualTo(2048));
                    Assert.That(atlas.height, Is.EqualTo(1024));
                }
                Assert.That(vertices, Is.LessThanOrEqualTo(3000), step.Item1.ToString());
                if (step.Item1 != FloorTheme.Foundry)
                    continue;
                // Floor 1 again: its meshes with its colours, nothing laid over them.
                int at = 0;
                foreach (MeshFilter filter in region.GetComponentsInChildren<MeshFilter>())
                {
                    Assert.That(filter.sharedMesh, Is.SameAs(meshes[at]));
                    if (filter.GetComponent<FoundryFlameMotion>() == null && filter.GetComponent<FoundryBannerMotion>() == null &&
                        filter.GetComponent<FoundryGateDoorMotion>() == null)
                        Assert.That(filter.sharedMesh.colors, Is.EqualTo(colours[at]), filter.name);
                    Assert.That(filter.GetComponent<MeshRenderer>().additionalVertexStreams, Is.Null, filter.name);
                    at++;
                }
                Assert.That(at, Is.EqualTo(meshes.Count));
            }
            LogAssert.NoUnexpectedReceived();
        }
    }
}
