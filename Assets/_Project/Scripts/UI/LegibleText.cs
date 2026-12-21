using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // Raises a best-fit label's smallest size (development/hud-clear.txt) without ever cutting its words: a text that does
    // not fit its box at the raised size keeps the size it was authored to shrink to. Measured again when the words or the
    // box change, in the frame that draws them.
    [DisallowMultipleComponent]
    public sealed class LegibleText : MonoBehaviour
    {
        private Text _label;
        private int _authoredMinimum;
        private int _minimum;
        private bool _stale;

        // Whether the shown words fit at the raised size. For tests.
        public bool IsRaised => _label != null && _label.resizeTextMinSize == _minimum;

        public static void On(Text label, int minimum)
        {
            if (label == null || !label.resizeTextForBestFit)
                return;
            if (!label.TryGetComponent(out LegibleText legible))
            {
                legible = label.gameObject.AddComponent<LegibleText>();
                legible._label = label;
                legible._authoredMinimum = label.resizeTextMinSize;
                label.RegisterDirtyVerticesCallback(legible.MarkStale);
            }
            legible._minimum = Mathf.Max(legible._authoredMinimum, Mathf.Min(minimum, label.resizeTextMaxSize));
            legible._stale = true;
        }

        private void MarkStale() => _stale = true;

        private void OnRectTransformDimensionsChange() => _stale = true;

        private void LateUpdate()
        {
            // A copy of a raised label (Instantiate) has this component but not what On gave it: it stays as it was copied.
            if (!_stale || _label == null)
                return;
            int size = Fits() ? _minimum : _authoredMinimum;
            if (_label.resizeTextMinSize != size)
                _label.resizeTextMinSize = size;
            _stale = false;
        }

        private bool Fits()
        {
            Vector2 box = _label.rectTransform.rect.size;
            if (string.IsNullOrEmpty(_label.text) || !(box.x > 0f) || !(box.y > 0f))
                return true;
            TextGenerationSettings settings = _label.GetGenerationSettings(box);
            settings.resizeTextForBestFit = false;
            settings.fontSize = _minimum;
            float height = _label.cachedTextGeneratorForLayout.GetPreferredHeight(_label.text, settings) / _label.pixelsPerUnit;
            return height <= box.y + .5f;
        }

        private void OnDestroy()
        {
            if (_label != null)
                _label.UnregisterDirtyVerticesCallback(MarkStale);
        }
    }
}
