using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // Read-only battle HUD. Text is formatted on state events, never per frame, in the language the game speaks (docs/60):
    // its numbers in the language's format, the hero's name through HeroText, and every line written again when the
    // language changes (the pause overlay's toggle).
    //
    // The hero's line changes with every blow the hero takes, several a frame under a horde: a change marks it and
    // LateUpdate writes it once that frame (WriteHero), without boxing its numbers (HudText). The pause screen's detailed
    // readout (_details) is seen only while the player pauses, and three of its lines change in the fight - the enemy's on
    // every blow its target takes, the relic's on every counter-strike, the gold's on every coin picked up - each
    // formatted and its hidden label laid out again every time. Those three keep what they would say and are written as
    // the pause opens, and again while it is open when the language changes, or at once wherever no panel hides them
    // (WriteDetails). What the HUD and the pause show is what they showed. The wave and weapon lines on the same panel
    // change a few times a floor and are written as they change.
    public sealed class RunHud : MonoBehaviour
    {
        [SerializeField] private CombatSetup _setup;
        [SerializeField] private EncounterController _encounters;
        [SerializeField] private Health _hero;
        [SerializeField] private HeroDefinition _heroDefinition;
        [SerializeField] private PrototypeTextDefinition _text;
        [SerializeField] private Text _titleLabel;
        [SerializeField] private Text _floorLabel;
        [SerializeField] private Text _weaponLabel;
        [SerializeField] private Text _relicLabel;
        [SerializeField] private Text _enemyLabel;
        [SerializeField] private Text _heroLabel;
        [SerializeField] private Text _statusLabel;
        [SerializeField] private Text _goldLabel;
        [SerializeField] private Text _experienceLabel;
        [SerializeField] private Image _enemyBar;
        [SerializeField] private Image _heroBar;
        [SerializeField] private Image _experienceBar;
        // Compact combat presentation. The detailed readout remains available on the pause screen.
        [SerializeField] private CanvasGroup _details;
        [SerializeField] private Text _compactGold;
        [SerializeField] private Text _weaponName;
        [SerializeField] private Image[] _roomPips;
        [SerializeField] private CanvasGroup _bossGroup;
        [SerializeField] private Text _bossName;
        [SerializeField] private UpgradeDefinition[] _badgeDefinitions;
        [SerializeField] private GameObject[] _upgradeBadges;
        [SerializeField] private Text[] _upgradeCounts;
        [SerializeField] private GameObject _relicBadge;
        [SerializeField] private Image _relicIcon;
        [SerializeField] private Text _relicCount;
        [SerializeField] private Sprite _secondWindIcon;
        [SerializeField] private Sprite _counterweightIcon;
        // Optional: the painted weapon and tome icons the loadout row's badges show.
        [SerializeField] private UpgradeIconSet _upgradeIcons;
        private LoadoutBadgesView _loadoutBadges;
        private Color32 _pipAhead = new Color32(60, 60, 79, 255);
        private bool _subscribed;
        // What the encounter's floor and wave labels were last formatted from, and the text each was given, and what its
        // enemy line keeps for the readout. Progress is reported on every hit any enemy of the wave takes - several a
        // frame in a crowd, and a burn ticks twice a second - while what these lines say rarely changes, so a label is
        // formatted again only when a value it shows has changed or its text is no longer the one formatted here, and the
        // enemy line is kept again only when one of its numbers has changed. The text is the same as formatting it every
        // time.
        private string _floorText;
        private int _floorNumber;
        private int _floorRoom;
        private int _floorRooms;
        private string _floorRoomName;
        // The enemy line the readout would show: none yet (the label keeps the scene's text), a room's line (_enemyLine: the
        // name of _enemyLineRoom, or nothing where that is null) or the target's health, formatted from the name, health
        // and others standing below as the readout is written.
        private DetailLine _enemyLineKind;
        private string _enemyLine;
        private RoomDefinition _enemyLineRoom;
        private string _enemyName;
        private float _enemyCurrent;
        private float _enemyMaximum;
        private int _enemyOthers;
        // The relic line's name (null without a relic) and triggers, and the gold line's two counts.
        private string _relicName;
        private int _relicTriggers;
        private int _goldShown;
        private int _goldAtRisk;
        // A deferred line whose state has changed, or whose language has, since it was last written.
        private bool _enemyStale;
        private bool _relicStale;
        private bool _goldStale;
        // The hero's line: marked on a change, written in LateUpdate; what it was last made from and the text made.
        private bool _heroStale;
        private string _heroText;
        private string _heroName;
        private string _heroFormat;
        private float _heroCurrent;
        private float _heroMaximum;
        private string _statusText;
        private int _statusKind;
        private int _statusFirst;
        private int _statusSecond;
        private float _statusSeconds;
        private string _statusName;
        // The enemy and status labels show a room's lines - a forge's, or a fight's enemy and wave line, its victory too -
        // (RefreshEncounter), until the next room's lines or the walk away from it.
        private bool _showsRoom;

        // The weapon and tome row on a category-mode run; null on the legacy cards. For tests.
        public LoadoutBadgesView LoadoutBadges => _loadoutBadges;
        // Whose health the enemy (boss) bar shows: the encounter's current enemy, which changes as the nearest one does.
        // Null when the bar shows nobody.
        internal Health ShownEnemy { get; private set; }
        // The floor's clock under the top panel; null without the compact top panel. For tests.
        public FloorClockView FloorClock { get; private set; }
        // How many times the hero's line and the deferred readout lines were made. For tests.
        internal int HeroWrites { get; private set; }
        internal int DetailWrites { get; private set; }

        private enum DetailLine
        {
            None,
            Text,
            Health,
        }

        // Run state exists after CombatSetup.Awake, so Start is the earliest safe subscription point.
        private void Start()
        {
            if (AnyMissing(_setup, _encounters, _hero, _heroDefinition, _text, _titleLabel, _floorLabel,
                    _weaponLabel, _relicLabel, _enemyLabel, _heroLabel, _statusLabel, _goldLabel, _experienceLabel, _enemyBar,
                    _heroBar, _experienceBar) ||
                _heroDefinition.StartingWeapon == null || _setup.Run == null || _encounters.Floor == null)
            {
                Debug.LogError("RunHud is missing a scene or content reference.", this);
                enabled = false;
                return;
            }

            // The run's title on the pause screen's readout names a difficulty tier above Forged (docs/54 section 21).
            LocalisedLabel.Bind(_titleLabel, () => TierText.AfterTitle(_text.Title, _setup.Tier));
            _hero.Changed += RefreshHero;
            _encounters.ProgressChanged += RefreshEncounter;
            // A swarm's ladder moves on its clock, with or without a spawn or a hit to report it.
            _encounters.SwarmStepped += RefreshEncounter;
            _setup.Weapon.StatsChanged += RefreshWeapon;
            _setup.Run.ExperienceChanged += RefreshExperience;
            _setup.Run.GoldChanged += RefreshGold;
            _setup.Upgrades.OfferChanged += RefreshBadges;
            _setup.Pause.Changed += RefreshDetails;
            if (_setup.Relic != null)
                _setup.Relic.Triggered += RefreshRelic;
            Loc.Changed += OnLanguageChanged;
            _subscribed = true;
            // The visible readability fixes, before anything is built on the labels they restyle (HudClearView).
            if (DevelopmentStart.HudClear())
            {
                gameObject.AddComponent<HudClearView>().Initialize(_heroLabel, _heroBar, _experienceLabel, _experienceBar,
                    _compactGold, _bossName);
                _pipAhead = HudClearView.Colour(HudLayout.Clear.RoomPipAhead);
                if (_roomPips != null)
                    foreach (Image pip in _roomPips)
                        HudClearView.Raise(pip);
            }
            // The danger readout sits on the compact top panel, so it needs the compact gold count to style itself on.
            if (_compactGold != null)
                gameObject.AddComponent<DangerReadoutView>().Initialize(_setup, _text, _compactGold);
            // The floor's clock (HordeClock) under the top panel, wherever a horde runs.
            if (_compactGold != null)
                FloorClock = gameObject.AddComponent<FloorClockView>();
            if (FloorClock != null)
                FloorClock.Initialize(_setup, _encounters, _text, _compactGold);
            // A category-mode run carries up to three weapons and three tomes, which the legacy row - the forge weapon's
            // name and two card stacks category mode never offers - can say none of. The loadout row takes that band of
            // the top panel, so the name is hidden here and the legacy badges in RefreshBadges; the first weapon badge is
            // the forge's weapon, and its name stays on the pause screen's detailed readout.
            if (_setup.Upgrades.IsCategoryMode && _compactGold != null)
            {
                _loadoutBadges = gameObject.AddComponent<LoadoutBadgesView>();
                _loadoutBadges.Initialize(_setup, _text, _compactGold);
                if (_upgradeIcons != null)
                    _loadoutBadges.UseIcons(_upgradeIcons);
                if (_weaponName != null)
                    _weaponName.gameObject.SetActive(false);
            }
            RefreshHero();
            WriteHero();
            RefreshEncounter();
            RefreshWeapon();
            RefreshExperience();
            RefreshGold();
            RefreshRelic();
            RefreshBadges();
            RefreshDetails();
            // The weapon line and the level's glyphs at every size they may be drawn at, before a pick or a level-up first
            // changes them (TextPrewarm).
            TextPrewarm prewarm = TextPrewarm.On(gameObject);
            prewarm.Add(_weaponLabel, TextPrewarm.Characters(_text.WeaponFormat, _setup.HeroWeapon != null
                ? _setup.HeroWeapon.DisplayName : string.Empty, TextPrewarm.Digits, ".,"));
            prewarm.Add(_experienceLabel, TextPrewarm.Characters(_text.ExperienceFormat, TextPrewarm.Digits));
        }

        // The language changed (the pause overlay's toggle, docs/60): every line is written again in it at once, the
        // encounter's past what it was last formatted from. The title follows by itself (LocalisedLabel).
        private void OnLanguageChanged()
        {
            _floorText = null;
            _statusText = null;
            // The readout's enemy line in the new language even where its numbers have not moved, a room's line named again
            // in it: on the walk between halls RefreshEncounter keeps the line once, as the room is left, and nothing more
            // until the next room's spawn, so the name it kept stayed in the language it was kept in.
            _enemyStale = true;
            if (_enemyLineKind == DetailLine.Text)
                _enemyLine = _enemyLineRoom != null ? _enemyLineRoom.DisplayName : string.Empty;
            RefreshHero();
            WriteHero();
            RefreshEncounter();
            RefreshWeapon();
            RefreshExperience();
            RefreshGold();
            RefreshRelic();
            DetailsChanged();
        }

        // The hero's line, once a frame at most: after every Update, where its health changes.
        private void LateUpdate()
        {
            if (_heroStale)
                WriteHero();
        }

        private void RefreshDetails()
        {
            if (_details == null)
                return;
            bool shown = _setup.Pause.IsPlayerPaused;
            // The lines kept while the panel was hidden are written as it opens, laid out in the frame it first shows.
            if (shown)
                WriteDetails();
            _details.alpha = shown ? 1f : 0f;
            _details.blocksRaycasts = false;
            _details.interactable = false;
        }

        // Whether a panel hides the readout now: the pause screen's, while the player has not paused.
        private bool DetailsHidden => _details != null && !_setup.Pause.IsPlayerPaused;

        // A deferred line's state was kept: written at once where the readout can be seen, else as the pause opens.
        private void DetailsChanged()
        {
            if (!DetailsHidden)
                WriteDetails();
        }

        // Each of the enemy, relic and gold lines whose state changed since it was last written, written from what it
        // keeps as string.Format and HudText made it on every change, in the language the game speaks now (the one it was
        // kept in: a language change keeps every line again). For tests too: the readout as the pause would show it.
        internal void WriteDetails()
        {
            if (!_enemyStale && !_relicStale && !_goldStale)
                return;
            DetailWrites++;
            if (_enemyStale)
            {
                _enemyStale = false;
                if (_enemyLineKind == DetailLine.Text)
                    _enemyLabel.text = _enemyLine;
                else if (_enemyLineKind == DetailLine.Health)
                    _enemyLabel.text = _enemyOthers > 0
                        ? string.Format(Loc.Numbers, _text.PackHealthFormat, _enemyName, _enemyCurrent, _enemyMaximum,
                            _enemyOthers)
                        : string.Format(Loc.Numbers, _text.HealthFormat, _enemyName, _enemyCurrent, _enemyMaximum);
            }
            if (_relicStale)
            {
                _relicStale = false;
                if (_relicName == null)
                    _relicLabel.text = string.Empty;
                else if (_relicTriggers == 0)
                    _relicLabel.text = string.Format(Loc.Numbers, _text.RelicFormat, _relicName);
                else
                    _relicLabel.text = string.Format(Loc.Numbers, _text.RelicTriggeredFormat, _relicName, _relicTriggers);
            }
            if (_goldStale)
            {
                _goldStale = false;
                _goldLabel.text = HudText.Format(_text.GoldFormat, _goldShown, _goldAtRisk);
            }
        }

        private void RefreshBadges()
        {
            using (PerformanceMarkers.PickHud.Auto())
                ShowBadges();
        }

        private void ShowBadges()
        {
            if (_badgeDefinitions == null || _upgradeBadges == null || _upgradeCounts == null)
                return;
            // The loadout row sits where these do; they are hidden whatever the pool holds, so a later pool change can
            // never draw them over it.
            if (_loadoutBadges != null)
            {
                for (int i = 0; i < _upgradeBadges.Length; i++)
                    if (_upgradeBadges[i] != null)
                        _upgradeBadges[i].SetActive(false);
                return;
            }
            int slots = Mathf.Min(_badgeDefinitions.Length, Mathf.Min(_upgradeBadges.Length, _upgradeCounts.Length));
            for (int i = 0; i < slots; i++)
            {
                int count = 0;
                if (_badgeDefinitions[i] != null)
                    foreach (UpgradeOption option in _setup.Upgrades.Pool)
                        if (option.Id == _badgeDefinitions[i].Id)
                            count = _setup.Upgrades.StacksOf(option);
                _upgradeBadges[i].SetActive(count > 0);
                _upgradeCounts[i].text = count.ToString();
            }
        }

        private void RefreshRelic()
        {
            RelicRuntime relic = _setup.Relic;
            // The readout's line (WriteDetails): "" without a relic, its name, or its name and triggers.
            _relicName = relic != null ? relic.Relic.DisplayName : null;
            _relicTriggers = relic != null ? relic.Triggers : 0;
            _relicStale = true;
            DetailsChanged();
            if (_relicBadge != null)
            {
                _relicBadge.SetActive(relic != null);
                if (relic != null)
                {
                    bool secondWind = relic.Relic.Effect == RelicEffect.SecondWind;
                    _relicIcon.sprite = secondWind ? _secondWindIcon : _counterweightIcon;
                    _relicIcon.color = secondWind && relic.Triggers > 0 ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                    _relicCount.text = secondWind ? (relic.Triggers == 0 ? "1" : "0") : relic.Triggers.ToString();
                }
            }
        }

        // On every change of the hero's health: the bar at once (HudArtView reads it in its LateUpdate), the line marked.
        private void RefreshHero()
        {
            _heroBar.fillAmount = Fraction(_hero.Current, _hero.Maximum);
            _heroStale = true;
        }

        // The hero's line as string.Format(Loc.Numbers, HealthFormat, name, current, maximum) made it on every change, made
        // only when what it shows may have changed: its name, its format (the language), a health, or a text on the label
        // that is not the one made here.
        private void WriteHero()
        {
            _heroStale = false;
            string name = HeroText.Name(_setup.Hero != null ? _setup.Hero : _heroDefinition);
            string format = _text.HealthFormat;
            float current = _hero.Current, maximum = _hero.Maximum;
            if (_heroText != null && ReferenceEquals(_heroLabel.text, _heroText) && current == _heroCurrent &&
                maximum == _heroMaximum && string.Equals(name, _heroName, System.StringComparison.Ordinal) &&
                string.Equals(format, _heroFormat, System.StringComparison.Ordinal))
                return;
            _heroLabel.text = HudText.Format(Loc.Numbers, format, name, current, maximum);
            // Read back: the label keeps its old string when the new one has the same characters.
            _heroText = _heroLabel.text;
            _heroName = name;
            _heroFormat = format;
            _heroCurrent = current;
            _heroMaximum = maximum;
            HeroWrites++;
        }

        private void RefreshEncounter()
        {
            RoomDefinition room = _encounters.CurrentRoom;
            int floorNumber = _encounters.FloorNumber;
            int roomNumber = Mathf.Max(1, _encounters.RoomNumber);
            int rooms = _encounters.RoomCount;
            string roomName = room != null ? room.DisplayName : string.Empty;
            if (!ReferenceEquals(_floorLabel.text, _floorText) || floorNumber != _floorNumber || roomNumber != _floorRoom ||
                rooms != _floorRooms || !string.Equals(roomName, _floorRoomName, System.StringComparison.Ordinal))
            {
                // A run on a tier above Forged says which before its floor (docs/54 section 21); Forged's line is as it was.
                _floorLabel.text = TierText.BeforeFloor(_setup.Tier,
                    string.Format(Loc.Numbers, _text.FloorProgressFormat, floorNumber, roomNumber, rooms, roomName));
                // Read back: the label keeps its old string when the new one has the same characters.
                _floorText = _floorLabel.text;
                _floorNumber = floorNumber;
                _floorRoom = roomNumber;
                _floorRooms = rooms;
                _floorRoomName = roomName;
            }
            if (_roomPips != null && _roomPips.Length > 0)
            {
                if (rooms > _roomPips.Length)
                    GrowRoomPips(rooms);
                int reached = _encounters.RoomNumber;
                for (int i = 0; i < _roomPips.Length; i++)
                {
                    _roomPips[i].gameObject.SetActive(i < rooms);
                    _roomPips[i].color = i < reached ? new Color32(218, 165, 84, 255) : _pipAhead;
                }
            }
            // While a gate boss stands, the banner and the bar are its, not the nearest enemy's: floor 2's Warden walks out
            // between two Cinder Mites that reach the hero first, and the banner read "Cinder Mite" until both fell (the
            // pre-push review, 2026-11-12). BossRevealView frames the same boss. Once it has fallen the boss readout goes
            // with it, its name and its bar: the banner went back to the nearest enemy and read "Cinder Mite" over the
            // escort the Regent or Myrr left standing (the review of 2026-12-04). A boss room with no gate boss - off the
            // foundry - still names its nearest enemy.
            Health gateBoss = _encounters.GateBoss;
            EnemyDefinition gateBossDefinition = gateBoss != null ? _encounters.GateBossDefinition : null;
            if (_bossGroup != null)
            {
                bool bossFallen = _encounters.HasGateBossFallen;
                _bossGroup.alpha = room != null && room.Kind == RoomKind.Boss && !bossFallen ? 1f : 0f;
                EnemyDefinition bossDefinition = bossFallen ? null : gateBossDefinition ?? _encounters.CurrentDefinition;
                _bossName.text = bossDefinition != null ? bossDefinition.DisplayName : string.Empty;
            }

            if (_encounters.IsInNonCombatRoom)
            {
                ShownEnemy = null;
                KeepEnemyLine(room);
                _enemyBar.fillAmount = 0f;
                _statusLabel.text = _text.ForgeStatus;
                _showsRoom = true;
                return;
            }

            EnemyDefinition definition = gateBossDefinition ?? _encounters.CurrentDefinition;
            if (definition == null)
            {
                // The room is behind the hero, a forge or a fight, and nobody stands to show: on the walk to the next marked
                // hall the forge's lines, or the last enemy's and the victory, named a room the hero had left (the run
                // flow's review, 2026-11-11). The hall ahead is named - the encounter's room is already the hall - the bar
                // shows nobody and the room's line goes, as the hall's marker says the way (ExitSealView). Once, as the room
                // is left: the walk formats nothing, and the next room's spawn shows its own lines.
                if (_showsRoom)
                {
                    _showsRoom = false;
                    ShownEnemy = null;
                    KeepEnemyLine(_encounters.IsRoomSiteOpen ? room : null);
                    _enemyBar.fillAmount = 0f;
                    _statusLabel.text = string.Empty;
                }
                return;
            }
            _showsRoom = true;

            // The bar follows the gate boss while it stands, otherwise the hero's current target; the line counts the rest
            // of the pack still standing. A blow that changes none of the line's numbers keeps nothing.
            Health enemy = gateBoss != null ? gateBoss : _encounters.CurrentEnemy;
            ShownEnemy = enemy;
            float current = enemy != null ? enemy.Current : 0f;
            float maximum = enemy != null ? enemy.Maximum : definition.MaximumHealth;
            int othersAlive = _encounters.AliveEnemyCount - (enemy != null && enemy.IsAlive ? 1 : 0);
            string name = definition.DisplayName;
            if (_enemyLineKind != DetailLine.Health || othersAlive != _enemyOthers || current != _enemyCurrent ||
                maximum != _enemyMaximum || !string.Equals(name, _enemyName, System.StringComparison.Ordinal))
            {
                _enemyLineKind = DetailLine.Health;
                _enemyName = name;
                _enemyCurrent = current;
                _enemyMaximum = maximum;
                _enemyOthers = othersAlive;
                _enemyStale = true;
                DetailsChanged();
            }
            _enemyBar.fillAmount = Fraction(current, maximum);
            RefreshStatus(definition);
        }

        // A room's line on the enemy label - a forge's name, the hall ahead, or nothing (null) - kept for the readout with
        // the room it names, so that a language change names it again (OnLanguageChanged).
        private void KeepEnemyLine(RoomDefinition named)
        {
            _enemyLineRoom = named;
            string line = named != null ? named.DisplayName : string.Empty;
            if (_enemyLineKind == DetailLine.Text && string.Equals(line, _enemyLine, System.StringComparison.Ordinal))
                return;
            _enemyLineKind = DetailLine.Text;
            _enemyLine = line;
            _enemyStale = true;
            DetailsChanged();
        }

        // One pip a room: a floor with more rooms than the scene has pips (the foundry's floor 1, its V0.1 elite before the
        // gate making seven) gets copies of the last pip, each a step further along the row at the scene's own spacing.
        // On the 1080-wide canvas the scene's six span x 52-614 and y 133-141 down from the safe area's top; a seventh
        // spans x 628-710: below the gold (to 106), above the relic badge and the loadout row (from 155), left of the
        // pause button (from 936) and inside the top surface (to 1056). The row has room for nine before the pause button
        // (RoomPipsThatFit; ClimbFloorContentTests holds every floor in the project to it, the 2026-11-04 render review's
        // second finding).
        public const int RoomPipsThatFit = 9;

        private void GrowRoomPips(int count)
        {
            int last = _roomPips.Length - 1;
            Vector2 step = last > 0
                ? _roomPips[last].rectTransform.anchoredPosition - _roomPips[last - 1].rectTransform.anchoredPosition
                : new Vector2(_roomPips[last].rectTransform.sizeDelta.x, 0f);
            var pips = new Image[count];
            System.Array.Copy(_roomPips, pips, _roomPips.Length);
            for (int i = _roomPips.Length; i < count; i++)
            {
                Image source = pips[i - 1];
                Image pip = Instantiate(source, source.transform.parent, false);
                pip.name = "Room Pip " + (i + 1);
                pip.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
                pip.rectTransform.anchoredPosition = source.rectTransform.anchoredPosition + step;
                pips[i] = pip;
            }
            _roomPips = pips;
        }

        // The pips as shown, the scene's and any copies GrowRoomPips made: HudArtView paints the copies too.
        internal int RoomPipCount => _roomPips?.Length ?? 0;
        internal Image RoomPipAt(int index) => _roomPips[index];

        // The wave's line on the details: the pack's or the enemy's victory, an enrage, or the wave under way (in a swarm
        // room, the ladder's).
        private void RefreshStatus(EnemyDefinition definition)
        {
            EnemyDefinition enraged = _encounters.EnragedDefinition;
            int kind, first = 0, second = 0;
            float seconds = 0f;
            string name = null;
            if (_encounters.IsCleared && _encounters.WaveEnemyCount > 1)
            {
                kind = 1;
                first = _encounters.WaveEnemyCount;
                second = _encounters.HitsTaken;
                seconds = _encounters.Elapsed;
            }
            else if (_encounters.IsCleared)
            {
                kind = 2;
                name = definition.DisplayName;
                second = _encounters.HitsTaken;
                seconds = _encounters.Elapsed;
            }
            else if (enraged != null)
            {
                kind = 3;
                name = enraged.DisplayName;
            }
            else
            {
                // A swarm room is one wave of the floor's for its whole life, and the line read "Wave 1/12" all through
                // the finale: there it counts the room's ladder, whose next wave walks in every SwarmRule.LadderSeconds.
                kind = 4;
                first = _encounters.IsInSwarmRoom ? _encounters.SwarmLadderWave : _encounters.WaveNumber;
                second = _encounters.WaveCount;
            }
            if (ReferenceEquals(_statusLabel.text, _statusText) && kind == _statusKind && first == _statusFirst &&
                second == _statusSecond && seconds == _statusSeconds &&
                string.Equals(name, _statusName, System.StringComparison.Ordinal))
                return;
            _statusLabel.text = kind == 1 ? string.Format(Loc.Numbers, _text.PackVictoryFormat, first, second, seconds)
                : kind == 2 ? string.Format(Loc.Numbers, _text.VictoryFormat, name, second, seconds)
                : kind == 3 ? string.Format(Loc.Numbers, _text.EnragedFormat, name)
                : string.Format(Loc.Numbers, _text.WaveFormat, first, second);
            _statusText = _statusLabel.text;
            _statusKind = kind;
            _statusFirst = first;
            _statusSecond = second;
            _statusSeconds = seconds;
            _statusName = name;
        }

        // The gold and experience lines change with every drop picked up, so they are made without string.Format's boxing
        // (HudText), as the same text. The compact count is grouped in the language's format, as the forge's gold is
        // (GearText.Gold): "1,250" in English, "1.250" in Turkish.
        private void RefreshGold()
        {
            // The readout's line (WriteDetails).
            _goldShown = _setup.Run.Gold;
            _goldAtRisk = _setup.Run.UnsecuredGold;
            _goldStale = true;
            DetailsChanged();
            if (_compactGold != null)
                // Ungrouped: the compact count's width is the top panel's, and English stays as it was ("999999").
                _compactGold.text = _setup.Run.Gold.ToString(Loc.Numbers);
        }

        private void RefreshWeapon()
        {
            using (PerformanceMarkers.PickHud.Auto())
            {
                _weaponLabel.text = string.Format(Loc.Numbers, _text.WeaponFormat, _setup.HeroWeapon.DisplayName,
                    _setup.Weapon.Damage, _setup.Weapon.Interval);
                if (_weaponName != null)
                    _weaponName.text = _setup.HeroWeapon.DisplayName;
            }
        }

        private void RefreshExperience()
        {
            RunState run = _setup.Run;
            _experienceLabel.text = HudText.Format(_text.ExperienceFormat, run.Level, run.Experience, run.ExperienceForNextLevel);
            _experienceBar.fillAmount = Fraction(run.Experience - run.ExperienceForCurrentLevel,
                run.ExperienceForNextLevel - run.ExperienceForCurrentLevel);
        }

        private static float Fraction(float value, float maximum) =>
            maximum > 0f ? Mathf.Clamp01(value / maximum) : 0f;

        private static bool AnyMissing(params Object[] references)
        {
            for (int i = 0; i < references.Length; i++)
            {
                if (references[i] == null)
                    return true;
            }
            return false;
        }

        private void OnDestroy()
        {
            if (!_subscribed)
                return;

            _hero.Changed -= RefreshHero;
            if (_encounters != null)
            {
                _encounters.ProgressChanged -= RefreshEncounter;
                _encounters.SwarmStepped -= RefreshEncounter;
            }
            _setup.Weapon.StatsChanged -= RefreshWeapon;
            _setup.Run.ExperienceChanged -= RefreshExperience;
            _setup.Run.GoldChanged -= RefreshGold;
            _setup.Upgrades.OfferChanged -= RefreshBadges;
            _setup.Pause.Changed -= RefreshDetails;
            if (_setup.Relic != null)
                _setup.Relic.Triggered -= RefreshRelic;
            Loc.Changed -= OnLanguageChanged;
        }
    }
}
