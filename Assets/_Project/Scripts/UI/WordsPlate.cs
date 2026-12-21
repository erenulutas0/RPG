using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // A soft dark band behind words that stand on the floor's art instead of a panel (development/hud-clear.txt): drawn
    // just before the label, as wide as its words, following where the label stands and whether it shows. The label's own
    // beat (its scale) is left to it: the band keeps still.
    [DisallowMultipleComponent]
    public sealed class WordsPlate : MonoBehaviour
    {
        private Text _label;
        private Image _image;
        private RectTransform _rect;
        private string _words;
        private float _scale;

        public Image Image => _image;

        // Behind a label anchored at one point, on the painted HUD's smoked band, or flat smoke without it.
        public static WordsPlate Behind(Text label, string name, Sprite band)
        {
            var plate = new GameObject(name, typeof(RectTransform));
            plate.layer = label.gameObject.layer;
            var rect = (RectTransform)plate.transform;
            rect.SetParent(label.transform.parent, false);
            rect.SetSiblingIndex(label.transform.GetSiblingIndex());
            rect.anchorMin = label.rectTransform.anchorMin;
            rect.anchorMax = label.rectTransform.anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            WordsPlate view = plate.AddComponent<WordsPlate>();
            view._label = label;
            view._rect = rect;
            view._image = plate.AddComponent<Image>();
            view._image.sprite = band;
            view._image.color = band != null ? Color.white : new Color(.07f, .06f, .09f, .6f);
            view._image.raycastTarget = false;
            view.Follow();
            return view;
        }

        private void LateUpdate() => Follow();

        private void Follow()
        {
            if (_label == null)
                return;
            bool shown = _label.isActiveAndEnabled && _label.text.Length > 0;
            if (_image.enabled != shown)
                _image.enabled = shown;
            if (!shown)
                return;
            RectTransform words = _label.rectTransform;
            var middle = new Vector2(words.anchoredPosition.x + (.5f - words.pivot.x) * words.sizeDelta.x,
                words.anchoredPosition.y + (.5f - words.pivot.y) * words.sizeDelta.y);
            if (_rect.anchoredPosition != middle)
                _rect.anchoredPosition = middle;
            float scale = _label.pixelsPerUnit;
            if (ReferenceEquals(_words, _label.text) && _scale == scale)
                return;
            _words = _label.text;
            _scale = scale;
            // The width at the label's full size; a longer line is drawn smaller, inside its box.
            float width = Mathf.Min(_label.preferredWidth, words.sizeDelta.x);
            _rect.sizeDelta = new Vector2(width * HudLayout.Clear.ClockPlateShare + HudLayout.Clear.ClockPlatePad,
                HudLayout.Clear.ClockPlateHeight);
        }
    }
}
