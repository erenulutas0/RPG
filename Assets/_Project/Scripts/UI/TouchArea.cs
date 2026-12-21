using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // A small button's touch, grown past its picture without anything drawn: the raycast padding of the graphic that takes
    // its taps, up to HudLayout.TouchWanted a side within the room its neighbours leave (TouchRoom). It follows the
    // button's rect, since some stand in rows that are a share of the screen's height.
    [DisallowMultipleComponent]
    public sealed class TouchArea : MonoBehaviour
    {
        private Graphic _graphic;
        private TouchRoom _room;

        public static TouchArea Grow(Graphic graphic, TouchRoom room)
        {
            if (graphic == null)
                return null;
            if (!graphic.TryGetComponent(out TouchArea area))
                area = graphic.gameObject.AddComponent<TouchArea>();
            area._graphic = graphic;
            area._room = room;
            area.Fit();
            return area;
        }

        private void OnEnable() => Fit();

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (_graphic == null)
                return;
            Rect rect = _graphic.rectTransform.rect;
            HudLayout.Grow(rect.width, _room.Left, _room.Right, out float left, out float right);
            HudLayout.Grow(rect.height, _room.Bottom, _room.Top, out float bottom, out float top);
            // Negative padding reaches outward.
            _graphic.raycastPadding = new Vector4(-left, -bottom, -right, -top);
        }
    }
}
