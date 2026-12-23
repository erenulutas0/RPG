using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // docs/70's three shared weapons, painted (SkillEffectArtSet.HasSharedWeapons, Tools/ArtReview/build_shared_weapon_vfx.py) -
    // sprites cut once, pooled renderers placed after every Update, nothing allocated a frame:
    // - The Gravity Anvil: a dark iron anvil dropping onto its target over DropSeconds and a steel-blue ring bursting out to the
    //   strike's ring (the weapon's SplashRadius); each enemy it pinned carries steel stars circling its head while the daze
    //   holds. Steel blue, #7FA7D9 to #CFE0F5 (docs/70 section 9).
    // - The Searing Lance: a white-hot streak from the hero through its target out to the line's end (SearingLanceRule.LineEnd
    //   at the weapon's reach), fading to straw over StreakSeconds. #FFFBEC to #FFD95A.
    // - Ember Mines: every mine on the field as a squat iron dome on the floor, its vent dull while it arms and glowing
    //   straw-amber once armed; a burst as a molten ring out to the burst's radius. #FFB347 to #FFE9A8.
    // Every colour keeps out of the telegraphs' red-orange (#FF5A3C, docs/52 2.1 rule 3). Presentation only: it reads the
    // attacker's field and the kit's events and changes neither. Added by CombatSetup where the three weapons join the pool
    // (StartSharedWeapons), so every other run draws nothing new; without the painted strips it draws nothing.
    // CombatEffectsView draws nothing at these weapons' targets but a crit's star (EffectArt's StrikeEffect.SharedWeapon).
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
        private const float DropHeight = 1.4f;
        // How far before its target's feet an anvil stands: a hair, so that only what is nearer the camera covers it.
        private const float AnvilStep = .01f;
        private const float DazeLift = .14f;
        private const float StreakLift = .35f;

        // The stars' and the vents' loops: drawings a second round a head, and the glow's own pace (radians a second).
        private const float DazeFramesASecond = 14f;
        private const float GlowPace = 6f;
        // The streak is painted white-hot; its tint carries it to straw.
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
            public Health Follow;
            // An anvil's alone: it sorts with the actors by where it stands, not by how high it hangs.
            public SortingGroup Group;
        }

        private sealed class Burst
        {
            public HalvedRing Ring;
            public float Left;
            public Vector3 At;
            public float Radius;
        }

        private CombatSetup _setup;
        private Health _hero;
        private AttackController _attack;
        private SharedWeaponsKit _kit;
        private Sprite[] _steelRing;
        private Sprite[] _moltenRing;
        private Sprite[] _anvilSprites;
        private Sprite[] _streakSprites;
        private Sprite[] _mineSprites;
        private Sprite[] _dazeSprites;
        // The streak's length at scale 1, world units.
        private float _streakUnits;
        private readonly Timed[] _anvils = new Timed[AnvilCapacity];
        private readonly Burst[] _rings = new Burst[RingCapacity];
        private readonly Timed[] _streaks = new Timed[StreakCapacity];
        private readonly Timed[] _marks = new Timed[DazeCapacity];
        private readonly SpriteRenderer[] _studs = new SpriteRenderer[EmberMineRule.Cap];
        private int _groundOrder;
        private bool _subscribed;

        // For the tests: what is on show.
        internal int ShownStuds => Count(_studs);
        internal int ShownArmedStuds { get; private set; }
        internal int ShownAnvils => Count(_anvils);
        internal SortingGroup ShownAnvil
        {
            get
            {
                for (int i = 0; i < _anvils.Length; i++)
                    if (_anvils[i] != null && _anvils[i].Renderer.enabled)
                        return _anvils[i].Group;
                return null;
            }
        }
        internal int ShownRings
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _rings.Length; i++)
                    if (_rings[i] != null && _rings[i].Ring.Shown)
                        count++;
                return count;
            }
        }

        internal int ShownStreaks => Count(_streaks);
        internal int ShownDazeMarks => Count(_marks);

        // art: the scene's skill set; without the shared weapons' strips the view stays empty.
        internal void Initialize(CombatSetup setup, Health hero, AttackController attack, Material material, SkillEffectArtSet art)
        {
            if (_subscribed || setup == null || hero == null || attack == null || setup.Shared == null || art == null ||
                !art.HasSharedWeapons)
                return;
            _setup = setup;
            _hero = hero;
            _attack = attack;
            _kit = setup.Shared;
            _steelRing = art.SteelRing.Cut("VFX Anvil Ring ");
            _moltenRing = art.MoltenRing.Cut("VFX Mine Ring ");
            _anvilSprites = art.Anvil.Cut("VFX Gravity Anvil ");
            _streakSprites = art.Lance.Cut("VFX Lance Streak ");
            _mineSprites = art.Mine.Cut("VFX Ember Mine ");
            _dazeSprites = art.Daze.Cut("VFX Daze Stars ");
            _streakUnits = art.Lance.Frames[0].Width / art.Lance.TexelsPerUnit;
            var arena = FindFirstObjectByType<ArenaView>();
            _groundOrder = arena != null && arena.IsFoundryRegion ? arena.GroundEffectSortingOrder : 0;

            var root = new GameObject("Shared Weapon Effects").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < _anvils.Length; i++)
            {
                var stand = new GameObject("Anvil stand " + i).transform;
                stand.SetParent(root, false);
                _anvils[i] = Make(stand, "Anvil " + i, material, _anvilSprites[0], 0);
                _anvils[i].Group = stand.gameObject.AddComponent<SortingGroup>();
                _anvils[i].Group.sortingOrder = GroundedSorting.ActorOrder;
                _anvils[i].Group.sortAtRoot = true;
            }
            for (int i = 0; i < _rings.Length; i++)
                _rings[i] = new Burst { Ring = new HalvedRing(root, "Ring " + i, material, _steelRing[0], _groundOrder + 1) };
            for (int i = 0; i < _streaks.Length; i++)
                _streaks[i] = Make(root, "Streak " + i, material, _streakSprites[0], _groundOrder + 2);
            for (int i = 0; i < _marks.Length; i++)
                _marks[i] = Make(root, "Daze " + i, material, _dazeSprites[0], _groundOrder + 2);
            for (int i = 0; i < _studs.Length; i++)
            {
                _studs[i] = Make(root, "Mine " + i, material, _mineSprites[0], _groundOrder + 1).Renderer;
                GroundedSorting.AttachFloor(_studs[i].transform, _studs[i], _studs[i].sortingLayerID, _groundOrder + 1);
            }

            _attack.StruckWith += OnStruckWith;
            _kit.Pinned += OnPinned;
            _kit.MineBurst += OnMineBurst;
            _subscribed = true;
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
                // It stands before the body it lands on - under it, an enemy as wide as the anvil hid it - and behind whoever is
                // nearer the camera, the hero too.
                SpriteRenderer body = BodyOf(target);
                if (body != null && anvil.Group.sortingLayerID != body.sortingLayerID)
                    anvil.Group.sortingLayerID = body.sortingLayerID;
                PlaceAnvil(anvil);
                StartRing(feet, weapon.SplashRadius, _steelRing[0]);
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
            StartRing(new Vector3(x, ArenaFloor.WorldY(y), z), radius, _moltenRing[0]);
        }

        private void StartRing(Vector3 at, float radius, Sprite half)
        {
            // A free ring, or the one nearest its end.
            Burst ring = _rings[0];
            for (int i = 1; i < _rings.Length && ring.Left > 0f; i++)
                if (_rings[i].Left < ring.Left)
                    ring = _rings[i];
            ring.Left = RingSeconds;
            ring.At = at;
            ring.Radius = radius;
            ring.Ring.Sprite = half;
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
            if (!_subscribed)
                return;
            bool alive = _hero != null && _hero.IsAlive && (_setup.Run == null || !_setup.Run.HasEnded);
            for (int i = 0; i < _anvils.Length; i++)
                if (Tick(_anvils[i], deltaTime, alive))
                    PlaceAnvil(_anvils[i]);
            for (int i = 0; i < _rings.Length; i++)
            {
                Burst ring = _rings[i];
                if (ring.Left <= 0f)
                    continue;
                ring.Left = alive ? ring.Left - deltaTime : 0f;
                if (ring.Left > 0f)
                    PlaceRing(ring);
                else
                    ring.Ring.Hide();
            }
            for (int i = 0; i < _streaks.Length; i++)
                if (Tick(_streaks[i], deltaTime, alive))
                    PlaceStreak(_streaks[i]);
            Sprite stars = _dazeSprites[(int)(Time.time * DazeFramesASecond) % _dazeSprites.Length];
            for (int i = 0; i < _marks.Length; i++)
            {
                Timed mark = _marks[i];
                bool following = mark.Follow != null && mark.Follow.IsAlive && mark.Follow.gameObject.activeInHierarchy;
                if (!Tick(mark, deltaTime, alive && following))
                    continue;
                mark.Renderer.sprite = stars;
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
            anvil.Group.transform.position = to + Vector3.down * AnvilStep;
            anvil.Transform.position = Vector3.LerpUnclamped(from, to, t * t);
            anvil.Renderer.color =
                new Color(1f, 1f, 1f, elapsed <= DropSeconds ? 1f : Mathf.Clamp01(anvil.Left / AnvilLingerSeconds));
            if (!anvil.Renderer.enabled)
                anvil.Renderer.enabled = true;
        }

        // A ring grows from a third of its radius to all of it and fades.
        private static void PlaceRing(Burst ring)
        {
            float t = 1f - Mathf.Clamp01(ring.Left / RingSeconds);
            ring.Ring.Place(ring.At, Mathf.Lerp(ring.Radius * .33f, ring.Radius, t), 1f - t * .8f);
        }

        // The streak from the hero's chest to the line's end, white-hot fading to straw.
        private void PlaceStreak(Timed streak)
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
            streak.Transform.localScale = new Vector3(length / _streakUnits, 1f, 1f);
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
            mark.Renderer.color = new Color(1f, 1f, 1f, .6f + .4f * Mathf.Clamp01(mark.Left / Mathf.Max(mark.Seconds, .01f)));
            SortOver(mark.Renderer, mark.Follow, 6);
            if (!mark.Renderer.enabled)
                mark.Renderer.enabled = true;
        }

        // Every mine on the attacker's field at its floor point: its vent dull while it arms, glowing slowly up and down once armed.
        private void RefreshMines(bool alive)
        {
            EmberMineField field = _attack != null ? _attack.Mines : null;
            int count = alive && field != null ? field.Count : 0;
            int armed = 0;
            float z = _hero != null ? _hero.transform.position.z : 0f;
            // The first drawing is the arming mine's; the rest climb from the dimmest glow to the brightest.
            float glow = .5f + .5f * Mathf.Sin(Time.time * GlowPace);
            Sprite glowing = _mineSprites[1 + Mathf.RoundToInt(glow * (_mineSprites.Length - 2))];
            for (int i = 0; i < _studs.Length; i++)
            {
                SpriteRenderer stud = _studs[i];
                bool shown = i < count;
                if (stud.enabled != shown)
                    stud.enabled = shown;
                if (!shown)
                    continue;
                stud.transform.position = new Vector3(field.X(i), ArenaFloor.WorldY(field.Y(i)), z);
                bool live = field.IsArmed(i);
                if (live)
                    armed++;
                Sprite sprite = live ? glowing : _mineSprites[0];
                if (stud.sprite != sprite)
                    stud.sprite = sprite;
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
            foreach (Sprite[] sprites in new[] { _steelRing, _moltenRing, _anvilSprites, _streakSprites, _mineSprites, _dazeSprites })
                if (sprites != null)
                    foreach (Sprite sprite in sprites)
                        if (sprite != null)
                            Destroy(sprite);
        }
    }
}
