using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The achievements' pictures (ArtDirection 2026-12-17 achievements-ui): a frame a tier and the well under it from
    // Resources/Achievements, the game's own icon in the well (AchievementIcons), the forge's stud where an achievement has
    // none, and a padlock on one not earned yet. One of these a view; the sprites are the game's, and only the grey twins of
    // the locked ones' icons are made (AchievementGreyIcons), for the view that shows such to dispose of.
    internal sealed class AchievementBadgeArt : System.IDisposable
    {
        internal const string Folder = "Achievements/";
        // How much of the badge an icon's square takes. The skills' and relics' are painted on a navy square with a margin of
        // its own: it fills the well and its corners go under the frame. A card's icon is cut out and drawn to its edges.
        internal const float PaintedShare = .58f;
        internal const float CutOutShare = .46f;
        internal const float StudShare = .34f;

        private readonly CombatSetup _setup;
        private readonly UpgradeIconSet _icons;
        private readonly RelicForgeView _forge;
        private readonly Sprite _stud;
        private readonly AchievementGreyIcons _greys = new AchievementGreyIcons();
        private readonly Sprite[] _frames = new Sprite[(int)AchievementTier.Secret + 1];

        // The painted screens' plates and cards, for the views round the badges; null without them.
        internal ScreenArtSet Screens { get; }
        internal Sprite Well { get; }
        internal Sprite Lock { get; }
        // A white disc: the count of new ones, the "+N" medallion.
        internal Sprite Dot { get; }

        internal AchievementBadgeArt(CombatSetup setup)
        {
            _setup = setup;
            var choices = Object.FindFirstObjectByType<RunChoiceView>(FindObjectsInactive.Include);
            _icons = choices != null ? choices.IconSet : null;
            _forge = Object.FindFirstObjectByType<RelicForgeView>(FindObjectsInactive.Include);
            var screens = Object.FindFirstObjectByType<ScreenArtView>(FindObjectsInactive.Include);
            Screens = screens != null && screens.Art != null && screens.Art.IsValid ? screens.Art : null;
            _stud = Screens != null ? Screens.Seal : null;
            _frames[(int)AchievementTier.Easy] = Resources.Load<Sprite>(Folder + "Badge_Iron");
            _frames[(int)AchievementTier.Medium] = Resources.Load<Sprite>(Folder + "Badge_Brass");
            _frames[(int)AchievementTier.Hard] = Resources.Load<Sprite>(Folder + "Badge_EmberGold");
            _frames[(int)AchievementTier.Secret] = Resources.Load<Sprite>(Folder + "Badge_Quicksilver");
            Well = Resources.Load<Sprite>(Folder + "Badge_Well");
            Lock = Resources.Load<Sprite>(Folder + "Badge_Lock");
            Dot = Resources.Load<Sprite>(Folder + "Dot");
        }

        // The cards' own icons (weapons, stats), for the views that show a thing itself (RunResultView.Goals.cs).
        internal UpgradeIconSet Icons => _icons;

        internal Sprite Frame(AchievementTier tier) => _frames[(int)tier];

        internal Sprite Grey(Sprite icon) => _greys.Of(icon);

        public void Dispose() => _greys.Dispose();

        internal Sprite Icon(string achievementId, out float share)
        {
            return CardIcon(AchievementIcons.IconOf(achievementId), out share);
        }

        // The same by the icon's own id (a skill, a weapon, a card or a relic).
        internal Sprite CardIcon(string id, out float share)
        {
            Sprite icon = IconFor(id, out bool painted);
            share = icon == null ? StudShare : painted ? PaintedShare : CutOutShare;
            return icon != null ? icon : _stud;
        }

        private Sprite IconFor(string id, out bool painted)
        {
            painted = false;
            if (id == null)
                return null;
            if (id.StartsWith("ability_", System.StringComparison.Ordinal))
            {
                painted = true;
                foreach (HeroDefinition hero in _setup.Heroes)
                {
                    for (int slot = 1; hero != null && slot <= 3; slot++)
                    {
                        AbilityDefinition skill = hero.SkillAt(slot);
                        if (skill != null && skill.Id == id)
                            return skill.Icon;
                    }
                }
                return null;
            }
            if (id.StartsWith("relic_", System.StringComparison.Ordinal))
            {
                painted = true;
                return _forge != null ? _forge.RelicIcon(id) : null;
            }
            return _icons != null ? _icons.CardIconFor(id) : null;
        }
    }

    // One badge: the well, the icon in it, the tier's frame over the icon's corners and the padlock over the well's foot. No
    // part takes a tap.
    internal sealed class AchievementBadge
    {
        // The padlock's square and its centre's height, as shares of the badge.
        internal const float LockShare = .19f;
        internal const float LockCentre = .235f;
        // Not earned: the iron frame gone dark, its icon grey and dimmed.
        internal static readonly Color LockedFrame = new Color(.55f, .56f, .62f, 1f);
        internal static readonly Color LockedIcon = new Color(.59f, .6f, .635f, .85f);

        internal RectTransform Root { get; }
        internal Image Well { get; }
        internal Image Frame { get; }
        internal Image Icon { get; }
        internal Image Lock { get; }

        internal AchievementBadge(Transform parent, string name)
        {
            Well = AchievementUi.Part(parent, name);
            Root = Well.rectTransform;
            Icon = AchievementUi.Part(Root, name + " Icon");
            Icon.preserveAspect = true;
            Frame = AchievementUi.Part(Root, name + " Frame");
            AchievementUi.Stretch(Frame.rectTransform, 0f, 0f, 0f, 0f);
            Lock = AchievementUi.Part(Root, name + " Lock");
            Lock.preserveAspect = true;
            Square(Lock.rectTransform, LockCentre, LockShare);
        }

        internal void Show(AchievementBadgeArt art, string id, AchievementTier tier, bool earned, bool hidden = false)
        {
            Dress(art, art.Icon(id, out float share), share, tier, earned, hidden);
            Lock.sprite = art.Lock;
            Lock.enabled = !earned && Lock.sprite != null;
        }

        // A badge about something else than an achievement (the trial stamps, docs/89): the icon by its own id, no padlock.
        internal void ShowIcon(AchievementBadgeArt art, string iconId, AchievementTier tier, bool earned = true)
        {
            Dress(art, art.CardIcon(iconId, out float share), share, tier, earned, false);
            Lock.enabled = false;
        }

        // The frame and its well alone, for words of the caller's own in them.
        internal void ShowEmpty(AchievementBadgeArt art, AchievementTier tier, bool earned)
        {
            Dress(art, null, 0f, tier, earned, true);
            Lock.enabled = false;
        }

        private void Dress(AchievementBadgeArt art, Sprite icon, float share, AchievementTier tier, bool earned, bool hidden)
        {
            Well.sprite = art.Well;
            Frame.sprite = art.Frame(earned ? tier : AchievementTier.Easy);
            Frame.color = earned ? Color.white : LockedFrame;
            Icon.sprite = hidden ? null : earned ? icon : art.Grey(icon);
            Square(Icon.rectTransform, .5f, share);
            Icon.enabled = Icon.sprite != null;
            Icon.color = earned ? Color.white : LockedIcon;
        }

        private static void Square(RectTransform rect, float centre, float share)
        {
            rect.anchorMin = new Vector2(.5f - share / 2f, centre - share / 2f);
            rect.anchorMax = new Vector2(.5f + share / 2f, centre + share / 2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    // The parts the achievements' four views are built of, and the colours they share.
    internal static class AchievementUi
    {
        internal static readonly Color Gold = new Color32(238, 191, 108, 255);
        internal static readonly Color Bright = new Color32(240, 234, 220, 255);
        internal static readonly Color Muted = new Color32(163, 167, 183, 255);
        internal static readonly Color Teal = new Color32(137, 213, 180, 255);
        internal static readonly Color Ember = new Color32(255, 140, 72, 255);
        internal static readonly Color Smoke = new Color(.07f, .06f, .09f, .9f);
        internal static readonly Color Dot = new Color32(204, 78, 34, 255);

        internal static Color TierColour(AchievementTier tier) => tier switch
        {
            AchievementTier.Medium => Gold,
            AchievementTier.Hard => Ember,
            AchievementTier.Secret => new Color32(140, 222, 222, 255),
            _ => Muted
        };

        internal static string Coloured(string text, Color colour) =>
            "<color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">" + text + "</color>";

        internal static Image Part(Transform parent, string name)
        {
            var part = new GameObject(name, typeof(RectTransform), typeof(Image));
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            var image = part.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        // A label that shrinks to least before it would lose a word.
        internal static Text Label(Transform parent, string name, Font font, int size, int least, TextAnchor alignment, Color colour,
            FontStyle style = FontStyle.Normal)
        {
            var labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            labelObject.layer = parent.gameObject.layer;
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.GetComponent<Text>();
            label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontStyle = style;
            label.fontSize = size;
            label.resizeTextForBestFit = least < size;
            label.resizeTextMinSize = least;
            label.resizeTextMaxSize = size;
            label.alignment = alignment;
            label.color = colour;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = true;
            label.raycastTarget = false;
            return label;
        }

        // The width a line takes at the label's full size.
        internal static float WidthOf(Text label, string line)
        {
            TextGenerationSettings settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.fontSize = label.fontSize;
            float scale = label.pixelsPerUnit > 0f ? label.pixelsPerUnit : 1f;
            return label.cachedTextGeneratorForLayout.GetPreferredWidth(line, settings) / scale;
        }

        internal static void Dress(Image image, Sprite sprite, Color plain)
        {
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = sprite != null ? Color.white : plain;
        }

        // A button on the forge's painted plates; primary for a chosen filter.
        internal static void Paint(Button button, ScreenArtSet screens, bool primary)
        {
            var image = (Image)button.targetGraphic;
            Dress(image, screens == null ? null : primary ? screens.Primary : screens.Secondary,
                primary ? new Color(.46f, .34f, .16f, 1f) : new Color(.22f, .2f, .26f, 1f));
            if (screens == null)
                return;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                pressedSprite = primary ? screens.PrimaryPressed : screens.SecondaryPressed,
                disabledSprite = primary ? screens.PrimaryDisabled : screens.SecondaryDisabled
            };
        }

        // At (x, y) from the parent's top-left, this wide and tall.
        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // Across the parent between two insets, from top, this tall.
        internal static void Band(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }

        internal static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
