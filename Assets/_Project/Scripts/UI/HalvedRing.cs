using UnityEngine;

namespace Cryptforge.UI
{
    // A floor ring drawn from its painted right half (SkillEffectArtSet's burst rings): the half and its mirror image, meeting on
    // the ring's middle line, under one transform. Half a ring takes half the sheet, so every burst ring stands on one sheet at
    // the density of the painted actors and they share a batch. The sprite is a unit-radius ring's: Place grows it to the radius
    // it marks. It allocates nothing once made.
    internal sealed class HalvedRing
    {
        private readonly Transform _transform;
        private readonly SpriteRenderer _right;
        private readonly SpriteRenderer _left;

        internal HalvedRing(Transform root, string name, Material material, Sprite half, int order)
        {
            _transform = new GameObject(name).transform;
            _transform.SetParent(root, false);
            _right = Half("Right", material, half, order);
            _left = Half("Left", material, half, order);
            _left.flipX = true;
        }

        internal bool Shown => _right.enabled;

        internal Sprite Sprite
        {
            set
            {
                if (_right.sprite == value)
                    return;
                _right.sprite = value;
                _left.sprite = value;
            }
        }

        internal void Place(Vector3 at, float radius, float alpha)
        {
            _transform.position = at;
            _transform.localScale = new Vector3(radius, radius, 1f);
            var colour = new Color(1f, 1f, 1f, alpha);
            _right.color = colour;
            _left.color = colour;
            Show(true);
        }

        internal void Hide() => Show(false);

        private void Show(bool shown)
        {
            if (_right.enabled == shown)
                return;
            _right.enabled = shown;
            _left.enabled = shown;
        }

        private SpriteRenderer Half(string name, Material material, Sprite half, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.sprite = half;
            renderer.sortingOrder = order;
            renderer.enabled = false;
            return renderer;
        }
    }
}
