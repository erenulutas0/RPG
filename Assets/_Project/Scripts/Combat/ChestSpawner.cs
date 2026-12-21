using System;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Combat
{
    // Puts one chest on the floor for every combat room, on the spot ChestRule picks, and opens it when the hero walks
    // onto it: even rooms mend a quarter of the hero's health, odd rooms pay gold at the floor's rate. A chest stays open
    // where it was until the next room's chest replaces it. It runs after the floor's own services, as the simulation reads
    // the chest after the pit, the bell and the ash (AltarService says the whole order): on a frame both reach the hero, a
    // blow lands before the chest mends. Its Awake and OnEnable then follow every default script's; OnEnable catches up
    // with a first wave that spawned before it.
    [DefaultExecutionOrder(14)]
    public sealed partial class ChestSpawner : MonoBehaviour
    {
        [SerializeField] private EncounterController _encounters;
        [SerializeField] private Health _hero;
        [SerializeField] private CombatSetup _setup;
        [SerializeField] private ArenaView _arena;
        // Sorted with the combatants, so the hero walks in front of or behind the chest by depth.
        [SerializeField] private int _sortingOrder = 1;
        [SerializeField] private ChestArtSet _art;
        private bool _borrowed;
        private float _openingRemaining;
        private const float OpeningDuration = .18f;
        private Sprite _closed;
        private Sprite _open;
        private SpriteRenderer _renderer;
        private int _floorNumber;
        private int _roomNumber;
        private float _floorX;
        private float _floorY;
        // Where the chest stands, as placed; reported on opening rather than read back from the transform, which the
        // foundry's presentation depth may have moved in z (FoundryVisibilityView).
        private Vector3 _spot;
        private ChestReward _reward;
        private bool _subscribed;
        // Chests placed so far in this run, counted across floors: the ordinal the run's seed uses to decide what each
        // chest holds, so the third chest of a run is the third one wherever it stands.
        private int _chestIndex = -1;

        public bool HasChest => _renderer != null && _renderer.enabled;
        public bool IsOpen { get; private set; }
        public int ChestsOpened { get; private set; }
        // How many of those chests held a book, and what the last one held, so whoever reports an opening can name it
        // without listening to the upgrade service as well.
        public int BooksTaken { get; private set; }
        public UpgradeOption LastBook { get; private set; }
        public UpgradeRarity LastBookRarity { get; private set; }
        public bool UsesPaintedArt => _borrowed;
        public bool IsOpening => _openingRemaining > 0f;
        public float ChestFloorX => _floorX;
        public float ChestFloorY => _floorY;
        // docs/65 B4b: the open map's chests this spawner has paid (the encounter's OpenMapStepped), for tests.
        public int OpenMapChestsOpened { get; private set; }
        // The chest's one renderer (null if the spawner could not start), for presentation that restyles it.
        internal SpriteRenderer Body => _renderer;
        public event Action<ChestReward, Vector3> Opened;

        private void Awake()
        {
            if (_encounters == null || _hero == null || _setup == null || _arena == null)
            {
                Debug.LogError("ChestSpawner needs the encounter controller, the hero, the combat setup and the arena.", this);
                enabled = false;
                return;
            }

            _borrowed = _art != null && _art.IsValid;
            _closed = _borrowed ? _art.Closed : PixelSpriteFactory.CreateSprite(ChestArt.Draw(false), "Chest Closed", PixelSpriteFactory.BottomCentre);
            _open = _borrowed ? _art.Open : PixelSpriteFactory.CreateSprite(ChestArt.Draw(true), "Chest Open", PixelSpriteFactory.BottomCentre);
            var chest = new GameObject("Chest");
            chest.transform.SetParent(transform, false);
            _renderer = chest.AddComponent<SpriteRenderer>();
            _renderer.sprite = _closed;
            _renderer.sortingOrder = _sortingOrder;
            GroundedSorting.Attach(chest.transform, _renderer.sortingLayerID, _sortingOrder);
            _renderer.enabled = false;
        }

        private void OnEnable()
        {
            if (_renderer == null)
                return;
            _encounters.EncounterStarted += OnEncounterStarted;
            _encounters.OpenMapStepped += OnOpenMapStepped;
            _subscribed = true;
            // The first wave may have spawned before this spawner could listen.
            if (_encounters.WaveEnemyCount > 0)
                OnEncounterStarted();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                _encounters.EncounterStarted -= OnEncounterStarted;
                _encounters.OpenMapStepped -= OnOpenMapStepped;
                _subscribed = false;
            }
        }

        private void Update()
        {
            if (!HasChest || Time.deltaTime <= 0f)
                return;
            if (IsOpen)
            {
                if (_openingRemaining > 0f)
                {
                    _openingRemaining = Mathf.Max(0f, _openingRemaining - Time.deltaTime);
                    if (_openingRemaining == 0f) _renderer.sprite = _open;
                }
                return;
            }
            if (!_hero.IsAlive || _setup.Run == null || _setup.Run.HasEnded) return;
            if (ChestRule.IsWithinReach(_encounters.HeroFloorX, _encounters.HeroFloorY, _floorX, _floorY))
                Open();
        }

        // A new room's first wave brings a new chest; later waves of the same room leave it be.
        private void OnEncounterStarted()
        {
            if (_encounters.FloorNumber == _floorNumber && _encounters.RoomNumber == _roomNumber)
                return;

            _floorNumber = _encounters.FloorNumber;
            _roomNumber = _encounters.RoomNumber;
            // The room's own index, but after the open map's stair its place on today's floor 1 (docs/65 7.6: the
            // Captain's post's and the Warden's chests as shipped, the simulation's ChestRoomOf).
            int roomIndex = _encounters.ChestRoomIndex;
            _chestIndex++;
            // The foundry's finale (a swarm room; docs/47, built 2026-11-11): its chest - room 0's quarter heal - stands
            // where the hero arrives from floor 2's gate, so a hero the Warden left near dead is mended as the swarm opens.
            // Every other room's chest, and the hall arena's swarm room's, stands on ChestRule's spot.
            if (_encounters.IsInSwarmRoom && _arena.IsFoundryRegion)
            {
                _floorX = _encounters.HeroFloorX;
                _floorY = _encounters.HeroFloorY;
            }
            else
                ChestRule.SpotFor(roomIndex, _arena.Geometry, out _floorX, out _floorY);
            _reward = ChestRule.RewardFor(roomIndex, _chestIndex, _setup.Run != null ? _setup.Run.Seed : 0);
            IsOpen = false;
            _openingRemaining = 0f;
            _renderer.sprite = _closed;
            _spot = new Vector3(_floorX, ArenaFloor.WorldY(_floorY), 0f);
            _renderer.transform.position = _spot;
            _renderer.enabled = true;
        }

        private void Open()
        {
            IsOpen = true;
            ChestsOpened++;
            _openingRemaining = _borrowed ? OpeningDuration : 0f;
            _renderer.sprite = _borrowed ? _art.Opening : _open;
            Pay(_reward, _chestIndex);
            Opened?.Invoke(_reward, _spot);
        }

        // What a chest holds, into the run: a heal of the hero's maximum, or gold at the floor's rate and the run's tier;
        // and a book where the chest at that run ordinal holds one.
        private void Pay(ChestReward reward, int chestIndex)
        {
            if (reward.Kind == ChestRewardKind.Heal)
            {
                _hero.Heal(_hero.Maximum * reward.HealFraction);
            }
            else
            {
                FloorModifierDefinition modifier = _encounters.Floor != null ? _encounters.Floor.Modifier : null;
                _setup.Run.AddGold(FloorScaling.Gold(reward.Gold, modifier != null ? modifier.GoldPercent : 0f, _encounters.Tier));
            }
            // The book is granted before the opening is announced, so a report of this chest can name what it held.
            LastBook = null;
            LastBookRarity = UpgradeRarity.Common;
            if (reward.HoldsBook && _setup.Upgrades != null &&
                _setup.Upgrades.TryGrantBook(chestIndex, out UpgradeOption book, out UpgradeRarity rarity))
            {
                LastBook = book;
                LastBookRarity = rarity;
                BooksTaken++;
            }
        }

        // docs/65 B4b: a chest of the open map opened (the open phase's ChestField; drawn by OpenMapObjectivesView, not by
        // this spawner's own chest). It takes the run's next chest ordinal - the open map's chests come before the boss
        // room's, so the book's draw stays one a chest across the run - and pays what OpenPhaseRule.ChestRewardFor gives by the
        // order the phase's chests opened (heal, gold, heal: the three halls' chests they replace) - a heal at the phase's
        // lever (OpenPhaseLevers.ChestHealFraction, docs/65 B6; the simulation's body) - then says so as every chest does
        // (Opened: the run's telemetry, the coins and the heal's number).
        private void OnOpenMapStepped(OpenMapMoment moment, int chest)
        {
            OpenPhase phase = _encounters.OpenPhase;
            if (moment != OpenMapMoment.Chest || phase == null || chest < 0 || chest >= phase.Chests.Count || !_hero.IsAlive ||
                _setup.Run == null || _setup.Run.HasEnded)
                return;
            _chestIndex++;
            ChestReward reward = OpenPhaseRule.ChestRewardFor(phase.Chests.OrderOf(chest), _chestIndex, _setup.Run.Seed,
                phase.Levers.ChestHealFraction);
            OpenMapChestsOpened++;
            Pay(reward, _chestIndex);
            Opened?.Invoke(reward, new Vector3(phase.Chests.XOf(chest), ArenaFloor.WorldY(phase.Chests.YOf(chest)), 0f));
        }

        private void OnDestroy()
        {
            if (!_borrowed)
            {
                PixelSpriteFactory.Destroy(_closed);
                PixelSpriteFactory.Destroy(_open);
            }
        }
    }
}
