using System.Collections.Generic;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Shared grid sprites let floor rings, shadows and pulses bend over both ramp seams.
    // Sources/textures are borrowed; copies and the single material belong to the scene.
    // Its one-time work - the shader loaded and the material made, a sprite's grid made - is done as the foundry loads for
    // the sprites every actor carries onto the ramp (Prewarm, from FoundryVisibilityView), and otherwise the first time a
    // floor sprite reaches the ramp; each step has its own profiler scope (PerformanceMarkers.Ground*), as has every
    // projection.
    internal sealed class FoundryGroundProjection
    {
        private const int Divisions = 16;
        private readonly Dictionary<Sprite, Sprite> _grids = new Dictionary<Sprite, Sprite>();
        private readonly List<SpriteRenderer> _shown = new List<SpriteRenderer>();
        private readonly List<Sprite> _sources = new List<Sprite>();
        private readonly List<Material> _materials = new List<Material>();
        private Material _material;

        // The scene's material, null until made; how many grids are made; whether a source has one; and how many floor
        // sprites have been projected so far, every render's counted (for the tests and the ramp-entry measurement).
        internal Material Material => _material;
        internal int GridCount => _grids.Count;
        internal bool HasGrid(Sprite source) => source != null && _grids.ContainsKey(source);
        internal int Projections { get; private set; }

        // The material and these sources' grids made now, so that no ramp overlap makes them. False when the shader is
        // missing: nothing is made, and every floor sprite stays flat as it always did.
        internal bool Prewarm(Sprite first, Sprite second)
        {
            if (!EnsureMaterial()) return false;
            if (first != null) Grid(first);
            if (second != null) Grid(second);
            return true;
        }

        // at: the renderer's own transform, which the caller has in hand.
        internal void Apply(SpriteRenderer renderer, Transform at, Vector3 region)
        {
            if (renderer == null || !renderer.enabled || renderer.sprite == null) return;
            // Most combat is on the unchanged court. Avoid grid/material work there;
            // the sprite's whole box includes any ring that straddles the foot of the ramp.
            if (Reach(renderer, at, region) <= FoundrySurface.RampStart) return;
            using (PerformanceMarkers.GroundApply.Auto())
            {
                if (!EnsureMaterial()) return;
                _material.SetVector("_Region", region);
                Sprite source = renderer.sprite;
                Sprite grid = Grid(source);
                _shown.Add(renderer); _sources.Add(source); _materials.Add(renderer.sharedMaterial);
                renderer.sprite = grid; renderer.sharedMaterial = _material;
                Bounds bounds = grid.bounds;
                bounds.Encapsulate(bounds.max + Vector3.up * (FoundrySurface.Rise / Mathf.Max(.001f, Mathf.Abs(renderer.transform.lossyScale.y))));
                renderer.localBounds = bounds;
                Projections++;
            }
        }

        // How far up the ramp's axis (design u) the sprite's box reaches, region-local: the far corner (x + 2y) of the box
        // round its quad, which is Renderer.bounds' box - the sprite's bounds, flipped as the renderer flips them, through
        // the transform (FoundryVisibilityView.Footprint, the body pass's own reading). Renderer.bounds itself, on the
        // shadows and the ring whose transforms the depth pass moves and puts back, cost about 10 us a read
        // (FoundryVisibilityView.Footprint's note); a renderer whose quad its sprite does not size (Sliced, Tiled) is still
        // asked for it. The same box within float rounding (FoundryElevationTests reads both on the shipped actors).
        internal static float Reach(SpriteRenderer renderer, Transform at, Vector3 region)
        {
            Vector2 high;
            if (!FoundryVisibilityView.Footprint(renderer, at, region, out _, out high, out _))
            {
                Vector3 max = renderer.bounds.max - region;
                high = new Vector2(max.x, max.y);
            }
            return (high.x + high.y * 2) * Cryptforge.Art.FoundryMap.Axis;
        }

        // The scene's material of the ground shader, made the first time it is wanted. False when the shader is missing:
        // every floor sprite then stays flat, as it always did.
        private bool EnsureMaterial()
        {
            if (_material != null) return true;
            using (PerformanceMarkers.GroundMaterial.Auto())
            {
                var shader = Resources.Load<Shader>("FoundryGround");
                if (shader == null) return false;
                _material = new Material(shader) { name = "Foundry surface ground sprites (scene)" };
                _material.SetVector("_Surface", new Vector4(FoundrySurface.RampStart,
                    1 / (FoundrySurface.RampEnd - FoundrySurface.RampStart), FoundrySurface.Rise, Cryptforge.Art.FoundryMap.Axis));
            }
            return true;
        }

        // The source's surface grid, made the first time it is wanted: the source's texture and rect over 16x16 cells.
        internal Sprite Grid(Sprite source)
        {
            if (_grids.TryGetValue(source, out var grid)) return grid;
            using (PerformanceMarkers.GroundGrid.Auto())
            {
                grid = Sprite.Create(source.texture, source.rect, source.pivot / source.rect.size,
                    source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                grid.name = source.name + " (surface grid)";
                var points = new Vector2[(Divisions + 1) * (Divisions + 1)];
                var triangles = new ushort[Divisions * Divisions * 6];
                // OverrideGeometry accepts pixel coordinates in Sprite.rect space; Unity
                // applies the pivot and pixels-per-unit itself (unlike Sprite.vertices).
                Vector2 low = Vector2.zero, size = source.rect.size;
                int t = 0;
                for (int y = 0; y <= Divisions; y++)
                    for (int x = 0; x <= Divisions; x++)
                    {
                        int i = y * (Divisions + 1) + x;
                        points[i] = low + Vector2.Scale(size, new Vector2(x / (float)Divisions, y / (float)Divisions));
                        if (x == Divisions || y == Divisions) continue;
                        triangles[t++] = (ushort)i; triangles[t++] = (ushort)(i + 1); triangles[t++] = (ushort)(i + Divisions + 2);
                        triangles[t++] = (ushort)i; triangles[t++] = (ushort)(i + Divisions + 2); triangles[t++] = (ushort)(i + Divisions + 1);
                    }
                grid.OverrideGeometry(points, triangles);
                _grids.Add(source, grid);
            }
            return grid;
        }

        internal void Restore()
        {
            for (int i = _shown.Count - 1; i >= 0; i--)
                if (_shown[i] != null)
                {
                    _shown[i].sprite = _sources[i]; _shown[i].sharedMaterial = _materials[i];
                    _shown[i].ResetLocalBounds();
                }
            _shown.Clear(); _sources.Clear(); _materials.Clear();
        }
        internal void Dispose()
        {
            Restore();
            foreach (var sprite in _grids.Values) Object.Destroy(sprite);
            _grids.Clear();
            if (_material != null) Object.Destroy(_material);
        }
    }
}
