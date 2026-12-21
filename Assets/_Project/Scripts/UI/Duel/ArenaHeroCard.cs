using System.Text;
using Cryptforge.Arena;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // One of the six heroes' cards on the arena's build page (docs/74 section 12, layout B: two across in the line chips'
    // columns, three rows), under the six heroes' table only. The hero stands in the forge's portrait niche on the left; on
    // the right its name, the character's own name and two tags - what it does and whether it fights near or far. A locked
    // hero stands in shade under a small padlock with "Locked" across the niche's foot, and where the run holds it its unlock
    // hint takes the lines under its name. The hint has a label of its own: a best fit does not shrink a <size> tag, which
    // is how the first grid cut it. Every rect is from the card's top-left; the sizes were reckoned with Arial's widths,
    // which the built-in font shares.
    internal sealed class ArenaHeroCard
    {
        public const int Columns = 2;
        public const float Width = 470f;
        public const float Height = 144f;
        public const float ColumnStep = 490f;
        public const float RowStep = 154f;

        private static readonly Color ReachTag = new Color32(150, 150, 165, 255);
        private static readonly Color LockedTag = new Color32(240, 140, 120, 255);
        private static readonly Color HintColour = new Color32(205, 200, 190, 255);
        // A locked hero's figure, in shade: a full silhouette (.17) sank into the locked plate's dark niche and showed no hero
        // at all, and a padlock over its middle hid what was left, so the padlock hangs in the niche's corner.
        private static readonly Color LockedShade = new Color(.46f, .45f, .56f, 1f);

        private const float TextLeft = 158f;
        private const float TextWidth = 290f;

        private readonly Text _name;
        private readonly Text _second;
        private readonly Text _hint;
        private readonly Image _padlock;
        private readonly Tag _role;
        private readonly Tag _reach;
        private readonly Tag _locked;

        private readonly struct Tag
        {
            private readonly Image _plate;
            private readonly Text _words;

            public Tag(ArenaUi ui, Transform card, string name, float x, float y, float width, float height, int size)
            {
                _plate = ui.Part(card, name, Color.white, ui.Tag);
                _plate.type = Image.Type.Sliced;
                ArenaUi.Place(_plate.rectTransform, x, y, width, height);
                _words = ui.Label(_plate.transform, name + " Label", size, TextAnchor.MiddleCenter, ArenaUi.Bright, FontStyle.Bold);
                ArenaUi.Stretch(_words.rectTransform, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            }

            public void Show(string words, Color colour)
            {
                _plate.gameObject.SetActive(words.Length > 0);
                _words.text = words;
                _plate.color = colour;
            }

            public string Words => _plate.gameObject.activeSelf ? _words.text : string.Empty;
        }

        public Image Picture { get; }

        // On a button of Width x Height, whose own label becomes the hero's name.
        public ArenaHeroCard(ArenaUi ui, Transform button, string name, Text label)
        {
            Image niche = ui.Painted
                ? ui.Part(button, name + " Niche", Color.white, ui.PortraitFrame)
                : ui.Part(button, name + " Niche", ArenaUi.Card, ui.White);
            if (ui.Painted)
                niche.type = Image.Type.Sliced;
            ArenaUi.Place(niche.rectTransform, 12f, 10f, 134f, 124f);
            Picture = ui.Part(button, name + " Portrait", Color.white);
            Picture.preserveAspect = true;
            ArenaUi.Place(Picture.rectTransform, 22f, 18f, 114f, 106f);
            _padlock = ui.Part(button, name + " Padlock", new Color(.8f, .8f, .84f, 1f), ui.Padlock);
            ArenaUi.Place(_padlock.rectTransform, 107f, 24f, 28f, 28f);
            _locked = new Tag(ui, button, name + " Locked", 27f, 100f, 104f, 28f, 19);

            _name = label;
            _name.fontStyle = FontStyle.Bold;
            _name.alignment = TextAnchor.MiddleLeft;
            ArenaUi.Place(_name.rectTransform, TextLeft, 8f, TextWidth, 43f);
            _second = ui.Label(button, name + " Second", 24, TextAnchor.MiddleLeft, ArenaUi.Muted);
            ArenaUi.Place(_second.rectTransform, TextLeft, 52f, TextWidth, 30f);
            _role = new Tag(ui, button, name + " Role", TextLeft, 92f, 141f, 34f, 21);
            _reach = new Tag(ui, button, name + " Reach", TextLeft + 149f, 92f, 141f, 34f, 21);
            _hint = ui.Label(button, name + " Hint", 22, TextAnchor.UpperLeft, HintColour);
            _hint.resizeTextMinSize = 18;
            ArenaUi.Place(_hint.rectTransform, TextLeft, 52f, TextWidth, 82f);
        }

        // hint: how to unlock it, for a locked hero the run holds; empty for any other, whose own name and tags show.
        public void Show(string name, string second, string role, Color roleColour, string reach, Sprite portrait, bool playable,
            string hint)
        {
            bool hinted = !playable && !string.IsNullOrEmpty(hint);
            _name.text = name;
            _name.color = playable ? ArenaUi.Bright : ArenaUi.Muted;
            _second.text = hinted ? string.Empty : second;
            _role.Show(hinted ? string.Empty : role, roleColour);
            _reach.Show(hinted ? string.Empty : reach, ReachTag);
            _hint.text = hinted ? hint : string.Empty;
            _locked.Show(playable ? string.Empty : ArenaText.Locked, LockedTag);
            _padlock.enabled = !playable;
            Picture.sprite = portrait;
            Picture.enabled = portrait != null;
            Picture.color = playable ? Color.white : LockedShade;
        }

        // A role's tag in the hero's own colour: gold steel, embers, blood, iron, the arc's blue, the woods.
        public static Color RoleColour(string heroId)
        {
            switch (heroId)
            {
                case ArenaRules.Vanguard: return new Color32(196, 150, 82, 255);
                case ArenaRules.Ilya: return new Color32(226, 110, 60, 255);
                case ArenaRules.Riftblade: return new Color32(200, 70, 90, 255);
                case ArenaRules.Bastion: return new Color32(120, 140, 170, 255);
                case ArenaRules.Voltwright: return new Color32(90, 170, 220, 255);
                case ArenaRules.Beaconkeeper: return new Color32(110, 180, 110, 255);
                default: return ReachTag;
            }
        }

        // Every word the card shows, a line each (for tests).
        public string Words
        {
            get
            {
                var words = new StringBuilder(_name.text);
                foreach (string line in new[] { _second.text, _role.Words, _reach.Words, _locked.Words, _hint.text })
                {
                    if (line.Length > 0)
                        words.Append('\n').Append(line);
                }
                return words.ToString();
            }
        }
    }
}
