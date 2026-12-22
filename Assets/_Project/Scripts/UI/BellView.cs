using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // Presentation only, docs/66 M1's Choir of Gears (development/new-floor.txt "choir"; BellService owns the clock, the
    // strikes and the pay), in the greybox's flat style on the open map (OpenMapView), every shape on the floor in its
    // projection (FloorRuleShapes):
    // - the pillars' shadows, always: each pillar's strip from its far face to the hall's wall, as wide as BellHall's shadow
    //   (its ShadowHalfWidth seen from the bell), a subtle indigo - where to stand when the bell swings;
    // - the warning (BellClock.IsWarning, WarningSeconds before each toll): the bell's dais glows, brightening and beating to
    //   the toll, and a ring round it swells out - the coming wave;
    // - the wave: a bright ring on the floor at its front's distance from the bell, run out to the walls, broken wherever a
    //   pillar's shadow holds the floor (BellHall.Shadow), off the hall's octagon (the chapels, the gate's alcove, the entry
    //   passage: the walls stop it) and over solid ground (the dais, the pillars);
    // - the hit: a ring flashing out under the hero, ember when the toll struck it, indigo when its front passed it by.
    // docs/71 N2, while Choirmaster Nine conducts the bell (BellService.Conductor):
    // - his count on the dais: nine ticks round the bell's dais (CountRadius, from the top, clockwise), one lit a beat
    //   (NineCount.BeatsLit), the ninth swelling through his breath;
    // - his breath is the warning: the dais's glow and the swelling ring, from NineCount.BreathProgress (his breath is
    //   the floor's swing, docs/71 2.3);
    // - the hush (phase two): the hushed pillar's strip drawn hollow (grey, faint) and a brass mute on the pillar, from the
    //   moment it is chosen - his whole next count ahead (NineCount.Hushed); his wave shows across the hushed strip too.
    // Every shape is built once; a frame sets a few colours and scales and, while a wave runs, the wave's vertices in place
    // (nothing allocated). Under the open map's view, so it goes dark with the greybox when the floor is left.
    [DefaultExecutionOrder(100)]
    public sealed class BellView : MonoBehaviour
    {
        // Sorting orders: the strips and the dais's glow over the greybox's marks and labels (-17, -16), the rings above
        // them, the flash under the ground effects (ArenaView.GroundEffectSortingOrder, -13) and the actors.
        internal const int StripOrder = -15;
        internal const int RingOrder = -14;
        internal const int FlashOrder = -14;
        internal const int WaveSegments = 144;
        internal const float WaveWidth = .45f;
        internal const float FlashSeconds = .55f;
        internal const int StripSteps = 10;
        private static readonly Color StripColour = new Color(.36f, .32f, .82f, .3f);
        private static readonly Color GlowColour = new Color(1f, .78f, .38f, 1f);
        private static readonly Color WaveColour = new Color(1f, .93f, .74f, .9f);
        private static readonly Color StruckColour = new Color(1f, .36f, .2f, 1f);
        private static readonly Color SparedColour = new Color(.55f, .5f, 1f, 1f);
        // docs/71 N2: his count's ticks (CountTicks round the dais at CountRadius, each TickRadius), unlit and lit, and the
        // hollow strip and brass mute of the hushed pillar.
        internal const int CountTicks = ChoirmasterRule.CountBeats;
        internal const float CountRadius = 6f;
        internal const float TickRadius = .32f;
        internal const float MuteRadius = .9f;
        private static readonly Color TickDim = new Color(.55f, .45f, .3f, .45f);
        private static readonly Color TickLit = new Color(1f, .78f, .38f, .95f);
        private static readonly Color TickNinth = new Color(1f, .45f, .2f, 1f);
        private static readonly Color32 StripNear = new Color32(255, 255, 255, 255);
        private static readonly Color32 StripFar = new Color32(255, 255, 255, 150);
        private static readonly Color32 HollowNear = new Color32(90, 90, 90, 70);
        private static readonly Color32 HollowFar = new Color32(90, 90, 90, 40);
        private static readonly Color MuteColour = new Color(.78f, .6f, .28f, .95f);
        // docs/72: the Husher's hush on the pillar, his mist's indigo.
        private static readonly Color MistColour = new Color(.3f, .32f, .62f, .9f);

        private BellService _service;
        private ArenaView _arena;
        private Transform _hero;
        private OpenMap _map;
        private BellHall _hall;
        private Transform _holder;
        private MeshRenderer _strips;
        private MeshRenderer _glow;
        private MeshRenderer _warning;
        private MeshRenderer _wave;
        private MeshRenderer _flash;
        private Material _stripMaterial;
        private Material _glowMaterial;
        private Material _warningMaterial;
        private Material _waveMaterial;
        private Material _flashMaterial;
        private Mesh _stripMesh;
        private Mesh _glowMesh;
        private Mesh _warningMesh;
        private Mesh _waveMesh;
        private Mesh _flashMesh;
        private Vector3[] _waveVertices;
        private Color32[] _waveColours;
        private float _flashAge = float.PositiveInfinity;
        private bool _flashStruck;
        private float _tollGlow;
        // docs/71 N2: the strips' colours (so one strip can be drawn hollow), the first vertex of each pillar's strip, the
        // hush drawn now (-1 none); the count's ticks and the mute, each its own renderer and material.
        private Color32[] _stripColours;
        private int[] _stripFirst;
        private int _hollow = -1;
        private Mesh _tickMesh;
        private readonly MeshRenderer[] _ticks = new MeshRenderer[CountTicks];
        private readonly Material[] _tickMaterials = new Material[CountTicks];
        private MeshRenderer _mute;
        private Material _muteMaterial;
        private Transform _muteStand;
        // The painted pillar's top, over its footprint's centre.
        private const float MuteLift = 1.35f;
        // The clockwork pillar of the floor's decor carries its dial a little lower.
        private const float DecorMuteLift = 1.25f;

        // For tests and captures: what is on show.
        // docs/71 N2: his count's ticks lit on the dais (0 while he does not conduct), the pillar drawn hollow (-1 none),
        // whether the mute shows, and whether the warning shows his breath.
        public int ShownBeats { get; private set; }
        public int ShownHush => _hollow;
        public bool IsMuteShown => _mute != null && _mute.enabled;
        public bool IsCountShown => ShownBeats > 0;
        public bool IsWarningShown => _warning != null && _warning.enabled;
        public bool IsWaveShown => _wave != null && _wave.enabled;
        public bool IsFlashShown => _flash != null && _flash.enabled;
        public bool FlashShowsStruck => _flashStruck;
        public float ShownGlow { get; private set; }
        public float ShownWaveRadius { get; private set; } = -1f;
        // The wave's segments on show this frame (those not in a shadow, on the hall's floor), and the strips drawn.
        public int ShownWaveSegments { get; private set; }
        public int StripCount { get; private set; }

        internal void Initialize(BellService service, Transform hero)
        {
            _service = service;
            _hero = hero;
            if (service == null)
                return;
            // docs/71 M3: a placed floor 4's bell binds as its map comes into play; the view is built then, on that map.
            if (!service.IsActive)
            {
                service.Bound += Build;
                return;
            }
            Build();
        }

        // Every shape built once, on the bell's hall and under the open map's view in play.
        private void Build()
        {
            if (_holder != null || _service == null || !_service.IsActive)
                return;
            BellService service = _service;
            _arena = FindFirstObjectByType<ArenaView>();
            _map = _arena.OpenMap;
            _hall = service.Hall;
            Material sprites = SharedSpriteMaterial.For(_arena);
            _holder = new GameObject("Bell (docs/66 M1)").transform;
            _holder.SetParent(_arena.OpenMapView != null ? _arena.OpenMapView.transform : _arena.transform, false);

            _stripMesh = BuildStrips();
            _strips = FloorRuleShapes.Renderer(_holder, "Bell Shadows", _stripMesh, sprites, StripOrder, out _stripMaterial);
            _stripMaterial.color = StripColour;

            Vector3 bell = FloorRuleShapes.Drawn(_hall.CentreX, _hall.CentreY, OpenMapGreybox.BlockRaise);
            _glowMesh = FloorRuleShapes.Disc("Bell Glow", ChoirOfGearsLayout.DaisRadius + .3f, 48, 255, 110);
            _glow = FloorRuleShapes.Renderer(_holder, "Bell Dais Glow", _glowMesh, sprites, StripOrder, out _glowMaterial);
            _glow.transform.localPosition = bell;
            _warningMesh = FloorRuleShapes.Ring("Bell Warning", 1f, .07f, 64);
            _warning = FloorRuleShapes.Renderer(_holder, "Bell Warning Ring", _warningMesh, sprites, RingOrder, out _warningMaterial);
            _warning.transform.localPosition = FloorRuleShapes.Drawn(_hall.CentreX, _hall.CentreY, 0f);

            _waveMesh = BuildWave();
            _wave = FloorRuleShapes.Renderer(_holder, "Bell Wave", _waveMesh, sprites, RingOrder, out _waveMaterial);
            _waveMaterial.color = Color.white;

            _flashMesh = FloorRuleShapes.Ring("Bell Flash", 1f, .16f, 40);
            _flash = FloorRuleShapes.Renderer(_holder, "Bell Hit Flash", _flashMesh, sprites, FlashOrder, out _flashMaterial);

            // docs/71 N2: his count's nine ticks round the dais, from the top clockwise, and the hushed pillar's mute.
            _tickMesh = FloorRuleShapes.Disc("Nine Count Tick", TickRadius, 16, 255, 200);
            for (int k = 0; k < CountTicks; k++)
            {
                float a = Mathf.PI * .5f - k * 2f * Mathf.PI / CountTicks;
                _ticks[k] = FloorRuleShapes.Renderer(_holder, "Nine Count Tick " + (k + 1), _tickMesh, sprites, RingOrder,
                    out _tickMaterials[k]);
                _ticks[k].transform.localPosition = FloorRuleShapes.Drawn(_hall.CentreX + Mathf.Cos(a) * CountRadius,
                    _hall.CentreY + Mathf.Sin(a) * CountRadius, OpenMapGreybox.BlockRaise);
                _ticks[k].enabled = false;
            }
            _mute = FloorRuleShapes.Renderer(_holder, "Nine Hushed Mute", _tickMesh, sprites, RingOrder, out _muteMaterial);
            _mute.transform.localScale = new Vector3(MuteRadius / TickRadius, MuteRadius / TickRadius, 1f);
            // On a painted pillar the mute stands as the pillar does (HallPropsView), a hair nearer the camera.
            if (_arena.OpenMapView != null && _arena.OpenMapView.Props != null)
            {
                _muteStand = new GameObject("Nine Hushed Mute Stand").transform;
                _muteStand.SetParent(_holder, false);
                _muteStand.gameObject.AddComponent<SortingGroup>().sortingOrder = GroundedSorting.ActorOrder;
                _mute.transform.SetParent(_muteStand, false);
                FloorDecorView decor = _arena.OpenMapView.Decor;
                bool clockwork = decor != null && decor.Set != null && decor.Set.Replaces("choir-pillar");
                _mute.transform.localPosition = new Vector3(0f, (clockwork ? DecorMuteLift : MuteLift) + .01f, 0f);
            }
            _muteMaterial.color = MuteColour;
            _mute.enabled = false;

            service.HeroStruck += OnHeroStruck;
            service.HeroSpared += OnHeroSpared;
            Refresh(0f);
        }

        private void OnHeroStruck(float paid) => Flash(true);
        private void OnHeroSpared(BellReach reach) => Flash(false);

        private void Flash(bool struck)
        {
            _flashStruck = struck;
            _flashAge = 0f;
        }

        // Each pillar's strip, StripSteps across its angle, from where the ray leaves the pillar's square to the hall's wall.
        private Mesh BuildStrips()
        {
            int pillars = _hall.PillarCount;
            StripCount = pillars;
            var vertices = new Vector3[pillars * (StripSteps + 1) * 2];
            var colours = new Color32[vertices.Length];
            _stripColours = colours;
            _stripFirst = new int[pillars];
            var triangles = new int[pillars * StripSteps * 6];
            double cx = _hall.CentreX, cy = _hall.CentreY;
            double half = ChoirOfGearsLayout.PillarSide * .5;
            int v = 0, t = 0;
            for (int k = 0; k < pillars; k++)
            {
                double px = _hall.PillarX(k) - cx, py = _hall.PillarY(k) - cy, radius = _hall.PillarRadius(k);
                double bearing = Math.Atan2(py, px), spread = Math.Atan2(_hall.ShadowHalfWidth, radius);
                int first = v;
                _stripFirst[k] = first;
                for (int s = 0; s <= StripSteps; s++)
                {
                    double a = bearing - spread + 2.0 * spread * s / StripSteps, cos = Math.Cos(a), sin = Math.Sin(a);
                    double near = Math.Min(Exit(Math.Abs(px) + half, Math.Abs(cos)), Exit(Math.Abs(py) + half, Math.Abs(sin)));
                    double far = OctagonReach(a);
                    if (near > far)
                        near = far;
                    vertices[v] = FloorRuleShapes.Drawn((float)(cx + cos * near), (float)(cy + sin * near), 0f);
                    vertices[v + 1] = FloorRuleShapes.Drawn((float)(cx + cos * far), (float)(cy + sin * far), 0f);
                    colours[v] = StripNear;
                    colours[v + 1] = StripFar;
                    v += 2;
                }
                for (int s = 0; s < StripSteps; s++)
                {
                    int a = first + s * 2;
                    triangles[t++] = a;
                    triangles[t++] = a + 2;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 2;
                    triangles[t++] = a + 3;
                }
            }
            return FloorRuleShapes.Mesh("Bell Shadows", vertices, colours, triangles, HallBounds());
        }

        // The distance along a ray (its direction's component) at which it reaches a face this far out; infinity along it.
        private static double Exit(double face, double component) => component > 1e-9 ? face / component : double.PositiveInfinity;

        // How far the hall's octagon reaches along a bearing from the bell: its apothem over the cosine to the nearest flat's
        // normal (the flats face every 45 degrees).
        private double OctagonReach(double bearing)
        {
            double eighth = Math.PI / 4;
            double off = bearing - eighth * Math.Round(bearing / eighth);
            return _hall.Apothem / Math.Cos(off);
        }

        private Bounds HallBounds()
        {
            float reach = _hall.EndRadius + 1f;
            Vector3 centre = FloorRuleShapes.Drawn(_hall.CentreX, _hall.CentreY, 0f);
            return new Bounds(centre, new Vector3(reach * 2f, reach + 1f, 1f));
        }

        // The wave's ring: a quad a segment, each its own four vertices so a segment can be hidden alone.
        private Mesh BuildWave()
        {
            _waveVertices = new Vector3[WaveSegments * 4];
            _waveColours = new Color32[_waveVertices.Length];
            var triangles = new int[WaveSegments * 6];
            for (int s = 0; s < WaveSegments; s++)
            {
                int a = s * 4, t = s * 6;
                triangles[t] = a;
                triangles[t + 1] = a + 1;
                triangles[t + 2] = a + 2;
                triangles[t + 3] = a + 2;
                triangles[t + 4] = a + 1;
                triangles[t + 5] = a + 3;
            }
            return FloorRuleShapes.Mesh("Bell Wave", _waveVertices, _waveColours, triangles, HallBounds());
        }

        private void LateUpdate() => Refresh(Time.unscaledDeltaTime);

        // The frame's look (internal for the allocation test): the warning's glow and ring, the wave's ring, the flash.
        internal void Refresh(float deltaTime)
        {
            if (_service == null || !_service.IsActive || _holder == null)
                return;
            BellClock clock = _service.Clock;
            bool running = enabled && _service.IsRunning;
            // The shadows stand on the bell's floor whatever its clock does (a forge's pick, the walk out of the gate).
            _strips.enabled = enabled && BellService.Rings(_arena.Geometry);
            // docs/71 N2: while Nine conducts, his breath is the warning (the bell's own clock stands).
            NineCount count = _service.Conductor;
            bool warning = running && (count != null ? count.IsBreathing : clock.IsWarning);
            float progress = warning ? count != null ? count.BreathProgress : clock.WarningProgress : 0f;
            DrawCount(running ? count : null);
            // docs/72: or the Husher's, while the bell keeps its own clock.
            _muteMaterial.color = count != null ? MuteColour : MistColour;
            DrawHush(!enabled ? -1 : count != null ? count.Hushed : _service.HushedPillar);
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 16f);
            if (running && clock.WaveRunning && _tollGlow <= 0f && clock.Front < .5f)
                _tollGlow = 1f;
            _tollGlow = Mathf.Max(0f, _tollGlow - deltaTime * 2.5f);
            ShownGlow = warning ? .2f + .6f * progress * (.7f + .3f * beat) : _tollGlow * .8f;
            _glow.enabled = running && ShownGlow > .01f;
            if (_glow.enabled)
                _glowMaterial.color = new Color(GlowColour.r, GlowColour.g, GlowColour.b, ShownGlow);
            _warning.enabled = warning;
            if (warning)
            {
                float radius = ChoirOfGearsLayout.DaisRadius + .4f + 1.4f * progress;
                _warning.transform.localScale = new Vector3(radius, radius, 1f);
                _warningMaterial.color = new Color(GlowColour.r, GlowColour.g, GlowColour.b, .35f + .6f * progress * (.6f + .4f * beat));
            }
            DrawWave(running && clock.WaveRunning ? clock.Front : -1f);
            DrawFlash(deltaTime);
        }

        // The wave's ring at the front's distance: each segment shown where its middle stands on the hall's floor out of every
        // shadow, fading as the front nears the walls.
        private void DrawWave(float front)
        {
            ShownWaveRadius = front;
            if (front < 0f)
            {
                _wave.enabled = false;
                ShownWaveSegments = 0;
                return;
            }
            float cx = _hall.CentreX, cy = _hall.CentreY;
            float inner = Mathf.Max(0f, front - WaveWidth * .5f), outer = front + WaveWidth * .5f;
            byte alpha = (byte)Mathf.RoundToInt(255f * WaveColour.a * Mathf.Clamp01(1.25f - front / _hall.EndRadius));
            var shown = new Color32((byte)(WaveColour.r * 255f), (byte)(WaveColour.g * 255f), (byte)(WaveColour.b * 255f), alpha);
            var hidden = new Color32(0, 0, 0, 0);
            int count = 0;
            float step = 2f * Mathf.PI / WaveSegments;
            // docs/71 N2: his wave runs across the hushed pillar's strip (it shelters nothing).
            int hushed = _service.TollIsNine ? _service.WaveHush : _service.HushedPillar;
            for (int s = 0; s < WaveSegments; s++)
            {
                float a0 = s * step, a1 = a0 + step, mid = a0 + step * .5f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                int v = s * 4;
                _waveVertices[v] = FloorRuleShapes.Drawn(cx + c0 * inner, cy + s0 * inner, 0f);
                _waveVertices[v + 1] = FloorRuleShapes.Drawn(cx + c1 * inner, cy + s1 * inner, 0f);
                _waveVertices[v + 2] = FloorRuleShapes.Drawn(cx + c0 * outer, cy + s0 * outer, 0f);
                _waveVertices[v + 3] = FloorRuleShapes.Drawn(cx + c1 * outer, cy + s1 * outer, 0f);
                float mx = cx + Mathf.Cos(mid) * front, my = cy + Mathf.Sin(mid) * front;
                bool on = _hall.Contains(mx, my) && _map.Contains(mx, my, 0f) &&
                          (hushed < 0 ? _hall.Shadow(mx, my) < 0 : BellRule.ShelteringPillar(_hall, mx, my, hushed) < 0);
                Color32 colour = on ? shown : hidden;
                _waveColours[v] = _waveColours[v + 1] = _waveColours[v + 2] = _waveColours[v + 3] = colour;
                if (on)
                    count++;
            }
            ShownWaveSegments = count;
            _waveMesh.SetVertices(_waveVertices);
            _waveMesh.SetColors(_waveColours);
            _wave.enabled = count > 0;
        }

        // docs/71 N2: his count's ticks round the dais - the beats lit so far bright, the ninth swelling and hot through his
        // breath - or none while he does not conduct.
        private void DrawCount(NineCount count)
        {
            int lit = count != null ? count.BeatsLit : 0;
            ShownBeats = lit;
            float breath = count != null && count.IsBreathing ? count.BreathProgress : 0f;
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 16f);
            for (int k = 0; k < CountTicks; k++)
            {
                MeshRenderer tick = _ticks[k];
                tick.enabled = count != null;
                if (count == null)
                    continue;
                bool ninth = k == CountTicks - 1;
                Color colour = k < lit ? TickLit : TickDim;
                float scale = 1f;
                if (ninth && breath > 0f)
                {
                    colour = Color.Lerp(TickLit, TickNinth, breath);
                    colour.a = .7f + .3f * beat;
                    scale = 1f + .8f * breath;
                }
                _tickMaterials[k].color = colour;
                tick.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        // docs/71 N2: the hushed pillar's strip drawn hollow and a brass mute on the pillar (-1: every strip as the floor's,
        // no mute). The strips' colours are set again only when the hush changes.
        private void DrawHush(int pillar)
        {
            if (pillar >= _hall.PillarCount)
                pillar = -1;
            if (pillar != _hollow)
            {
                if (_hollow >= 0)
                    PaintStrip(_hollow, StripNear, StripFar);
                if (pillar >= 0)
                    PaintStrip(pillar, HollowNear, HollowFar);
                _hollow = pillar;
                _stripMesh.SetColors(_stripColours);
                if (pillar >= 0 && _muteStand != null)
                    _muteStand.localPosition = FloorRuleShapes.Drawn(_hall.PillarX(pillar), _hall.PillarY(pillar), -.01f);
                else if (pillar >= 0)
                    _mute.transform.localPosition = FloorRuleShapes.Drawn(_hall.PillarX(pillar), _hall.PillarY(pillar),
                        OpenMapGreybox.BlockRaise + .02f);
            }
            _mute.enabled = enabled && pillar >= 0;
        }

        private void PaintStrip(int pillar, Color32 near, Color32 far)
        {
            int first = _stripFirst[pillar];
            for (int s = 0; s <= StripSteps; s++)
            {
                _stripColours[first + s * 2] = near;
                _stripColours[first + s * 2 + 1] = far;
            }
        }

        // The flash under the hero: a ring widening and fading over FlashSeconds.
        private void DrawFlash(float deltaTime)
        {
            if (float.IsPositiveInfinity(_flashAge))
            {
                _flash.enabled = false;
                return;
            }
            _flashAge += deltaTime;
            float t = _flashAge / FlashSeconds;
            if (t >= 1f || _hero == null)
            {
                _flashAge = float.PositiveInfinity;
                _flash.enabled = false;
                return;
            }
            float x = _hero.position.x, y = ArenaFloor.FloorY(_hero.position.y);
            _flash.transform.localPosition = FloorRuleShapes.Drawn(x, y, _map.Height(x, y));
            float radius = .55f + .8f * t;
            _flash.transform.localScale = new Vector3(radius, radius, 1f);
            Color colour = _flashStruck ? StruckColour : SparedColour;
            _flashMaterial.color = new Color(colour.r, colour.g, colour.b, 1f - t);
            _flash.enabled = true;
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.HeroStruck -= OnHeroStruck;
                _service.HeroSpared -= OnHeroSpared;
                _service.Bound -= Build;
            }
            DestroyAll(_stripMesh, _glowMesh, _warningMesh, _waveMesh, _flashMesh, _tickMesh);
            DestroyAll(_stripMaterial, _glowMaterial, _warningMaterial, _waveMaterial, _flashMaterial, _muteMaterial);
            DestroyAll(_tickMaterials);
        }

        private static void DestroyAll(params UnityEngine.Object[] objects)
        {
            foreach (UnityEngine.Object o in objects)
                if (o != null)
                    Destroy(o);
        }
    }
}
