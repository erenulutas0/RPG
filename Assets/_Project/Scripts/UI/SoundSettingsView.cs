using Cryptforge.Localisation;
using Cryptforge.Sound;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The pause screen's sound row (docs/85, development/sound.txt): "Sound: on" on the left, the volume's step on the right,
    // a tap each. Two buttons on the language toggle's plate, its words and look; SoundRuntime keeps the choice.
    public sealed class SoundSettingsView : MonoBehaviour
    {
        public const string ObjectName = "Sound Row";
        private const float Between = 24f;

        private Button _switch;
        private Button _volume;
        private Text _switchLabel;
        private Text _volumeLabel;
        private bool _inputEnabled = true;

        public Button Switch => _switch;
        public Button Volume => _volume;
        public string SwitchText => _switchLabel.text;
        public string VolumeText => _volumeLabel.text;

        public static string SwitchCaption() => SoundRuntime.IsOn
            ? Loc.Text("settings.sound_on", "Sound: on")
            : Loc.Text("settings.sound_off", "Sound: off");

        public static string VolumeCaption() =>
            Loc.Format("settings.volume", "Volume: {percent}%", ("percent", SoundRuntime.VolumePercent.ToString(Loc.Numbers)));

        // The row under parent, placed by the rect given; its words in labelStyle's font, style and colour at fontSize.
        public static SoundSettingsView Create(RectTransform parent, Text labelStyle, int fontSize, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var root = new GameObject(ObjectName, typeof(RectTransform));
            root.layer = parent.gameObject.layer;
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            var view = root.AddComponent<SoundSettingsView>();
            view._switch = Half(rect, "Sound Switch", 0f, .5f, 0f, -Between / 2f, labelStyle, fontSize, out view._switchLabel);
            view._volume = Half(rect, "Sound Volume", .5f, 1f, Between / 2f, 0f, labelStyle, fontSize, out view._volumeLabel);
            LocalisedLabel.Bind(view._switchLabel, SwitchCaption);
            LocalisedLabel.Bind(view._volumeLabel, VolumeCaption);
            view._switch.onClick.AddListener(view.OnSwitch);
            view._volume.onClick.AddListener(view.OnVolume);
            view.Refresh();
            return view;
        }

        private static Button Half(RectTransform parent, string name, float left, float right, float leftInset, float rightInset,
            Text labelStyle, int fontSize, out Text label)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            root.layer = parent.gameObject.layer;
            var rect = (RectTransform)root.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 1f);
            rect.offsetMin = new Vector2(leftInset, 0f);
            rect.offsetMax = new Vector2(rightInset, 0f);
            Button button = root.GetComponent<Button>();
            button.targetGraphic = root.GetComponent<Image>();
            LanguageToggleView.PaintPlate(button);

            var labelObject = new GameObject(name + " Label", typeof(RectTransform));
            labelObject.layer = root.layer;
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(24f, 10f);
            labelRect.offsetMax = new Vector2(-24f, -10f);
            label = labelObject.AddComponent<Text>();
            label.font = labelStyle.font;
            label.fontStyle = labelStyle.fontStyle;
            label.color = labelStyle.color;
            label.fontSize = fontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = fontSize / 2;
            label.resizeTextMaxSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            return button;
        }

        // The owning view's input gate: its delay after opening.
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            Refresh();
        }

        private void OnSwitch()
        {
            SoundRuntime.SetOn(!SoundRuntime.IsOn);
            Refresh();
        }

        private void OnVolume()
        {
            SoundRuntime.SetVolume(SoundVolume.Next(SoundRuntime.VolumePercent));
            Refresh();
        }

        private void Refresh()
        {
            _switchLabel.text = SwitchCaption();
            _volumeLabel.text = VolumeCaption();
            _switch.interactable = _inputEnabled;
            // Nothing to turn down while it is off.
            _volume.interactable = _inputEnabled && SoundRuntime.IsOn;
        }
    }
}
