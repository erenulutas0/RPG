using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // Presentation only: a floor's decor (FloorDecorSet) under the arena - what lies on its ground, its pools of light, what
    // hangs on its walls or stands past its edges, and on an enclosed floor the far plate behind them. Each layer is one mesh
    // on the floor's one page, one draw; the pieces that turn or stand among the actors are drawn one by one. No rule, walk or
    // simulation reads it, and without a set for a floor nothing is made and the floor looks as it did.
    //   Nothing is allocated a frame. Two things move: the flickering lights' vertex colours, StepsPerSecond times a second,
    // and the turning pieces; both on scaled time, so they stand still with the fight. The far plate follows the camera.
    public sealed class FloorDecorView : MonoBehaviour
    {
        // Behind all of an enclosed floor's terrain (OpenMapView.LavaOrder is -19).
        internal const int FarOrder = -20;
        // The court's paving and its inlays (FoundryRegionView: -15): after them by the render queue, under every raised
        // structure (-14 and up) and every ground effect (-13).
        internal const int CourtGroundOrder = -15;
        // Over the court's structures, under the actors.
        internal const int RimOrder = 0;
        internal const int OverOrder = GroundedSorting.ActorOrder + 1;
        // After everything else of the same order: OpenMapView's stone takes the queues up to about Transparent + 10.
        internal const int Queue = (int)RenderQueue.Transparent + 20;
        internal const float StepsPerSecond = 20f;

        // A picture among the actors: it thins while the hero stands behind it, as HallPropsView's objects do.
        private sealed class Stood
        {
            public SpriteRenderer Picture;
            public Color Tint;
            public float X, Y, HalfWidth, Top;
            public float Alpha = 1f;
        }

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Sprite> _sprites = new List<Sprite>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<Transform> _turning = new List<Transform>();
        private readonly List<float> _spin = new List<float>();
        private readonly List<Stood> _stood = new List<Stood>();
        private Transform _hero;
        private FloorDecorSet _set;
        private Mesh _flame;
        private Color32[] _flameColours;
        private int[] _flameOwners;
        private Transform _far;
        private Transform _camera;
        private float _nextStep;

        public FloorDecorSet Set => _set;
        public int RendererCount { get; private set; }
        public int VertexCount { get; private set; }
        public bool HasFarPlate => _far != null;
        internal Transform FarPlate => _far;
        internal Color32[] FlameColours => _flameColours;

        // The decor of a floor by its key ("foundry", "ice", "gloam", or NewFloorStart's); null where it has none.
        public static FloorDecorSet Load(string key)
        {
            var set = string.IsNullOrEmpty(key) ? null : Resources.Load<FloorDecorSet>(FloorDecorSet.Folder + key);
            return set != null && set.IsValid ? set : null;
        }

        public static string KeyOf(Content.FloorTheme theme) =>
            theme == Content.FloorTheme.Ice ? "ice" : theme == Content.FloorTheme.Gloam ? "gloam" : "foundry";

        // Builds the set's decor in place of what is on show; a null set clears it. court: floors 1-3's court; otherwise an
        // enclosed floor, whose objects the set replaces are drawn by HallPropsView. sprites: the scene's Sprites/Default.
        internal void Show(FloorDecorSet set, bool court, Material sprites, Camera camera)
        {
            if (set == _set)
                return;
            Clear();
            _set = set;
            if (set == null || sprites == null)
                return;
            _camera = camera != null ? camera.transform : null;
            Material page = Own(sprites, "Floor decor (scene)", set.Page, Queue);
            FloorDecorPlan plan = FloorDecorPlan.Build(set.Pieces, court);
            if (!court)
                BuildFar(set, sprites);
            Draw("Decor far", plan.Far, page, FarOrder);
            foreach (int index in plan.Turning)
                BuildTurning(set.Pieces[index], page);
            int ground = court ? CourtGroundOrder : OpenMapView.TerrainOrder;
            Draw("Decor ground", plan.Ground, page, ground);
            // The flickering pools over the still ones: one queue later.
            if (!plan.Flame.IsEmpty)
            {
                _flame = Draw("Decor flames", plan.Flame, Own(sprites, "Floor decor flames (scene)", set.Page, Queue + 1), ground);
                _flame.MarkDynamic();
                _flameOwners = plan.FlameOwners.ToArray();
                _flameColours = new Color32[_flameOwners.Length];
                Breathe(0f);
            }
            Draw("Decor walls", plan.Wall, page, OpenMapView.StoneWallOrder);
            Draw("Decor rim", plan.Rim, page, RimOrder);
            Draw("Decor over", plan.Over, page, OverOrder);
            foreach (int index in plan.Standing)
                BuildStanding(set, index, sprites);
        }

        // The far plate: one quad, its ink reaching past every screen edge.
        private void BuildFar(FloorDecorSet set, Material sprites)
        {
            if (set.Far == null)
                return;
            Vector4 box = set.FarBox;
            var ink = new OpenMapGreyboxMesh();
            FloorDecorPlan.Box(ink, Quad(400f, 400f, set.Ink));
            var plate = new OpenMapGreyboxMesh();
            FloorDecorPlan.Box(plate, Quad(box.z, box.w, new Color32(255, 255, 255, 255)));
            Draw("Decor ink", ink, Own(sprites, "Floor decor ink (scene)", Texture2D.whiteTexture, Queue - 2), FarOrder);
            Draw("Decor far plate", plate, Own(sprites, "Floor decor far plate (scene)", set.Far, Queue - 1), FarOrder);
            _far = transform.GetChild(transform.childCount - 1);
            Follow();
        }

        private static FloorDecorPiece Quad(float width, float height, Color32 tint) => new FloorDecorPiece
        {
            Left = -width * .5f, Bottom = -height * .5f, Width = width, Height = height, U1 = 1f, V1 = 1f, R = tint.r, G = tint.g, B = tint.b, A = tint.a
        };

        private void BuildTurning(FloorDecorPiece piece, Material page)
        {
            var mesh = new OpenMapGreyboxMesh();
            Vector3 at = new Vector3(piece.DrawnX, piece.DrawnY, 0f);
            float spin = piece.Spin;
            piece.X = piece.Y = piece.Lift = 0f;
            FloorDecorPlan.Box(mesh, piece);
            Draw("Decor turning", mesh, page, FarOrder);
            Transform turning = transform.GetChild(transform.childCount - 1);
            turning.localPosition = at;
            _turning.Add(turning);
            _spin.Add(spin);
        }

        // As HallPropsView stands an object: a sorting group at its floor point, its picture lifted onto its terrace. An object
        // the set replaces is HallPropsView's to draw, with its shadow and its thinning.
        private void BuildStanding(FloorDecorSet set, int index, Material sprites)
        {
            FloorDecorPiece piece = set.Pieces[index];
            if (IsHallProp(set, piece))
                return;
            Transform root = new GameObject("Decor standing").transform;
            root.SetParent(transform, false);
            root.localPosition = FloorRuleShapes.Drawn(piece.X, piece.Y, 0f);
            root.gameObject.AddComponent<SortingGroup>().sortingOrder = GroundedSorting.ActorOrder;
            var holder = new GameObject("Picture");
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = new Vector3(0f, piece.Lift, 0f);
            var renderer = holder.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = sprites;
            renderer.sprite = set.SpriteOf(index);
            renderer.flipX = set.IsMirrored(index);
            renderer.color = new Color32(piece.R, piece.G, piece.B, piece.A);
            _sprites.Add(renderer.sprite);
            _stood.Add(new Stood
            {
                Picture = renderer, Tint = renderer.color, X = piece.X, Y = piece.Y, HalfWidth = piece.Width * .5f,
                Top = piece.DrawnY + piece.Bottom + piece.Height
            });
            RendererCount++;
            VertexCount += 4;
        }

        // The key's objects whose own picture the set brings (HallProps.For): asked only as the floor is built.
        internal IReadOnlyList<HallProp> HallObjects { private get; set; }

        // The enclosed floor itself, for the hero's height on its terraces; null on the court.
        internal OpenMap Hall { private get; set; }

        private bool IsHallProp(FloorDecorSet set, in FloorDecorPiece piece)
        {
            if (HallObjects != null)
                foreach (HallProp prop in HallObjects)
                    if (set.Replaces(prop.Name) && Mathf.Abs(prop.X - piece.X) < .6f && Mathf.Abs(prop.Y - piece.Y) < .6f)
                        return true;
            return false;
        }

        private Material Own(Material source, string name, Texture texture, int queue)
        {
            var material = new Material(source) { name = name, mainTexture = texture, renderQueue = queue };
            _materials.Add(material);
            return material;
        }

        private Mesh Draw(string name, OpenMapGreyboxMesh plan, Material material, int order)
        {
            if (plan.IsEmpty)
                return null;
            int count = plan.VertexCount;
            var vertices = new Vector3[count];
            var colours = new Color32[count];
            var uvs = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(plan.X[i], plan.Y[i], 0f);
                Rgba c = plan.Colours[i];
                colours[i] = new Color32(c.R, c.G, c.B, c.A);
                uvs[i] = new Vector2(plan.U[i], plan.V[i]);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(plan.Triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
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
            RendererCount++;
            VertexCount += count;
            return mesh;
        }

        private void LateUpdate()
        {
            if (_set == null)
                return;
            Follow();
            if (_stood.Count > 0)
            {
                if (_hero == null)
                {
                    var movement = FindFirstObjectByType<HeroMovementInput>();
                    _hero = movement != null ? movement.transform : null;
                }
                if (_hero != null)
                {
                    float x = _hero.position.x, y = ArenaFloor.FloorY(_hero.position.y);
                    Thin(x, y, Hall != null ? Hall.Height(x, y) : 0f, Time.deltaTime);
                }
            }
            float now = Time.time;
            for (int i = 0; i < _turning.Count; i++)
                _turning[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Repeat(now * _spin[i], 360f));
            if (_flame == null || (now < _nextStep && now > _nextStep - 1f))
                return;
            _nextStep = now + 1f / StepsPerSecond;
            Breathe(now);
        }

        // The hero at a floor point, his terrace's height given: what stands before him and reaches over his feet thins, the
        // rest is whole again.
        internal void Thin(float x, float y, float height, float deltaTime)
        {
            for (int i = 0; i < _stood.Count; i++)
            {
                Stood stood = _stood[i];
                float target = y > stood.Y && y * .5f + height < stood.Top && Mathf.Abs(x - stood.X) < stood.HalfWidth + .3f ? HallPropsView.ThinAlpha : 1f;
                if (stood.Alpha == target)
                    continue;
                stood.Alpha = Mathf.MoveTowards(stood.Alpha, target, deltaTime * (1f - HallPropsView.ThinAlpha) / HallPropsView.ThinSeconds);
                Color tint = stood.Tint;
                tint.a *= stood.Alpha;
                stood.Picture.color = tint;
            }
        }

        internal int StoodCount => _stood.Count;
        internal float StoodAlpha(int index) => _stood[index].Alpha;
        internal Vector2 StoodAt(int index) => new Vector2(_stood[index].X, _stood[index].Y);

        internal void Follow()
        {
            if (_far == null || _camera == null)
                return;
            Vector4 box = _set.FarBox;
            Vector3 at = transform.InverseTransformPoint(_camera.position);
            float share = _set.FarFollow;
            _far.localPosition = new Vector3(box.x + (at.x - box.x) * share, box.y + (at.y - box.y) * share, 0f);
        }

        // The flickering lights at a moment; internal for the allocation test.
        internal void Breathe(float seconds)
        {
            IReadOnlyList<FloorDecorPiece> pieces = _set.Pieces;
            int owner = -1;
            var colour = new Color32();
            for (int i = 0; i < _flameOwners.Length; i++)
            {
                if (_flameOwners[i] != owner)
                {
                    owner = _flameOwners[i];
                    FloorDecorPiece piece = pieces[owner];
                    colour = new Color32(piece.R, piece.G, piece.B, (byte)(piece.A * FloorDecorPlan.Breath(piece.Flicker, owner, seconds)));
                }
                _flameColours[i] = colour;
            }
            _flame.SetColors(_flameColours);
        }

        // Takes the decor away as the floor changes.
        private void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            FloorDecorSet left = _set;
            Free();
            RendererCount = VertexCount = 0;
            // The floor just left: its page, its plate and the set itself, which nothing else holds.
            if (left != null)
            {
                Release(left.Page);
                Release(left.Far);
                Resources.UnloadAsset(left);
            }
        }

        private void Free()
        {
            foreach (Mesh mesh in _meshes)
                Destroy(mesh);
            foreach (Sprite sprite in _sprites)
                Destroy(sprite);
            foreach (Material material in _materials)
                Destroy(material);
            _meshes.Clear();
            _sprites.Clear();
            _materials.Clear();
            _turning.Clear();
            _spin.Clear();
            _stood.Clear();
            _flame = null;
            _flameColours = null;
            _flameOwners = null;
            _far = null;
            _set = null;
        }

        private static void Release(Texture2D texture)
        {
            if (texture != null)
                Resources.UnloadAsset(texture);
        }

        // The textures stay: a restart's new scene may already show the same floor's, and loading a scene drops unused ones.
        private void OnDestroy() => Free();
    }
}
