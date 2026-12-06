using Cryptforge.Art;
using Cryptforge.Combat;
using UnityEngine;

namespace Cryptforge.UI
{
    // Grounded under the actor root, so the body can nudge/flash without dragging the contact patch along with it.
    // All views borrow one session-owned texture; movement changes only a transform, with no drawing/allocation.
    public sealed class ContactShadowView : MonoBehaviour
    {
        private Health _health;
        private ArenaView _arena;
        private float _width;
        private float _widthScale = 1f;
        public SpriteRenderer Renderer { get; private set; }

        // The floor's say over the patch's width, against the actor's own: the hero's widens on the ice and in the garden
        // (ArenaView.DressFloor, FoundryRegionView.HeroShadowScale) and is 1 on the foundry, as every other actor's always
        // is. Refresh fits the widened patch inside the floor as it fits the actor's own; a scale written on the transform
        // instead lasted only until that LateUpdate's fit.
        internal float WidthScale
        {
            get => _widthScale;
            set
            {
                if (!(value > 0f) || float.IsInfinity(value))
                    throw new System.ArgumentOutOfRangeException(nameof(value));
                if (_widthScale == value)
                    return;
                _widthScale = value;
                Refresh();
            }
        }

        // The patch's own width, world units, as Attach set it: docs/69's Bastion widens its hero's under the bell
        // (HeroDefinition.Footprint, HeroLookView) once the run's hero is known.
        internal float Width
        {
            get => _width;
            set
            {
                if (!(value > 0f) || float.IsInfinity(value))
                    throw new System.ArgumentOutOfRangeException(nameof(value));
                if (_width == value)
                    return;
                _width = value;
                Refresh();
            }
        }

        internal static ContactShadowView Attach(Transform actor, SpriteRenderer body, float width, Health health)
        {
            // A live actor clone already contains the generated child, but not its non-serialized view state.
            // Rebind that child to the new owner instead of leaving an orphan view and adding another shadow.
            Transform existing = actor.Find("Contact Shadow");
            GameObject child = existing != null ? existing.gameObject : new GameObject("Contact Shadow");
            if (existing == null)
                child.transform.SetParent(actor, false);
            // TryGetComponent: a new child has neither yet, and a failed GetComponent allocates in the Editor on every spawn.
            if (!child.TryGetComponent(out ContactShadowView view))
                view = child.AddComponent<ContactShadowView>();
            view._width = width;
            view._health = health;
            if (!child.TryGetComponent(out SpriteRenderer renderer))
                renderer = child.AddComponent<SpriteRenderer>();
            view.Renderer = renderer;
            view.Renderer.sprite = ArenaSpriteCache.ContactShadow;
            view.Renderer.sortingLayerID = body.sortingLayerID;
            view.Renderer.sortingOrder = -10;
            GroundedSorting.AttachFloor(child.transform, renderer, body.sortingLayerID, -10);
            child.transform.localScale = new Vector3(width, width, 1f);
            return view;
        }

        private void Start()
        {
            _arena = FindFirstObjectByType<ArenaView>();
            if (_arena != null)
                Renderer.sortingOrder = _arena.GroundEffectSortingOrder;
            GroundedSorting.AttachFloor(transform, Renderer, Renderer.sortingLayerID, Renderer.sortingOrder);
            Refresh();
        }

        private void LateUpdate()
        {
            using (Cryptforge.Core.PerformanceMarkers.LateShadows.Auto())
                Refresh();
        }

        internal void Refresh()
        {
            if (Renderer == null)
                return;
            Renderer.enabled = _health == null || _health.IsAlive;
            if (!Renderer.enabled)
                return;
            float width = _width * _widthScale;
            float fit = 1f;
            if (_arena != null)
            {
                Vector3 position = transform.position - _arena.transform.position;
                fit = ContactShadowArt.Fit(_arena.Geometry, position.x, position.y, width);
            }
            transform.localScale = new Vector3(width * fit, width * fit, 1f);
        }
    }
}
