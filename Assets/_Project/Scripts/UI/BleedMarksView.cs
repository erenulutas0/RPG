using Cryptforge.Art;
using Cryptforge.Combat;
using UnityEngine;

namespace Cryptforge.UI
{
    // PLACEHOLDER LOOK (docs/46 question 7, the owner's to settle; P5's painted bleed mark is the final art): the mark a
    // bleeding enemy carries while the Riftblade's Bleed runs on it (BleedStatus, behind development/nix.txt) - a small
    // crimson (#CF4D64) rift with a pale silver edge, drawn in code, over the enemy's body, larger while its pool holds more
    // ticks' worth, gone the frame the bleed stops or the enemy falls. One pooled renderer per bleeding enemy (Capacity at
    // once; only crits open wounds, so few bleed together), placed after every Update: a crowd costs one pass over its slots
    // a frame and allocates nothing. Presentation only: it reads the bleeds and changes none. Added by CombatSetup for a hero
    // with Quicksilver Stride alone, so every other run draws nothing new.
    [AddComponentMenu("")]
    public sealed class BleedMarksView : MonoBehaviour
    {
        public const int Capacity = 12;
        // The mark stands this far over the body's top, world units.
        private const float Lift = .08f;
        private const int Width = 7;
        private const int Height = 11;

        private sealed class Mark
        {
            public Health Enemy;
            public BleedStatus Bleed;
            public SpriteRenderer Body;
            public float Top;
            public Transform Transform;
            public SpriteRenderer Renderer;
        }

        private readonly Mark[] _marks = new Mark[Capacity];
        private Texture2D _texture;
        private Sprite _sprite;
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
            for (int i = 0; i < _marks.Length; i++)
                if (_marks[i] != null && ReferenceEquals(_marks[i].Enemy, enemy))
                    return _marks[i].Renderer.enabled ? _marks[i].Renderer : null;
            return null;
        }

        internal void Initialize(Material material)
        {
            if (_sprite != null)
                return;
            _texture = PixelSpriteFactory.CreateTexture(DrawRift(), "VFX Bleed Mark (placeholder)");
            _sprite = PixelSpriteFactory.CreateSprite(_texture, PixelSpriteFactory.BottomCentre);
            _sprite.name = "VFX Bleed Mark (placeholder)";
            var root = new GameObject("Bleed Marks").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < _marks.Length; i++)
            {
                var child = new GameObject($"Bleed Mark {i}");
                child.transform.SetParent(root, false);
                var renderer = child.AddComponent<SpriteRenderer>();
                if (material != null)
                    renderer.sharedMaterial = material;
                renderer.sprite = _sprite;
                renderer.enabled = false;
                _marks[i] = new Mark { Transform = child.transform, Renderer = renderer };
            }
            BleedStatus.Wounded += OnWounded;
            _subscribed = true;
        }

        // The placeholder rift: a slanted crimson cut, a silver edge on its upper side, a dark outline so it reads on lava
        // and on dark stone.
        private static PixelCanvas DrawRift()
        {
            var canvas = new PixelCanvas(Width, Height);
            var outline = new Rgba(30, 16, 28);
            var crimson = new Rgba(207, 77, 100);
            var silver = new Rgba(214, 220, 236);
            for (int y = 1; y < Height - 1; y++)
            {
                int x = 1 + (y * (Width - 3)) / (Height - 2);
                canvas.Set(x - 1, y, outline);
                canvas.Set(x + 2, y, outline);
                canvas.Set(x, y, crimson);
                canvas.Set(x + 1, y, y > Height / 2 ? silver : crimson);
            }
            canvas.Set(1, 0, outline);
            canvas.Set(Width - 2, Height - 1, outline);
            return canvas;
        }

        private void OnWounded(Health enemy, float worth)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.TryGetComponent(out BleedStatus bleed))
                return;
            Mark free = null;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (ReferenceEquals(_marks[i].Enemy, enemy))
                    return;
                if (free == null && ReferenceEquals(_marks[i].Enemy, null))
                    free = _marks[i];
            }
            // Every renderer busy: the enemy's next wound asks again.
            if (free == null)
                return;
            free.Enemy = enemy;
            free.Bleed = bleed;
            free.Body = enemy.TryGetComponent(out EnemyLookView look) && look.Body != null
                ? look.Body
                : enemy.GetComponentInChildren<SpriteRenderer>();
            free.Top = free.Body != null ? free.Body.bounds.max.y - enemy.transform.position.y : .45f;
            Place(free);
        }

        private void LateUpdate() => Refresh();

        // Every mark on its enemy, after every Update has moved the enemies and ticked their bleeds.
        internal void Refresh()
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
            }
        }

        // Over the body's top, sorted just above it, a size up while the pool still holds three ticks or more.
        private static void Place(Mark mark)
        {
            Transform enemy = mark.Enemy.transform;
            mark.Transform.position = enemy.position + new Vector3(0f, mark.Top + Lift, 0f);
            float scale = mark.Bleed.State.TicksLeft >= 3 ? 1.25f : 1f;
            if (mark.Transform.localScale.x != scale)
                mark.Transform.localScale = new Vector3(scale, scale, 1f);
            if (mark.Body != null)
            {
                if (mark.Renderer.sortingLayerID != mark.Body.sortingLayerID)
                    mark.Renderer.sortingLayerID = mark.Body.sortingLayerID;
                int order = mark.Body.sortingOrder + 5;
                if (mark.Renderer.sortingOrder != order)
                    mark.Renderer.sortingOrder = order;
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
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                BleedStatus.Wounded -= OnWounded;
                _subscribed = false;
            }
            if (_sprite != null)
                Destroy(_sprite);
            if (_texture != null)
                Destroy(_texture);
        }
    }
}
