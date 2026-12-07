using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // GREYBOX LOOK (docs/70 "Built in the scene", 2026-12-07: readable on the phone, on HeroKitView's pattern - code-drawn
    // sprites made once, pooled renderers placed after every Update, nothing allocated a frame): docs/70's three shared weapons.
    // - The Gravity Anvil: a dark iron anvil dropping onto its target over DropSeconds and a pale steel-blue ring bursting out
    //   to the strike's ring (the weapon's SplashRadius); each enemy it pinned carries a steel-blue daze mark over its head
    //   while the daze holds.
    // - The Searing Lance: a white-hot streak from the hero through its target out to the line's end (SearingLanceRule.LineEnd
    //   at the weapon's reach), fading to straw over StreakSeconds.
    // - Ember Mines: every mine on the field as a small iron stud on the floor, dim while it arms and glowing straw-amber once
    //   armed; a burst as a straw-amber ring out to the burst's radius.
    // Every colour keeps out of the telegraphs' red-orange (#FF5A3C, docs/52 2.1 rule 3). Presentation only: it reads the
    // attacker's field and the kit's events and changes neither. Added by CombatSetup with development/shared-weapons.txt
    // alone (StartSharedWeapons), so every other run draws nothing new; CombatEffectsView draws nothing at these weapons'
    // targets but a crit's star (EffectArt's StrikeEffect.SharedWeapon).
    [AddComponentMenu("")]
    public sealed class SharedWeaponsView : MonoBehaviour
    {
        public const int AnvilCapacity = 3;
        public const int RingCapacity = 6;
        public const int StreakCapacity = 3;
        public const int DazeCapacity = 12;
        public const float DropSeconds = .15f;
        public const float AnvilLingerSeconds = .12f;
        public const float RingSeconds = .3f;
        public const float StreakSeconds = .15f;
        // The floor ring's radius at scale 1, world units: RingRadius texels at the factory's 32 a unit.
        private const int RingWidth = 80;
        private const int RingHeight = 40;
        private const int RingRadius = 38;
        private static readonly float RingUnits = RingRadius / PixelSpriteFactory.PixelsPerUnit;
        private const int StreakLength = 32;
        private const int StreakHeight = 5;
        private const float DropHeight = 1.4f;
        private const float DazeLift = .14f;
        private const float StreakLift = .35f;

        // Steel blue for the Anvil (docs/70 section 9's #7FA7D9 to #CFE0F5), straw-amber for the mines (#FFB347 to #FFE9A8),
        // white-hot to straw for the Lance (#FFFBEC to #FFD95A).
        internal static readonly Color Steel = new Color(.5f, .655f, .85f, 1f);
        internal static readonly Color SteelPale = new Color(.81f, .88f, .96f, 1f);
        internal static readonly Color Amber = new Color(1f, .7f, .28f, 1f);
        internal static readonly Color AmberDim = new Color(.45f, .36f, .26f, .85f);
        internal static readonly Color WhiteHot = new Color(1f, .98f, .92f, 1f);
        internal static readonly Color Straw = new Color(1f, .85f, .35f, 1f);

        private sealed class Timed
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float Left;
            public float Seconds;
            public Vector3 At;
            public Vector3 To;
            public float Radius;
            public Color Colour;
            public Health Follow;
        }

        private CombatSetup _setup;
        private Health _hero;
        private AttackController _attack;
        private SharedWeaponsKit _kit;
        private Texture2D[] _textures;
        private Sprite _ringSprite;
        private Sprite _anvilSprite;
        private Sprite _streakSprite;
        private Sprite _studSprite;
        private Sprite _markSprite;
        private readonly Timed[] _anvils = new Timed[AnvilCapacity];
        private readonly Timed[] _rings = new Timed[RingCapacity];
        private readonly Timed[] _streaks = new Timed[StreakCapacity];
        private readonly Timed[] _marks = new Timed[DazeCapacity];
        private readonly SpriteRenderer[] _studs = new SpriteRenderer[EmberMineRule.Cap];
        private int _groundOrder;
        private bool _subscribed;

        // For the tests: what is on show.
        internal int ShownStuds => Count(_studs);
        internal int ShownArmedStuds { get; private set; }
        internal int ShownAnvils => Count(_anvils);
        internal int ShownRings => Count(_rings);
        internal int ShownStreaks => Count(_streaks);
        internal int ShownDazeMarks => Count(_marks);

        internal void Initialize(CombatSetup setup, Health hero, AttackController attack, Material material)
        {
            if (_ringSprite != null || setup == null || hero == null || attack == null || setup.Shared == null)
                return;
            _setup = setup;
            _hero = hero;
            _attack = attack;
            _kit = setup.Shared;
            _textures = new Texture2D[5];
            _ringSprite = MakeSprite(0, DrawRing(), "VFX Shared Ring (greybox)", PixelSpriteFactory.Centre);
            _anvilSprite = MakeSprite(1, DrawAnvil(), "VFX Gravity Anvil (greybox)", PixelSpriteFactory.BottomCentre);
            _streakSprite = MakeSprite(2, DrawStreak(), "VFX Lance Streak (greybox)", new Vector2(0f, .5f));
            _studSprite = MakeSprite(3, DrawStud(), "VFX Ember Mine (greybox)", PixelSpriteFactory.Centre);
            _markSprite = MakeSprite(4, DrawMark(), "VFX Daze Mark (greybox)", PixelSpriteFactory.Centre);
            var arena = FindFirstObjectByType<ArenaView>();
            _groundOrder = arena != null && arena.IsFoundryRegion ? arena.GroundEffectSortingOrder : 0;

            var root = new GameObject("Shared Weapon Effects").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < _anvils.Length; i++)
                _anvils[i] = Make(root, "Anvil " + i, material, _anvilSprite, _groundOrder + 2);
            for (int i = 0; i < _rings.Length; i++)
                _rings[i] = Make(root, "Ring " + i, material, _ringSprite, _groundOrder + 1);
            for (int i = 0; i < _streaks.Length; i++)
                _streaks[i] = Make(root, "Streak " + i, material, _streakSprite, _groundOrder + 2);
            for (int i = 0; i < _marks.Length; i++)
                _marks[i] = Make(root, "Daze " + i, material, _markSprite, _groundOrder + 2);
            for (int i = 0; i < _studs.Length; i++)
            {
                _studs[i] = Make(root, "Mine " + i, material, _studSprite, _groundOrder + 1).Renderer;
                GroundedSorting.AttachFloor(_studs[i].transform, _studs[i], _studs[i].sortingLayerID, _groundOrder + 1);
            }

            _attack.StruckWith += OnStruckWith;
            _kit.Pinned += OnPinned;
            _kit.MineBurst += OnMineBurst;
            _subscribed = true;
        }

        private Sprite MakeSprite(int index, PixelCanvas canvas, string name, Vector2 pivot)
        {
            _textures[index] = PixelSpriteFactory.CreateTexture(canvas, name);
            Sprite sprite = PixelSpriteFactory.CreateSprite(_textures[index], pivot);
            sprite.name = name;
            return sprite;
        }

        private static Timed Make(Transform root, string name, Material material, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return new Timed { Transform = child.transform, Renderer = renderer };
        }

        // A floor ring: an isometric ellipse two texels thick, white (tinted per use), a dark rim outside it so it reads on lava.
        private static PixelCanvas DrawRing()
        {
            var canvas = new PixelCanvas(RingWidth, RingHeight);
            var white = new Rgba(255, 255, 255);
            var rim = new Rgba(24, 28, 40, 160);
            float cx = (RingWidth - 1) * .5f, cy = (RingHeight - 1) * .5f;
            for (int y = 0; y < RingHeight; y++)
                for (int x = 0; x < RingWidth; x++)
                {
                    float dx = (x - cx) / RingRadius, dy = (y - cy) / (RingRadius * .5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * RingRadius;
                    if (d >= RingRadius - 2f && d <= RingRadius)
                        canvas.Set(x, y, white);
                    else if (d > RingRadius && d <= RingRadius + 1f)
                        canvas.Set(x, y, rim);
                }
            return canvas;
        }

        // An anvil, base at the bottom row: a dark iron foot, a narrow waist, a wide face with a horn to the left, and a thin
        // brass edge along its face's top; outlined near-black.
        private static PixelCanvas DrawAnvil()
        {
            var canvas = new PixelCanvas(22, 14);
            var iron = new Rgba(58, 63, 76);
            var ironLight = new Rgba(118, 128, 148);
            var brass = new Rgba(214, 178, 96);
            var outline = new Rgba(12, 14, 20);
            // Rows from the bottom: (first x, last x) of the iron.
            int[,] rows =
            {
                { 5, 16 }, { 5, 16 }, { 6, 15 }, { 8, 13 }, { 8, 13 }, { 8, 13 }, { 7, 14 },
                { 3, 19 }, { 1, 19 }, { 0, 19 }, { 2, 19 }, { 4, 19 }
            };
            for (int y = 0; y < rows.GetLength(0); y++)
                for (int x = rows[y, 0]; x <= rows[y, 1]; x++)
                    canvas.Set(x + 1, y + 1, y >= rows.GetLength(0) - 1 ? brass : y >= 9 ? ironLight : iron);
            for (int y = 0; y < canvas.Height; y++)
                for (int x = 0; x < canvas.Width; x++)
                {
                    if (canvas.Get(x, y).A != 0)
                        continue;
                    if (canvas.Get(x - 1, y).A == 255 && !IsOutline(canvas.Get(x - 1, y), outline) ||
                        canvas.Get(x + 1, y).A == 255 && !IsOutline(canvas.Get(x + 1, y), outline) ||
                        canvas.Get(x, y - 1).A == 255 && !IsOutline(canvas.Get(x, y - 1), outline) ||
                        canvas.Get(x, y + 1).A == 255 && !IsOutline(canvas.Get(x, y + 1), outline))
                        canvas.Set(x, y, outline);
                }
            return canvas;
        }

        private static bool IsOutline(Rgba colour, Rgba outline) => colour.Equals(outline);

        // The lance's streak: one unit long along +x, a white core between two straw edges (tinted per use).
        private static PixelCanvas DrawStreak()
        {
            var canvas = new PixelCanvas(StreakLength, StreakHeight);
            var core = new Rgba(255, 255, 255);
            var edge = new Rgba(255, 214, 110, 200);
            var outline = new Rgba(40, 30, 16, 140);
            for (int x = 0; x < StreakLength; x++)
            {
                canvas.Set(x, 0, outline);
                canvas.Set(x, 1, edge);
                canvas.Set(x, 2, core);
                canvas.Set(x, 3, edge);
                canvas.Set(x, 4, outline);
            }
            return canvas;
        }

        // A mine: a squat iron dome with a glowing vent on top, white (tinted dim or amber per use), outlined dark.
        private static PixelCanvas DrawStud()
        {
            var canvas = new PixelCanvas(9, 6);
            var body = new Rgba(150, 150, 150);
            var vent = new Rgba(255, 255, 255);
            var outline = new Rgba(16, 14, 12);
            string[] rows =
            {
                ".ooooooo.",
                "oBBBBBBBo",
                "oBBBVBBBo",
                "oBBVVVBBo",
                ".oBBVBBo.",
                "..ooooo.."
            };
            for (int row = 0; row < rows.Length; row++)
            {
                int y = rows.Length - 1 - row;
                for (int x = 0; x < rows[row].Length; x++)
                {
                    char c = rows[row][x];
                    if (c == 'o')
                        canvas.Set(x, y, outline);
                    else if (c == 'B')
                        canvas.Set(x, y, body);
                    else if (c == 'V')
                        canvas.Set(x, y, vent);
                }
            }
            return canvas;
        }

        // A daze mark: three small white pips in a row (tinted steel blue), outlined dark - the stars of a dazed head.
        private static PixelCanvas DrawMark()
        {
            var canvas = new PixelCanvas(13, 5);
            var white = new Rgba(255, 255, 255);
            var outline = new Rgba(14, 18, 30);
            for (int pip = 0; pip < 3; pip++)
            {
                int cx = 2 + pip * 4, cy = pip == 1 ? 3 : 2;
                for (int y = cy - 2; y <= cy + 2; y++)
                    for (int x = cx - 2; x <= cx + 2; x++)
                    {
                        int d = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
                        if (d <= 1)
                            canvas.Set(x, y, white);
                        else if (d == 2 && canvas.Get(x, y).A == 0)
                            canvas.Set(x, y, outline);
                    }
            }
            return canvas;
        }

        // A strike of one of the three: the Anvil's drop and ring at its target, the Lance's streak along its line. The Mines'
        // bursts come through the kit (OnMineBurst).
        private void OnStruckWith(Health target, WeaponRuntime weapon)
        {
            if (target == null || weapon == null)
                return;
            string id = _setup.WeaponIdOf(weapon);
            if (id == GravityAnvilRule.WeaponId)
            {
                Vector3 feet = target.transform.position;
                Timed anvil = Oldest(_anvils);
                anvil.Seconds = DropSeconds + AnvilLingerSeconds;
                anvil.Left = anvil.Seconds;
                anvil.At = feet + Vector3.up * DropHeight;
                anvil.To = feet;
                anvil.Follow = target;
                anvil.Colour = Color.white;
                PlaceAnvil(anvil);
                StartRing(feet, weapon.SplashRadius, Steel);
            }
            else if (id == SearingLanceRule.WeaponId && _hero != null)
            {
                Vector3 from = _hero.transform.position, through = target.transform.position;
                float fromY = ArenaFloor.FloorY(from.y);
                SearingLanceRule.LineEnd(from.x, fromY, through.x, ArenaFloor.FloorY(through.y), weapon.TargetReach,
                    out float endX, out float endY);
                Timed streak = Oldest(_streaks);
                streak.Seconds = StreakSeconds;
                streak.Left = StreakSeconds;
                streak.At = new Vector3(from.x, from.y + StreakLift, from.z);
                streak.To = new Vector3(endX, ArenaFloor.WorldY(endY) + StreakLift, from.z);
                PlaceStreak(streak);
            }
        }

        private void OnPinned(Health enemy, float seconds)
        {
            if (enemy == null)
                return;
            // One mark an enemy: a pin on an enemy already marked renews its mark.
            Timed mark = null;
            for (int i = 0; i < _marks.Length; i++)
                if (_marks[i].Left > 0f && ReferenceEquals(_marks[i].Follow, enemy))
                    mark = _marks[i];
            mark ??= Oldest(_marks);
            mark.Follow = enemy;
            mark.Seconds = Mathf.Max(seconds, .01f);
            mark.Left = Mathf.Max(mark.Left, seconds);
            PlaceMark(mark);
        }

        private void OnMineBurst(float x, float y, float radius)
        {
            float z = _hero != null ? _hero.transform.position.z : 0f;
            StartRing(new Vector3(x, ArenaFloor.WorldY(y), z), radius, Amber);
        }

        private void StartRing(Vector3 at, float radius, Color colour)
        {
            Timed ring = Oldest(_rings);
            ring.Seconds = RingSeconds;
            ring.Left = RingSeconds;
            ring.At = at;
            ring.Radius = radius;
            ring.Colour = colour;
            PlaceRing(ring);
        }

        // A free slot, or the one nearest its end.
        private static Timed Oldest(Timed[] pool)
        {
            Timed oldest = pool[0];
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].Left <= 0f)
                    return pool[i];
                if (pool[i].Left < oldest.Left)
                    oldest = pool[i];
            }
            return oldest;
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        // Every effect in its place, after every Update has moved the bodies and fired the weapons: for the tests, a frame's
        // work.
        internal void Refresh(float deltaTime)
        {
            if (_ringSprite == null)
                return;
            bool alive = _hero != null && _hero.IsAlive && (_setup.Run == null || !_setup.Run.HasEnded);
            for (int i = 0; i < _anvils.Length; i++)
                if (Tick(_anvils[i], deltaTime, alive))
                    PlaceAnvil(_anvils[i]);
            for (int i = 0; i < _rings.Length; i++)
                if (Tick(_rings[i], deltaTime, alive))
                    PlaceRing(_rings[i]);
            for (int i = 0; i < _streaks.Length; i++)
                if (Tick(_streaks[i], deltaTime, alive))
                    PlaceStreak(_streaks[i]);
            for (int i = 0; i < _marks.Length; i++)
            {
                Timed mark = _marks[i];
                bool following = mark.Follow != null && mark.Follow.IsAlive && mark.Follow.gameObject.activeInHierarchy;
                if (Tick(mark, deltaTime, alive && following))
                    PlaceMark(mark);
            }
            RefreshMines(alive);
        }

        // Counts a slot's seconds down; false (and hidden) once it is spent.
        private static bool Tick(Timed timed, float deltaTime, bool shown)
        {
            if (timed.Left <= 0f)
                return false;
            timed.Left -= deltaTime;
            if (timed.Left > 0f && shown)
                return true;
            timed.Left = 0f;
            timed.Follow = null;
            if (timed.Renderer.enabled)
                timed.Renderer.enabled = false;
            return false;
        }

        // The anvil falls from over its target to its feet in DropSeconds, then rests a moment.
        private static void PlaceAnvil(Timed anvil)
        {
            float elapsed = anvil.Seconds - anvil.Left;
            float t = Mathf.Clamp01(elapsed / DropSeconds);
            Vector3 to = anvil.Follow != null && anvil.Follow.gameObject.activeInHierarchy ? anvil.Follow.transform.position : anvil.To;
            Vector3 from = to + (anvil.At - anvil.To);
            anvil.Transform.position = Vector3.LerpUnclamped(from, to, t * t);
            Color colour = anvil.Colour;
            colour.a = elapsed <= DropSeconds ? 1f : Mathf.Clamp01(anvil.Left / AnvilLingerSeconds);
            anvil.Renderer.color = colour;
            if (!anvil.Renderer.enabled)
                anvil.Renderer.enabled = true;
        }

        // A ring grows from a third of its radius to all of it and fades.
        private static void PlaceRing(Timed ring)
        {
            float t = 1f - Mathf.Clamp01(ring.Left / ring.Seconds);
            float scale = Mathf.Lerp(ring.Radius * .33f, ring.Radius, t) / RingUnits;
            ring.Transform.position = ring.At;
            ring.Transform.localScale = new Vector3(scale, scale, 1f);
            Color colour = ring.Colour;
            colour.a = 1f - t * .8f;
            ring.Renderer.color = colour;
            if (!ring.Renderer.enabled)
                ring.Renderer.enabled = true;
        }

        // The streak from the hero's chest to the line's end, white-hot fading to straw.
        private static void PlaceStreak(Timed streak)
        {
            Vector3 along = streak.To - streak.At;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                streak.Renderer.enabled = false;
                return;
            }
            streak.Transform.position = streak.At;
            streak.Transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
            float units = StreakLength / PixelSpriteFactory.PixelsPerUnit;
            streak.Transform.localScale = new Vector3(length / units, 1f, 1f);
            float t = 1f - Mathf.Clamp01(streak.Left / streak.Seconds);
            Color colour = Color.Lerp(WhiteHot, Straw, t);
            colour.a = 1f - t * .6f;
            streak.Renderer.color = colour;
            if (!streak.Renderer.enabled)
                streak.Renderer.enabled = true;
        }

        // The daze mark over the pinned enemy's head, bobbing a little.
        private static void PlaceMark(Timed mark)
        {
            if (mark.Follow == null)
                return;
            Vector3 at = mark.Follow.transform.position;
            float top = TopOf(mark.Follow);
            mark.Transform.position = new Vector3(at.x, at.y + top + DazeLift + .03f * Mathf.Sin(Time.time * 14f), at.z);
            Color colour = SteelPale;
            colour.a = .6f + .4f * Mathf.Clamp01(mark.Left / Mathf.Max(mark.Seconds, .01f));
            mark.Renderer.color = colour;
            SortOver(mark.Renderer, mark.Follow, 6);
            if (!mark.Renderer.enabled)
                mark.Renderer.enabled = true;
        }

        // Every mine on the attacker's field at its floor point: dim while it arms, amber (a slow glow) once armed.
        private void RefreshMines(bool alive)
        {
            EmberMineField field = _attack != null ? _attack.Mines : null;
            int count = alive && field != null ? field.Count : 0;
            int armed = 0;
            float z = _hero != null ? _hero.transform.position.z : 0f;
            float glow = .8f + .2f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < _studs.Length; i++)
            {
                SpriteRenderer stud = _studs[i];
                bool shown = i < count;
                if (stud.enabled != shown)
                    stud.enabled = shown;
                if (!shown)
                    continue;
                stud.transform.position = new Vector3(field.X(i), ArenaFloor.WorldY(field.Y(i)), z);
                Color colour;
                if (field.IsArmed(i))
                {
                    armed++;
                    colour = Amber;
                    colour.a = glow;
                }
                else
                {
                    colour = AmberDim;
                }
                if (stud.color != colour)
                    stud.color = colour;
            }
            ShownArmedStuds = armed;
        }

        // A body's top over its feet: its look's body renderer, else half a unit.
        private static float TopOf(Health enemy)
        {
            SpriteRenderer body = BodyOf(enemy);
            return body != null ? body.bounds.max.y - enemy.transform.position.y : .5f;
        }

        private static SpriteRenderer BodyOf(Health enemy) =>
            enemy.TryGetComponent(out EnemyLookView look) && look.Body != null ? look.Body : null;

        // Just above the body it rides on, as HeroKitView's marks are.
        private static void SortOver(SpriteRenderer renderer, Health enemy, int above)
        {
            SpriteRenderer body = BodyOf(enemy);
            if (body == null)
                return;
            if (renderer.sortingLayerID != body.sortingLayerID)
                renderer.sortingLayerID = body.sortingLayerID;
            int order = body.sortingOrder + above;
            if (renderer.sortingOrder != order)
                renderer.sortingOrder = order;
        }

        private static int Count(Timed[] pool)
        {
            int count = 0;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i] != null && pool[i].Renderer.enabled)
                    count++;
            return count;
        }

        private static int Count(SpriteRenderer[] renderers)
        {
            int count = 0;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null && renderers[i].enabled)
                    count++;
            return count;
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                if (_attack != null)
                    _attack.StruckWith -= OnStruckWith;
                _kit.Pinned -= OnPinned;
                _kit.MineBurst -= OnMineBurst;
                _subscribed = false;
            }
            foreach (Sprite sprite in new[] { _ringSprite, _anvilSprite, _streakSprite, _studSprite, _markSprite })
                if (sprite != null)
                    Destroy(sprite);
            if (_textures != null)
                foreach (Texture2D texture in _textures)
                    if (texture != null)
                        Destroy(texture);
        }
    }
}
