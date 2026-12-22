using System.Collections.Generic;
using Cryptforge.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // docs/65 step B4a: the open map's greybox, built in code under the arena (ArenaView.ShowOpenMap) as the run starts and
    // never touched again but for the lava's glow. Its geometry is OpenMapGreybox's plan, chunk by chunk - each chunk's
    // lava, terrain and markers their own renderers with tight bounds, so the camera culls what it does not see (docs/65
    // 2.3) - on the scene's Sprites/Default material: the terrain under a faint unit grid (one tile a cell, its plain centre
    // for the faces, edges, blocks and marks), the lava under a tiling ember texture whose tint pulses (one colour set a
    // frame, nothing allocated). Each marker's label is a TextMesh beside it. Flat colours, not art: the owner judges the
    // shapes and the walk on the phone, the art is P1's.
    // An enclosed floor with its painted stone (PlatformMaterialSet.HallFor) is drawn by HallSurface instead: a few meshes over
    // the whole map, each with its own material, and its objects by HallPropsView (without them, plain blocks and the
    // greybox's marks for the Forge and the gate).
    public sealed class OpenMapView : MonoBehaviour
    {
        // Sorting orders: the lava under all terrain, the terrain (the court's paving rank and below it), the marks and their
        // labels over the terrain, every one under the ground effects (ArenaView.GroundEffectSortingOrder, -13) and the actors.
        internal const int LavaOrder = -19;
        internal const int TerrainOrder = -18;
        internal const int MarkerOrder = -17;
        internal const int LabelOrder = -16;
        // The painted walls and blocks stand over what a floor's rule paints on the ground (BellView's strips and ring, -15 and
        // -14, AshTideView's ash and line): on the last of those orders, after them by the render queue.
        internal const int StoneWallOrder = -14;
        // The lava's glow: its tint between these, one breath every GlowSeconds, on unscaled time.
        internal const float GlowLow = .84f;
        internal const float GlowHigh = 1.12f;
        internal const float GlowSeconds = 2.6f;
        private const int TileTexels = 32;
        private const int LavaTexels = 32;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
        private readonly List<TextMesh> _labels = new List<TextMesh>();
        private readonly List<Material> _stone = new List<Material>();
        private OpenMapGreybox _plan;
        private Material _terrain;
        private Material _lava;
        private Texture2D _tile;
        private Texture2D _lavaTexture;

        // For tests and captures: the plan drawn, its renderers, the vertices they hold, the labels, the lava's tint now.
        public OpenMapGreybox Plan => _plan;
        public bool IsPainted => _stone.Count > 0;
        // The floor's painted objects; null where it has none.
        public HallPropsView Props { get; private set; }
        // The enclosed floor's decor (FloorDecorSet); null where it has none.
        public FloorDecorView Decor { get; private set; }
        public int RendererCount => _renderers.Count;
        public int VertexCount { get; private set; }
        public int LabelCount => _labels.Count;
        public float ShownGlow { get; private set; }
        internal IReadOnlyList<MeshRenderer> Renderers => _renderers;
        internal string LabelText(int index) => _labels[index].text;
        internal Vector3 LabelPosition(int index) => _labels[index].transform.position;

        // The rhombus the open map's ArenaGeometry carries: its framing only (ContactShadowArt.Fit reads it, never a rule),
        // round the whole map with room to spare, so nothing on the map is ever near its rim; and the floor's sites on it
        // (docs/66 M0, IFloorSites), carried with the map.
        public static ArenaGeometry Framing(OpenMap map, IFloorSites sites = null)
        {
            float middle = map.OriginY + map.Rows * .5f;
            float halfDepth = map.Rows * 1.5f;
            return new ArenaGeometry(middle - halfDepth, middle + halfDepth, map.Columns * 2.5f, map, sites);
        }

        internal void Build(OpenMap map, Material sprites, PlatformMaterialSet.HallStone stone = default,
            string hall = null, Camera camera = null)
        {
            IReadOnlyList<HallProp> props = HallProps.For(hall, map);
            FloorDecorSet decor = stone.IsComplete ? FloorDecorView.Load(hall) : null;
            bool objects = stone.IsComplete && HallPropsView.Covers(stone.Props, props);
            _plan = OpenMapGreybox.Build(map, stone.IsComplete, !objects);
            Material source = sprites != null ? sprites : new Material(Shader.Find("Sprites/Default"));
            _tile = PavingTile();
            _lavaTexture = LavaTexture();
            _terrain = new Material(source) { name = "Open map greybox (scene)", mainTexture = _tile };
            _lava = new Material(source) { name = "Open map lava (scene)", mainTexture = _lavaTexture };
            if (stone.IsComplete)
            {
                HallSurface surface = HallSurface.Build(map, objects ? HallProps.CoveredLevels(map, props) : null);
                if (objects && stone.Props.Inlay != null)
                    surface.LayInlay(HallProps.InlayOf(hall, map));
                BuildStone(surface, source, stone, decor != null && decor.Far != null);
            }
            if (objects)
            {
                Props = new GameObject("Hall props").AddComponent<HallPropsView>();
                Props.transform.SetParent(transform, false);
                Props.Build(props, stone.Props, sprites != null ? sprites : SharedSpriteMaterial.For(null), decor);
            }
            if (decor != null)
            {
                Decor = new GameObject("Hall decor").AddComponent<FloorDecorView>();
                Decor.transform.SetParent(transform, false);
                Decor.HallObjects = objects ? props : null;
                Decor.Hall = map;
                Decor.Show(decor, false, sprites != null ? sprites : SharedSpriteMaterial.For(null), camera);
            }
            if (sprites == null)
                Destroy(source);
            foreach (OpenMapGreyboxChunk chunk in _plan.Chunks)
            {
                string name = "Chunk " + chunk.Column + "," + chunk.Row;
                AddRenderer(name + " lava", chunk.Lava, _lava, LavaOrder);
                AddRenderer(name + " terrain", chunk.Terrain, _terrain, TerrainOrder);
                AddRenderer(name + " markers", chunk.Markers, _terrain, MarkerOrder);
            }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (OpenMapGreyboxLabel label in _plan.Labels)
                Label(label, font);
            Tick(0f);
        }

        // The meshes on the ground's order and the walls', their place in the drawing kept by the render queue.
        private void BuildStone(HallSurface surface, Material source, PlatformMaterialSet.HallStone stone, bool farPlate)
        {
            // Past the walls is ink, or the decor's far plate.
            if (!farPlate)
                AddStone("Stone under", surface.Under, source, null, TerrainOrder);
            AddStone("Stone floor", surface.Floor, source, stone.Floor, TerrainOrder);
            if (!surface.Inlay.IsEmpty)
                AddStone("Stone inlay", surface.Inlay, source, stone.Props.Inlay, TerrainOrder);
            AddStone("Stone shade", surface.Ink, source, null, TerrainOrder);
            AddStone("Stone steps", surface.Step, source, stone.Wall, TerrainOrder);
            AddStone("Stone lips", surface.Lip, source, stone.Trim, TerrainOrder);
            AddStone("Stone walls", surface.Wall, source, stone.Wall, StoneWallOrder);
            AddStone("Stone caps", surface.Trim, source, stone.Trim, StoneWallOrder);
        }

        private void AddStone(string name, OpenMapGreyboxMesh plan, Material source, Texture2D texture, int order)
        {
            var material = new Material(source)
            {
                name = name + " (scene)", mainTexture = texture != null ? texture : Texture2D.whiteTexture,
                renderQueue = (int)RenderQueue.Transparent + 1 + _stone.Count
            };
            _stone.Add(material);
            AddRenderer(name, plan, material, order);
        }

        private void LateUpdate() => Tick(Time.unscaledTime);

        // The lava's breath at a moment, unscaled seconds: one colour set on its material, nothing allocated.
        internal void Tick(float seconds)
        {
            if (_lava == null)
                return;
            float wave = .5f + .5f * Mathf.Sin(seconds * (2f * Mathf.PI / GlowSeconds));
            ShownGlow = Mathf.Lerp(GlowLow, GlowHigh, wave);
            float warm = Mathf.Lerp(.9f, 1f, wave);
            _lava.SetColor(ColorId, new Color(ShownGlow, ShownGlow * warm, ShownGlow * warm * .92f, 1f));
        }

        private void AddRenderer(string name, OpenMapGreyboxMesh plan, Material material, int order)
        {
            if (plan.IsEmpty)
                return;
            int count = plan.VertexCount;
            var vertices = new List<Vector3>(count);
            var colours = new List<Color32>(count);
            var uvs = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                vertices.Add(new Vector3(plan.X[i], plan.Y[i], 0f));
                Rgba c = plan.Colours[i];
                colours.Add(new Color32(c.R, c.G, c.B, c.A));
                uvs.Add(new Vector2(plan.U[i], plan.V[i]));
            }
            var mesh = new Mesh { name = "Open map " + name };
            if (count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(plan.Triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            VertexCount += count;
            var holder = new GameObject(name);
            holder.transform.SetParent(transform, false);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderers.Add(renderer);
        }

        private void Label(OpenMapGreyboxLabel label, Font font)
        {
            var holder = new GameObject("Label " + label.Text);
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(label.X, label.Y, 0f);
            TextMesh text = holder.AddComponent<TextMesh>();
            text.font = font;
            text.text = label.Text;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.fontStyle = FontStyle.Bold;
            bool stair = label.Kind == OpenMapSiteKind.Stair;
            // docs/66 M1: a floor's sites (the halls' districts, the Forge, the gate) read across the phone's screen.
            bool site = label.Kind == OpenMapSiteKind.HallDistrict || label.Kind == OpenMapSiteKind.Forge ||
                        label.Kind == OpenMapSiteKind.Gate;
            text.characterSize = stair ? .16f : site ? .12f : label.Kind == OpenMapSiteKind.Crate ? .06f : .08f;
            text.color = LabelColour(label.Kind);
            MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = LabelOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _labels.Add(text);
        }

        private static Color LabelColour(OpenMapSiteKind kind)
        {
            switch (kind)
            {
                case OpenMapSiteKind.Stair: return new Color(1f, .9f, .6f, 1f);
                case OpenMapSiteKind.Entry: return new Color(.6f, 1f, .9f, 1f);
                case OpenMapSiteKind.Anvil: return new Color(1f, .78f, .45f, 1f);
                case OpenMapSiteKind.Mouth: return new Color(.85f, .7f, 1f, 1f);
                case OpenMapSiteKind.Landmark: return new Color(.75f, .75f, .8f, .8f);
                case OpenMapSiteKind.HallDistrict: return new Color(1f, .72f, .6f, 1f);
                case OpenMapSiteKind.Forge: return new Color(1f, .72f, .4f, 1f);
                case OpenMapSiteKind.Gate: return new Color(.86f, .9f, 1f, 1f);
                case OpenMapSiteKind.Altar: return new Color(.84f, .7f, 1f, 1f);
                default: return new Color(.95f, .93f, .88f, 1f);
            }
        }

        // One cell's tile: plain white inside, a faint grout line along its south and west edges and a softer lip along the
        // others, so the unit grid reads (one cell, one unit) without a line between every two flat greys.
        private static Texture2D PavingTile()
        {
            var texture = new Texture2D(TileTexels, TileTexels, TextureFormat.RGBA32, false)
            {
                name = "Open map paving tile (scene)",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[TileTexels * TileTexels];
            for (int y = 0; y < TileTexels; y++)
                for (int x = 0; x < TileTexels; x++)
                {
                    float value = 1f;
                    if (x == 0 || y == 0)
                        value = .8f;
                    else if (x == TileTexels - 1 || y == TileTexels - 1)
                        value = .92f;
                    else if (x == 1 || y == 1)
                        value = .95f;
                    byte v = (byte)Mathf.RoundToInt(value * 255f);
                    pixels[y * TileTexels + x] = new Color32(v, v, v, 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // The lava's surface: bands of molten light over a darker crust, tiling (whole waves across the tile), white where it
        // is hottest so the vertex colour and the pulsing tint colour it.
        private static Texture2D LavaTexture()
        {
            var texture = new Texture2D(LavaTexels, LavaTexels, TextureFormat.RGBA32, false)
            {
                name = "Open map lava (scene)",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[LavaTexels * LavaTexels];
            float tau = 2f * Mathf.PI / LavaTexels;
            for (int y = 0; y < LavaTexels; y++)
                for (int x = 0; x < LavaTexels; x++)
                {
                    float flow = .5f + .25f * Mathf.Sin(tau * (2 * x + y)) + .15f * Mathf.Sin(tau * (x - 3 * y) + 1.3f) +
                                 .1f * Mathf.Sin(tau * (5 * x + 2 * y) + .4f);
                    float heat = Mathf.Clamp01(flow);
                    var hot = new Color(1f, .98f, .86f);
                    var crust = new Color(.5f, .2f, .1f);
                    Color colour = Color.Lerp(crust, hot, Mathf.SmoothStep(0f, 1f, heat));
                    pixels[y * LavaTexels + x] = colour;
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes)
                if (mesh != null)
                    Destroy(mesh);
            _meshes.Clear();
            foreach (Material material in _stone)
                if (material != null)
                    Destroy(material);
            _stone.Clear();
            if (_terrain != null)
                Destroy(_terrain);
            if (_lava != null)
                Destroy(_lava);
            if (_tile != null)
                Destroy(_tile);
            if (_lavaTexture != null)
                Destroy(_lavaTexture);
        }
    }
}
