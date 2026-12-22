using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cryptforge.Sound
{
    // The scene's ear (docs/85 section 5): hears what the game already says - the events its views and telemetry listen to -
    // and reads, once a frame, the few moments nothing raises an event for (a skill ready again, a warning begun, a mark
    // withdrawn), asks the SoundDirector and hands what it allows to the output. It writes to nothing it hears. Only behind
    // development/sound.txt (CombatSetup adds it); without the file there is no listener, no source and no clip in memory.
    // After every service and view of the frame, so a mark that fell and a blow that landed this frame are both read once.
    [AddComponentMenu("")]
    [DefaultExecutionOrder(200)]
    public sealed class SoundStage : MonoBehaviour
    {
        // The hero's share of health the heartbeat starts at, and the one it must climb back over to be warned again.
        public const float LowHealth = .3f;
        public const float LowHealthOver = .45f;
        // A hit of this share of the hero's health and up sounds in full; a drain's tick at the least.
        private const float FullHurt = .12f;

        // Stands in for the AudioSource pool in a test, which has no Audio module to play through (SoundPlayer).
        internal static Func<Transform, ISoundOutput> OutputOverride;

        private CombatSetup _setup;
        private AttackController _attack;
        private Health _hero;
        private AbilityController _ability;
        private EncounterController _encounters;
        private ChestSpawner _chests;
        private ISoundOutput _output;
        private SoundDirector _director;

        private bool _on;
        private bool _awake;
        private float _volume = 1f;
        private bool _frozen;
        private int _weaponFrame = -1;
        private bool _low;
        private readonly bool[] _ready = new bool[AbilityController.SlotCount];

        private Health _boss;
        private bool _marked;
        private SoundCue _markedBy;
        private bool _enraged;
        private bool _breathing;
        private bool _pitWarned;
        private bool _bellWarned;
        private bool _ashWarned;
        private bool _ashRan;
        private int _tolls;
        private bool _wayOpen;
        private string _floorId;
        private bool _ended;

        private HoldToStrike _held;
        private PointerEventData _pointer;
        private readonly List<RaycastResult> _under = new List<RaycastResult>(16);

        public SoundDirector Director => _director;

        // Null where nothing can play: the built-in Audio module is not in the project yet (SoundPlayer).
        public static SoundStage Create(CombatSetup setup, AttackController attack, Health hero, AbilityController ability)
        {
            ISoundOutput output = Output(setup.transform);
            if (output == null)
            {
                Debug.LogWarning("Sound is switched on (development/sound.txt), but the project has no Audio module (com.unity.modules.audio in Packages/manifest.json; docs/85 section 6): the run is silent.");
                return null;
            }
            SoundStage stage = setup.gameObject.AddComponent<SoundStage>();
            stage.Initialize(setup, attack, hero, ability, output);
            return stage;
        }

        private static ISoundOutput Output(Transform parent)
        {
            if (OutputOverride != null)
                return OutputOverride(parent);
#if CRYPTFORGE_AUDIO
            return SoundPlayer.Create(parent);
#else
            return null;
#endif
        }

        private void Initialize(CombatSetup setup, AttackController attack, Health hero, AbilityController ability, ISoundOutput output)
        {
            _setup = setup;
            _attack = attack;
            _hero = hero;
            _ability = ability;
            _encounters = setup.Encounters;
            _output = output;
            var seconds = new float[SoundBook.CueCount][];
            for (int i = 0; i < seconds.Length; i++)
            {
                seconds[i] = new float[SoundBook.Of((SoundCue)i).Variants];
                for (int v = 0; v < seconds[i].Length; v++)
                    seconds[i][v] = output.SecondsOf((SoundCue)i, v);
            }
            _director = new SoundDirector(seconds, (uint)Environment.TickCount | 1u);
            for (int slot = 0; slot < _ready.Length; slot++)
                _ready[slot] = true;

            _chests = AchievementService.ChestsOf(setup.gameObject.scene);
            _attack.StruckWith += OnStruck;
            _hero.Damaged += OnHeroDamaged;
            _ability.Used += OnAbilityUsed;
            _ability.SkillUsed += OnSkillUsed;
            _encounters.EnemyDefeated += OnEnemyDefeated;
            _encounters.GateBossArrived += OnBossArrived;
            if (_chests != null)
                _chests.Opened += OnChestOpened;
            _setup.Drops.Collecting += OnDropCollecting;
            _setup.Run.LevelChanged += OnLevelChanged;
            _setup.Run.Ended += OnRunEnded;
            _setup.Upgrades.Selected += OnCardPicked;
            _setup.Upgrades.WeaponAcquired += OnWeaponAcquired;
            _setup.Forge.Selected += OnForgePicked;
            _setup.Pause.Changed += OnPauseChanged;
            _setup.Anvil.Struck += OnAnvilStruck;
            _setup.Relics.Forged += OnRelicForged;
            _setup.Warden.Marked += OnBossMarked;
            _setup.Warden.Slammed += OnBossSlammed;
            _setup.Warden.TideCalled += OnTideCalled;
            _setup.Pit.Erupted += OnPitErupted;
            SoundRuntime.Changed += ReadSettings;
            ReadSettings();
            OnPauseChanged();
            // A floor whose first room is its gate: the boss walked out as the encounters were set up, before this listened.
            if (_encounters.GateBoss != null)
                OnBossArrived();
        }

        private void OnDestroy()
        {
            SoundRuntime.Changed -= ReadSettings;
            if (_setup == null)
                return;
            // The run's own services go with the scene; these outlive this component when it alone is taken away.
            if (_attack != null)
                _attack.StruckWith -= OnStruck;
            if (_hero != null)
                _hero.Damaged -= OnHeroDamaged;
            if (_ability != null)
            {
                _ability.Used -= OnAbilityUsed;
                _ability.SkillUsed -= OnSkillUsed;
            }
            if (_encounters != null)
            {
                _encounters.EnemyDefeated -= OnEnemyDefeated;
                _encounters.GateBossArrived -= OnBossArrived;
            }
            if (_chests != null)
                _chests.Opened -= OnChestOpened;
            _setup.Drops.Collecting -= OnDropCollecting;
            _setup.Run.LevelChanged -= OnLevelChanged;
            _setup.Run.Ended -= OnRunEnded;
            _setup.Upgrades.Selected -= OnCardPicked;
            _setup.Upgrades.WeaponAcquired -= OnWeaponAcquired;
            _setup.Forge.Selected -= OnForgePicked;
            _setup.Pause.Changed -= OnPauseChanged;
            _setup.Anvil.Struck -= OnAnvilStruck;
            _setup.Relics.Forged -= OnRelicForged;
            if (_setup.Warden != null)
            {
                _setup.Warden.Marked -= OnBossMarked;
                _setup.Warden.Slammed -= OnBossSlammed;
                _setup.Warden.TideCalled -= OnTideCalled;
            }
            if (_setup.Pit != null)
                _setup.Pit.Erupted -= OnPitErupted;
        }

        private static double Now => Time.unscaledTimeAsDouble;

        // ---- Asking and playing ------------------------------------------------------------------------------------------

        private void Say(SoundCue cue, float strength = 1f)
        {
            if (_on && _director.TryPlay(cue, Now, out SoundPlay play, strength))
                Hand(play);
        }

        private void Hand(SoundPlay play)
        {
            // A duck this play began must hold from its first frame, its own voice's level included.
            _awake = true;
            SetLevels();
            _output.Play(play);
        }

        private void Hush(SoundCue cue)
        {
            int voice = _director.Stop(cue, Now);
            if (voice >= 0)
                _output.Stop(voice);
        }

        private void SetLevels()
        {
            double now = Now;
            float ambient = SoundBook.Gain(SoundBook.AmbientDb + (_frozen ? SoundBook.AmbientFrozenDb : 0f)) * _director.AmbientDuckGain(now);
            _output.SetLevels(_volume * _director.DuckGain(SoundCategory.Crowd, now), _volume * _director.DuckGain(SoundCategory.Reward, now),
                _volume * _director.DuckGain(SoundCategory.Hero, now), _volume * _director.DuckGain(SoundCategory.Danger, now),
                _volume * _director.DuckGain(SoundCategory.Interface, now), _volume * ambient);
        }

        // The pause screen's row: off stops everything where it stands, and nothing is asked until it is on again.
        private void ReadSettings()
        {
            bool on = SoundRuntime.IsOn;
            _volume = SoundVolume.Gain(SoundRuntime.VolumePercent);
            if (on != _on)
            {
                _on = on;
                if (!on)
                    _output.Silence();
                else
                    _floorId = null;
            }
            SetLevels();
        }

        private void OnPauseChanged()
        {
            bool frozen = _setup.Pause.IsFrozen;
            if (frozen != _frozen)
            {
                _frozen = frozen;
                _director.SetFrozen(frozen, Now);
                _output.SetFrozen(frozen);
            }
            SetLevels();
        }

        // ---- What the game says ------------------------------------------------------------------------------------------

        private void OnStruck(Health target, WeaponRuntime weapon) =>
            Say(weapon.LastStrikeCritical ? SoundCue.Crit : SoundBook.HitOf(weapon.Pattern.Behavior));

        private void OnEnemyDefeated(Health enemy)
        {
            if (!ReferenceEquals(enemy, _encounters.GateBoss) && !ReferenceEquals(enemy, _boss))
                Say(SoundCue.Kill);
        }

        private void OnHeroDamaged(DamageContext hit)
        {
            if (hit.Amount > 0f && _hero.Maximum > 0f)
                Say(SoundCue.HeroHurt, hit.Amount / _hero.Maximum / FullHurt);
        }

        private void OnAbilityUsed() => Cast(1, _ability.Ability);

        private void OnSkillUsed(int slot, AbilityRuntime skill) => Cast(slot, skill);

        private void Cast(int slot, AbilityRuntime skill)
        {
            _ready[slot - 1] = false;
            Say(SoundBook.CastOf(skill.Kind));
        }

        private void OnDropCollecting(GroundDrops.Drop drop)
        {
            if (_on && _director.TryPickup(drop.Gold > 0, drop.Experience > 0, Now, out SoundPlay play))
                Hand(play);
            _awake = true;
        }

        private void OnChestOpened(ChestReward reward, Vector3 at) => Say(SoundCue.Chest);

        private void OnLevelChanged() => Say(SoundCue.LevelUp);

        // A weapon's card is heard as the weapon (raised first, in the same pick), not as a card.
        private void OnWeaponAcquired(WeaponCard card, WeaponRuntime weapon)
        {
            _weaponFrame = Time.frameCount;
            Say(SoundCue.NewWeapon);
        }

        private void OnCardPicked(UpgradeOption option, int slot)
        {
            if (Time.frameCount != _weaponFrame)
                Say(SoundCue.CardPick);
        }

        private void OnForgePicked(ForgeOption option, int slot) => Say(SoundCue.CardPick);

        private void OnRelicForged(RelicOption relic) => Say(SoundCue.AnvilStrike);

        private void OnAnvilStruck(AnvilAttempt attempt)
        {
            _held = null;
            Say(SoundCue.AnvilStrike);
            Say(attempt.Strike.Success ? SoundCue.AnvilSuccess : SoundCue.AnvilMiss);
        }

        private void OnBossArrived() => Say(SoundCue.BossReveal);

        private void OnBossMarked()
        {
            WardenSlamService boss = _setup.Warden;
            _markedBy = boss.Regent != null ? SoundCue.TellRegent : boss.Myrr != null ? SoundCue.TellMyrr : boss.Nine != null
                ? SoundCue.TellNine : boss.Astronomer != null ? SoundCue.TellAstronomer : SoundCue.TellWarden;
            _marked = true;
            Say(_markedBy);
        }

        private void OnBossSlammed(bool hit)
        {
            _marked = false;
            switch (_markedBy)
            {
                case SoundCue.TellRegent: Say(SoundCue.SlamRegent); break;
                case SoundCue.TellMyrr: Say(SoundCue.SlamMyrr); break;
                case SoundCue.TellNine: Say(SoundCue.SlamNine); break;
                case SoundCue.TellAstronomer: Say(SoundCue.SlamAstronomer); break;
                default: Say(SoundCue.SlamWarden); break;
            }
        }

        private void OnTideCalled() => Say(SoundCue.TellAsh);

        private void OnPitErupted()
        {
            _pitWarned = false;
            Say(SoundCue.PitErupt);
        }

        private void OnRunEnded()
        {
            _ended = true;
            // Extracting is the player's own way out with the gold: it is won as a cleared Descent is.
            Say(_setup.Run.Outcome == RunOutcome.Defeat ? SoundCue.Defeat : SoundCue.Victory);
        }

        // ---- What nothing raises an event for ----------------------------------------------------------------------------

        private void LateUpdate()
        {
            // Read with the sound off too: turned on again, it would tell of a boss that fell and a bell that rang meanwhile.
            ReadHero();
            ReadBoss();
            ReadFloor();
            if (!_on)
                return;
            ReadTap();
            if (!_awake)
                return;
            double now = Now;
            while (_director.TryNext(now, out SoundPlay play))
                _output.Play(play);
            SetLevels();
            // Asleep, a frame costs the readings above and no source is touched.
            _awake = !_director.IsQuiet(now);
        }

        private void ReadHero()
        {
            // Under a choice, the pause or the resume offer nothing of the hero's moves: a heartbeat there would warn of nothing.
            if (_frozen)
                return;
            for (int slot = 1; slot <= _ready.Length; slot++)
            {
                AbilityRuntime skill = _ability.SkillAt(slot);
                bool ready = skill == null || skill.IsReady;
                if (ready && !_ready[slot - 1] && !_ended)
                    Say(SoundCue.SkillReady);
                _ready[slot - 1] = ready;
            }
            float share = _hero.Maximum > 0f ? _hero.Current / _hero.Maximum : 1f;
            if (_low && share > LowHealthOver)
                _low = false;
            else if (!_low && share < LowHealth && _hero.IsAlive && !_ended)
            {
                _low = true;
                Say(SoundCue.LowHealth);
            }
        }

        private void ReadBoss()
        {
            WardenSlamService warden = _setup.Warden;
            Health boss = warden.Boss;
            // The mark went without its blow: the boss fell, or the run ended.
            if (_marked && !warden.IsMarked)
            {
                _marked = false;
                Hush(_markedBy);
            }
            if (_boss != null && boss == null && !_boss.IsAlive && !_ended)
                Say(SoundCue.BossFall);
            _boss = boss;
            bool enraged = boss != null && warden.IsEnraged;
            if (enraged && !_enraged)
                Say(SoundCue.BossEnrage);
            _enraged = enraged;
            bool breathing = boss != null && warden.KeepsCount && warden.Count.IsBreathing;
            if (breathing && !_breathing)
                Say(SoundCue.TellNineBreath);
            else if (!breathing && _breathing && (boss == null || _ended))
                Hush(SoundCue.TellNineBreath);
            _breathing = breathing;
        }

        private void ReadFloor()
        {
            PitEruptionService pit = _setup.Pit;
            bool pitWarns = pit.IsActive && pit.IsRunning && pit.Clock.IsWarning;
            if (pitWarns && !_pitWarned)
                Say(SoundCue.TellPit);
            else if (!pitWarns && _pitWarned)
                Hush(SoundCue.TellPit);
            _pitWarned = pitWarns;

            BellService bell = _setup.Bell;
            if (bell != null && bell.IsActive)
            {
                int tolls = bell.Clock.Tolls;
                bool warns = bell.IsRunning && bell.Clock.IsWarning;
                if (tolls != _tolls)
                    Say(SoundCue.BellToll);
                else if (warns && !_bellWarned)
                    Say(SoundCue.TellBell);
                else if (!warns && _bellWarned)
                    Hush(SoundCue.TellBell);
                _tolls = tolls;
                _bellWarned = warns;
            }

            AshTideService ash = _setup.AshTide;
            bool ashRuns = ash != null && ash.IsActive && ash.IsRunning;
            bool ashWarns = ashRuns && ash.Reading.Phase == AshTidePhase.Warning;
            if (ashWarns && !_ashWarned)
                Say(SoundCue.TellAsh);
            // The boss fell or the run ended: neither the floor's tide nor the one he called comes any more.
            else if (_ashRan && !ashRuns)
                Hush(SoundCue.TellAsh);
            _ashWarned = ashWarns;
            _ashRan = ashRuns;

            bool open = (_encounters.IsGateExitOpen || _encounters.IsStairOpen) && !_ended;
            if (open && !_wayOpen)
                Say(SoundCue.GateOpen);
            _wayOpen = open;

            string floor = _encounters.Floor != null ? _encounters.Floor.Id : null;
            if (_on && floor != _floorId)
            {
                _floorId = floor;
                _output.SetAmbient(SoundBook.AmbientOf(floor));
            }
        }

        // A finger down on a button is the button's click; on the Anvil's strike it is the hold, for as long as it is held.
        // The skills' buttons say nothing of their own: the skill does.
        private void ReadTap()
        {
            if (_held != null && !_held.IsHolding)
            {
                _held = null;
                Hush(SoundCue.AnvilHold);
            }
            EventSystem events = EventSystem.current;
            if (events == null || !Input.GetMouseButtonDown(0))
                return;
            _pointer ??= new PointerEventData(events);
            _pointer.position = Input.mousePosition;
            _under.Clear();
            events.RaycastAll(_pointer, _under);
            if (_under.Count == 0)
                return;
            Press(_under[0].gameObject.GetComponentInParent<Button>());
        }

        internal void Press(Button button)
        {
            if (button == null || !button.IsInteractable())
                return;
            if (button.TryGetComponent(out HoldToStrike hold))
            {
                if (!hold.IsHolding)
                    return;
                _held = hold;
                Say(SoundCue.AnvilHold);
                return;
            }
            if (button.GetComponentInParent<AbilityButtonView>() == null && button.GetComponentInParent<JumpButtonView>() == null)
                Say(SoundCue.Tap);
        }
    }
}
