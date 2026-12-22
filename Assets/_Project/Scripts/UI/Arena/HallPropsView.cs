using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // Presentation only: the painted objects of an enclosed floor (HallProps) under its open map's view. Each stands as an
    // actor does - a sorting group on the actors' order at its footprint's centre on the flat floor, its picture lifted onto
    // its terrace - so whoever stands south of it is drawn over it and whoever stands north behind it. A soft shadow lies
    // under each. A frame changes three things: the bell swings with its toll (BellSwing), the gate or the dome's door stands
    // open once the floor's way out does, and an object the hero stands behind thins so he is seen.
    public sealed class HallPropsView : MonoBehaviour
    {
        internal const float ThinAlpha = .45f;
        internal const float ThinSeconds = .18f;
        private const int ShadowTexels = 64;
        private const float ShadowAlpha = .42f;

        private sealed class Standing
        {
            public HallProp Prop;
            public SpriteRenderer Still;
            public SpriteRenderer Picture;
            public Sprite[] Frames;
            public int Frame;
            public float Alpha = 1f;
            // How far north of its centre its picture still hides a standing hero, floor units.
            public float Hides;
        }

        private readonly List<Standing> _standing = new List<Standing>();
        // The decor's pictures of its own objects, cut from its page here and so this view's to free.
        private readonly List<Sprite> _decorated = new List<Sprite>();
        private Texture2D _shadowTexture;
        private Sprite _shadow;
        private CombatSetup _setup;
        private Transform _hero;
        private Standing _bell;
        private Standing _door;
        private int _tolls;
        private float _sinceToll = float.PositiveInfinity;

        public int Count => _standing.Count;
        public int BellFrame => _bell != null ? _bell.Frame - BellSwing.Full : 0;
        public bool IsDoorOpen => _door != null && _door.Frame == 1;
        internal float AlphaOf(int index) => _standing[index].Alpha;
        internal HallProp PropOf(int index) => _standing[index].Prop;
        internal SpriteRenderer PictureOf(int index) => _standing[index].Picture;

        // Whether the set draws every object of the floor: the plain blocks stay otherwise.
        internal static bool Covers(HallPropSet set, IReadOnlyList<HallProp> props)
        {
            if (set == null || props.Count == 0)
                return false;
            foreach (HallProp prop in props)
                if (!set.TryFind(prop.Name, out _))
                    return false;
            return true;
        }

        // decor: the floor's decor, which may bring an object's picture itself (FloorDecorSet.Replaces); its footprint, shadow
        // and thinning stay the object's.
        internal void Build(IReadOnlyList<HallProp> props, HallPropSet set, Material sprites, FloorDecorSet decor = null)
        {
            _shadowTexture = ShadowTexture();
            _shadow = Sprite.Create(_shadowTexture, new Rect(0, 0, ShadowTexels, ShadowTexels), new Vector2(.5f, .5f), ShadowTexels);
            foreach (HallProp prop in props)
            {
                set.TryFind(prop.Name, out HallPropSet.Entry entry);
                int own = decor != null && decor.Replaces(prop.Name) ? decor.StandingAt(prop.X, prop.Y) : -1;
                if (own >= 0)
                {
                    Sprite picture = decor.SpriteOf(own);
                    _decorated.Add(picture);
                    entry = new HallPropSet.Entry { Name = prop.Name, Frames = new[] { picture } };
                }
                float lift = prop.Level * OpenMap.LevelLift;
                Transform root = new GameObject(prop.Name).transform;
                root.SetParent(transform, false);
                root.localPosition = FloorRuleShapes.Drawn(prop.X, prop.Y, 0f);
                var group = root.gameObject.AddComponent<SortingGroup>();
                group.sortingOrder = GroundedSorting.ActorOrder;
                var standing = new Standing
                {
                    Prop = prop,
                    Frames = entry.Frames,
                    Still = entry.Still != null ? Draw(root, "Still", entry.Still, sprites, lift, 0) : null,
                    Picture = Draw(root, "Picture", entry.Frames[0], sprites, lift, 1)
                };
                standing.Picture.flipX = own >= 0 && decor.IsMirrored(own);
                standing.Hides = standing.Picture.sprite.bounds.max.y * 2f;
                _standing.Add(standing);
                if (prop.Name == HallProps.Bell)
                    _bell = standing;
                else if (prop.Name == HallProps.ChoirGate || prop.Name == HallProps.Dome)
                    _door = standing;
                if (prop.Depth > 0f)
                {
                    SpriteRenderer shadow = Draw(transform, prop.Name + " shadow", _shadow, sprites, 0f, OpenMapView.MarkerOrder);
                    shadow.transform.localPosition = FloorRuleShapes.Drawn(prop.X, prop.Y - .1f, lift);
                    shadow.transform.localScale = new Vector3(prop.Width * 1.22f, prop.Depth * .61f, 1f);
                    shadow.color = new Color(1f, 1f, 1f, ShadowAlpha);
                }
            }
            if (_bell != null)
                Show(_bell, BellSwing.Full);
        }

        private static SpriteRenderer Draw(Transform parent, string name, Sprite sprite, Material material, float lift, int order)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0f, lift, 0f);
            var renderer = holder.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = material;
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void Show(Standing standing, int frame)
        {
            if (standing.Frame == frame || frame >= standing.Frames.Length)
                return;
            standing.Frame = frame;
            standing.Picture.sprite = standing.Frames[frame];
        }

        private void LateUpdate()
        {
            if (_setup == null)
            {
                _setup = FindFirstObjectByType<CombatSetup>();
                if (_setup == null)
                    return;
                var movement = FindFirstObjectByType<HeroMovementInput>();
                _hero = movement != null ? movement.transform : null;
            }
            Tick(Time.deltaTime);
        }

        // One frame; internal for the allocation test.
        internal void Tick(float deltaTime)
        {
            if (_bell != null && _setup.Bell != null && _setup.Bell.IsActive)
                Swing(_setup.Bell, deltaTime);
            EncounterController encounter = _setup.Encounters;
            if (_door != null && encounter != null)
                Show(_door, encounter.IsGateExitOpen || encounter.IsFloorCleared ? 1 : 0);
            if (_hero == null)
                return;
            float x = _hero.position.x, y = ArenaFloor.FloorY(_hero.position.y);
            for (int i = 0; i < _standing.Count; i++)
                if (_standing[i].Prop.Thins)
                    Thin(_standing[i], x, y, deltaTime);
        }

        private void Swing(BellService bell, float deltaTime)
        {
            BellClock clock = bell.Clock;
            if (clock.Tolls != _tolls)
            {
                _tolls = clock.Tolls;
                _sinceToll = 0f;
            }
            else
                _sinceToll += deltaTime;
            float warning = -1f, toToll = 0f;
            if (bell.IsRunning)
            {
                // docs/71 N2: while Nine conducts, his breath is the warning.
                NineCount count = bell.Conductor;
                if (count != null ? count.IsBreathing : clock.IsWarning)
                {
                    warning = count != null ? count.BreathProgress : clock.WarningProgress;
                    toToll = count != null ? count.ToToll : clock.ToToll;
                }
            }
            Show(_bell, BellSwing.Full + BellSwing.FrameAt(warning, toToll, _sinceToll));
        }

        private static void Thin(Standing standing, float x, float y, float deltaTime)
        {
            HallProp prop = standing.Prop;
            float target = y > prop.Y && y < prop.Y + standing.Hides && Mathf.Abs(x - prop.X) < prop.Width * .5f + .3f ? ThinAlpha : 1f;
            if (standing.Alpha == target)
                return;
            standing.Alpha = Mathf.MoveTowards(standing.Alpha, target, deltaTime * (1f - ThinAlpha) / ThinSeconds);
            var colour = new Color(1f, 1f, 1f, standing.Alpha);
            standing.Picture.color = colour;
            if (standing.Still != null)
                standing.Still.color = colour;
        }

        // Dark in the middle, gone at the edge.
        private static Texture2D ShadowTexture()
        {
            var texture = new Texture2D(ShadowTexels, ShadowTexels, TextureFormat.RGBA32, false)
            {
                name = "Hall prop shadow (scene)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[ShadowTexels * ShadowTexels];
            for (int y = 0; y < ShadowTexels; y++)
                for (int x = 0; x < ShadowTexels; x++)
                {
                    float dx = (x + .5f) / ShadowTexels * 2f - 1f, dy = (y + .5f) / ShadowTexels * 2f - 1f;
                    float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.55f, 1f, Mathf.Sqrt(dx * dx + dy * dy)));
                    pixels[y * ShadowTexels + x] = new Color32(8, 8, 14, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            foreach (Sprite picture in _decorated)
                Destroy(picture);
            if (_shadow != null)
                Destroy(_shadow);
            if (_shadowTexture != null)
                Destroy(_shadowTexture);
        }
    }
}
