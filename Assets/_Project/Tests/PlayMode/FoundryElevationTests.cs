using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    public sealed class FoundryElevationTests
    {
        private Scene _scene;
        [SetUp] public void Begin() => TestProfile.Begin();
        [UnityTearDown] public IEnumerator End()
        {
            Time.timeScale = 1;
            if (_scene.IsValid() && _scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("Elevation cleanup"));
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
            TestProfile.End();
        }
        // The first ramp entry's one-time work is done as the foundry loads (FoundryVisibilityView.Prewarm; docs/23
        // 2026-10-09, one 216.9 ms frame on the S23): before anything reaches the ramp the ground material and the grids
        // of the contact shadow and the ability ring exist, and the warm-up renderers wait at zero alpha for the first
        // render of a game camera (or have drawn in it and gone, where something renders). The hero's first ramp overlap
        // then makes nothing: its ring wears a grid made at load, in the material made at load.
        [UnityTest] public IEnumerator TheFirstRampEntrysMaterialAndGridsAreMadeAsTheFoundryLoads()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.RegionPreviewPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            _scene = SceneManager.GetActiveScene();
            yield return null;
            Time.timeScale = 0;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var visibility = arena.Region.GetComponent<FoundryVisibilityView>();
            var hero = Object.FindFirstObjectByType<HeroLookView>();
            var ring = hero.GetComponent<AbilityRingView>().Ring;
            Assert.That(FoundryVisibilityView.PrewarmFirstUse, Is.True, "The game pre-warms.");
            Assert.That(visibility.GroundProjections, Is.Zero, "Nothing has reached the ramp yet.");
            Material ground = visibility.GroundMaterial;
            Assert.That(ground != null, Is.True, "The ground material is made at load.");
            Assert.That(ground.shader.name, Is.EqualTo("Cryptforge/Foundry Ground"));
            Assert.That(visibility.HasGroundGrid(ArenaSpriteCache.ContactShadow), Is.True, "The contact shadow's grid is made at load.");
            Assert.That(visibility.HasGroundGrid(ring.sprite), Is.True, "The ability ring's grid is made at load.");
            int grids = visibility.GroundGridCount;
            Assert.That(grids, Is.EqualTo(2));

            var warm = new List<SpriteRenderer>();
            foreach (var renderer in arena.Region.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.name == FoundryVisibilityView.WarmUpName) warm.Add(renderer);
            if (visibility.WarmDraws == 0)
            {
                // Nothing has rendered (a batch Editor): both wait, invisible, one per shader.
                Assert.That(visibility.WarmPending, Is.EqualTo(2));
                Assert.That(warm.Count, Is.EqualTo(2));
                var shaders = new List<string>();
                foreach (var renderer in warm)
                {
                    Assert.That(renderer.enabled, Is.True, renderer.name);
                    Assert.That(renderer.color.a, Is.EqualTo(0f), "A warm-up draw changes no pixel.");
                    shaders.Add(renderer.sharedMaterial.shader.name);
                }
                Assert.That(shaders, Is.EquivalentTo(new[] { "Cryptforge/Foundry Ground", FoundryVisibilityView.XrayShaderName }));
                Assert.That(warm.Find(r => r.sharedMaterial == ground).sprite.vertices.Length, Is.GreaterThan(200),
                    "The ground material draws a surface grid, as on the ramp.");
            }
            else
            {
                Assert.That(visibility.WarmDraws, Is.EqualTo(1), "Drawn in one render.");
                Assert.That(visibility.WarmPending, Is.Zero);
                foreach (var renderer in warm) Assert.That(renderer.enabled, Is.False, "Gone after its render.");
            }

            // The hero's first ramp overlap makes no material and no grid.
            FoundryMap.ToFloor(FoundrySurface.RampStart + 1, FoundryMap.GateExitV, out float x, out float y);
            hero.transform.position = arena.Region.transform.position + new Vector3(x, y * .5f, 0);
            visibility.ApplyActorDepth();
            Assert.That(visibility.GroundProjections, Is.GreaterThan(0), "The ring and the shadow reach the ramp.");
            Assert.That(ring.sharedMaterial, Is.SameAs(ground));
            Assert.That(visibility.GroundGridCount, Is.EqualTo(grids), "No grid is made at the first ramp overlap.");
            Assert.That(ring.sprite.vertices.Length, Is.GreaterThan(200));
            visibility.RestoreActorDepth();
            LogAssert.NoUnexpectedReceived();
        }

        // Whether a floor sprite - a contact shadow, the hero's ability ring - reaches the ramp is read from its transform
        // and its sprite (FoundryGroundProjection.Reach, the body pass's Footprint), no longer from Renderer.bounds, which
        // cost about 10 us a read on the transforms the depth pass moves and puts back; and which children lie on the floor
        // is read from what GroundedSorting recorded as each attached, no longer asked of every child on every render. On
        // the shipped region's actors - the hero, its ring and the proof floor's crowd, every shadow at the size the
        // platform leaves it where it stands - walked over the foot of the ramp along three lines: the roles are the ones
        // the pass asked for (a ContactShadowView, or the hero's ring by name, and the child's SpriteRenderer), the box's far
        // corner is Renderer.bounds' within float rounding, and the depth pass projects exactly the sprites whose bounds
        // reach the ramp. A shadow turned, squashed and set off its root reads the bounds' corner too.
        [UnityTest, Timeout(180000)] public IEnumerator TheRampTestReadsTheBoundsBoxFromTheTransform()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.StartFloorPath));
            File.WriteAllText(DevelopmentStart.StartFloorPath, "floor_density_proof");
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            _scene = SceneManager.GetActiveScene();
            var encounters = Object.FindFirstObjectByType<EncounterController>();
            for (int frame = 0; frame < 600 && encounters.AllAliveCount == 0; frame++)
                yield return null;
            Assert.That(encounters.AllAliveCount, Is.GreaterThan(0), "The proof floor's wave stands on the floor.");
            // Every newcomer's Start has run: its contact shadow is in place.
            for (int frame = 0; frame < 5; frame++)
                yield return null;
            Time.timeScale = 0;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var visibility = arena.Region.GetComponent<FoundryVisibilityView>();
            Vector3 region = visibility.transform.position;
            Material ground = visibility.GroundMaterial;
            Assert.That(ground != null, Is.True, "The ground material is made at load.");
            visibility.RestoreActorDepth();

            // The roles, child by child, against what the pass asked every child for before.
            var actors = new List<Transform>();
            var floors = new List<SpriteRenderer>();
            var floorAt = new List<Transform>();
            var shadows = new List<ContactShadowView>();
            int rings = 0;
            foreach (Transform actor in GroundedSorting.Actors)
            {
                if (actor == null || !actor.gameObject.activeInHierarchy)
                    continue;
                actor.TryGetComponent(out EnemyLookView look);
                Transform ring = look == null ? actor.Find(AbilityRingView.RingName) : null;
                Transform body = look != null && look.Body != null ? look.Body.transform : null, bar = look != null ? look.Bar : null;
                bool carries = false;
                for (int c = 0; c < actor.childCount; c++)
                {
                    Transform child = actor.GetChild(c);
                    if (child == body || child == bar)
                        continue;
                    bool shadow = child.TryGetComponent(out ContactShadowView shadowView);
                    bool was = shadow || child == ring;
                    bool floor = GroundedSorting.IsFloor(child, out SpriteRenderer flat);
                    Assert.That(floor, Is.EqualTo(was), actor.name + "/" + child.name + " lies on the floor as it did.");
                    if (!was)
                        continue;
                    child.TryGetComponent(out SpriteRenderer own);
                    Assert.That(flat, Is.SameAs(own), actor.name + "/" + child.name + "'s renderer is its own.");
                    if (shadow)
                        shadows.Add(shadowView);
                    else
                        rings++;
                    if (!child.gameObject.activeInHierarchy)
                        continue;
                    floors.Add(flat);
                    floorAt.Add(child);
                    carries = true;
                }
                if (carries)
                    actors.Add(actor);
            }
            Assert.That(rings, Is.EqualTo(1), "The hero carries its ability ring.");
            Assert.That(shadows.Count, Is.GreaterThan(1), "The hero's shadow and the crowd's.");

            // Every actor walked over the foot of the ramp together, each shadow refitted where it stands.
            int reaching = 0, short_ = 0, onTheLine = 0, projected = 0;
            float worst = 0f;
            var expected = new bool[floors.Count];
            var onLine = new bool[floors.Count];
            foreach (float v in new[] { FoundryMap.GateExitV, 2.5f, 7.5f })
                for (float u = FoundrySurface.RampStart - 3.2f; u <= FoundrySurface.RampStart + .6f; u += .0937f)
                {
                    FoundryMap.ToFloor(u, v, out float x, out float y);
                    Vector3 at = region + new Vector3(x, y * .5f, 0);
                    foreach (Transform actor in actors)
                        actor.position = at;
                    foreach (ContactShadowView shadow in shadows)
                        shadow.Refresh();
                    for (int i = 0; i < floors.Count; i++)
                    {
                        SpriteRenderer floor = floors[i];
                        float bounds = BoundsReach(floor, region);
                        float reach = FoundryGroundProjection.Reach(floor, floorAt[i], region);
                        worst = Mathf.Max(worst, Mathf.Abs(reach - bounds));
                        Assert.That(reach, Is.EqualTo(bounds).Within(5e-4f),
                            floorAt[i].parent.name + "/" + floor.name + " at u " + u + ", v " + v + ": the bounds' far corner.");
                        expected[i] = floor.enabled && floor.sprite != null && bounds > FoundrySurface.RampStart;
                        // Float rounding may tip a sprite whose corner lies on the ramp's foot either way.
                        onLine[i] = Mathf.Abs(bounds - FoundrySurface.RampStart) < 5e-4f;
                        if (onLine[i]) onTheLine++;
                        else if (bounds > FoundrySurface.RampStart) reaching++;
                        else short_++;
                    }
                    visibility.ApplyActorDepth();
                    for (int i = 0; i < floors.Count; i++)
                    {
                        bool shown = floors[i].sharedMaterial == ground;
                        if (shown) projected++;
                        if (onLine[i])
                            continue;
                        Assert.That(shown, Is.EqualTo(expected[i]), floorAt[i].parent.name + "/" + floors[i].name + " at u " + u +
                            ", v " + v + ": projected exactly when its bounds reach the ramp.");
                    }
                    visibility.RestoreActorDepth();
                }
            TestContext.Out.WriteLine("Floor sprites " + floors.Count + " (" + shadows.Count + " shadows, " + rings +
                                      " ring); reaching the ramp " + reaching + ", short of it " + short_ +
                                      ", within 5e-4 of its foot " + onTheLine + "; projected " + projected +
                                      "; the largest difference from Renderer.bounds " + worst.ToString("G3"));
            Assert.That(reaching, Is.GreaterThan(0), "The walk reaches the ramp.");
            Assert.That(short_, Is.GreaterThan(0), "The walk starts short of it.");

            // A shadow turned, squashed and set off its root: the bounds' far corner still.
            Transform turned = shadows[0].transform;
            SpriteRenderer turnedRenderer = shadows[0].Renderer;
            Vector3 restPosition = turned.localPosition, restScale = turned.localScale;
            Quaternion restRotation = turned.localRotation;
            turned.localPosition = new Vector3(.2f, -.15f, 0f);
            turned.localRotation = Quaternion.Euler(0f, 0f, 33f);
            turned.localScale = new Vector3(1.3f, .6f, 1f);
            foreach (float u in new[] { FoundrySurface.RampStart - 1.37f, FoundrySurface.RampStart - .21f, FoundrySurface.RampStart + .43f })
            {
                FoundryMap.ToFloor(u, FoundryMap.GateExitV, out float x, out float y);
                turned.parent.position = region + new Vector3(x, y * .5f, 0);
                Assert.That(FoundryGroundProjection.Reach(turnedRenderer, turned, region),
                    Is.EqualTo(BoundsReach(turnedRenderer, region)).Within(5e-4f), "A turned, squashed shadow at u " + u + ".");
            }
            turned.localPosition = restPosition;
            turned.localRotation = restRotation;
            turned.localScale = restScale;
            LogAssert.NoUnexpectedReceived();
        }

        // What the ramp test read before: Renderer.bounds' far corner on the ramp's axis, region-local.
        private static float BoundsReach(SpriteRenderer renderer, Vector3 region)
        {
            Vector3 high = renderer.bounds.max - region;
            return (high.x + high.y * 2) * FoundryMap.Axis;
        }

        [UnityTest] public IEnumerator ElevatedActorsEffectsAndCameraShareContactsWithoutMovingGameplayRoots()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.RegionPreviewPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            _scene = SceneManager.GetActiveScene();
            yield return null;
            Time.timeScale = 0;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var visibility = arena.Region.GetComponent<FoundryVisibilityView>();
            var hero = Object.FindFirstObjectByType<HeroLookView>();
            var follow = Object.FindFirstObjectByType<ArenaCameraFollow>();
            var effects = Object.FindFirstObjectByType<CombatEffectsView>();
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            var enemy = setup.Encounters.WaveEnemyAt(0);
            var enemyLook = enemy.GetComponent<EnemyLookView>();
            var chest = Object.FindFirstObjectByType<ChestSpawner>().Body;
            var ring = hero.GetComponent<AbilityRingView>().Ring;
            Sprite sourceRing = ring.sprite;
            Material sourceMaterial = ring.sharedMaterial;
            Sprite grid = null;
            Material groundMaterial = null;
            visibility.RestoreActorDepth();
            int raisedFloorVertices = 0;
            foreach (var renderer in arena.Region.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.sharedMaterial != arena.PlatformMaterials.FoundryPaving) continue;
                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var points = mesh.vertices; var uv = mesh.uv;
                for (int i = 0; i < points.Length; i++)
                {
                    // Paving UVs retain the original floor coordinate, independent of height.
                    float u = (uv[i].x - 1) * FoundryRegionView.PavingGrainSpan / (2 * FoundryMap.Axis);
                    float v = (uv[i].y - 1) * FoundryRegionView.PavingGrainSpan / (2 * FoundryMap.Axis);
                    if (u < FoundrySurface.RampStart + .01f) continue;
                    Assert.That(Vector3.Distance(points[i], FoundrySurface.Project(u, v)), Is.LessThan(.002f), $"Paving vertex {i}: UV={uv[i]}, design={u},{v}, point={points[i]}, target={FoundrySurface.Project(u,v)}");
                    raisedFloorVertices++;
                }
                // Correct corners alone cannot prove a flush triangle: a decoration
                // straddling the ramp crest can float or cut through between them.
                // Test actual paving triangle interiors against the surface and its UVs.
                var triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                    Vector2 centreUv = (uv[a] + uv[b] + uv[c]) / 3;
                    float u = (centreUv.x - 1) * FoundryRegionView.PavingGrainSpan / (2 * FoundryMap.Axis);
                    float v = (centreUv.y - 1) * FoundryRegionView.PavingGrainSpan / (2 * FoundryMap.Axis);
                    if (u < FoundrySurface.RampStart - 1 || u > FoundrySurface.RampEnd + 1) continue;
                    Vector3 centre = (points[a] + points[b] + points[c]) / 3;
                    Assert.That(Vector3.Distance(centre, FoundrySurface.Project(u, v)), Is.LessThan(.002f),
                        $"Paving triangle {t / 3} must stay flush through the ramp seams.");
                }
            }
            Assert.That(raisedFloorVertices, Is.GreaterThan(20), "Actual paving uses the shared raised surface.");

            foreach (float u in new[] { FoundrySurface.RampStart-1.5f, FoundrySurface.RampStart-1, FoundrySurface.RampStart, FoundrySurface.RampStart+1, FoundrySurface.RampEnd, FoundrySurface.RampStart, FoundrySurface.RampStart-1.5f })
            {
                FoundryMap.ToFloor(u, 5, out float x, out float y);
                Vector3 flat = arena.transform.position + new Vector3(x, y * .5f, 0);
                hero.transform.position = enemy.transform.position = chest.transform.position = flat;
                float lift = FoundrySurface.Lift(flat, arena.transform.position);
                var rest = new Dictionary<Transform, Vector3>();
                foreach (Transform child in hero.transform) rest.Add(child, child.localPosition);
                rest.Add(chest.transform, chest.transform.localPosition);
                Vector3 bodyRest = enemyLook.Body.transform.position, barRest = enemyLook.Bar.position;
                Assert.That(follow.Goal().y, Is.EqualTo(flat.y + lift - follow.OffsetY).Within(.0001f));
                visibility.ApplyActorDepth();
                Assert.That(hero.transform.position, Is.EqualTo(flat));
                Assert.That(enemy.transform.position, Is.EqualTo(flat));
                Assert.That(enemyLook.Body.transform.position.y, Is.EqualTo(bodyRest.y + lift).Within(.0001f));
                Assert.That(enemyLook.Bar.position.y, Is.EqualTo(barRest.y + lift).Within(.0001f));
                Assert.That(enemyLook.Bar.position.z, Is.EqualTo(barRest.z));
                Assert.That(chest.transform.position.y, Is.EqualTo(flat.y + lift).Within(.0001f));
                Assert.That(ring.transform.position.y, Is.EqualTo(flat.y), "Ground shader supplies pointwise height.");
                Assert.That(ring.sprite.vertices.Length, Is.GreaterThan(200));
                Assert.That(ring.sharedMaterial.shader.name, Is.EqualTo("Cryptforge/Foundry Ground"));
                if (grid != null) Assert.That(ring.sprite, Is.SameAs(grid), "No grid allocation per move.");
                grid = ring.sprite; groundMaterial = ring.sharedMaterial;
                visibility.RestoreActorDepth();
                foreach (var item in rest) Assert.That(item.Key.localPosition, Is.EqualTo(item.Value));
                Assert.That(ring.sprite, Is.SameAs(sourceRing));
                Assert.That(ring.sharedMaterial, Is.SameAs(sourceMaterial));
            }

            FoundryMap.ToFloor(FoundryMap.GateLandingCentre, 5, out float ex, out float ey);
            enemy.transform.position = new Vector3(ex, ey * .5f, 0);
            float enemyLift = FoundrySurface.Lift(enemy.transform.position, arena.transform.position);
            enemy.ApplyDamage(new DamageContext(1));
            var effectRest = new Dictionary<Transform, Vector3>();
            for (int i = 0; i < effects.EffectSlotCount; i++)
            {
                var effect = effects.SurfaceEffect(i, out var contact, out bool above, out _);
                if (effect != null && above && contact == enemy.transform.position) effectRest.Add(effect, effect.position);
            }
            var numberRest = new Dictionary<Transform, Vector3>();
            for (int i = 0; i < effects.NumberSlotCount; i++)
            {
                var number = effects.SurfaceNumber(i, out var contact);
                if (number != null && contact == enemy.transform.position) numberRest.Add(number, number.position);
            }
            Assert.That(effectRest.Count, Is.GreaterThan(0));
            Assert.That(numberRest.Count, Is.GreaterThan(0));
            visibility.ApplyActorDepth();
            foreach (var item in effectRest) Assert.That(item.Key.position.y, Is.EqualTo(item.Value.y + enemyLift).Within(.0001f));
            foreach (var item in numberRest)
            {
                Assert.That(item.Key.position.y, Is.EqualTo(item.Value.y + enemyLift).Within(.0001f));
                Assert.That(item.Key.position.z, Is.EqualTo(item.Value.z));
            }
            visibility.enabled = false;
            foreach (var item in effectRest) Assert.That(item.Key.position, Is.EqualTo(item.Value));
            foreach (var item in numberRest) Assert.That(item.Key.position, Is.EqualTo(item.Value));
            Assert.That(ring.sprite, Is.SameAs(sourceRing));
            Object.Destroy(visibility);
            yield return null;
            Assert.That(grid == null, Is.True, "Scene owns generated meshes/sprites.");
            Assert.That(groundMaterial == null, Is.True);
            Assert.That(sourceRing != null, Is.True, "Borrowed art survives.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
