using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // docs/62 section 13's jump button (development/jump-button.txt, any text but "off", on a run that plays the Outworks): a
    // round button about JumpRule.ButtonDp across at the bottom right, out on the arc between the skills' buttons (docs/57
    // section 5.2's cluster, for the right thumb), that jumps on the press - not the release - as the double tap does: the
    // same jump along the walk's remembered heading (HeroMovementInput.TryJump). Shown only while the Outworks phase runs and
    // the run is live with no choice or pause over it; hidden, and so taking no touch, everywhere else - a hall, the forge,
    // a boss room, the result. Its ring fills as the jump's charge comes back (HeroJump.ReadyShare). The double tap stays on
    // beside it. A greybox built in code: a ring, a disc and a word; it hides by switching its graphics off, so it keeps
    // watching the phase. On a run that plays docs/65's open map (step B4a) it is shown while the open phase runs, as the
    // jump is.
    //   The ready cue under the hero's feet (JumpReadyView) says the same as its ring, for a player who never looks down
    // at the button.
    public sealed class JumpButtonView : MonoBehaviour, IPointerDownHandler
    {
        // Its centre from the safe area's bottom-right corner, in the 1080-wide canvas's units: on the arc through skill 2
        // (centre -178, 429) and skill 3 (-394, 248), 300 out from slot 1's centre (-157, 185), clear of all three.
        public static readonly Vector2 Centre = new Vector2(-350f, 415f);
        // Its size on the canvas is JumpRule.ButtonDp at the screen's density (the S23's about 138), kept between these: the
        // Editor's monitor reads as a small screen, and a coarse phone must not push it onto the skills (past 158 its box
        // would reach skill 3's).
        public const float MinimumSize = 96f;
        public const float MaximumSize = 150f;
        // The disc inside the ring, as a share of the ring.
        private const float DiscShare = .84f;
        private const int SpriteTexels = 128;
        private static readonly Color Ready = new Color(1f, .82f, .45f, 1f);
        private static readonly Color Charging = new Color(1f, .55f, .22f, .75f);
        private static readonly Color Face = new Color(.11f, .09f, .08f, .86f);
        private static readonly Color Ivory = new Color(.92f, .9f, .84f, 1f);
        private static readonly Color Dim = new Color(.92f, .9f, .84f, .45f);

        private CombatSetup _setup;
        private HeroMovementInput _movement;
        private Canvas _canvas;
        private Image _ring;
        private Image _disc;
        private Text _label;
        private Sprite _sprite;
        private float _size;

        // For tests: whether it stands on the screen (and so takes a touch), its ring's fill, and its size on the canvas.
        public bool IsShown => _disc != null && _disc.enabled;
        public float ShownFill => _ring != null ? _ring.fillAmount : 0f;
        public float Size => _size;
        public RectTransform Rect => transform as RectTransform;

        // The button on the HUD's safe area beside the ability button (slot 1's own parent), or none when the scene has no
        // ability button. Hidden until the phase runs.
        internal static JumpButtonView Create(CombatSetup setup, HeroMovementInput movement)
        {
            if (setup == null || movement == null)
                return null;
            AbilityButtonView ability = null;
            foreach (AbilityButtonView button in FindObjectsByType<AbilityButtonView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button.Slot == 1 && button.gameObject.scene == setup.gameObject.scene)
                {
                    ability = button;
                    break;
                }
            }
            if (ability == null || ability.transform.parent == null)
                return null;
            var root = new GameObject("Jump Button", typeof(RectTransform));
            root.layer = ability.gameObject.layer;
            var rect = (RectTransform)root.transform;
            rect.SetParent(ability.transform.parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Centre;
            JumpButtonView view = root.AddComponent<JumpButtonView>();
            view.Build(setup, movement);
            return view;
        }

        private void Build(CombatSetup setup, HeroMovementInput movement)
        {
            _setup = setup;
            _movement = movement;
            _canvas = GetComponentInParent<Canvas>();
            var disc = new PixelCanvas(SpriteTexels, SpriteTexels);
            int half = SpriteTexels / 2;
            disc.FillEllipse(half, half, half - 1, half - 1, Rgba.White);
            _sprite = PixelSpriteFactory.CreateSprite(disc, "Jump Button Disc", PixelSpriteFactory.Centre);
            _sprite.texture.filterMode = FilterMode.Bilinear;
            _ring = Part<Image>("Jump Button Ring", 1f);
            _ring.sprite = _sprite;
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _ring.fillClockwise = true;
            _ring.raycastTarget = false;
            _disc = Part<Image>("Jump Button Face", DiscShare);
            _disc.sprite = _sprite;
            _disc.color = Face;
            // The face takes the touch: the press lands on this view (IPointerDownHandler), never on the stick.
            _disc.raycastTarget = true;
            _label = Part<Text>("Jump Button Label", DiscShare);
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.alignment = TextAnchor.MiddleCenter;
            _label.fontStyle = FontStyle.Bold;
            _label.resizeTextForBestFit = true;
            _label.resizeTextMinSize = 12;
            _label.resizeTextMaxSize = 44;
            _label.raycastTarget = false;
            LocalisedLabel.Bind(_label, () => Loc.Text("outworks.jump_button", "JUMP"));
            Show(false);
            Resize();
        }

        // A child filling share of the button about its centre.
        private T Part<T>(string name, float share) where T : Graphic
        {
            var part = new GameObject(name, typeof(RectTransform));
            part.layer = gameObject.layer;
            var rect = (RectTransform)part.transform;
            rect.SetParent(transform, false);
            float inset = (1f - share) * .5f;
            rect.anchorMin = new Vector2(inset, inset);
            rect.anchorMax = new Vector2(1f - inset, 1f - inset);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return part.AddComponent<T>();
        }

        private void Update()
        {
            bool shown = _setup != null && _movement != null && _movement.isActiveAndEnabled && _movement.Jump != null &&
                         _setup.Encounters != null && _setup.Encounters.IsJumpFloor && _setup.Run != null &&
                         !_setup.Run.HasEnded && _setup.Choices != null && !_setup.Choices.IsOpen && _setup.Pause != null &&
                         !_setup.Pause.IsPlayerPaused;
            Show(shown);
            if (!shown)
                return;
            Resize();
            HeroJump jump = _movement.Jump;
            _ring.fillAmount = jump.ReadyShare;
            bool ready = jump.ChargesLeft > 0 && !jump.IsAirborne;
            _ring.color = ready ? Ready : Charging;
            _label.color = ready ? Ivory : Dim;
        }

        private void Show(bool shown)
        {
            if (_disc == null || _disc.enabled == shown)
                return;
            _ring.enabled = shown;
            _disc.enabled = shown;
            _label.enabled = shown;
        }

        // JumpRule.ButtonDp in the canvas's units: the screen's pixels a dp, over the canvas's pixels a unit.
        private void Resize()
        {
            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            float size = Mathf.Clamp(JumpRule.ButtonDp * JumpRule.PixelsPerDp(Screen.dpi) / scale, MinimumSize, MaximumSize);
            if (size == _size)
                return;
            _size = size;
            ((RectTransform)transform).sizeDelta = new Vector2(size, size);
            // The touch reaches to the ring's edge, and to the least a finger needs on a small one.
            float face = size * DiscShare;
            float reach = (Mathf.Max(size, HudLayout.TouchLeast) - face) * .5f;
            _disc.raycastPadding = new Vector4(-reach, -reach, -reach, -reach);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
                return;
            // docs/80 f1: the second tap of the one that closed a screen (CombatSetup.HoldsHudAfterThaw) is not a jump.
            if (_setup != null && _setup.HoldsHudAfterThaw)
                return;
            Press();
        }

        // A press on the shown button: the jump, or its refusal (HeroJump.Refused, telemetry's jump_refused). Nothing while it
        // is hidden. For tests too: the legacy Input cannot press a button.
        internal bool Press() => IsShown && _movement.TryJump(JumpSource.Button);

        private void OnDestroy() => PixelSpriteFactory.Destroy(_sprite);
    }
}
