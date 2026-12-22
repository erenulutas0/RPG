using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Trials;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The trial's goal on the HUD (docs/89): one small line at the left of the floor's clock, "Trial 143/250", gold once it is
    // met. Added by TrialService for a trial's run alone. Written again only as the goal moves; it takes no tap.
    [AddComponentMenu("")]
    public sealed class TrialHudView : MonoBehaviour
    {
        public const string LineName = "Trial Line";

        private CombatSetup _setup;
        private TrialService _service;
        private Text _label;
        private RectTransform _plate;
        private bool _underBoss;

        public string ShownText => _label != null ? _label.text : string.Empty;
        internal Text Label => _label;

        internal void Initialize(CombatSetup setup, TrialService service)
        {
            _setup = setup;
            _service = service;
        }

        // After every Awake: the HUD's parts stand.
        private void Start()
        {
            RectTransform area = null;
            foreach (AbilityButtonView button in FindObjectsByType<AbilityButtonView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button.gameObject.scene == gameObject.scene && button.Slot == 1)
                    area = button.transform.parent as RectTransform;
            }
            if (area == null)
                return;
            Text source = area.GetComponentInChildren<Text>(true);
            // Smoke behind the words, as wide as they are: they stand on the floor's art.
            Image plate = AchievementUi.Part(area, LineName + " Plate");
            plate.color = AchievementUi.Smoke;
            _plate = plate.rectTransform;
            _label = AchievementUi.Label(area, LineName, source != null ? source.font : null, TrialLayout.HudSize, TrialLayout.HudLeast,
                TextAnchor.MiddleLeft, AchievementUi.Bright, FontStyle.Bold);
            var rim = _label.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0f, 0f, 0f, .85f);
            rim.effectDistance = new Vector2(2f, -2f);
            _service.Progress.Changed += Write;
            Loc.Changed += Write;
            Write();
        }

        private void Write()
        {
            _label.text = TrialWords.Hud(_service.Progress);
            _label.color = _service.Progress.IsMet ? AchievementUi.Gold : AchievementUi.Bright;
            Stand();
        }

        private void Stand()
        {
            float top = _underBoss ? TrialLayout.HudTopUnderBoss : TrialLayout.HudTop;
            float words = Mathf.Min(_label.preferredWidth, TrialLayout.HudWidth - 2f * TrialLayout.HudPad);
            AchievementUi.Place(_plate, TrialLayout.HudLeft, top, words + 2f * TrialLayout.HudPad, TrialLayout.HudHeight);
            AchievementUi.Place(_label.rectTransform, TrialLayout.HudLeft + TrialLayout.HudPad, top,
                TrialLayout.HudWidth - 2f * TrialLayout.HudPad, TrialLayout.HudHeight);
        }

        // Beside the clock, which gives the band under the panel to a boss's name (FloorClockView).
        private void LateUpdate()
        {
            if (_label == null)
                return;
            bool underBoss = _setup.Encounters.GateBoss != null;
            if (underBoss == _underBoss)
                return;
            _underBoss = underBoss;
            Stand();
        }

        private void OnDestroy()
        {
            if (_label == null)
                return;
            Loc.Changed -= Write;
            _service.Progress.Changed -= Write;
        }
    }
}
