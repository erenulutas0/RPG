using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression;
using UnityEngine;

namespace Cryptforge.UI
{
    // Pooled strikes, hit sparks, numbers, deaths, arrivals and coins. Optional imported slash/spark/death frames are borrowed;
    // remaining procedural sprites are generated once in Awake. Per-hit effects reuse objects and arrays. Effects run
    // on scaled time so a pause freezes them; the shake runs on unscaled time so it always settles. Each effect above the
    // floor remembers the floor it stands on, which the foundry turns into depth while a camera renders
    // (FoundryVisibilityView); everywhere else that height is never read. The skills draw here too (docs/45): a burning
    // enemy's flame (BurnFlames, its own pool of one renderer per burning enemy), each Crucible Vent eruption, the ember
    // Ember Memory passes to a neighbour, and the Forge Burst's shockwave and sparks. Their painted art (a
    // SkillEffectArtSet, one sheet per effect family) is borrowed and cut into sprites here, as the painted strikes are
    // borrowed; without it they fall back to the pixel art BurnArt and EffectArt draw. Painted, the Vent's cast rings the
    // hero in ember rather than in the ability's steel seal, and the Forge Burst flashes at the hero. The Daggers' double
    // slash, the crit star, the smoke, the coins and the numbers are painted too when a CombatFeedbackArtSet is given (one
    // sheet for them all, cut here likewise), and otherwise EffectArt's pixel art. The Staff's hit is painted when the
    // strike set carries its ring and burst (cut here likewise), and otherwise the procedural ring StaffSplashArt draws,
    // which the Vent's eruptions fall back to, tinted ember, when the skill set carries no painted eruption ring. The
    // Cinder Saw's blade and edge ring are painted the same way when the strike set carries them, and otherwise
    // EffectArt's pixel blade and the procedural ring, tinted. docs/57's four new skills draw here when the skill set
    // carries their painted families (each optional): Iron Resolve's iron bell over the hero and its ring of rivets, the
    // Shield Rush's wake and impact, the Flame Sigil's burning glyph on the floor and Cinder Ward's whirling shell and its
    // flares at the strikers; without a family its skill draws nothing of its own, as before they were painted.
    public sealed class CombatEffectsView : MonoBehaviour
    {
        private sealed class Effect
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public float FrameDuration;
            public float Lifetime;
            public float Elapsed;
            public bool Loop;
            public Vector3 Origin;
            public Vector3 Velocity;
            public float Gravity;
            public bool Active;
            public bool Fade;
            // The colour a fading effect fades from; white for everything but the arrival puff.
            public Color Tint;
            // How far a fading effect settles into the floor as it goes, in world units.
            public float Sink;
            public bool AbilityPulse;
            public bool StaffPulse;
            // The Forge Burst's shockwave, which races out from the hero to PulseRadius.
            public bool Shockwave;
            public float PulseRadius;
            // Turned along its flight each frame: a sprite drawn facing +x, a streak whose tail trails behind it.
            public bool FaceMotion;
            // Drawn above the floor and standing on Ground (world): the feet of the actor it belongs to, or the floor under
            // the point it was placed at. Floor pulses never are; they already sort under the foundry's structures.
            public bool AboveFloor;
            public Vector3 Ground;
            // The game-feel pass's motes (docs/43 section 1): fading in and out over the whole life rather than only at its
            // end, and shrinking from the scale armed (BaseScale) as they go.
            public bool FadeAll;
            public bool Shrink;
            public float BaseScale;
        }

        // Numbers are read, not seen as things in the world, so they stay on the flat layer over every foundry structure,
        // like the HUD: a structure edge crossing a rising number would cut digits off and change the value it reads, and
        // an enemy hidden behind a structure is still marked by its silhouette, which its number rises from.
        private sealed class Number
        {
            public Transform Transform;
            public SpriteRenderer[] Digits;
            public int DigitCount;
            public Vector3 Ground;
            public float Elapsed;
            public Vector3 Origin;
            public bool Active;
        }

        // One slot of the current wave. Health.Damaged carries only the context, so each slot forwards its own enemy; the
        // slots are bound and released as waves come and go, never allocated per hit.
        private sealed class EnemyWatch
        {
            private readonly CombatEffectsView _view;
            public Health Enemy;
            public Transform Root;
            public Vector3 BodyOffset;
            public EnemyLookView Look;
            // OnDamaged as one delegate for the watch's life, so binding a newcomer allocates none.
            public readonly System.Action<DamageContext> Handler;

            public EnemyWatch(CombatEffectsView view)
            {
                _view = view;
                Handler = OnDamaged;
            }

            public void OnDamaged(DamageContext context) => _view.OnEnemyDamaged(this, context);
        }

        // Where effects land on an enemy whose body has no renderer yet, above its feet.
        private const float DefaultBodyHeight = 0.45f;
        private const float NumberLift = 0.25f;
        private const float NumberJitter = 0.35f;
        private const float StrikeFrameDuration = 0.05f;
        private const float StaffPulseDuration = .21f;
        // docs/63's shared weapons: the tracer's two frames over its short life (the shell's and the shot's), the shell's
        // last stretch above its target, the longest shot drawn whole (a farther target shows the shot's last 2.5 units),
        // and the Mortar's ember ring (BurnTint's ember, a little hotter).
        private const float TracerFrameDuration = .06f;
        private const float TracerSeconds = .16f;
        private const float MortarShellLength = 1.1f;
        private const float BowTracerLength = 2.5f;
        private static readonly Color MortarTint = new Color(1f, .52f, .18f, 1f);
        // The painted Staff hit's frame times: its floor ring a little longer than the procedural ring's 0.21 s, so its
        // break into four arcs reads as it fades, and the burst on the struck body over its first part.
        private const float PaintedStaffRingFrameDuration = .048f;
        private const float PaintedStaffBurstFrameDuration = .04f;
        private const float StarFrameDuration = 0.07f;
        private const float SparkFrameDuration = 0.06f;
        private const float SmokeFrameDuration = 0.12f;
        private const float SmokeRise = 0.4f;
        private const float SmokeScale = 0.55f;
        // A horde enemy's arrival: its body fades in over this long (EnemyLookView.Arrive) over a faint ember puff at its
        // feet, the death smoke's frames thinner, smaller and quicker. The puffs keep slots of their own past the shared
        // pool, so a crowd walking in never cuts a death's remains short.
        internal const float ArrivalSeconds = 0.25f;
        private const int PuffSlots = 6;
        private const float PuffFrameDuration = 0.1f;
        private const float PuffRise = 0.25f;
        // The puff's centre starts just above the feet, so it billows round the ankles rather than under the floor.
        private const float PuffLift = 0.08f;
        private const float PuffScale = 0.4f;
        private static readonly Color PuffTint = new Color(1f, 1f, 1f, 0.55f);
        // Burn's ember (docs/45): the Arcanist's accent, #E77232.
        private static readonly Color BurnTint = new Color(.906f, .447f, .196f, 1f);
        // The remains settle this far into the floor as they fade, so a fall ends lying down rather than lifting off.
        private const float RemainsSink = 0.05f;
        // A boss's own fall (EnemyArtSet.HasFall) plays for over a second, so it keeps a slot of its own past the bursts:
        // the sparks, falls and coins of a crowd meanwhile never cut it short. One boss falls at a time.
        private const int FallSlots = 1;
        // A horde enemy's own death (EnemyArtSet.HasOwnDeath) plays for about 0.6 s where a crowd may be dying round it,
        // so the deaths keep slots of their own past the boss's fall, round robin among themselves: one for each enemy
        // the scene lets stand at once (PackLayout.MaxPackSize, horde and waves together) and eight for the newcomers
        // that could walk in and die within one death (the horde's spawns are a quarter of a second apart, and a node's
        // next wave waits a second). So a crowd falling together never cuts a death short, and the deaths never take the
        // shared pool's slots from the sparks, strikes and coins they fall among.
        internal const int DeathSlots = PackLayout.MaxPackSize + 8;
        // The game-feel pass (docs/43 section 1, 2026-11-22): a fallen enemy dissolves - a few ash motes lift off its body
        // and thin to nothing over about 0.3 s, over its remains - and a horde newcomer rises out of embers that drift up
        // round its feet as it fades in. The motes keep slots of their own past the deaths', round robin among
        // themselves, so they never cut short a remains, a strike or a burst; when every slot is busy the oldest mote gives
        // way. How many a death throws falls as a crowd falls together (GameFeel.MotesPerDeath over the deaths of the last
        // 0.3 s: six for a few, three for a busy fight, one past thirty at once), the arrivals' likewise, so a crowd's end
        // costs little more than one enemy's. The mote is FeelArt's code-drawn disc; no painted frame.
        internal const int AshSlots = 64;
        private const float AshWindow = .3f;
        private const float AshSeconds = .3f;
        private const float AshSecondsSpread = .12f;
        private const float AshRise = .45f;
        private const float AshRiseSpread = .35f;
        private const float AshSize = .035f;
        private const float AshSizeSpread = .025f;
        private const float EmberSeconds = .28f;
        private const float EmberRise = .7f;
        private const float EmberSize = .03f;
        private const int AshSeed = 61;
        private static readonly Color AshGrey = new Color(.45f, .42f, .4f, .85f);
        private static readonly Color AshEmber = new Color(1f, .52f, .2f, .9f);
        // The floors' own dissolves: frost motes on the ice (docs/49), the garden's violet on the Gloam (docs/51).
        private static readonly Color AshFrost = new Color(.78f, .9f, 1f, .8f);
        private static readonly Color AshGloam = new Color(.78f, .62f, 1f, .8f);
        private const float CoinFrameDuration = 0.08f;
        private const float CoinGravity = 9.8f;
        private const float CoinLaunch = 2.4f;
        private const float CoinSpread = 0.9f;
        private const int CoinCount = 3;
        private const float MinRingScale = 0.75f;
        private const float MaxRingScale = 1.5f;
        // The skills' bursts - eruptions, passed embers, the Forge Burst's shockwave and sparks - keep slots of their own
        // past the puffs, round robin among themselves: a Vent across a crowd never cuts short the falls and hit sparks it
        // causes, and they never cut short its eruptions. Forty holds ten full eruptions at once.
        private const int BurstSlots = 40;
        // A Crucible Vent eruption: the column, scaled by the stacks it spent, and the embers it throws up, which rise
        // faster and larger with more stacks; a second cluster from three stacks.
        private const float VentColumnFrameDuration = 0.08f;
        private const float VentColumnScale = 0.62f;
        private const float VentColumnScalePerStack = 0.1f;
        private const float VentEmberFrameDuration = 0.2f;
        private const float VentEmberDuration = 0.6f;
        private const float VentEmberRise = 0.7f;
        private const float VentEmberRisePerStack = 0.12f;
        private const float VentEmberScale = 0.8f;
        private const float VentEmberScalePerStack = 0.08f;
        // How far up the column, at its scale, the embers leave it.
        private const float VentEmberLift = 0.45f;
        // Ember Memory's passed ember: from the fallen body to its neighbour's in this long, over an arc this high.
        internal const float SpreadFlightSeconds = 0.24f;
        private const float SpreadArcHeight = 0.35f;
        private const float SpreadFrameDuration = 0.06f;
        // The Forge Burst's shockwave grows from this share of the burst's reach to all of it, then fades.
        private const float ShockwaveFrameDuration = 0.07f;
        private const float ShockwaveGrowSeconds = 0.16f;
        private const float ShockwaveStart = 0.25f;
        // World radius of the pixel shockwave sprite at scale 1; the painted one is a unit ring.
        private const float PixelShockwaveSpriteRadius = EffectArt.ShockwaveRadius / PixelSpriteFactory.PixelsPerUnit;
        // The painted bursts' frame times: the painted strips carry more frames than the pixel ones, over about as long
        // (the eruption a little longer, so its column reads at phone size before it breaks).
        private const float PaintedVentColumnFrameDuration = 0.05f;
        private const float PaintedVentEmberFrameDuration = 0.15f;
        private const float PaintedShockwaveFrameDuration = 0.06f;
        private const float PaintedForgeSparkFrameDuration = 0.1f;
        // The painted eruption ring outlasts the procedural ring's 0.21 s a little, so its flames read at phone size before
        // it tears into embers and fades. It burns as painted on a full burn, cooler, redder and fainter the fewer stacks
        // the eruption spent.
        private const float PaintedVentSplashFrameDuration = 0.055f;
        private static readonly Color VentSplashCool = new Color(1f, .7f, .55f, .75f);
        // The painted Vent's cast ring burns out over the ability pulse's life; the Forge Burst's flash is gone faster,
        // centred on the hero's body this high over its feet.
        private const float VentCastFrameDuration = 0.07f;
        private const float ForgeFlashFrameDuration = 0.04f;
        private const float ForgeFlashLift = 0.5f;
        // Its sparks fly out along the floor at 1.6-2.4 times the reach a second, popping up as they go.
        internal const int ForgeSparkCount = 8;
        private const float ForgeSparkDuration = 0.3f;
        private const float ForgeSparkGravity = 6f;
        private const float ForgeSparkPop = 1.2f;
        private const float ForgeSparkLift = 0.3f;
        private const float ForgeSparkSpeed = 1.6f;
        private const float ForgeSparkSpeedSpread = 0.8f;
        // The painted feedback's frame times: its strips carry more frames than the pixel ones, the cuts and the star over
        // about as long, the death smoke and the arrival puff over exactly as long, and the coin one whole turn in eight.
        private const float PaintedDoubleSlashFrameDuration = 0.04f;
        private const float PaintedStarFrameDuration = 0.05f;
        private const float PaintedSmokeFrameDuration = 0.06f;
        private const float PaintedPuffFrameDuration = 0.05f;
        private const float PaintedCoinFrameDuration = 0.04f;
        // Sorting orders above the base: the floor ring lowest, coins highest. A burning enemy's flame sits on the base
        // itself, over the combatants and under every spark and strike that lands on it.

        private const int FlameOrder = 0;
        private const int SparkOrder = 1;
        private const int SmokeOrder = 1;
        private const int StrikeOrder = 2;
        private const int StarOrder = 3;
        private const int CoinOrder = 4;
        private const int NumberSeed = 41;
        private const int CoinSeed = 43;
        private const int ShakeSeed = 47;
        private const int VentEmberSeed = 57;
        private const int ForgeSparkSeed = 59;
        // docs/57's four new skills (SkillEffectArtSet's optional families, painted by build_hero_skill_vfx.py). Iron
        // Resolve's bell closes over the hero, holds while the guard does and falls away as it ends, following the hero in
        // a slot of its own, and its rivets stamp the floor a unit round the feet over 0.3 s (docs/57 3.1).
        internal const float ResolveCloseFrameDuration = .06f;
        internal const float ResolveHoldFrameDuration = .15f;
        internal const float ResolveEndFrameDuration = .07f;
        private const float ResolveRivetFrameDuration = .1f;
        internal const float ResolveRivetRadius = 1f;
        // Shield Rush: the wake rides the hero's middle, this high over its feet, for the dash and finishes where it ends;
        // the impact stands this far before the hero along the dash, where its shield meets what stopped it.
        private const float RushStreakFrameDuration = .06f;
        private const float RushImpactFrameDuration = .05f;
        internal const float RushLift = .45f;
        internal const float RushImpactReach = .3f;
        // Flame Sigil: ignited from Ilya's feet outward over IgniteSeconds, the glyph grown from this share of its radius
        // to all of it, then burning in a loop until the zone fades, dimming over its last second to this share.
        internal const float SigilIgniteSeconds = .2f;
        internal const float SigilIgniteStart = .3f;
        private const float SigilFrameDuration = .1f;
        private const float SigilDimSeconds = 1f;
        internal const float SigilDimTo = .3f;
        // Cinder Ward: its shell rising round Ilya, whirling while the ward holds and blowing apart as it ends or is spent,
        // following her in a slot of its own; a flare at each striker whose blow it absorbed.
        internal const float WardRaiseFrameDuration = .06f;
        private const float WardShellFrameDuration = .08f;
        internal const float WardBreakFrameDuration = .07f;
        private const float WardFlareFrameDuration = .05f;

        [SerializeField] private EncounterController _encounter;
        [SerializeField] private Health _hero;
        [SerializeField] private AttackController _heroAttack;
        // Optional: the hero's ability, whose burst rings the hero at its full radius.
        [SerializeField] private AbilityController _heroAbility;
        // Optional: the chests, whose opening pops coins or shows the heal.
        [SerializeField] private ChestSpawner _chests;
        [SerializeField] private Camera _camera;
        // Draws sprites; the built-in Sprites-Default material does.
        [SerializeField] private Material _material;
        [SerializeField] private StrikeArtSet _paintedArt;
        public bool UsesPaintedStrikes => _paintedArt != null && _paintedArt.IsValid;
        // The Staff's painted ring and burst ride the strike set too, but neither needs nor is needed by its slash and spark.
        public bool UsesPaintedStaffBlast => _paintedArt != null && _paintedArt.HasStaffBlast;
        // The Cinder Saw's painted blade and ring ride the strike set as well, needing nothing else of it.
        public bool UsesPaintedSaw => _paintedArt != null && _paintedArt.HasCinderSaw;
        // Optional: the skills' painted effects; without them the skills draw the pixel art.
        [SerializeField] private SkillEffectArtSet _skillArt;
        public SkillEffectArtSet SkillArt => _skillArt;
        public bool UsesPaintedSkills => _skillArt != null && _skillArt.IsValid;
        // Optional: the painted double slash, crit star, smoke, coin and numerals; without them, EffectArt's pixel art.
        [SerializeField] private CombatFeedbackArtSet _feedbackArt;
        public bool UsesPaintedFeedback => _feedbackArt != null && _feedbackArt.IsValid;
        [SerializeField, Min(1)] private int _effectPoolSize = 24;
        [SerializeField, Min(1)] private int _numberPoolSize = 12;
        // Effects draw from this order up to four above it, over the combatants; numbers draw over the health bars.
        [SerializeField] private int _sortingOrder = 5;
        [SerializeField] private int _numberSortingOrder = 12;
        [SerializeField, Min(0f)] private float _numberRise = 0.6f;
        [SerializeField, Min(0.01f)] private float _numberDuration = 0.7f;
        [SerializeField, Min(0.01f)] private float _coinDuration = 0.5f;
        // The blast ring shows this fraction of the staff's splash radius: the whole radius would ring the entire platform.
        [SerializeField, Range(0.1f, 1f)] private float _ringSplashFraction = 0.5f;
        [SerializeField, Min(0f)] private float _shakeAmplitude = 0.03f;
        [SerializeField, Min(0.01f)] private float _shakeDuration = 0.1f;

        private readonly List<Sprite> _sprites = new List<Sprite>();
        // Sprites cut from the painted skill sheets: this view owns them, the art set owns the sheets.
        private readonly List<Sprite> _cutSprites = new List<Sprite>();
        private Sprite[] _slash;
        private Sprite[] _ring;
        // The Staff's hit: the painted ring, or the procedural _ring when the strike set has none, and the painted burst on
        // the struck body (null without the painted ring), with the ring's frame time.
        private Sprite[] _staffRing;
        private Sprite[] _staffBurst;
        private float _staffRingFrameDuration;
        private Sprite[] _abilityPulse;
        private int _groundOrder;
        private Sprite[] _doubleSlash;
        private Sprite[] _star;
        private Sprite[] _spark;
        // docs/63's shared weapons: the Forge Bow's tracer and the Magma Mortar's falling shell (EffectArt.TracerFrames),
        // pinned at their heads and stretched along the shot.
        private Sprite[] _tracer;
        // docs/63 phase 2's Cinder Saw: its spinning blade, circling the hero in its own slot, and the ring its aura's edge
        // shows - the strike set's painted blade and ring, or EffectArt.SawFrames and the procedural _ring - with the frame
        // times and the ring's tint of the art in use.
        private Sprite[] _saw;
        private Sprite[] _sawRing;
        private float _sawFrameDuration;
        private float _sawRingFrameDuration;
        private Color _sawRingTint;
        // The scene's setup, for the id of the weapon behind a strike (WeaponIdOf); null in a scene without one.
        private CombatSetup _setup;
        private Sprite[] _smoke;
        private Sprite[] _coin;
        private Sprite[] _digits;
        private Sprite[] _critDigits;
        private Sprite[] _ventColumn;
        private Sprite[] _ventEmbers;
        private Sprite[] _emberArc;
        private Sprite[] _shockwave;
        private Sprite[] _forgeSpark;
        // Painted only: the Vent's ember cast ring and the Forge Burst's flash.
        private Sprite[] _ventCast;
        private Sprite[] _forgeFlash;
        // Painted only, when the skill set carries it: the Vent's eruption ring; without it, the procedural _ring in ember.
        private Sprite[] _ventSplash;
        // Painted only, when the skill set carries their families: docs/57's four new skills. Without a family its skill
        // draws nothing of its own, as before they were painted (the Vanguard's rendered dash still plays the Rush).
        private Sprite[] _resolveClose;
        private Sprite[] _resolveHold;
        private Sprite[] _resolveEnd;
        private Sprite[] _resolveRivets;
        private Sprite[] _rushStreak;
        private Sprite[] _rushImpact;
        private Sprite[] _sigilIgnite;
        private Sprite[] _sigilGlyph;
        private Sprite[] _wardRaise;
        private Sprite[] _wardShell;
        private Sprite[] _wardBreak;
        private Sprite[] _wardFlare;
        // Where each skill's own slot stands: a shell rising, holding or falling away; the glyph igniting or burning.
        internal enum SkillStage { Off, Rising, Holding, Ending }
        private SkillStage _guardStage;
        private SkillStage _wardStage;
        private SkillStage _sigilStage;
        private AbilityRuntime _guard;
        private AbilityRuntime _ward;
        // The health state whose absorbed blows flare (the hero's, bound at its first ward), the glyph's time since it was
        // drawn, and the Rush's screen heading while its wake rides the hero.
        private HealthState _wardHealth;
        private float _sigilTime;
        private bool _rushRiding;
        // The wake rides a Phase Dash (the Riftblade's placeholder): no shield impact as it ends.
        private bool _rushWithoutImpact;
        private float _rushAngle;
        // The frame times of the art in use, painted or pixel, and the shockwave sprite's world radius at scale 1.
        private float _ventColumnFrameDuration;
        private float _ventEmberFrameDuration;
        private float _shockwaveFrameDuration;
        private float _forgeSparkFrameDuration;
        private float _shockwaveSpriteRadius;
        // The same for the feedback art in use, and its numerals' stride and glyph width, normal and crit, in world units.
        private float _doubleSlashFrameDuration;
        private float _starFrameDuration;
        private float _smokeFrameDuration;
        private float _puffFrameDuration;
        private float _coinFrameDuration;
        private float _digitStride;
        private float _critDigitStride;
        private float _digitWidth;
        private float _critDigitWidth;
        // The painted cuts are drawn leading rightward and mirror for a target on the hero's left; the pixel ones never do.
        private bool _mirrorCuts;
        private GameObject _poolRoot;
        private Effect[] _effects;
        private BurnFlames _flames;
        private int _nextBurst;
        private int _ventCount;
        private int _forgeBursts;
        private Number[] _numbers;
        private EnemyWatch[] _watches;
        // The floor's horde, watched by its places, so its hits and falls show as the wave's do.
        private EnemyWatch[] _hordeWatches;
        private int _watchCount;
        private int _nextEffect;
        private int _nextPuff;
        private int _nextDeath;
        // The motes' slots and their budgets (game feel): the deaths and the arrivals of the last AshWindow.
        private Sprite[] _mote;
        private int _nextAsh;
        private int _ashCount;
        private readonly FeelBudget _deaths = new FeelBudget(AshWindow, 64);
        private readonly FeelBudget _arrivals = new FeelBudget(AshWindow, 64);
        private int _nextNumber;
        private int _hitCount;
        private int _deathCount;
        private bool _critPending;
        private bool _ready;
        private bool _subscribed;
        private float _shakeRemaining;
        private int _shakeStep;
        private Vector3 _shakeRest;
        private Vector3 _shakeOffset;

        public int ActiveEffectCount
        {
            get
            {
                int count = 0;
                for (int i = 0; _effects != null && i < _effects.Length; i++)
                {
                    if (_effects[i].Active)
                        count++;
                }
                return count;
            }
        }

        public int ActiveNumberCount
        {
            get
            {
                int count = 0;
                for (int i = 0; _numbers != null && i < _numbers.Length; i++)
                {
                    if (_numbers[i].Active)
                        count++;
                }
                return count;
            }
        }

        public bool IsShaking => _shakeRemaining > 0f;

        // The flame on show on this burning enemy, or null, how many are on show and may be, every frame of the flame
        // at a stack count, and the shockwave sprite's world radius at scale 1: for the tests.
        internal SpriteRenderer BurnFlameOn(Health enemy) => _flames?.On(enemy);
        internal int ShownFlameCount => _flames != null ? _flames.ShownCount : 0;
        internal int FlameCapacity => _flames != null ? _flames.SlotCount : 0;
        internal Sprite[] BurnFlameFrames(int stacks) => _flames?.Frames(stacks);
        internal bool PaintsBurnFlames => _flames != null && _flames.IsPainted;
        internal float ShockwaveSpriteRadius => _shockwaveSpriteRadius;
        // The motes the last death threw and the last arrival's embers (game feel), and how many motes are on show: for
        // the tests and the capture.
        internal int LastMotesPerDeath { get; private set; }
        internal int LastEmbersPerArrival { get; private set; }
        // The crit stars drawn so far, each over the strike that critted (ShowCritStar): for the tests.
        internal int CritStarsShown { get; private set; }
        internal int ShownMotes
        {
            get
            {
                int shown = 0;
                for (int i = AshStart; _effects != null && i < AshStart + AshSlots; i++)
                    if (_effects[i].Active)
                        shown++;
                return shown;
            }
        }
        private int AshStart => _effectPoolSize + PuffSlots + BurstSlots + FallSlots + DeathSlots;
        // docs/63 phase 2's Cinder Saw: one slot of its own after the motes', for the blade circling the hero while the Saw is
        // held (TickSaw), so the foundry's depth test sees it as it sees every other effect standing on the floor.
        private const int SawSlots = 1;
        private int SawSlot => AshStart + AshSlots;
        // docs/57's new skills: a slot each after the saw's for what follows the hero or stays on the floor for the
        // skill's seconds (Iron Resolve's bell, Cinder Ward's shell, the Flame Sigil's glyph, the Shield Rush's wake), so
        // a crowd's bursts never cut them short and the foundry's depth test sees them as every other effect.
        private const int SkillSlots = 4;
        private int ResolveSlot => SawSlot + SawSlots;
        private int WardSlot => ResolveSlot + 1;
        private int SigilSlot => ResolveSlot + 2;
        private int RushSlot => ResolveSlot + 3;
        // The renderer each new skill shows in its own slot (null while it shows nothing there) and where its shell or
        // glyph stands: for the tests and the captures.
        internal SpriteRenderer SkillShown(AbilityKind kind)
        {
            if (_effects == null)
                return null;
            int slot = kind == AbilityKind.Guard ? ResolveSlot : kind == AbilityKind.Ward ? WardSlot
                : kind == AbilityKind.Sigil ? SigilSlot : kind == AbilityKind.Rush ? RushSlot : -1;
            return slot >= 0 && _effects[slot].Active ? _effects[slot].Renderer : null;
        }

        internal SkillStage StageOf(AbilityKind kind) =>
            kind == AbilityKind.Guard ? _guardStage : kind == AbilityKind.Ward ? _wardStage
            : kind == AbilityKind.Sigil ? _sigilStage : SkillStage.Off;

        internal bool PaintsSkill(AbilityKind kind) =>
            kind == AbilityKind.Guard ? _resolveClose != null : kind == AbilityKind.Ward ? _wardShell != null
            : kind == AbilityKind.Sigil ? _sigilGlyph != null : kind == AbilityKind.Rush && _rushStreak != null;
        // The saw's blade over the floor, its turn round the hero (a full circle every SawOrbitSeconds) and how far out it
        // circles as a share of the aura's radius, so it runs just inside the circle that strikes: the painted blade is half
        // a unit across, so its teeth reach 0.85 x 2.0 + 0.25 = 1.95 of the base circle's 2.0. Its frames' time, pixel
        // and painted (eight frames over a fifth of a turn: a turn every 1.4 s on top of the orbit).
        private const float SawOrbitSeconds = .7f;
        private const float SawOrbitShare = .85f;
        private const float SawLift = .18f;
        private const float SawFrameDuration = .04f;
        private const float PaintedSawFrameDuration = .035f;
        // A faint ring at the aura's edge round the hero, once every this many of its strikes (once a second at its base
        // 0.2 s): the circle shown without a ring on every strike. Painted, its own three frames in the blade's yellow-white
        // over the procedural ring's 0.21 s; otherwise the procedural ring tinted out of the red-orange docs/52 section 2.1
        // rule 3 keeps for telegraphs - its violet multiplied toward a pale straw at the core (the multiply cannot make
        // violet yellow-white; the painted ring is the look).
        private const int SawRingEvery = 5;
        private const float PaintedSawRingFrameDuration = .07f;
        private static readonly Color PaintedSawRingTint = new Color(1f, 1f, 1f, .6f);
        private static readonly Color SawRingTint = new Color(1f, 1f, .55f, .5f);
        // Whether the saw is circling, where it is, the frame it shows, and where in its turn it is (radians).
        internal bool SawCircling => _effects != null && _effects[SawSlot].Active;
        internal Vector3 SawPosition => _effects != null ? _effects[SawSlot].Transform.position : Vector3.zero;
        internal Sprite SawSprite => _effects != null ? _effects[SawSlot].Renderer.sprite : null;
        private float _sawTurn;

        // Pool slots, and the effect on show above the floor in one with the world height of the floor it stands on, for
        // presentation that depth-tests effects against scenery (FoundryVisibilityView). Floor pulses and numbers are
        // never returned, and a parked slot is null. The burning enemies' flames follow the effects' slots: each stands on
        // its enemy's feet, so the structure that hides an enemy hides its flame.
        internal int EffectSlotCount => _effects != null ? _effects.Length + _flames.SlotCount : 0;

        internal Transform AboveFloorEffect(int slot, out float groundY)
        {
            if (slot >= _effects.Length)
            {
                Transform flame = _flames.Surface(slot - _effects.Length, out Vector3 feet);
                groundY = feet.y;
                return flame;
            }
            Effect effect = _effects[slot];
            groundY = effect.Ground.y;
            return effect.Active && effect.AboveFloor ? effect.Transform : null;
        }

        internal Transform SurfaceEffect(int slot, out Vector3 ground, out bool above, out SpriteRenderer floor)
        {
            if (slot >= _effects.Length)
            {
                above = true;
                floor = null;
                return _flames.Surface(slot - _effects.Length, out ground);
            }
            var effect = _effects[slot]; ground = effect.Ground; above = effect.AboveFloor;
            floor = !above && effect.Active ? effect.Renderer : null;
            return effect.Active ? effect.Transform : null;
        }
        internal int NumberSlotCount => _numbers != null ? _numbers.Length : 0;
        internal Transform SurfaceNumber(int slot, out Vector3 ground)
        {
            var number = _numbers[slot]; ground = number.Ground;
            return number.Active ? number.Transform : null;
        }

        private void Awake()
        {
            if (_encounter == null || _hero == null || _heroAttack == null || _camera == null || _material == null)
            {
                Debug.LogError("CombatEffectsView needs the encounter controller, the hero's health and attack, the camera and a sprite material.", this);
                enabled = false;
                return;
            }

            BuildSprites();
            BuildPools();
            _watches = new EnemyWatch[PackLayout.MaxPackSize];
            for (int i = 0; i < _watches.Length; i++)
                _watches[i] = new EnemyWatch(this);
            _hordeWatches = new EnemyWatch[PackLayout.MaxPackSize];
            for (int i = 0; i < _hordeWatches.Length; i++)
                _hordeWatches[i] = new EnemyWatch(this);
            _ready = true;
        }

        private void Start()
        {
            var arena = FindFirstObjectByType<ArenaView>();
            if (arena != null && arena.IsFoundryRegion)
                _groundOrder = arena.GroundEffectSortingOrder;
            _setup = FindFirstObjectByType<CombatSetup>();
        }

        private void OnEnable()
        {
            if (!_ready)
                return;

            _encounter.EncounterStarted += OnEncounterStarted;
            _encounter.EnemyDefeated += OnEnemyDefeated;
            _encounter.HordeEnemySpawned += OnHordeEnemySpawned;
            _encounter.SwarmEnemySpawned += OnSwarmEnemySpawned;
            _encounter.HordeReleased += ReleaseHorde;
            _encounter.EnemyRemoved += OnEnemyRemoved;
            _heroAttack.Struck += OnHeroStruck;
            _heroAttack.StruckWith += OnHeroStruckWith;
            _hero.Damaged += OnHeroDamaged;
            if (_heroAbility != null)
            {
                _heroAbility.Used += OnAbilityUsed;
                _heroAbility.Vented += OnVented;
                _heroAbility.SkillUsed += OnSkillUsed;
            }
            if (_chests != null)
                _chests.Opened += OnChestOpened;
            // Any burn in the scene, whoever lit it: a tick finds a burning enemy the strikes did not (a spread, a test's
            // own ignition) within half a second.
            BurnStatus.Burned += OnBurned;
            BurnStatus.Spread += OnBurnSpread;
            _subscribed = true;
            // The first wave may have spawned in an earlier Awake, before this view could listen.
            if (_encounter.WaveEnemyCount > 0)
                BindWave();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                _encounter.EncounterStarted -= OnEncounterStarted;
                _encounter.EnemyDefeated -= OnEnemyDefeated;
                _encounter.HordeEnemySpawned -= OnHordeEnemySpawned;
                _encounter.SwarmEnemySpawned -= OnSwarmEnemySpawned;
                _encounter.HordeReleased -= ReleaseHorde;
                _encounter.EnemyRemoved -= OnEnemyRemoved;
                ReleaseHorde();
                _heroAttack.Struck -= OnHeroStruck;
                _heroAttack.StruckWith -= OnHeroStruckWith;
                _hero.Damaged -= OnHeroDamaged;
                if (_heroAbility != null)
                {
                    _heroAbility.Used -= OnAbilityUsed;
                    _heroAbility.Vented -= OnVented;
                    _heroAbility.SkillUsed -= OnSkillUsed;
                }
                ListenForWardBlows(null);
                if (_chests != null)
                    _chests.Opened -= OnChestOpened;
                BurnStatus.Burned -= OnBurned;
                BurnStatus.Spread -= OnBurnSpread;
                _subscribed = false;
            }
            ReleaseWave();
            HideAll();
            _flames?.Clear();
            EndShake();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _sprites.Count; i++)
                PixelSpriteFactory.Destroy(_sprites[i]);
            _sprites.Clear();
            // Only the sprites: their sheets are the art set's.
            for (int i = 0; i < _cutSprites.Count; i++)
                Destroy(_cutSprites[i]);
            _cutSprites.Clear();
            _flames?.Dispose();
            _flames = null;
            if (_poolRoot != null)
                Destroy(_poolRoot);
        }

        private void BuildSprites()
        {
            _slash = UsesPaintedStrikes ? _paintedArt.Slash : Build(EffectArt.SlashFrames(), "VFX Slash", PixelSpriteFactory.Centre);
            // Borrowed for the session (FeelArt), never destroyed here.
            _mote = new[] { FeelArt.Disc() };
            _ring = new[] { StaffSplashArt.Get() }; // Borrowed session art.
            if (UsesPaintedStaffBlast)
            {
                // The ring pins at its centre, on the target's feet; the burst at the middle of the struck body.
                _staffRing = Cut(_paintedArt.StaffRing, "VFX Staff Ring ");
                _staffBurst = Cut(_paintedArt.StaffBurst, "VFX Staff Burst ");
                _staffRingFrameDuration = PaintedStaffRingFrameDuration;
            }
            else
            {
                _staffRing = _ring;
                _staffRingFrameDuration = StaffPulseDuration;
            }
            _abilityPulse = new[] { AbilityRingArt.Get() }; // Borrowed; never added to _sprites.
            _spark = UsesPaintedStrikes ? _paintedArt.Spark : Build(EffectArt.SparkFrames(), "VFX Spark", PixelSpriteFactory.Centre);
            _tracer = Build(EffectArt.TracerFrames(), "VFX Tracer",
                new Vector2((EffectArt.TracerLength - 1.5f) / EffectArt.TracerLength, .5f));
            if (UsesPaintedSaw)
            {
                // The blade pins at its axle, the ring at its centre on the hero's feet.
                _saw = Cut(_paintedArt.SawBlade, "VFX Saw Blade ");
                _sawRing = Cut(_paintedArt.SawRing, "VFX Saw Ring ");
                _sawFrameDuration = PaintedSawFrameDuration;
                _sawRingFrameDuration = PaintedSawRingFrameDuration;
                _sawRingTint = PaintedSawRingTint;
            }
            else
            {
                _saw = Build(EffectArt.SawFrames(), "VFX Cinder Saw", PixelSpriteFactory.Centre);
                _sawRing = _ring;
                _sawFrameDuration = SawFrameDuration;
                _sawRingFrameDuration = StaffPulseDuration;
                _sawRingTint = SawRingTint;
            }
            // Imported references are borrowed; only generated sprites enter the destruction list.
            BuildFeedbackSprites();

            if (UsesPaintedSkills)
            {
                // Each strip pins where its painted frames say: the column at its foot, the streaks at their heads so
                // they trail behind the point they fly through, the rings at their centres.
                _ventColumn = Cut(_skillArt.VentColumn, "VFX Vent Column ");
                _ventEmbers = Cut(_skillArt.VentEmbers, "VFX Vent Embers ");
                _ventCast = Cut(_skillArt.VentRing, "VFX Vent Cast ");
                if (_skillArt.HasVentSplash)
                    _ventSplash = Cut(_skillArt.VentSplash, "VFX Vent Splash ");
                _emberArc = Cut(_skillArt.EmberArc, "VFX Ember Arc ");
                _shockwave = Cut(_skillArt.Shockwave, "VFX Forge Shockwave ");
                _forgeSpark = Cut(_skillArt.ForgeSpark, "VFX Forge Spark ");
                _forgeFlash = Cut(_skillArt.ForgeFlash, "VFX Forge Flash ");
                // docs/57's four new skills, each where its family is whole: the shells pin at the hero's feet, the
                // wake and the impact at their heads, the rivets and the glyph at their centres on the floor.
                if (_skillArt.HasIronResolve)
                {
                    _resolveClose = Cut(_skillArt.ResolveClose, "VFX Resolve Close ");
                    _resolveHold = Cut(_skillArt.ResolveHold, "VFX Resolve Hold ");
                    _resolveEnd = Cut(_skillArt.ResolveEnd, "VFX Resolve End ");
                    _resolveRivets = Cut(_skillArt.ResolveRivets, "VFX Resolve Rivets ");
                }
                if (_skillArt.HasShieldRush)
                {
                    _rushStreak = Cut(_skillArt.RushStreak, "VFX Rush Streak ");
                    _rushImpact = Cut(_skillArt.RushImpact, "VFX Rush Impact ");
                }
                if (_skillArt.HasFlameSigil)
                {
                    _sigilIgnite = Cut(_skillArt.SigilIgnite, "VFX Sigil Ignite ");
                    _sigilGlyph = Cut(_skillArt.SigilGlyph, "VFX Sigil Glyph ");
                }
                if (_skillArt.HasCinderWard)
                {
                    _wardRaise = Cut(_skillArt.WardRaise, "VFX Ward Raise ");
                    _wardShell = Cut(_skillArt.WardShell, "VFX Ward Shell ");
                    _wardBreak = Cut(_skillArt.WardBreak, "VFX Ward Break ");
                    _wardFlare = Cut(_skillArt.WardFlare, "VFX Ward Flare ");
                }
                _ventColumnFrameDuration = PaintedVentColumnFrameDuration;
                _ventEmberFrameDuration = PaintedVentEmberFrameDuration;
                _shockwaveFrameDuration = PaintedShockwaveFrameDuration;
                _forgeSparkFrameDuration = PaintedForgeSparkFrameDuration;
                _shockwaveSpriteRadius = 1f;
                return;
            }
            // The Arcanist's bursts are drawn on BurnArt's finer grid; the column stands on the floor at its foot, and the
            // streaks pin at their heads so they trail behind the point they fly through.
            _ventColumn = Build(BurnArt.VentColumnFrames(), "VFX Vent Column", PixelSpriteFactory.BottomCentre, BurnArt.TexelsPerUnit);
            _ventEmbers = Build(BurnArt.VentEmberFrames(), "VFX Vent Embers", PixelSpriteFactory.Centre, BurnArt.TexelsPerUnit);
            _emberArc = Build(BurnArt.EmberArcFrames(), "VFX Ember Arc",
                new Vector2((BurnArt.EmberArcHeadX + .5f) / BurnArt.EmberArcWidth, .5f), BurnArt.TexelsPerUnit);
            _shockwave = Build(EffectArt.ShockwaveFrames(), "VFX Forge Shockwave", PixelSpriteFactory.Centre);
            _forgeSpark = Build(EffectArt.ForgeSparkFrames(), "VFX Forge Spark",
                new Vector2((EffectArt.ForgeSparkHeadX + .5f) / EffectArt.ForgeSparkWidth, .5f));
            _ventColumnFrameDuration = VentColumnFrameDuration;
            _ventEmberFrameDuration = VentEmberFrameDuration;
            _shockwaveFrameDuration = ShockwaveFrameDuration;
            _forgeSparkFrameDuration = ForgeSparkDuration * .5f;
            _shockwaveSpriteRadius = PixelShockwaveSpriteRadius;
        }

        // The double slash, crit star, smoke, coin and numerals, and the times and layout of the art in use. Either way the
        // numerals pivot at their bottom-left corners, so a number is laid out left to right by stride.
        private void BuildFeedbackSprites()
        {
            if (UsesPaintedFeedback)
            {
                // Cut from the set's one sheet, so the strikes, puffs, coins and every number on screen batch together.
                _doubleSlash = Cut(_feedbackArt.DoubleSlash, "VFX Double Slash ");
                _star = Cut(_feedbackArt.CritStar, "VFX Crit Star ");
                _smoke = Cut(_feedbackArt.Smoke, "VFX Smoke ");
                _coin = Cut(_feedbackArt.Coin, "VFX Coin ");
                _digits = Cut(_feedbackArt.Digits, "VFX Digit ");
                _critDigits = Cut(_feedbackArt.CritDigits, "VFX Crit Digit ");
                _doubleSlashFrameDuration = PaintedDoubleSlashFrameDuration;
                _starFrameDuration = PaintedStarFrameDuration;
                _smokeFrameDuration = PaintedSmokeFrameDuration;
                _puffFrameDuration = PaintedPuffFrameDuration;
                _coinFrameDuration = PaintedCoinFrameDuration;
                _digitStride = _feedbackArt.DigitStride;
                _critDigitStride = _feedbackArt.CritDigitStride;
                _digitWidth = _digits[0].bounds.size.x;
                _critDigitWidth = _critDigits[0].bounds.size.x;
                _mirrorCuts = true;
                return;
            }
            _doubleSlash = Build(EffectArt.DoubleSlashFrames(), "VFX Double Slash", PixelSpriteFactory.Centre);
            _star = Build(EffectArt.StarBurstFrames(), "VFX Crit Star", PixelSpriteFactory.Centre);
            _smoke = Build(EffectArt.SmokeFrames(), "VFX Smoke", PixelSpriteFactory.Centre);
            _coin = Build(EffectArt.CoinFrames(), "VFX Coin", PixelSpriteFactory.Centre);
            var digits = new PixelCanvas[10];
            var critDigits = new PixelCanvas[10];
            for (int digit = 0; digit < 10; digit++)
            {
                digits[digit] = EffectArt.DigitCanvas(digit, Rgba.White);
                critDigits[digit] = EffectArt.DigitCanvas(digit, PixelPalette.CoinLight, EffectArt.CritNumberScale);
            }
            _digits = Build(digits, "VFX Digit", Vector2.zero);
            _critDigits = Build(critDigits, "VFX Crit Digit", Vector2.zero);
            _doubleSlashFrameDuration = StrikeFrameDuration;
            _starFrameDuration = StarFrameDuration;
            _smokeFrameDuration = SmokeFrameDuration;
            _puffFrameDuration = PuffFrameDuration;
            _coinFrameDuration = CoinFrameDuration;
            // Outlined numerals overlap their outlines at the stride, so a glyph is the bare numeral and an outline each
            // side; a crit is all of it at CritNumberScale.
            const float texel = 1f / PixelSpriteFactory.PixelsPerUnit;
            _digitStride = EffectArt.DigitStride * texel;
            _critDigitStride = EffectArt.DigitStride * EffectArt.CritNumberScale * texel;
            _digitWidth = (EffectArt.DigitWidth + 2) * texel;
            _critDigitWidth = (EffectArt.DigitWidth + 2) * EffectArt.CritNumberScale * texel;
        }

        private Sprite[] Cut(SkillEffectArtSet.Strip strip, string prefix)
        {
            Sprite[] sprites = strip.Cut(prefix);
            _cutSprites.AddRange(sprites);
            return sprites;
        }

        private Sprite[] Build(PixelCanvas[] canvases, string name, Vector2 pivot,
            float pixelsPerUnit = PixelSpriteFactory.PixelsPerUnit)
        {
            var sprites = new Sprite[canvases.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i] = PixelSpriteFactory.CreateSprite(canvases[i], $"{name} {i}", pivot, pixelsPerUnit);
                _sprites.Add(sprites[i]);
            }
            return sprites;
        }

        private void BuildPools()
        {
            _poolRoot = new GameObject("Combat Effects");
            _poolRoot.transform.SetParent(transform, false);

            _effects = new Effect[_effectPoolSize + PuffSlots + BurstSlots + FallSlots + DeathSlots + AshSlots + SawSlots +
                                  SkillSlots];
            for (int i = 0; i < _effects.Length; i++)
            {
                SpriteRenderer renderer = CreateRenderer($"Effect {i}", _poolRoot.transform, _sortingOrder);
                _effects[i] = new Effect { Transform = renderer.transform, Renderer = renderer };
            }
            // One flame for every enemy the scene lets stand at once (HordeRule.SceneCap, horde and waves together); a
            // burning enemy past that waits for a free one.
            _flames = new BurnFlames(_poolRoot.transform, _material, _sortingOrder + FlameOrder, PackLayout.MaxPackSize,
                UsesPaintedSkills ? _skillArt : null);

            _numbers = new Number[_numberPoolSize];
            for (int i = 0; i < _numbers.Length; i++)
            {
                var root = new GameObject($"Number {i}");
                root.transform.SetParent(_poolRoot.transform, false);
                var digits = new SpriteRenderer[EffectArt.MaxDigits];
                for (int d = 0; d < digits.Length; d++)
                    digits[d] = CreateRenderer($"Digit {d}", root.transform, _numberSortingOrder);
                _numbers[i] = new Number { Transform = root.transform, Digits = digits };
            }
        }

        private SpriteRenderer CreateRenderer(string name, Transform parent, int sortingOrder)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = false;
            return renderer;
        }

        private void OnEncounterStarted() => BindWave();

        private void BindWave()
        {
            ReleaseWave();
            int count = Mathf.Min(_encounter.WaveEnemyCount, _watches.Length);
            for (int i = 0; i < count; i++)
            {
                Health enemy = _encounter.WaveEnemyAt(i);
                if (enemy != null)
                    Bind(_watches[i], enemy);
            }
            _watchCount = count;
        }

        // A horde enemy has walked into a place: its watch follows the newcomer instead of the body it replaced.
        private void OnHordeEnemySpawned(int slot)
        {
            if (slot < 0 || slot >= _hordeWatches.Length)
                return;
            EnemyWatch watch = _hordeWatches[slot];
            Unbind(watch);
            Health enemy = _encounter.HordeEnemyAt(slot);
            if (enemy == null)
                return;
            Bind(watch, enemy);
            if (watch.Look != null)
                watch.Look.Arrive(ArrivalSeconds);
            ShowArrivalPuff(watch.Root.position);
            ShowArrivalEmbers(watch.Root.position);
        }

        // Embers drifting up round a newcomer's feet as it fades in: it rises out of them (game feel).
        private void ShowArrivalEmbers(Vector3 feet)
        {
            float now = Time.time;
            _arrivals.Record(now);
            int count = GameFeel.EmbersPerArrival(_arrivals.Recent(now));
            LastEmbersPerArrival = count;
            _ashCount++;
            for (int i = 0; i < count; i++)
            {
                float n = PixelNoise.Value(i, _ashCount, AshSeed);
                float m = PixelNoise.Value(i, _ashCount, AshSeed + 1);
                var origin = feet + new Vector3((i - (count - 1) * .5f) * .16f + (n - .5f) * .08f, .02f + .05f * m, 0f);
                var velocity = new Vector3((n - .5f) * .2f, EmberRise * (.8f + .4f * m), 0f);
                ShowMote(origin, feet, velocity, EmberSeconds * (.9f + .25f * n), EmberSize * (.85f + .4f * m), AshEmber);
            }
        }

        // A fallen enemy's ash: a few motes off its body, lifting and thinning to nothing over about 0.3 s. A boss's own
        // fall carries its own end (BossFeelView), so it throws none here.
        private void ShowAsh(EnemyWatch watch, Vector3 anchor, Vector3 ground)
        {
            EnemyArtSet painted = watch != null && watch.Look != null ? watch.Look.PaintedArt : null;
            if (painted != null && painted.HasFall)
                return;
            float now = Time.time;
            _deaths.Record(now);
            int count = GameFeel.MotesPerDeath(_deaths.Recent(now));
            LastMotesPerDeath = count;
            Color dust = AshGrey;
            if (watch != null && watch.Look != null)
            {
                FloorTheme theme = watch.Look.ShownTheme;
                if (theme == FloorTheme.Ice)
                    dust = AshFrost;
                else if (theme == FloorTheme.Gloam)
                    dust = AshGloam;
            }
            _ashCount++;
            for (int i = 0; i < count; i++)
            {
                float n = PixelNoise.Value(i, _ashCount, AshSeed + 2);
                float m = PixelNoise.Value(i, _ashCount, AshSeed + 3);
                var origin = anchor + new Vector3((n - .5f) * .36f, (m - .5f) * .4f, 0f);
                var velocity = new Vector3((m - .5f) * .4f, AshRise + AshRiseSpread * n, 0f);
                ShowMote(origin, ground, velocity, AshSeconds + AshSecondsSpread * m, AshSize + AshSizeSpread * n,
                    i % 3 == 1 ? AshEmber : dust);
            }
        }

        // The motes' reserved slots (AshSlots), round robin among themselves; standing on ground for the foundry's depth.
        private void ShowMote(Vector3 origin, Vector3 ground, Vector3 velocity, float lifetime, float size, Color tint)
        {
            Effect mote = _effects[AshStart + _nextAsh];
            _nextAsh = (_nextAsh + 1) % AshSlots;
            Arm(mote, _mote, lifetime, lifetime, origin, _sortingOrder + SparkOrder, velocity, 0f, false, size);
            mote.FadeAll = true;
            mote.Shrink = true;
            mote.Tint = tint;
            Color hidden = tint;
            hidden.a = 0f;
            mote.Renderer.color = hidden;
            StandOn(mote, ground);
        }

        // A swarm room fills a fallen place, or opens a new one, for its whole life after the one EncounterStarted: the
        // place's watch follows the newcomer, so its hits, numbers and fall are drawn like the opening wave's.
        private void OnSwarmEnemySpawned(int slot)
        {
            if (slot < 0 || slot >= _watches.Length)
                return;
            EnemyWatch watch = _watches[slot];
            Unbind(watch);
            Health enemy = slot < _encounter.WaveEnemyCount ? _encounter.WaveEnemyAt(slot) : null;
            if (enemy == null)
                return;
            Bind(watch, enemy);
            if (slot >= _watchCount)
                _watchCount = slot + 1;
        }

        // Reserved slots, round robin among themselves: when all are busy the oldest puff gives way, never a remains.
        private void ShowArrivalPuff(Vector3 feet)
        {
            Effect puff = Arm(_effects[_effectPoolSize + _nextPuff], _smoke, _puffFrameDuration, _smoke.Length * _puffFrameDuration,
                feet + Vector3.up * PuffLift, _sortingOrder + SmokeOrder, Vector3.up * PuffRise, 0f, false, PuffScale);
            _nextPuff = (_nextPuff + 1) % PuffSlots;
            puff.Fade = true;
            puff.Tint = PuffTint;
            puff.Renderer.color = PuffTint;
            StandOn(puff, feet);
        }

        private void ReleaseHorde()
        {
            if (_hordeWatches == null)
                return;
            for (int i = 0; i < _hordeWatches.Length; i++)
                Unbind(_hordeWatches[i]);
        }

        // A horde body has left the floor: no watch follows it now. The horde's bodies are pooled (EncounterController), and
        // a watch left on a retired body whose place has not filled again would follow it into its next life in another
        // place - found first for its fall, and drawing its hits twice had its health kept its listeners.
        private void OnEnemyRemoved(Health enemy)
        {
            if (_hordeWatches == null)
                return;
            for (int i = 0; i < _hordeWatches.Length; i++)
            {
                if (ReferenceEquals(_hordeWatches[i].Enemy, enemy))
                    Unbind(_hordeWatches[i]);
            }
        }

        private void Unbind(EnemyWatch watch)
        {
            if (!ReferenceEquals(watch.Enemy, null))
                watch.Enemy.Damaged -= watch.Handler;
            watch.Enemy = null;
            watch.Root = null;
            watch.Look = null;
        }

        private void Bind(EnemyWatch watch, Health enemy)
        {
            watch.Enemy = enemy;
            watch.Root = enemy.transform;
            watch.Look = enemy.GetComponent<EnemyLookView>();
            // Effects land at the middle of the body, whatever look the enemy was given. Only its place on screen: the
            // foundry may have moved the body in z for a render (FoundryVisibilityView), which effects must not inherit.
            SpriteRenderer body = enemy.GetComponentInChildren<SpriteRenderer>();
            Vector3 offset = body != null ? body.bounds.center - watch.Root.position : Vector3.up * DefaultBodyHeight;
            offset.z = 0f;
            watch.BodyOffset = offset;
            enemy.Damaged += watch.Handler;
        }

        // Unsubscribing goes through the managed object, so it is safe after Unity destroyed the enemy.
        private void ReleaseWave()
        {
            for (int i = 0; i < _watchCount; i++)
            {
                EnemyWatch watch = _watches[i];
                if (!ReferenceEquals(watch.Enemy, null))
                    watch.Enemy.Damaged -= watch.Handler;
                watch.Enemy = null;
                watch.Root = null;
                watch.Look = null;
            }
            _watchCount = 0;
        }

        private EnemyWatch FindWatch(Health enemy)
        {
            for (int i = 0; i < _watchCount; i++)
            {
                if (ReferenceEquals(_watches[i].Enemy, enemy))
                    return _watches[i];
            }
            for (int i = 0; _hordeWatches != null && i < _hordeWatches.Length; i++)
            {
                if (ReferenceEquals(_hordeWatches[i].Enemy, enemy))
                    return _hordeWatches[i];
            }
            return null;
        }

        private Vector3 AnchorOf(EnemyWatch watch, Health enemy)
        {
            if (watch != null && watch.Root != null)
                return watch.Root.position + watch.BodyOffset;
            return enemy != null ? enemy.transform.position + Vector3.up * DefaultBodyHeight : Vector3.zero;
        }

        // The floor the enemy stands on (its root, which the foundry's depth never moves), for the effects on its body.
        private static Vector3 FeetOf(EnemyWatch watch, Health enemy)
        {
            if (watch != null && watch.Root != null)
                return watch.Root.position;
            return enemy != null ? enemy.transform.position : Vector3.zero;
        }

        private void OnEnemyDamaged(EnemyWatch watch, DamageContext context)
        {
            Vector3 anchor = AnchorOf(watch, watch.Enemy);
            Effect spark = StandOn(Show(_spark, SparkFrameDuration, anchor, _sortingOrder + SparkOrder), FeetOf(watch, watch.Enemy));
            // A burning enemy sparks in ember (docs/45), so a Burn reads on the floor without a status icon: its ticks
            // spark twice a second until it goes out. TryGetComponent: most enemies never burn, and a failed
            // GetComponent allocates in the Editor on every hit.
            if (watch.Enemy != null && watch.Enemy.TryGetComponent(out BurnStatus burn) && burn.IsBurning)
            {
                spark.Tint = BurnTint;
                spark.Renderer.color = BurnTint;
            }

            bool fromHero = ReferenceEquals(context.Source, _hero);
            if (fromHero && context.IsCritical)
                _critPending = true;

            int amount = Mathf.RoundToInt(context.Amount);
            if (amount <= 0)
                return;

            _hitCount++;
            float jitter = (PixelNoise.Value(_hitCount, 0, NumberSeed) - 0.5f) * NumberJitter;
            ShowGroundNumber(amount, context.IsCritical, anchor + new Vector3(jitter, NumberLift, 0f), FeetOf(watch, watch.Enemy));
        }

        private void OnHeroStruck(Health target) => DrawStrike(target, _heroAttack.Weapon, TakeCrit());

        // A weapon after the first (docs/42 PR 9) strikes with its own effect - a Staff picked up beside the Sword rings,
        // the Sword beside the Staff slashes. The first weapon's strike is drawn by OnHeroStruck; each is drawn with its own
        // crit (TakeCrit), so a later weapon's crit stars its own strike and never the first weapon's next one.
        private void OnHeroStruckWith(Health target, WeaponRuntime weapon)
        {
            // Every weapon's hit may set its target alight (Ember Memory), so its flame shows on the frame of the hit
            // rather than at the burn's first tick.
            _flames.Consider(target);
            if (ReferenceEquals(weapon, _heroAttack.Weapon))
                return;
            DrawStrike(target, weapon, TakeCrit());
        }

        // Whether the strike being drawn critted, and the crit no longer pending. A weapon's strike lands its hits - each
        // heard here at once (OnEnemyDamaged) - and is reported (Struck for the first weapon, StruckWith for the others)
        // before the next weapon fires (AttackController.Fire), so a crit pending at a strike is that strike's own. Only
        // the first weapon's strike took it before: a later weapon's crit stayed pending and starred the first weapon's
        // next strike, critical or not.
        private bool TakeCrit()
        {
            bool critical = _critPending;
            _critPending = false;
            return critical;
        }

        private void DrawStrike(Health target, WeaponRuntime weapon, bool critical)
        {
            if (weapon == null || target == null)
                return;

            EnemyWatch watch = FindWatch(target);
            Vector3 anchor = AnchorOf(watch, target);
            Vector3 ground = FeetOf(watch, target);
            switch (EffectArt.StrikeFor(WeaponIdOf(weapon), weapon.Pattern.Behavior))
            {
                case StrikeEffect.SwordSlash:
                    Effect slash = StandOn(ShowMoving(_slash, StrikeFrameDuration, _slash.Length * StrikeFrameDuration, anchor,
                        _sortingOrder + StrikeOrder, Vector3.zero, 0, false), ground);
                    if (UsesPaintedStrikes)
                    {
                        Vector3 direction = target.transform.position - _hero.transform.position;
                        slash.Transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 45);
                    }
                    break;
                case StrikeEffect.StaffBlast:
                    Vector3 feet = watch != null && watch.Root != null ? watch.Root.position : target.transform.position;
                    float radius = RingScale(weapon) * EffectArt.RingFullRadius / PixelSpriteFactory.PixelsPerUnit;
                    // Either ring is a unit ring the pulse grows to the radius and fades; the painted one's frames carry
                    // its flash and its break into arcs over that.
                    Effect impact = ShowMoving(_staffRing, _staffRingFrameDuration, _staffRing.Length * _staffRingFrameDuration,
                        feet, _groundOrder, Vector3.zero, 0, false, radius * (24f / 38));
                    impact.StaffPulse = true;
                    impact.PulseRadius = radius;
                    // Painted, the Staff's orb bursts on the struck body as well, over its hit spark as the other strikes are.
                    if (_staffBurst != null)
                        StandOn(Show(_staffBurst, PaintedStaffBurstFrameDuration, anchor, _sortingOrder + StrikeOrder), ground);
                    break;
                case StrikeEffect.MortarBlast:
                {
                    // docs/63: the shell's last stretch drops onto the struck body, and the blast rings the floor in ember at
                    // the Staff's scale for the same radius (RingScale), Reach and the area line widening it as it strikes.
                    Effect shell = StandOn(ShowMoving(_tracer, TracerFrameDuration, TracerSeconds, anchor, _sortingOrder + StrikeOrder,
                        Vector3.zero, 0f, false), ground);
                    Stretch(shell, Vector3.down, MortarShellLength);
                    Vector3 blastFeet = watch != null && watch.Root != null ? watch.Root.position : target.transform.position;
                    float blastRadius = RingScale(weapon) * EffectArt.RingFullRadius / PixelSpriteFactory.PixelsPerUnit;
                    Effect blast = ShowMoving(_ring, StaffPulseDuration, StaffPulseDuration, blastFeet, _groundOrder, Vector3.zero, 0,
                        false, blastRadius * (24f / 38));
                    blast.StaffPulse = true;
                    blast.PulseRadius = blastRadius;
                    blast.Tint = MortarTint;
                    blast.Renderer.color = MortarTint;
                    break;
                }
                case StrikeEffect.BowShot:
                {
                    // docs/63: a hot tracer from the hero's body to the struck one, its head on the target, at most
                    // BowTracerLength long; a crit's star as the Daggers' (each strike's own crit, TakeCrit).
                    Vector3 from = _hero.transform.position + Vector3.up * DefaultBodyHeight;
                    Vector3 shot = anchor - from;
                    Effect tracer = StandOn(ShowMoving(_tracer, TracerFrameDuration, TracerSeconds, anchor, _sortingOrder + StrikeOrder,
                        Vector3.zero, 0f, false), ground);
                    Stretch(tracer, shot, Mathf.Min(shot.magnitude, BowTracerLength));
                    if (critical)
                        ShowCritStar(anchor, ground);
                    break;
                }
                case StrikeEffect.SawBite:
                {
                    // docs/63 phase 2's Cinder Saw: its blade circles the hero (TickSaw) and every struck enemy sparks as any
                    // hit does, so a strike draws nothing at its target; once every SawRingEvery strikes a faint ring marks
                    // the aura's edge round the hero, at the radius it strikes (SplashRadius, the Area it carries: the circle
                    // the blade runs just inside). Not RingScale: that is the Staff's shown half of its splash.
                    if (weapon.AttacksMade % SawRingEvery != 0)
                        break;
                    float sawRadius = weapon.SplashRadius;
                    Effect edge = ShowMoving(_sawRing, _sawRingFrameDuration, StaffPulseDuration, _hero.transform.position,
                        _groundOrder, Vector3.zero, 0, false, sawRadius * (24f / 38));
                    edge.StaffPulse = true;
                    edge.PulseRadius = sawRadius;
                    edge.Tint = _sawRingTint;
                    edge.Renderer.color = _sawRingTint;
                    break;
                }
                case StrikeEffect.SharedWeapon:
                    // docs/70's three: SharedWeaponsView draws the anvil, the lance's streak and the mines; a crit's star here.
                    if (critical)
                        ShowCritStar(anchor, ground);
                    break;
                default:
                    Effect cuts = StandOn(Show(_doubleSlash, _doubleSlashFrameDuration, anchor, _sortingOrder + StrikeOrder),
                        ground);
                    // Painted, the first cut leads away from the hero, as the painted sword slash turns to its target.
                    if (_mirrorCuts)
                        cuts.Renderer.flipX = target.transform.position.x < _hero.transform.position.x;
                    if (critical)
                        ShowCritStar(anchor, ground);
                    break;
            }
        }

        // A crit's star over its strike, standing on the struck body's floor.
        private void ShowCritStar(Vector3 anchor, Vector3 ground)
        {
            StandOn(Show(_star, _starFrameDuration, anchor, _sortingOrder + StarOrder), ground);
            CritStarsShown++;
        }

        // The id of the hero's weapon behind a strike: the loadout's slot holding this runtime on the foundry, the run's own
        // weapon in the legacy engine; null for any other (an enemy's, or a scene without a setup), which strikes by its
        // behaviour. At most three slots to look at, and no allocation.
        private string WeaponIdOf(WeaponRuntime weapon)
        {
            if (_setup == null || weapon == null)
                return null;
            WeaponLoadout loadout = _setup.Upgrades != null ? _setup.Upgrades.Loadout : null;
            if (loadout != null)
            {
                for (int i = 0; i < loadout.Count; i++)
                    if (ReferenceEquals(loadout.At(i).Runtime, weapon))
                        return loadout.At(i).WeaponId;
                return null;
            }
            return ReferenceEquals(weapon, _setup.Weapon) && _setup.HeroWeapon != null ? _setup.HeroWeapon.Id : null;
        }

        // A tracer along a direction, its head where it was placed: turned to the direction and stretched to the length, then
        // faded over its short life.
        private static void Stretch(Effect effect, Vector3 direction, float length)
        {
            float texels = EffectArt.TracerLength / PixelSpriteFactory.PixelsPerUnit;
            effect.Transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            effect.Transform.localScale = new Vector3(Mathf.Max(.25f, length / texels), 1f, 1f);
            effect.Fade = true;
        }

        // The ring sprite's full frame reaches RingFullRadius texels either side; scale it to the shown part of the splash.
        // The runtime's radius rather than the pattern's, so a ring widened by Area is drawn as wide as it strikes.
        private float RingScale(WeaponRuntime weapon)
        {
            float wantedTexels = weapon.SplashRadius * _ringSplashFraction * PixelSpriteFactory.PixelsPerUnit;
            return Mathf.Clamp(wantedTexels / EffectArt.RingFullRadius, MinRingScale, MaxRingScale);
        }

        // A heal shows its amount over the chest; gold pops coins and shows the sum in gold. The position is where the
        // chest stands on the floor, so its spark and coins stand there too.
        private void OnChestOpened(ChestReward reward, Vector3 position)
        {
            Vector3 anchor = position + Vector3.up * 0.5f;
            if (reward.Kind == ChestRewardKind.Heal)
            {
                ShowGroundNumber(Mathf.RoundToInt(_hero.Maximum * reward.HealFraction), false, anchor, position);
                StandOn(Show(_spark, SparkFrameDuration, anchor, _sortingOrder + SparkOrder), position);
                return;
            }
            _deathCount++;
            for (int i = 0; i < CoinCount; i++)
            {
                float spread = (i - (CoinCount - 1) * 0.5f) * CoinSpread + (PixelNoise.Value(i, _deathCount, CoinSeed) - 0.5f) * 0.4f;
                float launch = CoinLaunch + PixelNoise.Value(i, _deathCount, CoinSeed + 1) * 0.6f;
                StandOn(ShowMoving(_coin, _coinFrameDuration, _coinDuration, position, _sortingOrder + CoinOrder,
                    new Vector3(spread, launch, 0f), CoinGravity, true), position);
            }
            ShowGroundNumber(reward.Gold, true, anchor, position);
        }

        // A Crucible Vent eruption (docs/45) where the burning enemy stood: an ember ring as wide as its splash, a column of
        // flame from its feet and embers rising off it, both larger the more stacks it spent. The burst slots, so a Vent
        // through a crowd keeps every eruption beside the sparks, numbers and falls it causes. The ring is painted when the
        // skill set carries it - a burning band that leaps into flame and tears into embers, hotter the more stacks it
        // spent, every other one mirrored so a crowd's rings never repeat side by side - and otherwise the procedural ring
        // in ember. Either is a unit floor ring the pulse grows to the splash and fades, as the Staff's are.
        private void OnVented(Health enemy, int stacks)
        {
            if (enemy == null)
                return;
            EnemyWatch watch = FindWatch(enemy);
            Vector3 feet = FeetOf(watch, enemy);
            float radius = BurnRule.VentSplashRadius;
            int spent = Mathf.Clamp(stacks, 1, BurnRule.MaxStacks);
            bool painted = _ventSplash != null;
            Sprite[] frames = painted ? _ventSplash : _ring;
            float frameDuration = painted ? PaintedVentSplashFrameDuration : StaffPulseDuration;
            Effect ring = ShowBurst(frames, frameDuration, frames.Length * frameDuration, feet, _groundOrder,
                Vector3.zero, 0f, radius * (24f / 38), false);
            ring.StaffPulse = true;
            ring.PulseRadius = radius;
            ring.Tint = painted ? Color.Lerp(VentSplashCool, Color.white, (spent - 1f) / (BurnRule.MaxStacks - 1)) : BurnTint;
            ring.Renderer.color = ring.Tint;
            ring.Renderer.flipX = painted && (_ventCount & 1) == 1;

            float scale = VentColumnScale + VentColumnScalePerStack * spent;
            StandOn(ShowBurst(_ventColumn, _ventColumnFrameDuration, _ventColumn.Length * _ventColumnFrameDuration, feet,
                _sortingOrder + StrikeOrder, Vector3.zero, 0f, scale, false), feet);
            _ventCount++;
            int clusters = spent >= 3 ? 2 : 1;
            for (int i = 0; i < clusters; i++)
            {
                // The second cluster mirrors the first and drifts the other way, so a big eruption sprays both sides.
                float side = i == 0 ? 1f : -1f;
                float drift = side * (.1f + .15f * PixelNoise.Value(i, _ventCount, VentEmberSeed));
                var velocity = new Vector3(drift, VentEmberRise + VentEmberRisePerStack * spent, 0f);
                Vector3 origin = feet + Vector3.up * (VentEmberLift * scale);
                Effect embers = StandOn(ShowBurst(_ventEmbers, _ventEmberFrameDuration, VentEmberDuration, origin,
                    _sortingOrder + StarOrder, velocity, 0f, VentEmberScale + VentEmberScalePerStack * spent, false), feet);
                embers.Fade = true;
                embers.Renderer.flipX = i == 1;
            }
        }

        // A burn tick: its enemy burns, so it carries a flame if it did not already.
        private void OnBurned(Health enemy, float damage) => _flames.Track(enemy, 0f);

        // Ember Memory passes a stack from the fallen to a neighbour: an ember hops from one body to the other over a low
        // arc, and the neighbour's flame shows as it lands, so the spread reads as cause and effect.
        private void OnBurnSpread(Health fallen, Health neighbour)
        {
            if (fallen == null || neighbour == null)
                return;
            Vector3 from = AnchorOf(FindWatch(fallen), fallen);
            EnemyWatch target = FindWatch(neighbour);
            Vector3 to = AnchorOf(target, neighbour);
            // Launched so the arc's apex stands SpreadArcHeight over the straight line and it lands on the body at the end.
            const float flight = SpreadFlightSeconds;
            const float gravity = 8f * SpreadArcHeight / (flight * flight);
            Vector3 velocity = (to - from) / flight + Vector3.up * (.5f * gravity * flight);
            Effect ember = StandOn(ShowBurst(_emberArc, SpreadFrameDuration, flight, from, _sortingOrder + SparkOrder,
                velocity, gravity, 1f, true), FeetOf(target, neighbour));
            ember.FaceMotion = true;
            _flames.Track(neighbour, flight);
        }

        // The burst's ring covers the ability's whole radius, unlike the staff's, which shows only part of its splash; the
        // painted Vent's cast rings it in burning ember instead of the ability's steel seal. The Forge Burst also sends a
        // shockwave out to that radius and flings forge sparks, painted with a flash at the hero; the Vent's own
        // eruptions are its blast.
        private void OnAbilityUsed()
        {
            float radius = _heroAbility.Ability.Radius;
            Vector3 feet = _hero.transform.position;
            AbilityKind kind = _heroAbility.Ability.Kind;
            // docs/46's Phase Dash (the Riftblade, behind development/nix.txt): no ring - it strikes nothing round the hero -
            // but the Shield Rush's wake behind it while it travels, a PLACEHOLDER for the dash's own silver streak, without
            // the Rush's impact at its end.
            if (kind == AbilityKind.Dash)
            {
                if (_rushStreak != null)
                {
                    BeginRush();
                    _rushWithoutImpact = true;
                }
                return;
            }
            // docs/69's new heroes' skill 1 (behind their development switches): Molten Guard, Overclock and Signal Flare strike
            // nothing round the hero, so no ring here - their greybox looks are HeroKitView's (the shield, the coil's flare, the
            // flare's burst and mark).
            if (kind == AbilityKind.Guard || kind == AbilityKind.Overclock || kind == AbilityKind.Flare)
                return;
            bool ember = kind == AbilityKind.Vent && _ventCast != null;
            Effect pulse = ember
                ? ShowBurst(_ventCast, VentCastFrameDuration, .21f, feet, _groundOrder, Vector3.zero, 0f, radius * .6f, false)
                : ShowMoving(_abilityPulse, .21f, .21f, feet, _groundOrder, Vector3.zero, 0f, false, radius * .6f);
            pulse.AbilityPulse = true;
            pulse.PulseRadius = radius;
            pulse.Renderer.color = new Color(1f, 1f, 1f, .85f);
            if (kind != AbilityKind.Burst)
                return;

            Effect wave = ShowBurst(_shockwave, _shockwaveFrameDuration, _shockwave.Length * _shockwaveFrameDuration, feet,
                _groundOrder, Vector3.zero, 0f, ShockwaveStart * radius / _shockwaveSpriteRadius, false);
            wave.Shockwave = true;
            wave.PulseRadius = radius;
            if (_forgeFlash != null)
                StandOn(ShowBurst(_forgeFlash, ForgeFlashFrameDuration, _forgeFlash.Length * ForgeFlashFrameDuration,
                    feet + Vector3.up * ForgeFlashLift, _sortingOrder + SparkOrder, Vector3.zero, 0f, 1f, false), feet);
            _forgeBursts++;
            Vector3 origin = feet + Vector3.up * ForgeSparkLift;
            for (int i = 0; i < ForgeSparkCount; i++)
            {
                float angle = (i + (PixelNoise.Value(i, _forgeBursts, ForgeSparkSeed) - .5f) * .6f) * (2f * Mathf.PI / ForgeSparkCount);
                float speed = radius * (ForgeSparkSpeed + ForgeSparkSpeedSpread * PixelNoise.Value(i, _forgeBursts, ForgeSparkSeed + 1));
                // Out along the floor, which the camera sees at half its depth, with a pop upward that gravity takes back.
                var velocity = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed * .5f + ForgeSparkPop, 0f);
                Effect spark = StandOn(ShowBurst(_forgeSpark, _forgeSparkFrameDuration, ForgeSparkDuration, origin,
                    _sortingOrder + SparkOrder, velocity, ForgeSparkGravity, 1f, false), feet);
                spark.FaceMotion = true;
                spark.Fade = true;
            }
        }

        // docs/57's skills 2 and 3 at the press, each painted where the skill set carries its family; without it the skill
        // draws nothing of its own here, as before its strips were painted.
        private void OnSkillUsed(int slot, AbilityRuntime skill)
        {
            if (skill == null || !_hero.IsAlive)
                return;
            switch (skill.Kind)
            {
                case AbilityKind.Guard:
                    if (_resolveClose != null)
                        BeginGuard(skill);
                    break;
                case AbilityKind.Rush:
                    if (_rushStreak != null)
                        BeginRush();
                    break;
                case AbilityKind.Sigil:
                    if (_sigilGlyph != null)
                        BeginSigil();
                    break;
                case AbilityKind.Ward:
                    if (_wardShell != null)
                        BeginWard(skill);
                    break;
            }
        }

        // Iron Resolve: the bell closes over the hero (and holds, and falls away: TickSkills) while its rivets stamp the
        // floor round the feet at their radius. The bell draws over the hero, under its strikes.
        private void BeginGuard(AbilityRuntime skill)
        {
            Vector3 feet = _hero.transform.position;
            _guard = skill;
            _guardStage = SkillStage.Rising;
            StandOn(Arm(_effects[ResolveSlot], _resolveClose, ResolveCloseFrameDuration, float.MaxValue, feet,
                _sortingOrder + SparkOrder, Vector3.zero, 0f, false, 1f), feet);
            ShowBurst(_resolveRivets, ResolveRivetFrameDuration, _resolveRivets.Length * ResolveRivetFrameDuration, feet,
                _groundOrder, Vector3.zero, 0f, ResolveRivetRadius, false);
        }

        // Shield Rush: the wake rides the hero's middle along the dash's heading on screen (the floor's depth halved), and
        // where the dash ends the impact shows (TickSkills). It draws at the effects' lowest order, under the strikes.
        private void BeginRush()
        {
            HeroDash dash = _heroAbility.Dash;
            if (dash == null)
                return;
            Vector3 feet = _hero.transform.position;
            _rushAngle = Mathf.Atan2(ArenaFloor.WorldY(dash.HeadingY), dash.HeadingX) * Mathf.Rad2Deg;
            Effect wake = StandOn(Arm(_effects[RushSlot], _rushStreak, RushStreakFrameDuration,
                _rushStreak.Length * RushStreakFrameDuration, feet + Vector3.up * RushLift, _sortingOrder + FlameOrder,
                Vector3.zero, 0f, false, 1f), feet);
            wake.Fade = true;
            wake.Transform.localRotation = Quaternion.Euler(0f, 0f, _rushAngle);
            _rushRiding = true;
        }

        private void ShowRushImpact()
        {
            Vector3 feet = _hero.transform.position;
            float angle = _rushAngle * Mathf.Deg2Rad;
            Vector3 ahead = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * RushImpactReach;
            Effect impact = StandOn(ShowBurst(_rushImpact, RushImpactFrameDuration,
                _rushImpact.Length * RushImpactFrameDuration, feet + ahead + Vector3.up * RushLift,
                _sortingOrder + SparkOrder, Vector3.zero, 0f, 1f, false), feet + ahead);
            impact.Transform.localRotation = Quaternion.Euler(0f, 0f, _rushAngle);
        }

        // Flame Sigil: the glyph on the floor where Ilya drew it, under the actors, ignited from her feet outward and grown
        // to the zone's radius (TickSkills), burning while the zone lives.
        private void BeginSigil()
        {
            SigilZone zone = _heroAbility.Sigil;
            if (zone == null || !zone.IsLive)
                return;
            var at = new Vector3(zone.X, ArenaFloor.WorldY(zone.Y), _hero.transform.position.z);
            _sigilTime = 0f;
            _sigilStage = SkillStage.Rising;
            Arm(_effects[SigilSlot], _sigilIgnite, SigilIgniteSeconds / _sigilIgnite.Length, float.MaxValue, at,
                _groundOrder, Vector3.zero, 0f, false, zone.Radius * SigilIgniteStart);
        }

        // Cinder Ward: the shell rises round Ilya (and whirls, and blows apart: TickSkills); every blow it absorbs from
        // here on flares at the striker.
        private void BeginWard(AbilityRuntime skill)
        {
            Vector3 feet = _hero.transform.position;
            _ward = skill;
            _wardStage = SkillStage.Rising;
            StandOn(Arm(_effects[WardSlot], _wardRaise, WardRaiseFrameDuration, float.MaxValue, feet,
                _sortingOrder + SparkOrder, Vector3.zero, 0f, false, 1f), feet);
            ListenForWardBlows(_hero.State);
        }

        // The health state whose absorbed blows flare: the hero's, bound at its first ward and again should it change.
        private void ListenForWardBlows(HealthState state)
        {
            if (ReferenceEquals(state, _wardHealth))
                return;
            if (_wardHealth != null)
                _wardHealth.WardAbsorbed -= OnWardAbsorbed;
            _wardHealth = state;
            if (_wardHealth != null)
                _wardHealth.WardAbsorbed += OnWardAbsorbed;
        }

        private void OnWardAbsorbed(DamageContext context, float absorbed)
        {
            if (_wardFlare == null || !(context.Source is Health striker) || striker == null)
                return;
            EnemyWatch watch = FindWatch(striker);
            StandOn(ShowBurst(_wardFlare, WardFlareFrameDuration, _wardFlare.Length * WardFlareFrameDuration,
                AnchorOf(watch, striker), _sortingOrder + SparkOrder, Vector3.zero, 0f, 1f, false), FeetOf(watch, striker));
        }

        // Each frame, before the effects step and after the hero's walk and dash step (HeroMovementInput runs first, at
        // -60): the shells follow the hero and move from rising to holding to ending as their skill does, the wake rides the
        // dash and the impact shows where it ends, and the glyph grows, burns and dims with its zone. A skill's clock may
        // tick before or after this in a frame (AbilityController's order is the default's), so a shell may end a frame
        // late, never early. Nothing here is read by the fight.
        private void TickSkills(float deltaTime)
        {
            if (_guardStage != SkillStage.Off)
                TickShell(_effects[ResolveSlot], ref _guardStage, ref _guard, _resolveClose.Length * ResolveCloseFrameDuration,
                    _resolveHold, ResolveHoldFrameDuration, _resolveEnd, ResolveEndFrameDuration, false);
            if (_wardStage != SkillStage.Off)
                TickShell(_effects[WardSlot], ref _wardStage, ref _ward, _wardRaise.Length * WardRaiseFrameDuration,
                    _wardShell, WardShellFrameDuration, _wardBreak, WardBreakFrameDuration, true);
            TickSigil(deltaTime);
            if (_rushRiding)
            {
                Effect wake = _effects[RushSlot];
                Vector3 feet = _hero.transform.position;
                if (wake.Active)
                {
                    wake.Ground = feet;
                    wake.Origin = feet + Vector3.up * RushLift;
                    wake.Transform.position = wake.Origin;
                }
                HeroDash dash = _heroAbility != null ? _heroAbility.Dash : null;
                if (dash == null || !dash.IsDashing || !_hero.IsAlive)
                {
                    _rushRiding = false;
                    if (_hero.IsAlive && !_rushWithoutImpact)
                        ShowRushImpact();
                    _rushWithoutImpact = false;
                }
            }
        }

        // A shell on the hero: rising until its first frames are shown, holding (a loop) while its skill does - and, for
        // the ward, while its pool lasts - then ending once; gone with the hero.
        private void TickShell(Effect shell, ref SkillStage stage, ref AbilityRuntime skill, float riseSeconds,
            Sprite[] hold, float holdFrame, Sprite[] end, float endFrame, bool pool)
        {
            if (!shell.Active || !_hero.IsAlive || skill == null)
            {
                if (shell.Active)
                    Hide(shell);
                stage = SkillStage.Off;
                skill = null;
                return;
            }
            Vector3 feet = _hero.transform.position;
            shell.Origin = shell.Ground = feet;
            shell.Transform.position = feet;
            if (stage == SkillStage.Rising && shell.Elapsed >= riseSeconds)
            {
                Restart(shell, hold, holdFrame, float.MaxValue, true);
                stage = SkillStage.Holding;
            }
            bool holds = skill.IsActive && (!pool || (_hero.State != null && _hero.State.Ward > 0f));
            if (stage != SkillStage.Ending && !holds)
            {
                Restart(shell, end, endFrame, end.Length * endFrame, false);
                stage = SkillStage.Ending;
            }
        }

        private void TickSigil(float deltaTime)
        {
            if (_sigilStage == SkillStage.Off)
                return;
            Effect glyph = _effects[SigilSlot];
            SigilZone zone = _heroAbility != null ? _heroAbility.Sigil : null;
            if (zone == null || !zone.IsLive || !glyph.Active)
            {
                if (glyph.Active)
                    Hide(glyph);
                _sigilStage = SkillStage.Off;
                return;
            }
            _sigilTime += deltaTime;
            float grow = Mathf.Clamp01(_sigilTime / SigilIgniteSeconds);
            float size = zone.Radius * Mathf.Lerp(SigilIgniteStart, 1f, 1f - (1f - grow) * (1f - grow));
            glyph.Transform.localScale = new Vector3(size, size, 1f);
            if (_sigilStage == SkillStage.Rising && _sigilTime >= SigilIgniteSeconds)
            {
                Restart(glyph, _sigilGlyph, SigilFrameDuration, float.MaxValue, true);
                _sigilStage = SkillStage.Holding;
            }
            // It dims over the zone's own last second (SigilZone.Elapsed), which the boss's reveal holds with the fight; a
            // clock of the view's own ran on through the reveal and dimmed a glyph that still burned for seconds.
            Color tint = Color.white;
            tint.a = Mathf.Lerp(SigilDimTo, 1f, Mathf.Clamp01((zone.Duration - zone.Elapsed) / SigilDimSeconds));
            glyph.Renderer.color = tint;
        }

        // An effect on show starts over on other frames, where it stands.
        private static void Restart(Effect effect, Sprite[] frames, float frameDuration, float lifetime, bool loop)
        {
            effect.Frames = frames;
            effect.FrameDuration = frameDuration;
            effect.Lifetime = lifetime;
            effect.Elapsed = 0f;
            effect.Loop = loop;
            effect.Renderer.sprite = frames[0];
        }

        private void OnEnemyDefeated(Health enemy)
        {
            EnemyWatch watch = FindWatch(enemy);
            Vector3 anchor = AnchorOf(watch, enemy);
            // The collapse, the smoke and the swarm's coins all stand where the enemy fell.
            Vector3 ground = FeetOf(watch, enemy);
            // Remains outlive the actor without delaying death rewards or the next wave; fallback smoke stays small. A boss
            // with its own fall plays that instead, in the facing it fell in, from its reserved slot; a horde enemy with
            // its own death likewise, from the deaths' slots.
            var painted = watch != null && watch.Look != null ? watch.Look.PaintedArt : null;
            if (painted != null)
            {
                Effect remains = StandOn(painted.HasFall
                    ? Arm(_effects[_effectPoolSize + PuffSlots + BurstSlots], painted.FallTimeline(watch.Look.RearFacing),
                        EnemyArtSet.FallStep, painted.FallSeconds, enemy.transform.position, _sortingOrder + SmokeOrder,
                        Vector3.zero, 0f, false, 1f)
                    : painted.HasOwnDeath
                    ? ShowDeath(painted.GetOwnDeath(watch.Look.RearFacing), painted.OwnDeathStep, painted.OwnDeathSeconds,
                        enemy.transform.position)
                    : ShowMoving(painted.Death, .16f, .4f, enemy.transform.position, _sortingOrder + SmokeOrder,
                        Vector3.zero, 0, false), ground);
                remains.Renderer.flipX = watch.Look.Mirrored;
                remains.Fade = true;
                remains.Sink = RemainsSink;
            }
            else StandOn(ShowMoving(_smoke, _smokeFrameDuration, _smoke.Length * _smokeFrameDuration, anchor, _sortingOrder + SmokeOrder,
                Vector3.up * SmokeRise, 0f, false, SmokeScale), ground);
            ShowAsh(watch, anchor, ground);
            // Descent rewards now remain on the floor; its drop view is the collectible cue. Swarm pays immediately.
            if (!_encounter.IsInSwarmRoom || _encounter.GoldRewardOf(enemy) <= 0)
                return;

            _deathCount++;
            for (int i = 0; i < CoinCount; i++)
            {
                float spread = (i - (CoinCount - 1) * 0.5f) * CoinSpread + (PixelNoise.Value(i, _deathCount, CoinSeed) - 0.5f) * 0.4f;
                float launch = CoinLaunch + PixelNoise.Value(i, _deathCount, CoinSeed + 1) * 0.6f;
                StandOn(ShowMoving(_coin, _coinFrameDuration, _coinDuration, anchor, _sortingOrder + CoinOrder,
                    new Vector3(spread, launch, 0f), CoinGravity, true), ground);
            }
        }

        private void OnHeroDamaged(DamageContext context)
        {
            if (_shakeRemaining <= 0f)
            {
                _shakeRest = _camera.transform.position;
                _shakeOffset = Vector3.zero;
            }
            _shakeRemaining = _shakeDuration;
        }

        private Effect Show(Sprite[] frames, float frameDuration, Vector3 origin, int sortingOrder, float scale = 1f) =>
            ShowMoving(frames, frameDuration, frames.Length * frameDuration, origin, sortingOrder, Vector3.zero, 0f, false, scale);

        // Marks an effect as drawn above the floor, standing on a floor contact (world). The foundry uses it for height/depth.
        private static Effect StandOn(Effect effect, Vector3 ground)
        {
            effect.AboveFloor = true;
            effect.Ground = ground;
            return effect;
        }

        // Takes the next pool slot round robin, so when every slot is busy the oldest effect gives way.
        private Effect ShowMoving(Sprite[] frames, float frameDuration, float lifetime, Vector3 origin, int sortingOrder,
            Vector3 velocity, float gravity, bool loop, float scale = 1f)
        {
            Effect effect = _effects[_nextEffect];
            _nextEffect = (_nextEffect + 1) % _effectPoolSize;
            return Arm(effect, frames, frameDuration, lifetime, origin, sortingOrder, velocity, gravity, loop, scale);
        }

        // The skills' reserved slots (BurstSlots), round robin among themselves.
        private Effect ShowBurst(Sprite[] frames, float frameDuration, float lifetime, Vector3 origin, int sortingOrder,
            Vector3 velocity, float gravity, float scale, bool loop)
        {
            Effect effect = _effects[_effectPoolSize + PuffSlots + _nextBurst];
            _nextBurst = (_nextBurst + 1) % BurstSlots;
            return Arm(effect, frames, frameDuration, lifetime, origin, sortingOrder, velocity, gravity, loop, scale);
        }

        // The deaths' reserved slots (DeathSlots), round robin among themselves, on the remains' sorting order.
        private Effect ShowDeath(Sprite[] frames, float step, float lifetime, Vector3 origin)
        {
            Effect effect = _effects[_effectPoolSize + PuffSlots + BurstSlots + FallSlots + _nextDeath];
            _nextDeath = (_nextDeath + 1) % DeathSlots;
            return Arm(effect, frames, step, lifetime, origin, _sortingOrder + SmokeOrder, Vector3.zero, 0f, false, 1f);
        }

        private static Effect Arm(Effect effect, Sprite[] frames, float frameDuration, float lifetime, Vector3 origin,
            int sortingOrder, Vector3 velocity, float gravity, bool loop, float scale)
        {
            effect.Frames = frames;
            effect.FrameDuration = frameDuration;
            effect.Lifetime = lifetime;
            effect.Elapsed = 0f;
            effect.Loop = loop;
            effect.Origin = origin;
            effect.Velocity = velocity;
            effect.Gravity = gravity;
            effect.Active = true;
            effect.Fade = false;
            effect.Tint = Color.white;
            effect.Sink = 0f;
            effect.AbilityPulse = false;
            effect.StaffPulse = false;
            effect.Shockwave = false;
            effect.PulseRadius = 0f;
            effect.FaceMotion = false;
            effect.AboveFloor = false;
            effect.Ground = origin;
            effect.FadeAll = false;
            effect.Shrink = false;
            effect.BaseScale = scale;
            effect.Transform.position = origin;
            effect.Transform.localRotation = Quaternion.identity;
            effect.Transform.localScale = new Vector3(scale, scale, 1f);
            effect.Renderer.sprite = frames[0];
            effect.Renderer.sortingOrder = sortingOrder;
            effect.Renderer.color = Color.white;
            effect.Renderer.flipX = false;
            effect.Renderer.enabled = true;
            return effect;
        }

        private void ShowNumber(int value, bool critical, Vector3 origin) => ShowGroundNumber(value, critical, origin, origin);

        private void ShowGroundNumber(int value, bool critical, Vector3 origin, Vector3 ground)
        {
            Number number = _numbers[_nextNumber];
            _nextNumber = (_nextNumber + 1) % _numbers.Length;
            Sprite[] font = critical ? _critDigits : _digits;
            int count = EffectArt.DigitCount(value);
            float stride = critical ? _critDigitStride : _digitStride;
            // The row runs from the first glyph's left edge to the last one's right: a stride for each glyph after the
            // first, and one glyph's width.
            float width = (count - 1) * stride + (critical ? _critDigitWidth : _digitWidth);
            float left = -width * 0.5f;
            for (int i = 0; i < number.Digits.Length; i++)
            {
                SpriteRenderer digit = number.Digits[i];
                bool used = i < count;
                digit.enabled = used;
                if (!used)
                    continue;
                digit.sprite = font[EffectArt.DigitAt(value, count - 1 - i)];
                digit.transform.localPosition = new Vector3(left + i * stride, 0f, 0f);
                digit.color = Color.white;
            }
            number.DigitCount = count;
            number.Origin = origin;
            number.Ground = ground;
            number.Elapsed = 0f;
            number.Active = true;
            number.Transform.position = origin;
        }

        private void Update()
        {
            using (Cryptforge.Core.PerformanceMarkers.EffectsTick.Auto())
                Tick(Time.deltaTime);
        }

        // docs/63 phase 2's Cinder Saw: while the hero's loadout holds it, one blade circles the hero just inside the aura's
        // radius (the runtime's, Area included), spinning, standing on the floor under it for the depth test; gone the
        // frame the Saw is not held or the hero has fallen. Nothing here is read by the fight.
        private void TickSaw(float deltaTime)
        {
            Effect saw = _effects[SawSlot];
            WeaponRuntime held = HeldSaw();
            // docs/69's Bastion (behind development/bastion.txt) wears the Cinder Saw as the halo its rendered set draws turning
            // round its head (docs/68 "Bastion"), so the circling blade is hidden beside it; the aura's edge ring still shows
            // its reach (DrawStrike's SawBite).
            if (held == null || !_hero.IsAlive || WearsTheSaw)
            {
                if (saw.Active)
                    Hide(saw);
                return;
            }
            if (!saw.Active)
            {
                Arm(saw, _saw, _sawFrameDuration, float.MaxValue, _hero.transform.position, _sortingOrder + StrikeOrder,
                    Vector3.zero, 0f, true, 1f);
                saw.AboveFloor = true;
            }
            _sawTurn = (_sawTurn + deltaTime * (2f * Mathf.PI / SawOrbitSeconds)) % (2f * Mathf.PI);
            float radius = held.SplashRadius * SawOrbitShare;
            Vector3 at = _hero.transform.position +
                         new Vector3(Mathf.Cos(_sawTurn) * radius, ArenaFloor.WorldY(Mathf.Sin(_sawTurn) * radius), 0f);
            saw.Ground = at;
            saw.Origin = at + Vector3.up * SawLift;
            saw.Transform.position = saw.Origin;
        }

        // Whether the run's hero draws the Cinder Saw itself: docs/69's Bastion, whose halo is its Saw (its kit, BastionKit).
        internal bool WearsTheSaw => _setup != null && _setup.Kit is BastionKit;

        // The Cinder Saw's runtime in the hero's loadout, or null: at most three slots to look at, no allocation.
        private WeaponRuntime HeldSaw()
        {
            WeaponLoadout loadout = _setup != null && _setup.Upgrades != null ? _setup.Upgrades.Loadout : null;
            if (loadout == null)
                return null;
            for (int i = 0; i < loadout.Count; i++)
                if (loadout.At(i).WeaponId == WeaponRoster.CinderSawId)
                    return loadout.At(i).Runtime;
            return null;
        }

        private void Tick(float deltaTime)
        {
            TickSaw(deltaTime);
            TickSkills(deltaTime);
            for (int i = 0; i < _effects.Length; i++)
            {
                Effect effect = _effects[i];
                if (!effect.Active)
                    continue;

                effect.Elapsed += deltaTime;
                if (effect.Elapsed >= effect.Lifetime)
                {
                    Hide(effect);
                    continue;
                }

                int frame = (int)(effect.Elapsed / effect.FrameDuration);
                frame = effect.Loop ? frame % effect.Frames.Length : Mathf.Min(frame, effect.Frames.Length - 1);
                Sprite sprite = effect.Frames[frame];
                if (!ReferenceEquals(effect.Renderer.sprite, sprite))
                    effect.Renderer.sprite = sprite;
                if (effect.AbilityPulse || effect.StaffPulse)
                {
                    float progress = Mathf.Clamp01(effect.Elapsed / .14f);
                    float radius = effect.PulseRadius * Mathf.Lerp(effect.StaffPulse ? 24f / 38 : .6f, 1f, 1f - (1f - progress) * (1f - progress));
                    effect.Transform.localScale = new Vector3(radius, radius, 1f);
                    // From its tint, so a Vent's ember ring stays ember as it fades; every other pulse's tint is white.
                    Color pulse = effect.Tint;
                    pulse.a *= (effect.StaffPulse ? 1f : .85f) * Mathf.Clamp01((effect.Lifetime - effect.Elapsed) / .11f);
                    effect.Renderer.color = pulse;
                }
                if (effect.Shockwave)
                {
                    float grow = Mathf.Clamp01(effect.Elapsed / ShockwaveGrowSeconds);
                    float reach = Mathf.Lerp(ShockwaveStart, 1f, 1f - (1f - grow) * (1f - grow));
                    float size = effect.PulseRadius / _shockwaveSpriteRadius * reach;
                    effect.Transform.localScale = new Vector3(size, size, 1f);
                    Color wave = effect.Tint;
                    wave.a *= Mathf.Clamp01((effect.Lifetime - effect.Elapsed) / .1f);
                    effect.Renderer.color = wave;
                }
                if (effect.FadeAll)
                {
                    // In over its first tenth, then thinning to nothing; shrinking by half as it goes.
                    float life = effect.Elapsed / effect.Lifetime;
                    Color mote = effect.Tint;
                    mote.a *= Mathf.Min(1f, life * 10f) * (1f - life);
                    effect.Renderer.color = mote;
                    if (effect.Shrink)
                    {
                        float size = effect.BaseScale * (1f - .5f * life);
                        effect.Transform.localScale = new Vector3(size, size, 1f);
                    }
                }
                if (effect.Fade)
                {
                    float left = Mathf.Clamp01((effect.Lifetime - effect.Elapsed) / .16f);
                    Color tint = effect.Tint;
                    tint.a *= left;
                    effect.Renderer.color = tint;
                    if (effect.Sink != 0f)
                        effect.Transform.position = effect.Origin + Vector3.down * (effect.Sink * (1f - left));
                }
                if (effect.Gravity != 0f || effect.Velocity != Vector3.zero)
                {
                    float t = effect.Elapsed;
                    Vector3 offset = effect.Velocity * t;
                    offset.y -= 0.5f * effect.Gravity * t * t;
                    effect.Transform.position = effect.Origin + offset;
                    if (effect.FaceMotion)
                    {
                        float rising = effect.Velocity.y - effect.Gravity * t;
                        effect.Transform.localRotation = Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(rising, effect.Velocity.x) * Mathf.Rad2Deg);
                    }
                }
            }

            for (int i = 0; i < _numbers.Length; i++)
            {
                Number number = _numbers[i];
                if (!number.Active)
                    continue;

                number.Elapsed += deltaTime;
                float t = number.Elapsed / _numberDuration;
                if (t >= 1f)
                {
                    Hide(number);
                    continue;
                }

                // Rises fast then eases out, and fades over its last part so the next hit's number stands out.
                float rise = 1f - (1f - t) * (1f - t);
                number.Transform.position = number.Origin + Vector3.up * (_numberRise * rise);
                float alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                for (int d = 0; d < number.DigitCount; d++)
                {
                    Color color = number.Digits[d].color;
                    color.a = alpha;
                    number.Digits[d].color = color;
                }
            }
        }

        private void LateUpdate()
        {
            using (Cryptforge.Core.PerformanceMarkers.LateEffects.Auto())
                LateTick();
        }

        // After the camera framing, which only moves the camera when the screen changes; the shake is measured from the
        // framing's own position each frame so a frame change mid-shake is kept, and the rest position is restored exactly.
        private void LateTick()
        {
            // After every Update has moved the enemies and lit, spent or put out their burns, so each flame stands on its
            // enemy in the frame it is drawn, and on scaled time, so a pause holds the flicker as it holds the burn.
            _flames.Tick(Time.deltaTime);
            if (_shakeRemaining <= 0f)
                return;

            Vector3 current = _camera.transform.position;
            if (current != _shakeRest + _shakeOffset)
                _shakeRest = current - _shakeOffset;

            _shakeRemaining -= Time.unscaledDeltaTime;
            if (_shakeRemaining <= 0f)
            {
                EndShake();
                return;
            }

            _shakeStep++;
            float strength = _shakeAmplitude * (_shakeRemaining / _shakeDuration);
            float x = PixelNoise.Value(_shakeStep, 0, ShakeSeed) < 0.5f ? -strength : strength;
            float y = PixelNoise.Value(_shakeStep, 1, ShakeSeed) < 0.5f ? -strength : strength;
            _shakeOffset = new Vector3(x, y, 0f);
            _camera.transform.position = _shakeRest + _shakeOffset;
        }

        private void EndShake()
        {
            if (_shakeRemaining <= 0f && _shakeOffset == Vector3.zero)
                return;
            _shakeRemaining = 0f;
            _shakeOffset = Vector3.zero;
            if (_camera != null)
                _camera.transform.position = _shakeRest;
        }

        private static void Hide(Effect effect)
        {
            effect.Active = false;
            effect.Renderer.enabled = false;
        }

        private static void Hide(Number number)
        {
            number.Active = false;
            for (int d = 0; d < number.Digits.Length; d++)
                number.Digits[d].enabled = false;
        }

        private void HideAll()
        {
            for (int i = 0; _effects != null && i < _effects.Length; i++)
                Hide(_effects[i]);
            _guardStage = _wardStage = _sigilStage = SkillStage.Off;
            _guard = _ward = null;
            _rushRiding = false;
            _rushWithoutImpact = false;
            for (int i = 0; _numbers != null && i < _numbers.Length; i++)
                Hide(_numbers[i]);
        }
    }
}
