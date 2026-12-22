using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, for docs/65 step B4b's open phase (development/open-map.txt; EncounterController and its OpenPhase own
    // every rule). The greybox (OpenMapView) draws each objective's mark once; this view draws what changes on top of it, in
    // the greybox's own flat lines so the owner reads the objectives on the phone before any art:
    // - each Tithe Anvil's charge as a gold arc round its ring, and once captured a bright ring with a tick;
    // - each chest's stay as an arc filling round it, and once opened its lid thrown back over a dark hollow (the challenge's
    //   reward chest drawn whole where its ring was);
    // - a broken crate and the opened secret as a dark patch of rubble over their marks;
    // - the hall challenge's ring (W): its start filling as the hero stays, grey while sealed (the Keeper's pack stands or is
    //   due, or the Bell has rung), beating red while its wave stands, gold once cleared;
    // - the Keeper: a lantern under its Captain, a column of lantern light rising where it walks on (its arrival, which may
    //   lie at the view's edge), and a gold ring widening where it falls (the key);
    // - the stair: once open, light flowing up its beacon (the design's "still while closed, flowing up while open"); its
    //   seal, hold and arrow are ExitSealView's;
    // - the pad's centre filling as the hero stands on it, as P0a's;
    // - one world label near what the hero can do there (an anvil's ring, the challenge's ring, the sealed stair);
    // - at most three edge marks (OpenMapRun.ChooseMarks: the stair from the start, then the Keeper while it stands or the
    //   nearest anvil, then a near chance), an arrow and a name for each off the screen - the open stair's own arrow
    //   (ExitSealView's) counted among them; marks of one name pointing one way merge.
    // Shown only while the open phase runs; the swap to the boss room hides it. Runs after ExitSealView (order 100) so the
    // open stair's label is placed before these are laid round it. Nothing allocates a frame.
    [DefaultExecutionOrder(101)]
    public sealed class OpenMapObjectivesView : MonoBehaviour
    {
        private const int Segments = 40;
        // Over the greybox's marks and labels (OpenMapView: -17, -16), under the ground effects (-13) and the actors.
        internal const int GroundOrder = OpenMapView.LabelOrder + 1;
        internal const int FillOrder = OpenMapView.LabelOrder + 2;
        private const float LabelReach = 3.2f;
        private const float MergeReach = .6f;
        private const float LabelGap = .06f;
        // The Keeper's arrival: a column of lantern light rising RiseHeight over its stop through RiseSeconds, then fading.
        internal const float RiseSeconds = 1.6f;
        // What one frame moves a light at the most: the frame that walks the Keeper's escort on can take longer than a light lasts,
        // and swallowed it whole on a busy machine.
        private const float LongestStep = .1f;
        internal const float RiseHeight = 4f;
        // The key: a gold ring widening from the Captain's feet over KeySeconds.
        internal const float KeySeconds = 1.2f;
        // The challenge's ring beats once every PulseSeconds while its wave stands.
        internal const float PulseSeconds = .8f;
        // The open stair: Motes bright dashes flowing up its beacon (OpenMapGreybox.BeaconHeight), each FlowSeconds a climb.
        internal const int Motes = 3;
        internal const float FlowSeconds = 1.4f;
        private const float MoteLength = .55f;

        private static readonly Color Gold = new Color(1f, .82f, .45f, 1f);
        private static readonly Color Brass = new Color(.78f, .63f, .36f, 1f);
        private static readonly Color Ivory = new Color(.88f, .93f, .87f, 1f);
        private static readonly Color Lantern = new Color(1f, .7f, .3f, .85f);
        private static readonly Color Rubble = new Color(.17f, .14f, .12f, .92f);
        private static readonly Color RubbleEdge = new Color(.48f, .4f, .3f, 1f);
        private static readonly Color Hollow = new Color(.1f, .08f, .07f, .94f);
        private static readonly Color ChestBody = new Color(.59f, .38f, .16f, 1f);
        private static readonly Color Sealed = new Color(.52f, .52f, .58f, .85f);
        private static readonly Color Running = new Color(1f, .3f, .22f, 1f);
        private static readonly Color Mote = new Color(1f, .95f, .72f, .95f);

        private CombatSetup _setup;
        private EncounterController _encounters;
        private OpenPhase _phase;
        private Transform _hero;
        private ArenaView _arena;
        private Camera _camera;
        private ArenaCameraFollow _framing;
        private ExitSealView _exitSeal;
        private Material _material;
        private GameObject _root;
        // The anvils: each one's holder, charge arc, captured mark and the share its arc was last laid for.
        private GameObject[] _anvils;
        private LineRenderer[] _anvilCharge;
        private GameObject[] _anvilTaken;
        private float[] _anvilShare;
        // The chests (the layout's, and the challenge's reward once it stands): built as the phase adds them.
        private GameObject[] _chests;
        private LineRenderer[] _chestHold;
        private GameObject[] _chestOpen;
        private float[] _chestShare;
        private int _chestsBuilt;
        private GameObject[] _crates;
        private GameObject[] _secrets;
        private GameObject _challenge;
        private LineRenderer _challengeFill;
        private LineRenderer _challengeRing;
        private float _challengeShare = -1f;
        private GameObject _lantern;
        private LineRenderer _rise;
        private float _riseAge = float.PositiveInfinity;
        private Vector3 _riseAt;
        private LineRenderer _key;
        private float _keyAge = float.PositiveInfinity;
        private readonly LineRenderer[] _motes = new LineRenderer[Motes];
        private Vector3 _stairGround;
        private LineRenderer[] _padDwell;
        private TextMesh _label;
        private string _shownLabel;
        private readonly OpenMapMark[] _marks = new OpenMapMark[OpenMapRun.MaxMarks];
        private readonly LineRenderer[] _arrows = new LineRenderer[OpenMapRun.MaxMarks];
        private readonly TextMesh[] _arrowLabels = new TextMesh[OpenMapRun.MaxMarks];
        private readonly string[] _arrowShown = new string[OpenMapRun.MaxMarks];
        private readonly MeshRenderer[] _arrowRenderers = new MeshRenderer[OpenMapRun.MaxMarks];
        private readonly Vector3[] _laidCue = new Vector3[OpenMapRun.MaxMarks];
        private readonly string[] _laidName = new string[OpenMapRun.MaxMarks];
        private readonly Vector3[] _laidCentre = new Vector3[OpenMapRun.MaxMarks];
        private readonly Vector3[] _laidExtents = new Vector3[OpenMapRun.MaxMarks];
        private int _laid;
        private float _bandBottom = .20f, _bandTop = .80f;
        private readonly Vector3[] _arc = new Vector3[Segments + 1];
        private readonly Vector3[] _corners = new Vector3[4];

        // For tests and captures: whether the phase is drawn; an anvil's charge shown and its captured mark; a chest's stay
        // and its opened mark; a crate's and the secret's rubble; the challenge's ring (its colour) and fill; the Keeper's
        // lantern, its arrival's light and the key's ring; the stair's light flowing; the pad's dwell; the world label; the
        // edge marks chosen and the arrows standing, with their names.
        public bool IsShown => _root != null && _root.activeSelf;
        public float ShownAnvilCharge(int anvil) => _anvilCharge != null && _anvilCharge[anvil].enabled ? _anvilShare[anvil] : 0f;
        public bool IsAnvilTakenShown(int anvil) => _anvilTaken != null && _anvilTaken[anvil].activeSelf;
        public int ChestsDrawn => _chestsBuilt;
        public float ShownChestHold(int chest) => chest < _chestsBuilt && _chestHold[chest].enabled ? _chestShare[chest] : 0f;
        public bool IsChestOpenShown(int chest) => chest < _chestsBuilt && _chestOpen[chest].activeSelf;
        public bool IsCrateBrokenShown(int crate) => _crates != null && _crates[crate].activeSelf;
        public bool IsSecretOpenShown(int secret) => _secrets != null && _secrets[secret].activeSelf;
        public bool IsChallengeRingShown => _challengeRing != null && _challengeRing.enabled;
        public Color ShownChallengeColour => _challengeRing != null ? _challengeRing.startColor : Color.clear;
        public float ShownChallengeFill => _challengeFill != null && _challengeFill.enabled ? _challengeShare : 0f;
        public bool IsLanternShown => _lantern != null && _lantern.activeSelf;
        public bool IsArrivalShown => _rise != null && _rise.enabled;
        public bool IsKeyShown => _key != null && _key.enabled;
        public bool IsStairFlowing => _motes[0] != null && _motes[0].enabled;
        public float ShownPadDwell { get; private set; }
        public string ShownLabel => _label != null && _label.gameObject.activeSelf ? _shownLabel : null;
        public int MarksChosen { get; private set; }
        public OpenMapMark MarkAt(int index) => _marks[index];
        public int ArrowsShown { get; private set; }
        public int ArrowLabelsShown { get; private set; }
        public string ArrowLabel(int index) => index >= 0 && index < ArrowLabelsShown ? _arrowShown[index] : null;

        internal void Initialize(CombatSetup setup, Transform hero)
        {
            _setup = setup;
            _encounters = setup.Encounters;
            _phase = _encounters.OpenPhase;
            _hero = hero;
            _arena = FindFirstObjectByType<ArenaView>();
            _camera = Camera.main;
            _framing = _camera != null ? _camera.GetComponent<ArenaCameraFollow>() : null;
            _exitSeal = GetComponent<ExitSealView>();
            _material = SharedSpriteMaterial.For(_arena);
            _root = new GameObject("Open Map Objectives");
            _root.transform.SetParent(transform, false);
            if (_phase == null)
            {
                _root.SetActive(false);
                return;
            }
            BuildAnvils();
            _chests = new GameObject[_phase.Chests.Count + 1];
            _chestHold = new LineRenderer[_chests.Length];
            _chestOpen = new GameObject[_chests.Length];
            _chestShare = new float[_chests.Length];
            BuildChests();
            _crates = Caches("Crate", _phase.Crates);
            _secrets = Caches("Secret", _phase.Secret);
            BuildChallenge();
            BuildKeeper();
            BuildStair();
            BuildPads();
            _label = Label("Open Map Instruction", _root.transform, .04f, Gold);
            for (int i = 0; i < _arrows.Length; i++)
            {
                _arrows[i] = Line("Open Map Mark " + i, _root.transform, Ivory, .045f, 100);
                _arrows[i].positionCount = 3;
                _arrowLabels[i] = Label("Open Map Mark Label " + i, _root.transform, .032f, Ivory);
                _arrowRenderers[i] = _arrowLabels[i].GetComponent<MeshRenderer>();
            }
            _encounters.OpenMapStepped += OnStepped;
            Loc.Changed += Rewrite;
            Refresh();
        }

        private void BuildAnvils()
        {
            AnvilField anvils = _phase.Anvils;
            int count = anvils.Count;
            _anvils = new GameObject[count];
            _anvilCharge = new LineRenderer[count];
            _anvilTaken = new GameObject[count];
            _anvilShare = new float[count];
            for (int i = 0; i < count; i++)
            {
                var anvil = new GameObject("Tithe Anvil " + i);
                anvil.transform.SetParent(_root.transform, false);
                anvil.transform.position = Ground(anvils.XOf(i), anvils.YOf(i));
                _anvils[i] = anvil;
                _anvilCharge[i] = Line("Anvil Charge", anvil.transform, Gold, .11f, FillOrder);
                _anvilCharge[i].positionCount = Segments + 1;
                _anvilCharge[i].enabled = false;
                _anvilShare[i] = -1f;
                var taken = new GameObject("Anvil Captured");
                taken.transform.SetParent(anvil.transform, false);
                Ring(taken.transform, Gold, .14f, anvils.Radius * 1.04f, FillOrder);
                LineRenderer tick = Line("Anvil Tick", taken.transform, Gold, .09f, FillOrder);
                tick.positionCount = 3;
                tick.SetPosition(0, Project(new Vector2(-.34f, .52f)));
                tick.SetPosition(1, Project(new Vector2(-.1f, .3f)));
                tick.SetPosition(2, Project(new Vector2(.36f, .84f)));
                taken.SetActive(false);
                _anvilTaken[i] = taken;
            }
        }

        // Every chest the phase holds now (the challenge's reward joins it once won): its stay's arc and its opened mark,
        // and a whole chest for one the greybox did not draw.
        private void BuildChests()
        {
            ChestField chests = _phase.Chests;
            int layout = _phase.Map.SiteCount(OpenMapSiteKind.Chest);
            for (int i = _chestsBuilt; i < chests.Count && i < _chests.Length; i++)
            {
                var chest = new GameObject("Chest " + i);
                chest.transform.SetParent(_root.transform, false);
                chest.transform.position = Ground(chests.XOf(i), chests.YOf(i));
                if (i >= layout)
                {
                    Patch(chest.transform, .45f, .32f, ChestBody, GroundOrder);
                    Patch(chest.transform, .45f, .05f, Gold, GroundOrder);
                }
                _chestHold[i] = Line("Chest Stay", chest.transform, Gold, .08f, FillOrder);
                _chestHold[i].positionCount = Segments + 1;
                _chestHold[i].enabled = false;
                _chestShare[i] = -1f;
                var open = new GameObject("Chest Opened");
                open.transform.SetParent(chest.transform, false);
                Patch(open.transform, .4f, .27f, Hollow, FillOrder);
                LineRenderer lid = Line("Chest Lid", open.transform, Gold, .07f, FillOrder);
                lid.positionCount = 2;
                lid.SetPosition(0, Project(new Vector2(-.46f, .42f)));
                lid.SetPosition(1, Project(new Vector2(.46f, .58f)));
                open.SetActive(false);
                _chestOpen[i] = open;
                _chests[i] = chest;
                _chestsBuilt = i + 1;
            }
        }

        // A cache's rubble, one each: a dark patch over its mark with a lighter rim, shown once it breaks.
        private GameObject[] Caches(string name, CacheField caches)
        {
            var marks = new GameObject[caches.Count];
            for (int i = 0; i < caches.Count; i++)
            {
                var rubble = new GameObject(name + " Broken " + i);
                rubble.transform.SetParent(_root.transform, false);
                rubble.transform.position = Ground(caches.XOf(i), caches.YOf(i));
                Patch(rubble.transform, .4f, .4f, Rubble, GroundOrder);
                LineRenderer rim = Line("Rubble Rim", rubble.transform, RubbleEdge, .04f, GroundOrder);
                rim.positionCount = 5;
                rim.SetPosition(0, Project(new Vector2(-.4f, -.4f)));
                rim.SetPosition(1, Project(new Vector2(.4f, -.4f)));
                rim.SetPosition(2, Project(new Vector2(.4f, .4f)));
                rim.SetPosition(3, Project(new Vector2(-.4f, .4f)));
                rim.SetPosition(4, Project(new Vector2(-.4f, -.4f)));
                LineRenderer shard = Line("Rubble Shard", rubble.transform, RubbleEdge, .05f, GroundOrder);
                shard.positionCount = 3;
                shard.SetPosition(0, Project(new Vector2(-.26f, -.14f)));
                shard.SetPosition(1, Project(new Vector2(.02f, .1f)));
                shard.SetPosition(2, Project(new Vector2(.24f, -.2f)));
                rubble.SetActive(false);
                marks[i] = rubble;
            }
            return marks;
        }

        private void BuildChallenge()
        {
            HallChallenge challenge = _phase.Challenge;
            if (challenge == null)
                return;
            _challenge = new GameObject("Hall Challenge");
            _challenge.transform.SetParent(_root.transform, false);
            _challenge.transform.position = Ground(challenge.X, challenge.Y);
            _challengeRing = Ring(_challenge.transform, Sealed, .12f, challenge.Radius, FillOrder);
            _challengeRing.enabled = false;
            _challengeFill = Line("Challenge Start", _challenge.transform, Gold, .1f, FillOrder);
            _challengeFill.positionCount = Segments + 1;
            _challengeFill.enabled = false;
        }

        private void BuildKeeper()
        {
            _lantern = new GameObject("Keeper Lantern");
            _lantern.transform.SetParent(_root.transform, false);
            Ring(_lantern.transform, Lantern, .08f, 1.1f, FillOrder);
            Ring(_lantern.transform, Lantern, .04f, .7f, FillOrder);
            _lantern.SetActive(false);
            _rise = Line("Keeper Arrival", _root.transform, Lantern, .5f, 0);
            _rise.useWorldSpace = true;
            _rise.positionCount = 2;
            _rise.numCapVertices = 0;
            _rise.enabled = false;
            _key = Ring(_root.transform, Gold, .08f, 1f, 0);
            _key.enabled = false;
        }

        // The open stair's light: dashes climbing its beacon, laid in world space each frame it is open.
        private void BuildStair()
        {
            _stairGround = Ground(_phase.StairX, _phase.StairY);
            for (int i = 0; i < Motes; i++)
            {
                _motes[i] = Line("Stair Light " + i, _root.transform, Mote, .12f, GroundOrder);
                _motes[i].useWorldSpace = true;
                _motes[i].positionCount = 2;
                _motes[i].enabled = false;
            }
        }

        private void BuildPads()
        {
            PadSet pads = _phase.Pads;
            _padDwell = new LineRenderer[pads.Count];
            for (int i = 0; i < pads.Count; i++)
            {
                pads.Launch(i, out float x, out float y);
                var pad = new GameObject("Pad " + i);
                pad.transform.SetParent(_root.transform, false);
                pad.transform.position = Ground(x, y);
                _padDwell[i] = Line("Pad Dwell", pad.transform, Gold, .07f, FillOrder);
                _padDwell[i].positionCount = Segments + 1;
                _padDwell[i].enabled = false;
            }
        }

        // The Keeper's arrival lights a column at its stop; its fall throws the key's ring out from where it fell.
        private void OnStepped(OpenMapMoment moment, int index)
        {
            if (moment == OpenMapMoment.KeeperArrived && index >= 0 && index < _phase.KeeperStopCount)
            {
                _phase.KeeperStopSpot(index, out float x, out float y);
                _riseAt = Ground(x, y);
                _riseAge = 0f;
            }
            else if (moment == OpenMapMoment.KeeperFell && !float.IsNaN(_encounters.KeyDropX))
            {
                _key.transform.position = Ground(_encounters.KeyDropX, _encounters.KeyDropY);
                _keyAge = 0f;
            }
        }

        private void Rewrite()
        {
            _shownLabel = null;
            for (int i = 0; i < _arrowShown.Length; i++)
                _arrowShown[i] = null;
        }

        private void OnDestroy()
        {
            Loc.Changed -= Rewrite;
            if (_encounters != null)
                _encounters.OpenMapStepped -= OnStepped;
        }

        private void LateUpdate() => Refresh();

        internal void Refresh()
        {
            if (_root == null || _phase == null)
                return;
            bool shown = enabled && _encounters.IsInOpenMap && _setup.Run != null && !_setup.Run.HasEnded;
            if (_root.activeSelf != shown)
                _root.SetActive(shown);
            ArrowsShown = 0;
            ArrowLabelsShown = 0;
            ShownPadDwell = 0f;
            MarksChosen = 0;
            if (!shown)
                return;
            float now = Time.unscaledTime, step = Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            float heroX = _hero.position.x, heroY = ArenaFloor.FloorY(_hero.position.y);
            string text = null;
            Vector3 at = Vector3.zero;

            // The anvils: the charge's arc while it fills or drains, the captured ring once taken.
            AnvilField anvils = _phase.Anvils;
            float nearest = LabelReach * LabelReach;
            for (int i = 0; i < _anvils.Length; i++)
            {
                bool captured = anvils.IsCaptured(i);
                if (_anvilTaken[i].activeSelf != captured)
                    _anvilTaken[i].SetActive(captured);
                float share = captured ? 0f : Mathf.Clamp01(anvils.ShareOf(i));
                bool charging = share > 0f;
                if (_anvilCharge[i].enabled != charging)
                    _anvilCharge[i].enabled = charging;
                if (charging && share != _anvilShare[i])
                    LayArc(_anvilCharge[i], share, anvils.Radius * 1.08f);
                _anvilShare[i] = share;
                if (captured)
                    continue;
                float d = ArenaFloor.FloorDistanceSquared(heroX, heroY, anvils.XOf(i), anvils.YOf(i));
                if (d < nearest)
                {
                    nearest = d;
                    text = Loc.Text("outworks.anvil_instruction", "TITHE ANVIL - Stand in the ring");
                    at = _anvils[i].transform.position + Vector3.down * .7f;
                }
            }

            // The chests: the stay's arc on the one the hero stays at, the opened mark on each opened.
            ChestField chests = _phase.Chests;
            if (chests.Count > _chestsBuilt)
                BuildChests();
            for (int i = 0; i < _chestsBuilt; i++)
            {
                bool open = chests.IsOpen(i);
                if (_chestOpen[i].activeSelf != open)
                    _chestOpen[i].SetActive(open);
                float share = !open && chests.Standing == i ? chests.HeldShare : 0f;
                bool staying = share > 0f;
                if (_chestHold[i].enabled != staying)
                    _chestHold[i].enabled = staying;
                if (staying && share != _chestShare[i])
                    LayArc(_chestHold[i], share, chests.Reach * 1.25f);
                _chestShare[i] = share;
            }

            // The crates and the secret: rubble once broken.
            for (int i = 0; i < _crates.Length; i++)
                if (_crates[i].activeSelf != _phase.Crates.IsBroken(i))
                    _crates[i].SetActive(_phase.Crates.IsBroken(i));
            for (int i = 0; i < _secrets.Length; i++)
                if (_secrets[i].activeSelf != _phase.Secret.IsBroken(i))
                    _secrets[i].SetActive(_phase.Secret.IsBroken(i));

            // The hall challenge: grey while sealed, its start's fill while the hero stays, red beating while its wave stands,
            // gold once cleared, grey again once withdrawn.
            HallChallenge challenge = _phase.Challenge;
            if (challenge != null)
            {
                ChallengeState state = challenge.State;
                bool sealedNow = state == ChallengeState.Ready && _phase.ChallengeSealed;
                bool ring = sealedNow || state != ChallengeState.Ready;
                if (_challengeRing.enabled != ring)
                    _challengeRing.enabled = ring;
                if (ring)
                {
                    Color colour = state == ChallengeState.Running
                        ? Color.Lerp(Running, Gold, .5f + .5f * Mathf.Sin(now * (2f * Mathf.PI / PulseSeconds)))
                        : state == ChallengeState.Cleared ? Gold : Sealed;
                    _challengeRing.startColor = _challengeRing.endColor = colour;
                }
                float share = challenge.HeldShare;
                bool filling = share > 0f;
                if (_challengeFill.enabled != filling)
                    _challengeFill.enabled = filling;
                if (filling && share != _challengeShare)
                    LayArc(_challengeFill, share, challenge.Radius * 1.12f);
                _challengeShare = share;
                if (text == null && state == ChallengeState.Ready && !sealedNow &&
                    ArenaFloor.FloorDistanceSquared(heroX, heroY, challenge.X, challenge.Y) < LabelReach * LabelReach)
                {
                    text = Loc.Text("open_map.challenge_instruction", "HALL WAVE - Stand in the ring to start");
                    at = _challenge.transform.position + Vector3.down * .6f;
                }
            }

            // The Keeper: its lantern under its Captain, its arrival's column, the key's ring.
            Health keeper = _encounters.KeeperLeader;
            float keeperX = 0f, keeperY = 0f;
            bool lantern = keeper != null && _encounters.TryFloorPositionOf(keeper, out keeperX, out keeperY);
            if (_lantern.activeSelf != lantern)
                _lantern.SetActive(lantern);
            if (lantern)
                _lantern.transform.position = Ground(keeperX, keeperY);
            StepRise(step);
            StepKey(step);

            // The stair: sealed, its label when near; open, its light flows up (its seal is ExitSealView's).
            bool stairOpen = _phase.StairOpen;
            for (int i = 0; i < Motes; i++)
            {
                if (_motes[i].enabled != stairOpen)
                    _motes[i].enabled = stairOpen;
                if (!stairOpen)
                    continue;
                float t = Mathf.Repeat(now / FlowSeconds + i / (float)Motes, 1f);
                float bottom = t * (OpenMapGreybox.BeaconHeight - MoteLength);
                Color colour = Mote;
                colour.a = Mote.a * Mathf.Sin(t * Mathf.PI);
                _motes[i].startColor = _motes[i].endColor = colour;
                _motes[i].SetPosition(0, _stairGround + Vector3.up * bottom);
                _motes[i].SetPosition(1, _stairGround + Vector3.up * (bottom + MoteLength));
            }
            if (text == null && !stairOpen &&
                ArenaFloor.FloorDistanceSquared(heroX, heroY, _phase.StairX, _phase.StairY) < LabelReach * LabelReach)
            {
                text = Loc.Text("outworks.stair_sealed", "ASCENT STAIR - Opens at the Bell or with the Keeper's key");
                at = _stairGround + Vector3.down * .7f;
            }

            // The pad's centre filling as the hero stands on it.
            HeroLeap leap = _encounters.Leap;
            int dwellPad = leap != null ? leap.DwellPad : -1;
            for (int i = 0; i < _padDwell.Length; i++)
            {
                bool dwelling = i == dwellPad && leap.DwellShare > 0f;
                if (_padDwell[i].enabled != dwelling)
                    _padDwell[i].enabled = dwelling;
                if (!dwelling)
                    continue;
                ShownPadDwell = leap.DwellShare;
                LayArc(_padDwell[i], ShownPadDwell, OutworksRule.PadTriggerRadius * 1.15f);
            }

            _label.gameObject.SetActive(text != null);
            if (text != null)
            {
                _label.transform.position = at;
                if (_shownLabel != text)
                {
                    _label.text = text;
                    _shownLabel = text;
                }
            }

            // The edge marks, their order OpenMapRun's: the stair (the open stair's arrow is ExitSealView's, its label's box
            // laid among these), the chosen objective, a near chance.
            _laid = 0;
            Band();
            MarksChosen = OpenMapRun.ChooseMarks(_phase, heroX, heroY, lantern, keeperX, keeperY, _marks);
            for (int m = 0; m < MarksChosen; m++)
            {
                OpenMapMark mark = _marks[m];
                Vector3 position = mark.Kind == OpenMapMarkKind.Keeper ? _lantern.transform.position : Ground(mark.X, mark.Y);
                if (!Offscreen(position, out Vector3 cue, out Vector3 direction))
                    continue;
                if (mark.Kind == OpenMapMarkKind.Stair && stairOpen)
                {
                    Bounds box = _exitSeal != null && _exitSeal.ShowsDirection ? _exitSeal.DirectionLabelBounds : default;
                    Lay(cue, NameOf(mark.Kind), box.center, box.extents);
                    ArrowsShown++;
                    continue;
                }
                Arrow(cue, direction, NameOf(mark.Kind));
            }
            HideArrowsFrom(ArrowLabelsShown);
        }

        private static string NameOf(OpenMapMarkKind kind)
        {
            switch (kind)
            {
                case OpenMapMarkKind.Stair:
                    return Loc.Text("outworks.stair_direction", "ASCENT STAIR");
                case OpenMapMarkKind.Keeper:
                    return Loc.Text("outworks.keeper_direction", "KEEPER");
                case OpenMapMarkKind.Chest:
                    return Loc.Text("open_map.chest_direction", "CHEST");
                default:
                    return Loc.Text("outworks.anvil_direction", "ANVIL");
            }
        }

        // The Keeper's arrival: the column rises from its stop over the first half, then fades.
        private void StepRise(float deltaTime)
        {
            if (float.IsPositiveInfinity(_riseAge))
                return;
            _riseAge += deltaTime;
            float t = _riseAge / RiseSeconds;
            if (t >= 1f)
            {
                _riseAge = float.PositiveInfinity;
                _rise.enabled = false;
                return;
            }
            float height = RiseHeight * Mathf.Min(1f, t * 2f);
            Color colour = Lantern;
            colour.a = Lantern.a * (t < .5f ? 1f : 2f - 2f * t);
            _rise.startColor = colour;
            colour.a *= .2f;
            _rise.endColor = colour;
            _rise.SetPosition(0, _riseAt);
            _rise.SetPosition(1, _riseAt + Vector3.up * height);
            _rise.enabled = true;
        }

        // The key: a gold ring widening from the Captain's feet and fading.
        private void StepKey(float deltaTime)
        {
            if (float.IsPositiveInfinity(_keyAge))
                return;
            _keyAge += deltaTime;
            float t = _keyAge / KeySeconds;
            if (t >= 1f)
            {
                _keyAge = float.PositiveInfinity;
                _key.enabled = false;
                return;
            }
            float radius = .4f + 1.6f * t;
            _key.transform.localScale = new Vector3(radius, radius, 1f);
            Color colour = Gold;
            colour.a = 1f - t;
            _key.startColor = _key.endColor = colour;
            _key.enabled = true;
        }

        // An arc of share (0 to 1) round the line's holder at radius, from the top, clockwise.
        private void LayArc(LineRenderer line, float share, float radius)
        {
            for (int s = 0; s <= Segments; s++)
            {
                float a = Mathf.PI / 2 - s * (Mathf.PI * 2 / Segments) * share;
                _arc[s] = Project(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            line.SetPositions(_arc);
        }

        // One arrow to what lies off the screen at cue's way, as OutworksView lays P0a's: merged into an earlier one of the
        // same name that points the same way; else its label on its inner side, inside the safe area, clear of the labels
        // laid before it - without a chevron of its own when an earlier arrow already points this way.
        private void Arrow(Vector3 cue, Vector3 direction, string label)
        {
            bool chevron = true;
            for (int i = 0; i < _laid; i++)
            {
                if ((cue - _laidCue[i]).sqrMagnitude >= MergeReach * MergeReach)
                    continue;
                if (_laidName[i] == label)
                    return;
                chevron = false;
            }
            int index = ArrowLabelsShown;
            if (index >= _arrows.Length)
                return;
            LineRenderer line = _arrows[index];
            line.enabled = chevron;
            if (chevron)
            {
                Vector3 side = new Vector3(-direction.y, direction.x, 0f);
                line.transform.position = cue;
                line.SetPosition(0, -direction * .18f + side * .12f);
                line.SetPosition(1, Vector3.zero);
                line.SetPosition(2, -direction * .18f - side * .12f);
            }
            TextMesh text = _arrowLabels[index];
            if (!text.gameObject.activeSelf)
                text.gameObject.SetActive(true);
            if (_arrowShown[index] != label)
            {
                text.text = label;
                _arrowShown[index] = label;
            }
            Vector3 extents = _arrowRenderers[index].bounds.extents;
            Vector3 centre = EdgeLabel.Place(_camera, cue, direction, extents, EdgeLabel.ChevronReach, _bandBottom, _bandTop);
            centre = ClearOfLaid(centre, extents);
            text.transform.position = centre;
            Lay(cue, label, centre, extents);
            ArrowLabelsShown++;
            ArrowsShown++;
        }

        // A label's centre moved off the labels laid before it: stacked above or below the one it meets, toward the band's
        // middle first, kept inside the safe area (OutworksView's rule).
        private Vector3 ClearOfLaid(Vector3 centre, Vector3 extents)
        {
            if (_camera == null)
                return centre;
            float depth = _camera.WorldToViewportPoint(centre).z;
            float middle = _camera.ViewportToWorldPoint(new Vector3(.5f, (_bandBottom + _bandTop) * .5f, depth)).y;
            for (int pass = 0; pass < _laid; pass++)
            {
                int met = -1;
                for (int i = 0; i < _laid && met < 0; i++)
                    if (_laidExtents[i] != Vector3.zero &&
                        EdgeLabel.Overlaps(centre, extents, _laidCentre[i], _laidExtents[i], LabelGap))
                        met = i;
                if (met < 0)
                    return centre;
                float stepY = extents.y + _laidExtents[met].y + LabelGap;
                float toward = _laidCentre[met].y <= middle ? 1f : -1f;
                Vector3 moved = EdgeLabel.Clamp(_camera, new Vector3(centre.x, _laidCentre[met].y + toward * stepY, 0f),
                    extents, _bandBottom, _bandTop);
                if (EdgeLabel.Overlaps(moved, extents, _laidCentre[met], _laidExtents[met], LabelGap))
                    moved = EdgeLabel.Clamp(_camera, new Vector3(centre.x, _laidCentre[met].y - toward * stepY, 0f),
                        extents, _bandBottom, _bandTop);
                centre = moved;
            }
            return centre;
        }

        private void Lay(Vector3 cue, string name, Vector3 centre, Vector3 extents)
        {
            if (_laid >= _laidCue.Length)
                return;
            _laidCue[_laid] = cue;
            _laidName[_laid] = name;
            _laidCentre[_laid] = centre;
            _laidExtents[_laid] = extents;
            _laid++;
        }

        private void HideArrowsFrom(int index)
        {
            for (int i = index; i < _arrows.Length; i++)
            {
                if (_arrows[i] != null && _arrows[i].enabled)
                    _arrows[i].enabled = false;
                if (_arrowLabels[i] != null && _arrowLabels[i].gameObject.activeSelf)
                    _arrowLabels[i].gameObject.SetActive(false);
            }
        }

        // The band between the HUD blocks, as viewport heights, read once a frame for the arrows and their labels.
        private void Band()
        {
            float bottom = .20f, top = .80f;
            if (_framing != null && _framing.TopHud != null && _framing.BottomHud != null)
            {
                _framing.TopHud.GetWorldCorners(_corners);
                top = _corners[0].y / Screen.height - .04f;
                _framing.BottomHud.GetWorldCorners(_corners);
                bottom = _corners[1].y / Screen.height + .04f;
                if (top <= bottom)
                {
                    bottom = .20f;
                    top = .80f;
                }
            }
            _bandBottom = bottom;
            _bandTop = top;
        }

        // Whether a world point is off the band between the HUD blocks; where on the band's edge its arrow stands and which
        // way it points (ExitSealView's reading of the band).
        private bool Offscreen(Vector3 position, out Vector3 cue, out Vector3 direction)
        {
            cue = position;
            direction = Vector3.up;
            if (_camera == null)
                return false;
            Vector3 viewport = _camera.WorldToViewportPoint(position);
            bool outside = viewport.x < .08f || viewport.x > .92f || viewport.y < _bandBottom || viewport.y > _bandTop;
            if (!outside)
                return false;
            Vector3 edge = new Vector3(Mathf.Clamp(viewport.x, .08f, .92f), Mathf.Clamp(viewport.y, _bandBottom, _bandTop),
                viewport.z);
            cue = _camera.ViewportToWorldPoint(edge);
            cue.z = 0f;
            Vector3 toward = position - cue;
            toward.z = 0f;
            direction = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.up;
            return true;
        }

        // A floor point on the open map's ground: drawn at x, y / 2, lifted by the map's height (FoundrySurface.Lift).
        private Vector3 Ground(float floorX, float floorY)
        {
            Vector3 region = _arena != null ? _arena.transform.position : Vector3.zero;
            var flat = new Vector3(floorX, ArenaFloor.WorldY(floorY), 0f) + region;
            return flat + Vector3.up * FoundrySurface.Lift(flat, region);
        }

        private LineRenderer Ring(Transform parent, Color colour, float width, float radius, int order)
        {
            LineRenderer ring = Line("Ring", parent, colour, width, order);
            ring.positionCount = Segments + 1;
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2 / Segments;
                ring.SetPosition(i, Project(new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius)));
            }
            return ring;
        }

        // A filled floor rectangle of half sides (halfX, halfY) round its holder: one straight line as wide as the rectangle
        // is drawn tall (a floor unit draws half a unit high), square-ended.
        private void Patch(Transform parent, float halfX, float halfY, Color colour, int order)
        {
            LineRenderer patch = Line("Patch", parent, colour, halfY, order);
            patch.numCapVertices = 0;
            patch.positionCount = 2;
            patch.SetPosition(0, Project(new Vector2(-halfX, 0f)));
            patch.SetPosition(1, Project(new Vector2(halfX, 0f)));
        }

        private LineRenderer Line(string name, Transform parent, Color colour, float width, int order)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = _material;
            line.useWorldSpace = false;
            line.startColor = line.endColor = colour;
            line.startWidth = line.endWidth = width;
            line.sortingOrder = order;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static TextMesh Label(string name, Transform parent, float size, Color colour)
        {
            var labelObject = new GameObject(name);
            labelObject.transform.SetParent(parent, false);
            var label = labelObject.AddComponent<TextMesh>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.GetComponent<MeshRenderer>().sortingOrder = 100;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = size;
            label.color = colour;
            labelObject.SetActive(false);
            return label;
        }

        private static Vector3 Project(Vector2 floor) => new Vector3(floor.x, ArenaFloor.WorldY(floor.y), 0f);
    }
}
