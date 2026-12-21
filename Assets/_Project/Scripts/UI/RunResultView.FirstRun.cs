using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The first result a new player sees points at one of its two buttons and says why (development/first-run.txt): the Forge
    // when it can do something with what the player already holds, another run otherwise (FirstRunPointer). A line inside the
    // button under its own word and a gold rule breathing round it; the other button, the offer and the taps are what they
    // were. Once a profile, shown on a death and on a return alike; nothing on it speaks of the video or the store (docs/58).
    public sealed partial class RunResultView
    {
        public const string PointerName = "First Run Pointer";
        private const float PointerRule = 4f;
        private const float PointerOutset = 4f;
        private const float PointerPeriod = 1.8f;
        private const int PointerSize = 28;
        private const int PointerMinSize = 22;
        // The button's word keeps the upper part of the button, the reason the lower (shares of its height).
        private const float PointerWordFoot = .42f;
        private const float PointerReasonFoot = .12f;
        private static readonly Color PointerGold = new Color32(238, 191, 108, 255);

        private FirstRunAdvice _advice;
        private CanvasGroup _pointer;
        private Text _pointerReason;

        // For tests and captures: whether the pointer stands, what it names, and its parts.
        public bool ShowsPointer => _pointer != null;
        internal FirstRunAdvice Advice => _advice;
        internal Text PointerReason => _pointerReason;
        internal Button PointedButton => _pointer == null ? null : _advice.PointsAtForge ? _forgeButton : _restartButton;

        private void PointFirstRun()
        {
            FirstRunRecord record = _setup.FirstRun != null ? _setup.FirstRun.Record : null;
            if (record == null || _pointer != null || !record.IsOwed(FirstRunRecord.AfterRun))
                return;
            HeroDefinition hero = _setup.Hero != null ? _setup.Hero : _heroDefinition;
            _advice = FirstRunPointer.For(_setup.Profile, _setup.Relics, _setup.Anvil, hero.Id, slot => hero.SkillAt(slot) != null,
                _setup.HeroWeapon != null ? _setup.HeroWeapon.Id : null);
            BuildPointer(_advice.PointsAtForge ? _forgeButton : _restartButton,
                _advice.PointsAtForge ? _forgeButtonLabel : _restartLabel, hero);
            record.MarkShown(FirstRunRecord.AfterRun, FirstRunPointer.IdOf(_advice.Step));
        }

        private string ReasonFor(HeroDefinition hero)
        {
            switch (_advice.Step)
            {
                case FirstRunStep.Equip:
                    return Loc.Format("first_run.next_equip", "{0}: ready to equip", _setup.ItemDisplayName(_advice.Id));
                case FirstRunStep.Relic:
                    RelicOption relic = _setup.Relics.NextUnlock;
                    return Loc.Format("first_run.next_forge", "Your gold can forge this now: {0}",
                        relic != null ? relic.DisplayName : string.Empty);
                case FirstRunStep.Skill:
                    return Loc.Format("first_run.next_forge", "Your gold can forge this now: {0}",
                        AbilityText.Name(hero.SkillAt(_advice.Slot)));
                case FirstRunStep.Strike:
                    return Loc.Format("first_run.next_strike", "Your gold can upgrade this now: {0}", _setup.HeroWeapon.DisplayName);
                default:
                    return Loc.Text("first_run.next_retry", "Best next step: another run");
            }
        }

        private void BuildPointer(Button button, Text word, HeroDefinition hero)
        {
            RectTransform wordRect = word.rectTransform;
            wordRect.anchorMin = new Vector2(wordRect.anchorMin.x, PointerWordFoot);

            var reason = new GameObject(PointerName + " Reason", typeof(RectTransform));
            reason.layer = button.gameObject.layer;
            var rect = (RectTransform)reason.transform;
            rect.SetParent(button.transform, false);
            rect.anchorMin = new Vector2(.05f, PointerReasonFoot);
            rect.anchorMax = new Vector2(.95f, PointerWordFoot);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _pointerReason = reason.AddComponent<Text>();
            _pointerReason.font = word.font;
            _pointerReason.fontSize = PointerSize;
            _pointerReason.resizeTextForBestFit = true;
            _pointerReason.resizeTextMinSize = PointerMinSize;
            _pointerReason.resizeTextMaxSize = PointerSize;
            _pointerReason.color = PointerGold;
            _pointerReason.alignment = TextAnchor.MiddleCenter;
            _pointerReason.horizontalOverflow = HorizontalWrapMode.Wrap;
            _pointerReason.verticalOverflow = VerticalWrapMode.Truncate;
            _pointerReason.raycastTarget = false;
            LocalisedLabel.Bind(_pointerReason, () => ReasonFor(hero));

            var frame = new GameObject(PointerName, typeof(RectTransform));
            frame.layer = button.gameObject.layer;
            rect = (RectTransform)frame.transform;
            rect.SetParent(button.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-PointerOutset, -PointerOutset);
            rect.offsetMax = new Vector2(PointerOutset, PointerOutset);
            _pointer = frame.AddComponent<CanvasGroup>();
            _pointer.blocksRaycasts = false;
            _pointer.interactable = false;
            Rule(rect, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, PointerRule));
            Rule(rect, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, PointerRule));
            Rule(rect, Vector2.zero, new Vector2(0f, 1f), new Vector2(PointerRule, 0f));
            Rule(rect, new Vector2(1f, 0f), Vector2.one, new Vector2(PointerRule, 0f));
        }

        private static void Rule(RectTransform frame, Vector2 from, Vector2 to, Vector2 thickness)
        {
            var side = new GameObject("Rule", typeof(RectTransform));
            side.layer = frame.gameObject.layer;
            var rect = (RectTransform)side.transform;
            rect.SetParent(frame, false);
            rect.anchorMin = from;
            rect.anchorMax = to;
            rect.pivot = (from + to) * .5f;
            rect.sizeDelta = thickness;
            rect.anchoredPosition = Vector2.zero;
            Image image = side.AddComponent<Image>();
            image.color = PointerGold;
            image.raycastTarget = false;
        }

        // Never dark, so the pointed button reads at a glance at any moment.
        private void BreathePointer()
        {
            if (_pointer != null)
                _pointer.alpha = .7f + .3f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / PointerPeriod);
        }

        // The pointed button tapped: the player took the step.
        private void FollowPointer(bool forge)
        {
            if (_pointer != null && forge == _advice.PointsAtForge)
                _setup.FirstRun.Record.MarkLearned(FirstRunRecord.AfterRun, FirstRunPointer.IdOf(_advice.Step));
        }
    }
}
