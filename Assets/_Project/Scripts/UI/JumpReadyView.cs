using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // docs/65 B4a: the jump's ready cue (JumpReadyCue) - a small warm glow on the floor under the hero's feet, lit while the
    // jump's charge waits and the hero stands on a floor that jumps, swelling once as the charge comes back, dark through
    // the recharge and in the air. For the double tap as for the button (the owner's S23 session: 21 of 25 refused presses
    // fell in the cooldown), on docs/62 section 13's court probe and on the open map alike; no text. It lies on the floor
    // as the contact shadow does (GroundedSorting.AttachFloor), so the foundry's depth pass lifts it onto the ground in
    // play. Presentation only; nothing per frame allocates.
    [DefaultExecutionOrder(102)]
    public sealed class JumpReadyView : MonoBehaviour
    {
        internal const string CueName = "Jump Ready";
        private const int Texels = 64;
        private static readonly Color Glow = new Color(1f, .86f, .52f, 1f);

        private readonly JumpReadyCue _cue = new JumpReadyCue();
        private CombatSetup _setup;
        private HeroMovementInput _movement;
        private Health _hero;
        private SpriteRenderer _renderer;
        private Sprite _sprite;
        private float _shownScale = -1f;

        // For tests and captures: whether it is lit, its alpha and size now, and the swells there have been.
        public bool IsLit => _renderer != null && _renderer.enabled;
        public float ShownAlpha => _cue.Alpha;
        public float ShownScale => _cue.Scale;
        public int Swells => _cue.Swells;
        internal SpriteRenderer Renderer => _renderer;

        internal void Initialize(CombatSetup setup, HeroMovementInput movement)
        {
            _setup = setup;
            _movement = movement;
            _hero = movement != null ? movement.GetComponent<Health>() : null;
            if (movement == null)
                return;
            var cue = new GameObject(CueName);
            cue.transform.SetParent(movement.transform, false);
            _renderer = cue.AddComponent<SpriteRenderer>();
            _sprite = PixelSpriteFactory.CreateSprite(Ring(), "Jump Ready Glow", PixelSpriteFactory.Centre, Texels);
            _sprite.texture.filterMode = FilterMode.Bilinear;
            _renderer.sprite = _sprite;
            var arena = FindFirstObjectByType<ArenaView>();
            _renderer.sharedMaterial = SharedSpriteMaterial.For(arena);
            // Over the contact shadows and the ability's ring (the ground effects' rank), under every body.
            int order = (arena != null ? arena.GroundEffectSortingOrder : 0) + 1;
            _renderer.sortingOrder = order;
            GroundedSorting.AttachFloor(cue.transform, _renderer, _renderer.sortingLayerID, order);
            _renderer.enabled = false;
            Refresh(0f);
        }

        private void LateUpdate() => Refresh(Time.unscaledDeltaTime);

        internal void Refresh(float deltaTime)
        {
            HeroJump jump = _movement != null ? _movement.Jump : null;
            if (_renderer == null || jump == null)
                return;
            EncounterController encounters = _setup.Encounters;
            bool shown = encounters != null && encounters.IsJumpFloor && _setup.Run != null && !_setup.Run.HasEnded &&
                         (_hero == null || _hero.IsAlive);
            _cue.Step(jump.ChargesLeft, jump.IsAirborne, shown, deltaTime);
            if (_renderer.enabled != _cue.IsLit)
                _renderer.enabled = _cue.IsLit;
            if (!_cue.IsLit)
                return;
            Color colour = Glow;
            colour.a = _cue.Alpha;
            _renderer.color = colour;
            if (_cue.Scale != _shownScale)
            {
                _shownScale = _cue.Scale;
                // The glow lies on the floor: a circle of JumpRule.ReadyRadius, half as tall as wide on the screen.
                float width = 2f * JumpRule.ReadyRadius * _cue.Scale;
                _renderer.transform.localScale = new Vector3(width, ArenaFloor.WorldY(width), 1f);
            }
        }

        // A soft ring a sprite unit across: a bright rim inside its edge, a faint fill within.
        private static PixelCanvas Ring()
        {
            var canvas = new PixelCanvas(Texels, Texels);
            float centre = (Texels - 1) * .5f;
            for (int y = 0; y < Texels; y++)
                for (int x = 0; x < Texels; x++)
                {
                    float dx = (x - centre) / centre, dy = (y - centre) / centre;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float rim = Mathf.Exp(-((d - .78f) / .1f) * ((d - .78f) / .1f));
                    float fill = d < .78f ? .22f * (1f - d / .78f) : 0f;
                    float alpha = Mathf.Clamp01(rim + fill);
                    if (d > 1f)
                        alpha = 0f;
                    canvas.Set(x, y, new Rgba(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f)));
                }
            return canvas;
        }

        private void OnDestroy() => PixelSpriteFactory.Destroy(_sprite);
    }
}
