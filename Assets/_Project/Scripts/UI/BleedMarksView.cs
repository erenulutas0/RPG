using Cryptforge.Art;
using Cryptforge.Combat;
using UnityEngine;

namespace Cryptforge.UI
{
    // The mark a bleeding enemy carries while the Riftblade's Bleed runs on it (docs/46 P5; BleedStatus, behind
    // development/nix.txt), painted by the owner: one crimson cut with a silver edge for one wound, two for two, three for
    // three or more, over the enemy's body, gone the frame the bleed stops or the enemy falls; each tick sheds a droplet
    // that falls from it. One pooled pair of renderers per bleeding enemy (Capacity at once; only crits open wounds, so few
    // bleed together), placed after every Update: a crowd costs one pass over its slots a frame and allocates nothing.
    // Presentation only: it reads the bleeds and changes none. Added by CombatSetup for a hero with Quicksilver Stride alone,
    // so every other run draws nothing new.
    [AddComponentMenu("")]
    public sealed class BleedMarksView : MonoBehaviour
    {
        public const int Capacity = 12;
        // The mark stands this far over the body's top, world units.
        private const float Lift = .04f;
        // The droplet leaves the cuts this far over their foot, and shows each of its drawings this long: gone before the
        // next tick (BleedRule.TickSeconds).
        private const float DropLift = .05f;
        private const float DropFrameSeconds = .07f;

        private sealed class Mark
        {
            public Health Enemy;
            public BleedStatus Bleed;
            public SpriteRenderer Body;
            public float Top;
            public Transform Transform;
            public SpriteRenderer Renderer;
            public SpriteRenderer Drop;
            public int Wounds;
            public float DropClock;
        }

        private readonly Mark[] _marks = new Mark[Capacity];
        private Sprite[] _cuts;
        private Sprite[] _drops;
        private bool _subscribed;

        // The marks on show, for the tests.
        public int ShownCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _marks.Length; i++)
                    if (_marks[i] != null && _marks[i].Renderer.enabled)
                        count++;
                return count;
            }
        }

        // The mark on show over this enemy, or null.
        public SpriteRenderer On(Health enemy)
        {
            Mark mark = Of(enemy);
            return mark != null && mark.Renderer.enabled ? mark.Renderer : null;
        }

        // Whether a tick's droplet is falling from this enemy's mark, for the tests.
        public bool SheddingOn(Health enemy)
        {
            Mark mark = Of(enemy);
            return mark != null && mark.Drop.enabled;
        }

        // art: a skill set with the bleed's strips (SkillEffectArtSet.HasBleed).
        internal void Initialize(Material material, SkillEffectArtSet art)
        {
            if (_cuts != null)
                return;
            _cuts = art.BleedMarks.Cut("VFX Bleed Mark ");
            _drops = art.BleedDrop.Cut("VFX Bleed Drop ");
            var root = new GameObject("Bleed Marks").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < _marks.Length; i++)
            {
                SpriteRenderer renderer = NewRenderer($"Bleed Mark {i}", root, material);
                SpriteRenderer drop = NewRenderer("Drop", renderer.transform, material);
                drop.transform.localPosition = new Vector3(0f, DropLift, 0f);
                _marks[i] = new Mark { Transform = renderer.transform, Renderer = renderer, Drop = drop };
            }
            BleedStatus.Wounded += OnWounded;
            BleedStatus.Bled += OnBled;
            _subscribed = true;
        }

        private static SpriteRenderer NewRenderer(string name, Transform parent, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.enabled = false;
            return renderer;
        }

        private Mark Of(Health enemy)
        {
            for (int i = 0; i < _marks.Length; i++)
                if (_marks[i] != null && ReferenceEquals(_marks[i].Enemy, enemy))
                    return _marks[i];
            return null;
        }

        private void OnWounded(Health enemy, float worth)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.TryGetComponent(out BleedStatus bleed))
                return;
            Mark free = null;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (ReferenceEquals(_marks[i].Enemy, enemy))
                {
                    _marks[i].Wounds++;
                    return;
                }
                if (free == null && ReferenceEquals(_marks[i].Enemy, null))
                    free = _marks[i];
            }
            // Every renderer busy: the enemy's next wound asks again.
            if (free == null)
                return;
            free.Enemy = enemy;
            free.Bleed = bleed;
            free.Wounds = 1;
            free.Body = enemy.TryGetComponent(out EnemyLookView look) && look.Body != null
                ? look.Body
                : enemy.GetComponentInChildren<SpriteRenderer>();
            free.Top = free.Body != null ? free.Body.bounds.max.y - enemy.transform.position.y : .45f;
            Place(free);
        }

        private void OnBled(Health enemy, float damage)
        {
            Mark mark = Of(enemy);
            if (mark == null)
                return;
            mark.DropClock = 0f;
            mark.Drop.sprite = _drops[0];
            mark.Drop.enabled = true;
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        // Every mark on its enemy, after every Update has moved the enemies and ticked their bleeds.
        internal void Refresh(float deltaTime)
        {
            for (int i = 0; i < _marks.Length; i++)
            {
                Mark mark = _marks[i];
                if (mark == null || ReferenceEquals(mark.Enemy, null))
                    continue;
                // A destroyed enemy or status compares equal to null here, so a retired body ends its mark too.
                if (mark.Enemy == null || !mark.Enemy.IsAlive || mark.Bleed == null || !mark.Bleed.IsBleeding ||
                    !mark.Enemy.gameObject.activeInHierarchy)
                {
                    Release(mark);
                    continue;
                }
                Place(mark);
                Shed(mark, deltaTime);
            }
        }

        private void Shed(Mark mark, float deltaTime)
        {
            if (!mark.Drop.enabled)
                return;
            int frame = (int)(mark.DropClock / DropFrameSeconds);
            mark.DropClock += deltaTime;
            if (frame < _drops.Length)
                mark.Drop.sprite = _drops[frame];
            else
                mark.Drop.enabled = false;
        }

        // Over the body's top, sorted just above it, a cut a wound.
        private void Place(Mark mark)
        {
            Transform enemy = mark.Enemy.transform;
            mark.Transform.position = enemy.position + new Vector3(0f, mark.Top + Lift, 0f);
            mark.Renderer.sprite = _cuts[Mathf.Min(mark.Wounds, _cuts.Length) - 1];
            if (mark.Body != null)
            {
                if (mark.Renderer.sortingLayerID != mark.Body.sortingLayerID)
                    mark.Renderer.sortingLayerID = mark.Drop.sortingLayerID = mark.Body.sortingLayerID;
                int order = mark.Body.sortingOrder + 5;
                if (mark.Renderer.sortingOrder != order)
                {
                    mark.Renderer.sortingOrder = order;
                    mark.Drop.sortingOrder = order + 1;
                }
            }
            if (!mark.Renderer.enabled)
                mark.Renderer.enabled = true;
        }

        private static void Release(Mark mark)
        {
            mark.Enemy = null;
            mark.Bleed = null;
            mark.Body = null;
            mark.Renderer.enabled = false;
            mark.Drop.enabled = false;
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                BleedStatus.Wounded -= OnWounded;
                BleedStatus.Bled -= OnBled;
                _subscribed = false;
            }
            Release(_cuts);
            Release(_drops);
        }

        // The sprites are this view's; their sheet is the art set's.
        private static void Release(Sprite[] sprites)
        {
            if (sprites == null)
                return;
            foreach (Sprite sprite in sprites)
                if (sprite != null)
                    Destroy(sprite);
        }
    }
}
