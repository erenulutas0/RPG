using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The near goals on the result screen (docs/88; docs/04's "one more run"): up to three of the closest things to win
    // (NearGoals), each a picture, a title, a bar that fills from where it stood before the run to where it stands now, and
    // what is left. One this run completed stands on a gold plate, and as its bar closes the row swells and the run's own
    // painted ring and sparks play over its picture. The card takes the forge hint's place and grows the surface by what more
    // it needs (GoalLayout); it takes no tap and the buttons wait no longer for it. Behind development/goals.txt: without it
    // nothing here is made, and the hint stands. The hint also stands when nothing is left to win.
    public sealed partial class RunResultView
    {
        public const string GoalsCardName = "Goals Card";
        // Unscaled seconds: before the first bar moves, a bar's own way, and the next one's start after it.
        internal const float GoalsWait = .3f;
        internal const float GoalFill = .7f;
        internal const float GoalStagger = .22f;
        internal const float GoalCheer = .7f;
        private const float GoalSwell = .035f;
        private const int GoalSparks = 8;

        private static readonly Color GoalHad = new Color32(150, 106, 46, 255);
        private static readonly Color GoalGained = new Color32(255, 190, 84, 255);
        private static readonly Color GoalOpen = new Color(1f, 1f, 1f, .045f);
        private static readonly Color GoalWon = new Color(.93f, .68f, .3f, .24f);

        private sealed class GoalRow
        {
            public NearGoal Goal;
            public RectTransform Root;
            public Image Plate;
            public Image Picture;
            public AchievementBadge Badge;
            public Text Title;
            public Text Left;
            public RectTransform Had;
            public RectTransform Gained;
            // Shares of the bar: where the move began, where it ends, and what is shown.
            public float From;
            public float To;
            public float Shown;
            public float StartsAt;
            // When its celebration began; below zero for none yet, or none due.
            public float CheerAt = -1f;
            public Image Ring;
            public Image[] Sparks;
        }

        private bool _goalsOn;
        private GoalCatalogue _goalCatalogue;
        private GoalMoment _goalsBefore;
        private RectTransform _goalsCard;
        private readonly List<GoalRow> _goalRows = new List<GoalRow>();
        private GoalCardShape _goalsShape;
        private Text _goalsHeading;
        private Text _goalsGold;
        private AchievementBadgeArt _goalArt;
        private readonly Dictionary<int, Sprite> _goalMaps = new Dictionary<int, Sprite>();
        private readonly Dictionary<Sprite, Sprite> _goalFaces = new Dictionary<Sprite, Sprite>();
        private Sprite[] _goalRing;
        private Sprite[] _goalSpark;

        // For tests and captures.
        internal RectTransform GoalsCard => _goalsCard;
        internal GoalCardShape GoalsShape => _goalsShape;
        internal int GoalsShown => _goalRows.Count;
        internal NearGoal GoalAt(int row) => _goalRows[row].Goal;
        internal string GoalTitleAt(int row) => _goalRows[row].Title.text;
        internal string GoalLeftAt(int row) => _goalRows[row].Left.text;
        internal float GoalBarAt(int row) => _goalRows[row].Shown;
        internal bool GoalPictureAt(int row) =>
            _goalRows[row].Picture.enabled || (_goalRows[row].Badge != null && _goalRows[row].Badge.Root.gameObject.activeSelf);
        internal bool GoalCheeredAt(int row) => _goalRows[row].CheerAt >= 0f;

        // Start: the profile as it was before the run. The run's gold reaches it only as a floor is banked or the run ends, and
        // this scene's Start comes before either; a climb gone on with after a kill has its earlier floors taken back.
        private void StartGoals()
        {
            _goalsOn = DevelopmentStart.Goals();
            if (!_goalsOn)
                return;
            HeroDefinition hero = _setup.Hero != null ? _setup.Hero : _heroDefinition;
            var heroes = new List<GoalHero>();
            // A hero with neither a weapon nor a feat to its unlock is not won by play (CombatSetup.UnlockHeroesForFloor).
            foreach (HeroDefinition each in _setup.Heroes)
                if (each != null && (each.UnlockWeapon != null || each.UnlockFeat != HeroUnlockFeat.None))
                    heroes.Add(new GoalHero(each.Id, each.UnlockedFromStart, each.UnlockFloor, each.UnlockFeat));
            // What a trial of the day lends (docs/89) is not the player's to forge or strike.
            bool heroLent = _setup.Trial != null && !_setup.IsHeroPlayable(hero);
            bool weaponLent = heroLent || _setup.Trial?.Kind.WeaponId != null;
            _goalCatalogue = new GoalCatalogue
            {
                Heroes = heroes,
                Relics = _setup.Relics.Relics,
                HeroId = heroLent ? null : hero.Id,
                HeroHasSkill = slot => hero.SkillAt(slot) != null,
                WeaponId = !weaponLent && _setup.HeroWeapon != null ? _setup.HeroWeapon.Id : null,
                FloorsPlaced = _setup.PlacesNewFloors,
                Achievements = _setup.Achievements != null ? _setup.Achievements.Engine : null
            };
            _goalsBefore = GoalMoment.Of(_setup.Profile, _goalCatalogue);
            RunBank bank = _setup.Bank;
            if (bank != null)
            {
                _goalsBefore.Gold = Math.Max(0, _goalsBefore.Gold - bank.Deposited);
                for (int i = 0; i < _goalsBefore.Materials.Length; i++)
                    _goalsBefore.Materials[i] = Math.Max(0, _goalsBefore.Materials[i] - bank.MaterialDeposited((MaterialKind)i));
            }
            if (_setup.IsResumedClimb)
                _goalsBefore.RewindTo(_setup.DeepestFloorClearedAtStart, heroes);
        }

        private IReadOnlyList<NearGoal> FindGoals()
        {
            UnlockFeats feats = _setup.Feats;
            var run = new GoalRun
            {
                Tier = _setup.Tier,
                StartFloor = _encounters.StartFloorNumber,
                Floor = _encounters.FloorNumber,
                RoomsCleared = _encounters.RoomsCleared,
                Rooms = _encounters.RoomCount,
                FeatCount = feat => feat switch
                {
                    HeroUnlockFeat.WardenSlamTaken => feats.SlamsTaken,
                    HeroUnlockFeat.ThreeKillStrikes => feats.ThreeKillStrikes,
                    HeroUnlockFeat.SwiftElites => feats.SwiftElites,
                    _ => 0
                }
            };
            return NearGoals.For(_goalCatalogue, _goalsBefore, _setup.Profile, run);
        }

        // Show: after the offer's row and before the achievements' card, which keeps at least its one line.
        private void ShowGoals()
        {
            if (!_goalsOn || _goalsCard != null || _offerButton == null)
                return;
            IReadOnlyList<NearGoal> goals = FindGoals();
            if (goals.Count == 0)
                return;
            if (_laidOut == null)
                CaptureLayout();
            RectTransform hint = _forgeHintLabel.rectTransform;
            var area = (RectTransform)hint.parent;

            // The hint's place: from the lowest foot above it to the highest head below it.
            float middle = Middle(hint), top = middle + hint.rect.height / 2f, foot = middle - hint.rect.height / 2f;
            float above = float.MaxValue, below = float.MinValue;
            foreach (RectTransform part in _laidOut)
            {
                if (part == null || part == hint || !part.gameObject.activeSelf)
                    continue;
                float centre = Middle(part);
                if (centre > middle)
                    above = Mathf.Min(above, centre - part.rect.height / 2f);
                else
                    below = Mathf.Max(below, centre + part.rect.height / 2f);
            }
            if (above == float.MaxValue)
                above = top + GoalLayout.GapAbove;
            if (below == float.MinValue)
                below = foot - GoalLayout.GapBelow;
            float slot = above - below - GoalLayout.GapAbove - GoalLayout.GapBelow;
            float free = area.rect.height - (_surface != null ? _surface.sizeDelta.y : 0f) - 2f * AchievementsMargin;
            if (_setup.Achievements != null && _setup.Achievements.Earned.Count > 0)
                free -= AchievementsLineHeight + AchievementsGap;
            _goalsShape = GoalLayout.Choose(slot, free, goals.Count, out int rows, out float grow);
            if (_goalsShape == GoalCardShape.None)
                return;

            for (int i = 0; i < _laidOut.Count; i++)
            {
                RectTransform part = _laidOut[i];
                if (part != null && part != hint)
                    part.anchoredPosition += new Vector2(0f, Middle(part) > middle ? grow / 2f : -grow / 2f);
            }
            if (_surface != null)
                _surface.sizeDelta += new Vector2(0f, grow);
            float height = GoalLayout.Height(_goalsShape, rows);
            float centreY = above + grow / 2f - GoalLayout.GapAbove - height / 2f;
            hint.anchoredPosition += new Vector2(0f, centreY - middle);
            if (_offerRow)
            {
                // The offer's own parts hang from the gold's foot, which has risen.
                Place((RectTransform)_offerButton.transform, ButtonCentre(), OfferButtonWidth, OfferButtonHeight);
                Place((RectTransform)_skipLink.transform, LinkCentre(), LinkWidth, LinkHeight);
            }

            // The hint keeps its words for the tests and gives up its look; the card rides on it, so what moves the hint moves
            // the card.
            _forgeHintLabel.enabled = false;
            BuildGoalsCard(hint, rows, height);
            WriteGoals(goals);
            float start = Time.unscaledTime + GoalsWait;
            for (int i = 0; i < _goalRows.Count; i++)
                _goalRows[i].StartsAt = start + i * GoalStagger;
            if (_offerRow)
                RedrawOffer();
        }

        private static float Middle(RectTransform part) => part.localPosition.y + part.rect.center.y;

        // The hint is written again: the offer's gold came, or the language changed. A bar goes on from where it stands.
        private void RedrawGoals()
        {
            if (_goalsCard != null)
                WriteGoals(FindGoals());
        }

        private void WriteGoals(IReadOnlyList<NearGoal> goals)
        {
            if (_goalsHeading != null)
            {
                _goalsHeading.text = GoalWords.Heading;
                _goalsGold.text = GoalWords.ForgeGold(_setup.Profile.Gold);
            }
            for (int i = 0; i < _goalRows.Count; i++)
            {
                GoalRow row = _goalRows[i];
                row.Root.gameObject.SetActive(i < goals.Count);
                if (i < goals.Count)
                    WriteGoal(row, goals[i]);
            }
        }

        private void WriteGoal(GoalRow row, NearGoal goal)
        {
            bool same = goal.IsSame(row.Goal);
            float to = goal.After / (float)NearGoal.Whole;
            if (!same)
            {
                row.From = row.Shown = goal.Before / (float)NearGoal.Whole;
                row.StartsAt = Time.unscaledTime;
                row.CheerAt = -1f;
                row.Had.anchorMax = new Vector2(row.From, 1f);
                DrawGoalPicture(row, goal);
            }
            else if (!Mathf.Approximately(to, row.To))
            {
                row.From = row.Shown;
                row.StartsAt = Mathf.Max(row.StartsAt, Time.unscaledTime);
            }
            row.To = to;
            row.Goal = goal;
            row.Gained.anchorMax = new Vector2(row.Shown, 1f);
            row.Plate.color = goal.Completed ? GoalWon : GoalOpen;
            row.Title.text = GoalWords.Title(goal, GoalName(goal));
            row.Left.text = GoalWords.Left(goal, TierText.Name(goal.Tier), _goalsShape != GoalCardShape.Full);
            row.Left.color = goal.Completed || goal.Ready ? AchievementUi.Teal : AchievementUi.Muted;
        }

        private string GoalName(NearGoal goal)
        {
            switch (goal.Kind)
            {
                case GoalKind.Tier:
                    return TierText.Name((DifficultyTier)goal.Step);
                case GoalKind.Hero:
                    HeroDefinition hero = GoalHeroOf(goal.Id);
                    return hero != null ? HeroText.Name(hero) : string.Empty;
                case GoalKind.Skill:
                    AbilityDefinition skill = GoalSkill(goal.Step);
                    return skill != null ? AbilityText.Name(skill) : string.Empty;
                case GoalKind.Map:
                    FloorDefinition floor = _encounters.FloorAt(goal.Step);
                    return floor != null ? floor.DisplayName : string.Empty;
                case GoalKind.Relic:
                    foreach (RelicOption relic in _setup.Relics.Relics)
                        if (relic.Id == goal.Id)
                            return relic.DisplayName;
                    return string.Empty;
                case GoalKind.Strike:
                    return _setup.ItemDisplayName(goal.Id);
                default:
                    return AchievementWords.Name(goal.Id);
            }
        }

        private HeroDefinition GoalHeroOf(string id)
        {
            foreach (HeroDefinition hero in _setup.Heroes)
                if (hero != null && hero.Id == id)
                    return hero;
            return null;
        }

        private AbilityDefinition GoalSkill(int slot) => (_setup.Hero != null ? _setup.Hero : _heroDefinition).SkillAt(slot);

        // The thing's own picture, as the screens that sell or name it show it.
        private void DrawGoalPicture(GoalRow row, NearGoal goal)
        {
            bool badge = goal.Kind == GoalKind.Achievement;
            if (badge && row.Badge == null)
            {
                row.Badge = new AchievementBadge(row.Picture.transform.parent, row.Root.name + " Badge");
                AchievementUi.Stretch(row.Badge.Root, 0f, 0f, 0f, 0f);
                // Under the ring and the sparks.
                row.Badge.Root.SetSiblingIndex(row.Picture.transform.GetSiblingIndex() + 1);
            }
            if (row.Badge != null)
                row.Badge.Root.gameObject.SetActive(badge);
            if (badge)
                row.Badge.Show(_goalArt, goal.Id, AchievementCatalogue.TierOf(goal.Id), false);

            Sprite sprite = null;
            Color colour = Color.white;
            switch (goal.Kind)
            {
                case GoalKind.Tier:
                    sprite = _goalArt.Screens != null ? _goalArt.Screens.Seal : null;
                    colour = TierText.Colour((DifficultyTier)goal.Step);
                    break;
                case GoalKind.Hero:
                    HeroDefinition hero = GoalHeroOf(goal.Id);
                    sprite = hero != null ? GoalFace(hero.Portrait) : null;
                    break;
                case GoalKind.Skill:
                    AbilityDefinition skill = GoalSkill(goal.Step);
                    sprite = skill != null ? skill.Icon : null;
                    break;
                case GoalKind.Map:
                    sprite = GoalMap(goal.Step);
                    break;
                case GoalKind.Relic:
                    sprite = _forge.RelicIcon(goal.Id);
                    break;
                case GoalKind.Strike:
                    sprite = AnvilView.IconOf(GoalSlotOf(goal.Id), goal.Id, _setup.ItemIcon(goal.Id), _goalArt.Icons);
                    break;
            }
            row.Picture.sprite = sprite;
            row.Picture.color = colour;
            row.Picture.enabled = !badge && sprite != null;
        }

        private GearSlot GoalSlotOf(string id)
        {
            for (GearSlot slot = GearSlot.Armour; slot <= GearSlot.Ring; slot++)
            {
                ItemInstance item = _setup.Profile.Gear.Equipped(slot);
                if (item != null && item.ItemId == id)
                    return slot;
            }
            return GearSlot.Weapon;
        }

        // A piece of the map's plate; made once, and this view's to destroy. The plates are dark in the middle, where the
        // platform stands over them, so in so small a place it is their lit wall at the left that tells one from another.
        private Sprite GoalMap(int number)
        {
            if (_goalMaps.TryGetValue(number, out Sprite made))
                return made;
            FloorDefinition floor = _encounters.FloorAt(number);
            Sprite cut = floor != null ? Square(MapChoiceView.PlateOf(floor, FindFirstObjectByType<ArenaView>()), .42f, 0f, .47f) : null;
            _goalMaps[number] = cut;
            return cut;
        }

        // A square of a sprite, side of its width, left and foot of the room that leaves, on the sprite's own texture; null for
        // no sprite or one a rect cannot be cut from. The caller destroys it.
        private static Sprite Square(Sprite whole, float side, float left, float foot)
        {
            if (whole == null || whole.texture == null || (whole.packed && whole.packingMode == SpritePackingMode.Tight))
                return null;
            Rect source = whole.packed ? whole.textureRect : whole.rect;
            float size = Mathf.Min(source.width * side, source.height);
            var rect = new Rect(source.x + (source.width - size) * left, source.y + (source.height - size) * foot, size, size);
            Sprite cut = Sprite.Create(whole.texture, rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            cut.name = whole.name + " (goal)";
            return cut;
        }

        // The face of the hero's bust (docs/90): whole, it is lost in so small a place. Cut once as the maps are.
        private Sprite GoalFace(Sprite portrait)
        {
            if (portrait == null)
                return null;
            if (!_goalFaces.TryGetValue(portrait, out Sprite face))
            {
                face = Square(portrait, .62f, .55f, .82f);
                _goalFaces[portrait] = face;
            }
            return face != null ? face : portrait;
        }

        private void BuildGoalsCard(RectTransform hint, int rows, float height)
        {
            _goalArt = new AchievementBadgeArt(_setup);
            RunFeedbackArtSet feedback = _setup.RunFeedbackArt;
            if (feedback != null)
            {
                _goalRing = feedback.LevelRing.Cut("Goal Ring ");
                _goalSpark = feedback.GoldSpark.Cut("Goal Spark ");
            }
            Image card = AchievementUi.Part(hint, GoalsCardName);
            AchievementUi.Dress(card, _goalArt.Screens != null ? _goalArt.Screens.CardFor(UnlockStatus.Owned) : null, AchievementUi.Smoke);
            _goalsCard = card.rectTransform;
            _goalsCard.anchorMin = _goalsCard.anchorMax = _goalsCard.pivot = new Vector2(.5f, .5f);
            _goalsCard.sizeDelta = new Vector2(GoalLayout.Width, height);

            Font font = _goldLabel.font;
            if (_goalsShape != GoalCardShape.Bare)
            {
                _goalsHeading = AchievementUi.Label(_goalsCard, GoalsCardName + " Heading", font, 31, 22, TextAnchor.MiddleLeft,
                    AchievementUi.Gold, FontStyle.Bold);
                AchievementUi.Place(_goalsHeading.rectTransform, GoalLayout.Edge + GoalLayout.RowInset, GoalLayout.Edge - 1f, 440f, 40f);
                _goalsGold = AchievementUi.Label(_goalsCard, GoalsCardName + " Gold", font, 28, 20, TextAnchor.MiddleRight, AchievementUi.Bright);
                AchievementUi.Place(_goalsGold.rectTransform, GoalLayout.Width - GoalLayout.Edge - GoalLayout.RowInset - 380f, GoalLayout.Edge - 1f, 380f, 40f);
            }
            for (int i = 0; i < rows; i++)
                _goalRows.Add(BuildGoalRow(i, font));
            // Over every row: a celebration may leave its own.
            foreach (GoalRow row in _goalRows)
                BuildCheer(row);
        }

        private GoalRow BuildGoalRow(int index, Font font)
        {
            bool full = _goalsShape == GoalCardShape.Full;
            string name = GoalsCardName + " Row " + (index + 1);
            float height = GoalLayout.RowHeight(_goalsShape), top = GoalLayout.RowTop(_goalsShape, index);
            var row = new GoalRow { Plate = AchievementUi.Part(_goalsCard, name) };
            row.Root = row.Plate.rectTransform;
            row.Root.anchorMin = row.Root.anchorMax = new Vector2(.5f, 1f);
            row.Root.pivot = new Vector2(.5f, .5f);
            row.Root.sizeDelta = new Vector2(GoalLayout.RowWidth, height);
            row.Root.anchoredPosition = new Vector2(0f, -(top + height / 2f));

            float icon = full ? GoalLayout.FullIcon : GoalLayout.SmallIcon;
            Image well = AchievementUi.Part(row.Root, name + " Well");
            AchievementUi.Dress(well, _goalArt.Screens != null ? _goalArt.Screens.IconWell : null, new Color(.05f, .05f, .09f, 1f));
            AchievementUi.Place(well.rectTransform, GoalLayout.RowInset, (height - icon) / 2f, icon, icon);
            row.Picture = AchievementUi.Part(well.transform, name + " Picture");
            row.Picture.preserveAspect = true;
            AchievementUi.Stretch(row.Picture.rectTransform, 4f, 4f, 4f, 4f);

            float left = 2f * GoalLayout.RowInset + icon, width = GoalLayout.RowWidth - left - GoalLayout.RowInset;
            row.Title = AchievementUi.Label(row.Root, name + " Title", font, full ? 31 : 27, 18, TextAnchor.MiddleLeft, AchievementUi.Bright,
                FontStyle.Bold);
            row.Left = AchievementUi.Label(row.Root, name + " Left", font, full ? 26 : 25, 17, full ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight,
                AchievementUi.Muted);
            Image rim = AchievementUi.Part(row.Root, name + " Bar");
            rim.color = new Color32(92, 70, 38, 255);
            if (full)
            {
                AchievementUi.Place(row.Title.rectTransform, left, GoalLayout.FullTitleTop, width, GoalLayout.FullTitleHeight);
                AchievementUi.Place(row.Left.rectTransform, left, GoalLayout.FullLeftTop, width, GoalLayout.FullLeftHeight);
                AchievementUi.Place(rim.rectTransform, left, GoalLayout.FullBarTop, width, GoalLayout.FullBarHeight);
            }
            else
            {
                float title = width * GoalLayout.SmallTitleShare;
                AchievementUi.Place(row.Title.rectTransform, left, GoalLayout.SmallLineTop, title - 8f, GoalLayout.SmallLineHeight);
                AchievementUi.Place(row.Left.rectTransform, left + title, GoalLayout.SmallLineTop, width - title, GoalLayout.SmallLineHeight);
                AchievementUi.Place(rim.rectTransform, left, GoalLayout.SmallBarTop, width, GoalLayout.SmallBarHeight);
            }
            Image track = AchievementUi.Part(rim.transform, name + " Track");
            track.color = new Color32(24, 24, 34, 255);
            AchievementUi.Stretch(track.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);
            // What this run added stands bright past what was there before it.
            row.Gained = Fill(" Gained", GoalGained);
            row.Had = Fill(" Had", GoalHad);
            return row;

            RectTransform Fill(string part, Color colour)
            {
                Image fill = AchievementUi.Part(track.transform, name + part);
                fill.color = colour;
                AchievementUi.Stretch(fill.rectTransform, 0f, 0f, 0f, 0f);
                fill.rectTransform.anchorMax = new Vector2(0f, 1f);
                return fill.rectTransform;
            }
        }

        // The celebration's own parts, hidden until a bar closes; none without the painted set.
        private void BuildCheer(GoalRow row)
        {
            if (_goalRing == null)
                return;
            row.Ring = Hidden(" Ring");
            row.Sparks = new Image[GoalSparks];
            for (int i = 0; i < GoalSparks; i++)
                row.Sparks[i] = Hidden(" Spark " + (i + 1));

            Image Hidden(string part)
            {
                Image image = AchievementUi.Part(_goalsCard, row.Root.name + part);
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(.5f, .5f);
                image.enabled = false;
                return image;
            }
        }

        // Update: the bars and the celebrations, on unscaled time as the screen's own delay is.
        private void MoveGoals()
        {
            if (_goalsCard == null)
                return;
            float now = Time.unscaledTime;
            foreach (GoalRow row in _goalRows)
            {
                if (row.Goal == null)
                    continue;
                float t = Mathf.Clamp01((now - row.StartsAt) / GoalFill);
                float shown = Mathf.Lerp(row.From, row.To, 1f - (1f - t) * (1f - t) * (1f - t));
                if (shown != row.Shown)
                {
                    row.Shown = shown;
                    row.Gained.anchorMax = new Vector2(shown, 1f);
                }
                if (row.Goal.Completed && row.CheerAt < 0f && t >= 1f)
                    row.CheerAt = now;
                if (row.CheerAt >= 0f)
                    Cheer(row, (now - row.CheerAt) / GoalCheer);
            }
        }

        private void Cheer(GoalRow row, float life)
        {
            bool over = life >= 1f;
            row.Root.localScale = Vector3.one * (over ? 1f : 1f + GoalSwell * Mathf.Sin(life * Mathf.PI));
            if (row.Ring == null || (over && !row.Ring.enabled))
                return;
            float icon = _goalsShape == GoalCardShape.Full ? GoalLayout.FullIcon : GoalLayout.SmallIcon;
            var at = new Vector2(GoalLayout.Edge + GoalLayout.RowInset + icon / 2f, row.Root.anchoredPosition.y);
            row.Ring.enabled = !over;
            if (!over)
            {
                row.Ring.sprite = _goalRing[Mathf.Min(_goalRing.Length - 1, (int)(life * _goalRing.Length))];
                row.Ring.rectTransform.anchoredPosition = at;
                float wide = icon * Mathf.Lerp(1f, 1.65f, 1f - (1f - life) * (1f - life));
                Rect cell = row.Ring.sprite.rect;
                // The floor ring is painted half as deep as wide; round a picture it stands upright.
                row.Ring.rectTransform.sizeDelta = new Vector2(wide, wide * cell.height / cell.width * 1.6f);
                row.Ring.color = new Color(1f, 1f, 1f, 1f - life * life);
            }
            for (int i = 0; i < row.Sparks.Length; i++)
            {
                Image spark = row.Sparks[i];
                spark.enabled = !over;
                if (over)
                    continue;
                float angle = (i + .5f) / GoalSparks * 2f * Mathf.PI;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                spark.sprite = _goalSpark[Mathf.Min(_goalSpark.Length - 1, (int)(life * _goalSpark.Length))];
                spark.rectTransform.sizeDelta = new Vector2(30f, 16f);
                spark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
                spark.rectTransform.anchoredPosition = at + way * (icon * Mathf.Lerp(.45f, .95f, 1f - (1f - life) * (1f - life)));
                spark.color = new Color(1f, 1f, 1f, 1f - life * life);
            }
        }

        private void DestroyGoals()
        {
            _goalArt?.Dispose();
            foreach (Sprite map in _goalMaps.Values)
                if (map != null)
                    Destroy(map);
            _goalMaps.Clear();
            foreach (Sprite face in _goalFaces.Values)
                if (face != null)
                    Destroy(face);
            _goalFaces.Clear();
            DestroyAll(_goalRing);
            DestroyAll(_goalSpark);
            _goalRing = _goalSpark = null;
        }

        private static void DestroyAll(Sprite[] sprites)
        {
            for (int i = 0; sprites != null && i < sprites.Length; i++)
                if (sprites[i] != null)
                    Destroy(sprites[i]);
        }
    }
}
