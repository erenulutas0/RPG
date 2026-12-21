using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The floor's clock, said under the top panel (HordeClock; the owner, 2026-10-26: "Sürü bassın", five minutes a
    // floor). It counts down to the overrun in parchment, turns ember for the last LastMinuteSeconds with a beat on every
    // second, and once the floor is overrun counts up in red - "OVERRUN +0:12" - beating harder, so the player knows the
    // horde is growing and why. Shown only while a horde runs: hidden in the finale, on the walk up after the gate and on
    // floors without one. While the room before the gate holds for the floor's clock it says when the gate opens instead,
    // unless the floor is overrun. When the gate boss stands, its name and bar take the band under the panel and the clock
    // steps below them. RunHud adds it; it builds its label in code on the HUD's safe area, so the scene does not change.
    public sealed class FloorClockView : MonoBehaviour
    {
        public const float LastMinuteSeconds = 60f;
        // On the 1080-wide canvas, centred, 64 tall, from the safe area's top: under the top surface (to 252), or under
        // the boss readout (name 265-307, bar 313-327) while the gate boss stands.
        public const float Top = 262f;
        public const float TopUnderBoss = 338f;
        private const float BeatSeconds = .35f;
        private const float WarningGrowth = .08f;
        private const float OverrunGrowth = .16f;
        private static readonly Color Parchment = new Color(.96f, .9f, .78f, 1f);
        private static readonly Color Ember = new Color(1f, .55f, .22f, 1f);
        private static readonly Color Overrun = new Color(1f, .27f, .2f, 1f);
        private static readonly Color Flare = new Color(1f, .86f, .62f, 1f);
        private CombatSetup _setup;
        private EncounterController _encounters;
        private PrototypeTextDefinition _text;
        private Text _label;
        private Outline _outline;
        // The whole second the label says, and in which mode; the string is rebuilt only when either moves.
        private int _shownSecond = -1;
        private bool _shownOverrun;
        private bool _shownGate;
        private bool _underBoss;
        private float _beatStart = -1f;
        // docs/62 P0a's Outworks (and docs/65 B4b's open phase): the label says the Bell's count, or that it has rung, while
        // the phase runs.
        private bool _shownOutworks;
        private bool _shownBell;
        // docs/67: the danger's rank the label says (FloorDanger.Level); 0 without the lever.
        private int _shownRank;

        // For tests and for anything that wants to read what the player is being shown.
        public bool IsShown => _label != null && _label.gameObject.activeSelf;
        public string ShownText => _label != null ? _label.text : string.Empty;
        public bool IsOverrunShown => IsShown && _shownOverrun;
        public bool IsGateShown => IsShown && _shownGate;
        public bool IsUnderBoss => _underBoss;
        public Color ShownColor => _label != null ? _label.color : Color.clear;
        public bool IsBeating => _beatStart >= 0f;
        // docs/67: the danger's rank the label shows past the knee (0 without the lever or before it).
        public int ShownDangerRank => IsShown && _shownOverrun ? _shownRank : 0;

        // The band behind the words; null without development/hud-clear.txt.
        public WordsPlate Plate { get; private set; }

        // style is the compact gold count: the clock shares its font and layer, and sits on the same safe area.
        internal void Initialize(CombatSetup setup, EncounterController encounters, PrototypeTextDefinition text, Text style)
        {
            _setup = setup; _encounters = encounters; _text = text;
            var labelObject = new GameObject("Floor Clock", typeof(RectTransform));
            labelObject.layer = style.gameObject.layer;
            var rect = (RectTransform)labelObject.transform;
            rect.SetParent(style.rectTransform.parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -Top);
            rect.sizeDelta = new Vector2(420f, 64f);
            _label = labelObject.AddComponent<Text>();
            _label.font = style.font;
            _label.fontSize = 44;
            _label.fontStyle = FontStyle.Bold;
            _label.resizeTextForBestFit = true;
            _label.resizeTextMinSize = 28;
            _label.resizeTextMaxSize = 44;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.horizontalOverflow = HorizontalWrapMode.Wrap;
            _label.verticalOverflow = VerticalWrapMode.Truncate;
            _label.raycastTarget = false;
            _label.color = Parchment;
            // The clock stands on the floor's art, not on a panel: a dark rim keeps it legible over lava and stone.
            _outline = labelObject.AddComponent<Outline>();
            _outline.effectColor = new Color(0f, 0f, 0f, .85f);
            _outline.effectDistance = new Vector2(2f, -2f);
            // The rim alone lets a pale flagstone or an enemy's bar through (the audit of 2026-12-17): a smoked band behind the
            // words, behind development/hud-clear.txt.
            if (DevelopmentStart.HudClear())
            {
                HudArtView art = FindFirstObjectByType<HudArtView>();
                Plate = WordsPlate.Behind(_label, "Floor Clock Plate", art != null && art.Art != null ? art.Art.BossNamePlate : null);
            }
            labelObject.SetActive(false);
            Loc.Changed += Rewrite;
            Refresh();
        }

        // The language changed: the next Update writes the same second in the new words (no beat: -2 is no second shown).
        private void Rewrite()
        {
            if (_shownSecond >= 0)
                _shownSecond = -2;
        }

        private void OnDestroy() => Loc.Changed -= Rewrite;

        private void Update()
        {
            if (_label == null)
                return;
            Refresh();
            Beat();
        }

        private void Refresh()
        {
            bool shown = _encounters != null && _encounters.IsHordeActive && _setup.Run != null && !_setup.Run.HasEnded;
            if (_label.gameObject.activeSelf != shown)
                _label.gameObject.SetActive(shown);
            if (!shown)
            {
                _shownSecond = -1;
                return;
            }

            bool underBoss = _encounters.GateBoss != null;
            if (underBoss != _underBoss)
            {
                _underBoss = underBoss;
                _label.rectTransform.anchoredPosition = new Vector2(0f, -(underBoss ? TopUnderBoss : Top));
            }

            // docs/62 P0a: while the Outworks phase runs the clock counts down to its Bell, then says it has rung, in ember
            // and without the beat; the floor's own clock takes over from the first hall, written afresh. docs/65 B4b's open
            // phase the same, from its own Bell (2:40), until its stair is held; the boss room's clock is the floor's again.
            bool outworks = _encounters.IsInOutworks;
            if (outworks || _encounters.IsInOpenMap)
            {
                bool rung = outworks ? _encounters.Outworks.BellRung : _encounters.OpenPhase.BellRung;
                float bellSeconds = outworks ? _encounters.Outworks.BellSeconds : _encounters.OpenPhase.BellSeconds;
                float phaseSeconds = outworks ? _encounters.Outworks.Seconds : _encounters.OpenPhase.Seconds;
                int left = rung ? 0 : Mathf.CeilToInt(Mathf.Max(0f, bellSeconds - phaseSeconds));
                if (_shownOutworks && rung == _shownBell && left == _shownSecond)
                    return;
                _shownOutworks = true;
                _shownBell = rung;
                _shownSecond = left;
                _shownGate = false;
                _shownOverrun = false;
                _beatStart = -1f;
                _label.rectTransform.localScale = Vector3.one;
                _label.text = rung
                    ? Loc.Text("outworks.bell_rung", "THE BELL - Reach the stair")
                    : string.Format(Loc.Numbers, Loc.Text("outworks.bell_in_format", "Bell in {0}:{1:00}"), left / 60, left % 60);
                _label.color = Ember;
                return;
            }
            if (_shownOutworks)
            {
                _shownOutworks = false;
                _shownSecond = -1;
            }

            // docs/67's lever (development/progression.txt): the clock the danger reads - held from the gate's opening - and,
            // past the knee, its rank in place of the overrun's word ("DANGER 5 +1:12"), in a red that deepens with the rank.
            // Without the lever the danger is null and the clock is the floor's, as before.
            FloorDanger danger = _encounters.FloorDangerCurve;
            float clock = danger != null ? _encounters.DangerSeconds : _encounters.FloorClockSeconds;
            bool overrun = danger != null ? danger.IsPastKnee(clock) : HordeClock.IsOvertime(clock);
            int rank = danger != null ? danger.Level(clock) : 0;
            // An overrun floor says so in red and beats, whatever else holds it: the overrun is what the player must see.
            bool gate = !overrun && _encounters.IsHoldingForGate;
            int second = gate ? Mathf.CeilToInt(_encounters.GateOpensIn)
                : danger != null && overrun ? (int)danger.PastKnee(clock) : HordeClock.ShownSecond(clock);
            if (second == _shownSecond && overrun == _shownOverrun && gate == _shownGate && rank == _shownRank)
                return;
            _shownRank = rank;
            if (gate)
            {
                // The gate's own count, in ember and without the beat: a wait, not a warning.
                _shownSecond = second;
                _shownOverrun = false;
                _shownGate = true;
                _beatStart = -1f;
                _label.rectTransform.localScale = Vector3.one;
                _label.text = string.Format(Loc.Numbers, _text.GateOpensFormat, second / 60, second % 60);
                _label.color = Ember;
                return;
            }
            // The floor clock taking over from the gate's count is its first showing too, not a new second of the warning
            // (the 2026-11-04 render review's first finding: a gate held past 4:00 would beat as it opened).
            bool afterGate = _shownGate;
            _shownGate = false;
            bool lastMinute = !overrun && HordeClock.Remaining(clock) <= LastMinuteSeconds;
            // A beat on each new second of the last minute and of the overrun, not on the label's first showing.
            if (_shownSecond >= 0 && !afterGate && (overrun || lastMinute))
                _beatStart = Time.unscaledTime;
            _shownSecond = second;
            _shownOverrun = overrun;
            _label.text = danger != null && overrun
                ? string.Format(Loc.Numbers, Loc.Text("progression.danger_format", "DANGER {0} +{1}:{2:00}"), rank, second / 60, second % 60)
                : string.Format(Loc.Numbers, overrun ? _text.OverrunFormat : _text.FloorClockFormat, second / 60, second % 60);
            if (_beatStart < 0f)
                _label.color = Rest(overrun, lastMinute);
        }

        private Color Rest(bool overrun, bool lastMinute) =>
            overrun ? DangerColour(_encounters != null ? _encounters.FloorDangerCurve : null, _shownRank) : lastMinute ? Ember : Parchment;

        // docs/67: past the knee the overrun's red, deepening towards violet over the next DeepRanks ranks; without the lever
        // the overrun's red alone.
        private const int DeepRanks = 5;
        private static readonly Color Deep = new Color(.72f, .22f, 1f, 1f);

        private static Color DangerColour(FloorDanger danger, int rank)
        {
            if (danger == null)
                return Overrun;
            return Color.Lerp(Overrun, Deep, Mathf.Clamp01((rank - danger.InTimeLevels) / (float)DeepRanks));
        }

        // Unscaled time, so the beat finishes behind an open choice instead of freezing half-swollen.
        private void Beat()
        {
            if (_beatStart < 0f)
                return;
            bool lastMinute = !_shownOverrun && HordeClock.Remaining(_encounters.FloorClockSeconds) <= LastMinuteSeconds;
            float t = (Time.unscaledTime - _beatStart) / BeatSeconds;
            if (t >= 1f)
            {
                _beatStart = -1f;
                _label.rectTransform.localScale = Vector3.one;
                _label.color = Rest(_shownOverrun, lastMinute);
                return;
            }
            float swell = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            float scale = 1f + (_shownOverrun ? OverrunGrowth : WarningGrowth) * swell;
            _label.rectTransform.localScale = new Vector3(scale, scale, 1f);
            _label.color = Color.Lerp(Rest(_shownOverrun, lastMinute), Flare, swell * (_shownOverrun ? .6f : .4f));
        }
    }
}
