using Cryptforge.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // docs/66 M1: the greybox's shapes for a floor rule's view (BellView, AshTideView), in the open map's projection - a
    // floor point (x, y) on ground of height h draws at (x, y / 2 + h) under the arena (OpenMapGreybox.DrawnY), as the
    // greybox's own meshes - on the scene's Sprites/Default, each renderer its own material so its tint can breathe (one
    // colour set a frame, nothing allocated). Flat colours, not art.
    internal static class FloorRuleShapes
    {
        // A floor point's drawn place under the arena.
        internal static Vector3 Drawn(float x, float y, float h) => new Vector3(x, OpenMapGreybox.DrawnY(y, h), 0f);

        // A renderer of the mesh under the parent, its own material from the scene's sprites material, at the order.
        internal static MeshRenderer Renderer(Transform parent, string name, Mesh mesh, Material sprites, int order,
            out Material material)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = holder.AddComponent<MeshRenderer>();
            material = new Material(sprites) { name = name + " (scene)" };
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        // A mesh from its arrays, its bounds as given (a mesh whose vertices move each frame keeps the bounds it can reach,
        // so nothing is recalculated a frame).
        internal static Mesh Mesh(string name, Vector3[] vertices, Color32[] colours, int[] triangles, Bounds bounds)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }

        // A ring of the radius and width round the local origin (an ellipse on the screen, half as tall as wide), white:
        // the renderer's material tints it.
        internal static Mesh Ring(string name, float radius, float width, int segments)
        {
            var vertices = new Vector3[(segments + 1) * 2];
            var colours = new Color32[vertices.Length];
            var triangles = new int[segments * 6];
            float inner = radius - width * .5f, outer = radius + width * .5f;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                vertices[i * 2] = Drawn(cos * inner, sin * inner, 0f);
                vertices[i * 2 + 1] = Drawn(cos * outer, sin * outer, 0f);
                colours[i * 2] = colours[i * 2 + 1] = new Color32(255, 255, 255, 255);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2, t = i * 6;
                triangles[t] = a;
                triangles[t + 1] = a + 2;
                triangles[t + 2] = a + 1;
                triangles[t + 3] = a + 1;
                triangles[t + 4] = a + 2;
                triangles[t + 5] = a + 3;
            }
            return Mesh(name, vertices, colours, triangles, new Bounds(Vector3.zero, new Vector3(outer * 2f, outer, 1f)));
        }

        // A filled disc of the radius round the local origin, its centre fading to its rim's colour, white tinted by the
        // material.
        internal static Mesh Disc(string name, float radius, int segments, byte centreAlpha, byte rimAlpha)
        {
            var vertices = new Vector3[segments + 1];
            var colours = new Color32[vertices.Length];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            colours[0] = new Color32(255, 255, 255, centreAlpha);
            for (int i = 0; i < segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                vertices[i + 1] = Drawn(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                colours[i + 1] = new Color32(255, 255, 255, rimAlpha);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % segments;
                triangles[i * 3 + 2] = 1 + i;
            }
            return Mesh(name, vertices, colours, triangles, new Bounds(Vector3.zero, new Vector3(radius * 2f, radius, 1f)));
        }
    }
}
