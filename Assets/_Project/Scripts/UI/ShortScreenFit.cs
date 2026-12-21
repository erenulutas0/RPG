using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // Draws a canvas smaller on a screen too short for its panels (a 4:3 or 16:10 tablet), where the canvas's 1080 units
    // across leave fewer down than they need: the pause overlay's run details covered its title and hint, and the result
    // with its offer row ran off both ends. A phone keeps the 1080-wide canvas, unchanged (HudLayout.WidthFor).
    [DisallowMultipleComponent]
    public sealed class ShortScreenFit : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private float _height;
        private Rect _safe;
        private int _screenWidth;
        private int _screenHeight;

        // On the canvas a view sits on, for panels that need this safe height in canvas units.
        public static void On(Component view, float height)
        {
            CanvasScaler scaler = view != null ? view.GetComponentInParent<CanvasScaler>(true) : null;
            if (scaler == null)
                return;
            if (!scaler.TryGetComponent(out ShortScreenFit fit))
                fit = scaler.gameObject.AddComponent<ShortScreenFit>();
            fit._scaler = scaler;
            fit._height = Mathf.Max(fit._height, height);
            fit.Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _safe || Screen.width != _screenWidth || Screen.height != _screenHeight)
                Apply();
        }

        private void Apply()
        {
            _safe = Screen.safeArea;
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            float width = HudLayout.WidthFor(_screenWidth, _screenHeight, _safe.height, _height);
            Vector2 reference = _scaler.referenceResolution;
            if (!Mathf.Approximately(reference.x, width))
                _scaler.referenceResolution = new Vector2(width, reference.y);
        }
    }
}
