using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // docs/69's new heroes' kits, painted (SkillEffectArtSet.HasHeroKits, Tools/ArtReview/build_shared_weapon_vfx.py) in the
    // approved P1 palettes: the Bastion's ember (#FF7A1F) and molten plate (#FFD173), the Voltwright's cyan (#54E6F2), the
    // Beaconkeeper's ochre (#F5C24D).
    // - The Bastion (BastionKit): the halo's bank as a saw-toothed ember ring on the floor round the hero, brighter as the bank fills
    //   toward its flare (RetortState.Bank over Threshold); the flare as an ember ring bursting out to the Saw's circle;
    //   Molten Guard as a molten shield ring round the hero, wider and white-hot while its armour holds.
    // - The Voltwright (VoltwrightKit): each arc as a cyan lightning bolt from the conductor it left to the enemy it struck, for
    //   ArcSeconds; Overclock as a cyan ring flaring round the hero while it holds.
    // - The Beaconkeeper (BeaconkeeperKit): the kindled target's stacks as small ochre flames over its body, one a stack; Signal
    //   Flare's mark as an ochre beacon ring under the marked enemy for its seconds, and a flare burst over it at the press.
    // - docs/69's skills 2 and 3 (docs/69 section 12): Groundbreak as a molten ring bursting out to its reach round the
    //   Bastion, Scatter Shot as a ring of ochre arrows round the Beaconkeeper, and each throw along the floor from the hero
    //   for ThrowSeconds (AbilityController.Thrown): the Halo Cast's halo at the head of its wake, the Piercing Volley's arrow.
    // - The Voltwright's skills 2 and 3 (docs/69 section 14): the Barrage as three impacts landing at once on its centre -
    //   rings of the coil's cyan and the Mortar's ember bursting out to the Mortar's blast (AbilityController.Barraged) - and
    //   the Coil Anchor as a cyan ring on the floor where it was laid, its reach, flickering while it lives
    //   (AbilityController.Anchor).
    // Pooled renderers placed after every Update, so a frame allocates nothing; presentation only - it reads the kit and the
    // ability and changes neither. Added by CombatSetup for a kit's hero alone (StartHeroKit), so every other run draws
    // nothing new; without the painted strips it draws nothing.
    [AddComponentMenu("")]
    public sealed class HeroKitView : MonoBehaviour
    {
        public const int ArcCapacity = 8;
        public const int PipCapacity = BeaconkeeperRule.KindleStacks;
        public const float ArcSeconds = .15f;
        public const float BurstSeconds = .3f;
        public const float ThrowSeconds = .25f;
        // The hero's own ring sits just outside the hero's feet; the mark's under the enemy's.
        internal const float HeroRingRadius = .75f;
        internal const float GuardRingRadius = 1.05f;
        internal const float MarkRingRadius = .7f;
        private const float PipLift = .12f;
        private const float PipGap = .16f;
        private const float ArcLift = .35f;

        // A bolt shorter than this takes the short painting, so its jags keep their size, world units.
        private const float ShortBolt = 2f;
        private const float KindleFramesASecond = 10f;

        private sealed class Pulse
        {
            public HalvedRing Ring;
            public float Left;
            public float Seconds;
            public float From;
            public float To;
            public Health Follow;
            // A pulse on a floor point rather than on a body (the Barrage's impacts): At, its world position.
            public bool Fixed;
            public Vector3 At;
        }

        // The Barrage's three impacts, one a shell, and their seconds.
        public const float ImpactSeconds = .35f;
        private readonly Pulse[] _impacts = new Pulse[BarrageRule.Shells];
        // The Coil Anchor's ring on the floor.
        private HalvedRing _anchorRing;

        private sealed class Arc
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float Left;
            public float FromX;
            public float FromY;
            public Health To;
        }

        private CombatSetup _setup;
        private Health _hero;
        private AbilityController _ability;
        private HeroKit _kit;
        private BastionKit _bastion;
        private VoltwrightKit _voltwright;
        private BeaconkeeperKit _beacon;
        private Sprite[] _moltenRing;
        private Sprite[] _emberRing;
        private Sprite[] _cyanRing;
        private Sprite[] _ochreRing;
        private Sprite[] _haloRing;
        private Sprite[] _guardRing;
        private Sprite[] _overclockRing;
        private Sprite[] _beaconRing;
        private Sprite[] _flames;
        private Sprite[] _boltLong;
        private Sprite[] _boltShort;
        private Sprite[] _haloWake;
        private Sprite[] _volley;
        private SpriteRenderer _heroRing;
        private SpriteRenderer _markRing;
        // docs/69's throws: the line on show, its floor ends and its seconds left.
        private SpriteRenderer _throw;
        private Vector2 _throwFrom;
        private Vector2 _throwTo;
        private float _throwLeft;
        private readonly Pulse[] _pulses = new Pulse[2];
        private readonly Arc[] _arcs = new Arc[ArcCapacity];
        private readonly SpriteRenderer[] _pips = new SpriteRenderer[PipCapacity];
        private int _groundOrder;
        private bool _subscribed;

        // For the tests: what is on show.
        internal SpriteRenderer HeroRing => _heroRing;
        internal SpriteRenderer MarkRing => _markRing;
        internal int ShownArcs
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _arcs.Length; i++)
                    if (_arcs[i] != null && _arcs[i].Renderer.enabled)
                        count++;
                return count;
            }
        }

        internal int ShownPips
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _pips.Length; i++)
                    if (_pips[i] != null && _pips[i].enabled)
                        count++;
                return count;
            }
        }

        internal bool BurstShown => (_pulses[0] != null && _pulses[0].Ring.Shown) || (_pulses[1] != null && _pulses[1].Ring.Shown);
        internal bool ThrowShown => _throw != null && _throw.enabled;
        internal int ShownImpacts
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _impacts.Length; i++)
                    if (_impacts[i] != null && _impacts[i].Ring.Shown)
                        count++;
                return count;
            }
        }

        internal bool AnchorShown => _anchorRing != null && _anchorRing.Shown;

        // art: the scene's skill set; without the kits' strips the view stays empty.
        internal void Initialize(CombatSetup setup, Health hero, AbilityController ability, Material material, SkillEffectArtSet art)
        {
            if (_subscribed || setup == null || hero == null || setup.Kit == null || art == null || !art.HasHeroKits)
                return;
            _setup = setup;
            _hero = hero;
            _ability = ability;
            _kit = setup.Kit;
            _bastion = _kit as BastionKit;
            _voltwright = _kit as VoltwrightKit;
            _beacon = _kit as BeaconkeeperKit;
            _moltenRing = art.MoltenRing.Cut("VFX Molten Ring ");
            _emberRing = art.EmberRing.Cut("VFX Ember Ring ");
            _cyanRing = art.CyanRing.Cut("VFX Cyan Ring ");
            _ochreRing = art.OchreRing.Cut("VFX Ochre Ring ");
            _haloRing = art.HaloRing.Cut("VFX Halo Ring ");
            _guardRing = art.GuardRing.Cut("VFX Guard Ring ");
            _overclockRing = art.OverclockRing.Cut("VFX Overclock Ring ");
            _beaconRing = art.MarkRing.Cut("VFX Beacon Mark ");
            _flames = art.Kindle.Cut("VFX Kindle Flame ");
            _boltLong = art.BoltLong.Cut("VFX Long Bolt ");
            _boltShort = art.BoltShort.Cut("VFX Short Bolt ");
            _haloWake = art.HaloWake.Cut("VFX Halo Cast ");
            _volley = art.Volley.Cut("VFX Piercing Volley ");
            var arena = FindFirstObjectByType<ArenaView>();
            _groundOrder = arena != null && arena.IsFoundryRegion ? arena.GroundEffectSortingOrder : 0;

            // The hero's ring lies on the floor under it, as the ability's ring does (AbilityRingView).
            var ring = new GameObject("Kit Ring");
            ring.transform.SetParent(hero.transform, false);
            _heroRing = ring.AddComponent<SpriteRenderer>();
            Dress(_heroRing, material, _haloRing[0], _groundOrder);
            GroundedSorting.AttachFloor(ring.transform, _heroRing, _heroRing.sortingLayerID, _groundOrder);
            _heroRing.enabled = false;

            var root = new GameObject("Kit Effects").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < _pulses.Length; i++)
                _pulses[i] = new Pulse { Ring = new HalvedRing(root, "Kit Burst " + i, material, _emberRing[0], _groundOrder + 1) };
            for (int i = 0; i < _arcs.Length; i++)
            {
                SpriteRenderer renderer = Child(root, "Kit Arc " + i, material, _boltLong[0], 0);
                _arcs[i] = new Arc { Transform = renderer.transform, Renderer = renderer };
            }
            for (int i = 0; i < _pips.Length; i++)
                _pips[i] = Child(root, "Kit Pip " + i, material, _flames[0], 0);
            _markRing = Child(root, "Kit Mark", material, _beaconRing[0], _groundOrder);
            _throw = Child(root, "Kit Throw", material, _volley[0], _groundOrder + 1);
            // Cyan between two embers.
            for (int i = 0; i < _impacts.Length; i++)
                _impacts[i] = new Pulse
                {
                    Ring = new HalvedRing(root, "Kit Impact " + i, material, i == 1 ? _cyanRing[0] : _emberRing[0], _groundOrder + 1),
                    Fixed = true
                };
            _anchorRing = new HalvedRing(root, "Kit Coil", material, _cyanRing[0], _groundOrder);

            if (_bastion != null)
                _bastion.Flared += OnFlared;
            if (_voltwright != null)
                _voltwright.Arced += OnArced;
            if (_ability != null)
            {
                _ability.Flared += OnSignalFlare;
                _ability.SkillUsed += OnSkillUsed;
                _ability.Thrown += OnThrown;
                _ability.Barraged += OnBarraged;
            }
            _subscribed = true;
        }

        private static SpriteRenderer Child(Transform root, string name, Material material, Sprite sprite, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            Dress(renderer, material, sprite, order);
            renderer.enabled = false;
            return renderer;
        }

        private static void Dress(SpriteRenderer renderer, Material material, Sprite sprite, int order)
        {
            if (material != null)
                renderer.sharedMaterial = material;
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
        }

        // The Bastion's flare: an ember ring bursting from the hero out to the Saw's circle.
        private void OnFlared(float damage, float radius) =>
            Burst(0, _hero, HeroRingRadius, radius > 0f ? radius : BastionRule.MoltenGuardReach, _emberRing[0]);

        // An arc: the bolt from the conductor's floor point to the enemy it struck.
        private void OnArced(float fromX, float fromY, Health to)
        {
            Arc free = null;
            for (int i = 0; i < _arcs.Length; i++)
                if (_arcs[i].Left <= 0f)
                {
                    free = _arcs[i];
                    break;
                }
            // Every line busy: the oldest makes way.
            if (free == null)
            {
                free = _arcs[0];
                for (int i = 1; i < _arcs.Length; i++)
                    if (_arcs[i].Left < free.Left)
                        free = _arcs[i];
            }
            free.Left = ArcSeconds;
            free.FromX = fromX;
            free.FromY = fromY;
            free.To = to;
            PlaceArc(free);
        }

        // Signal Flare struck: a flare burst over its target.
        private void OnSignalFlare(Health target)
        {
            if (_beacon != null && target != null)
                Burst(1, target, .2f, BeaconkeeperRule.FlareSplash, _ochreRing[0]);
        }

        // docs/69's slam and ring: a burst out to the skill's reach round the hero.
        private void OnSkillUsed(int slot, AbilityRuntime skill)
        {
            if (skill == null)
                return;
            if (skill.Kind == AbilityKind.Groundbreak)
                Burst(0, _hero, HeroRingRadius, skill.Radius, _moltenRing[0]);
            else if (skill.Kind == AbilityKind.ScatterShot)
                Burst(1, _hero, .3f, skill.Radius, _ochreRing[0]);
        }

        // The Barrage: its shells' impacts at once on the floor point they landed on, rings out to the Mortar's blast - cyan
        // between two embers, each a little wider than the last.
        private void OnBarraged(int slot, Vector2 at, float blast)
        {
            var world = new Vector3(at.x, ArenaFloor.WorldY(at.y), 0f);
            for (int i = 0; i < _impacts.Length; i++)
            {
                Pulse pulse = _impacts[i];
                pulse.At = world;
                pulse.Follow = null;
                pulse.Left = ImpactSeconds;
                pulse.Seconds = ImpactSeconds;
                pulse.From = .15f + .1f * i;
                pulse.To = Mathf.Max(.5f, blast) * (.7f + .15f * i);
                PlacePulse(pulse);
            }
        }

        // A throw: its line along the floor, the halo on its wake or the arrow.
        private void OnThrown(int slot, Vector2 from, Vector2 to)
        {
            AbilityRuntime skill = _ability != null ? _ability.SkillAt(slot) : null;
            _throwFrom = from;
            _throwTo = to;
            _throwLeft = ThrowSeconds;
            _throw.sprite = skill != null && skill.Kind == AbilityKind.HaloCast ? _haloWake[0] : _volley[0];
            PlaceThrow();
        }

        private void PlaceThrow()
        {
            var from = new Vector3(_throwFrom.x, ArenaFloor.WorldY(_throwFrom.y) + ArcLift, 0f);
            var to = new Vector3(_throwTo.x, ArenaFloor.WorldY(_throwTo.y) + ArcLift, 0f);
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                _throw.enabled = false;
                return;
            }
            _throw.transform.position = from;
            _throw.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
            _throw.transform.localScale = new Vector3(length / _throw.sprite.bounds.size.x, 1f, 1f);
            _throw.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_throwLeft / ThrowSeconds) * .6f + .4f);
            if (!_throw.enabled)
                _throw.enabled = true;
        }

        private void Burst(int slot, Health centre, float from, float to, Sprite half)
        {
            Pulse pulse = _pulses[slot];
            pulse.Follow = centre;
            pulse.Left = BurstSeconds;
            pulse.Seconds = BurstSeconds;
            pulse.From = from;
            pulse.To = to;
            pulse.Ring.Sprite = half;
            PlacePulse(pulse);
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        // Every mark on its body, after every Update has moved the bodies and run the kit: for the tests, a frame's work.
        internal void Refresh(float deltaTime)
        {
            if (!_subscribed)
                return;
            bool alive = _hero != null && _hero.IsAlive && (_setup.Run == null || !_setup.Run.HasEnded);
            RefreshHeroRing(alive);
            for (int i = 0; i < _pulses.Length; i++)
            {
                Pulse pulse = _pulses[i];
                if (pulse.Left <= 0f)
                    continue;
                pulse.Left -= deltaTime;
                if (pulse.Left <= 0f || pulse.Follow == null || !alive)
                {
                    pulse.Left = 0f;
                    pulse.Ring.Hide();
                    continue;
                }
                PlacePulse(pulse);
            }
            for (int i = 0; i < _impacts.Length; i++)
            {
                Pulse pulse = _impacts[i];
                if (pulse.Left <= 0f)
                    continue;
                pulse.Left -= deltaTime;
                if (pulse.Left <= 0f || !alive)
                {
                    pulse.Left = 0f;
                    pulse.Ring.Hide();
                    continue;
                }
                PlacePulse(pulse);
            }
            RefreshAnchor(alive);
            for (int i = 0; i < _arcs.Length; i++)
            {
                Arc arc = _arcs[i];
                if (arc.Left <= 0f)
                    continue;
                arc.Left -= deltaTime;
                if (arc.Left <= 0f || arc.To == null || !arc.To.gameObject.activeInHierarchy)
                {
                    arc.Left = 0f;
                    arc.Renderer.enabled = false;
                    continue;
                }
                PlaceArc(arc);
            }
            if (_throwLeft > 0f)
            {
                _throwLeft -= deltaTime;
                if (_throwLeft <= 0f || !alive)
                {
                    _throwLeft = 0f;
                    _throw.enabled = false;
                }
                else
                    PlaceThrow();
            }
            RefreshKindle(alive);
            RefreshMark(alive);
        }

        // The hero's ring: Molten Guard's shield while it holds, else the halo's bank glowing toward its flare (the Bastion);
        // Overclock's flare while it holds (the Voltwright); nothing for the Beaconkeeper.
        private void RefreshHeroRing(bool alive)
        {
            float radius = HeroRingRadius;
            Sprite sprite = _haloRing[0];
            float alpha = 1f;
            bool shown = false;
            if (alive && _bastion != null)
            {
                AbilityRuntime guard = _ability != null ? _ability.Ability : null;
                if (guard != null && guard.Kind == AbilityKind.Guard && guard.IsActive)
                {
                    shown = true;
                    radius = GuardRingRadius;
                    sprite = _guardRing[0];
                    alpha = .75f + .2f * Mathf.Sin(Time.time * 18f);
                }
                else if (_bastion.Retort.Bank > 0f)
                {
                    shown = true;
                    float fill = Mathf.Clamp01(_bastion.Retort.Bank / _bastion.Retort.Threshold);
                    alpha = .2f + .7f * fill;
                }
            }
            else if (alive && _voltwright != null && _voltwright.IsOverclocked)
            {
                shown = true;
                sprite = _overclockRing[0];
                radius = HeroRingRadius + .12f * Mathf.Sin(Time.time * 24f);
                alpha = .85f;
            }
            if (_heroRing.enabled != shown)
                _heroRing.enabled = shown;
            if (!shown)
                return;
            if (_heroRing.sprite != sprite)
                _heroRing.sprite = sprite;
            // A unit-radius ring: its scale is its radius.
            Transform ring = _heroRing.transform;
            if (ring.localScale.x != radius)
                ring.localScale = new Vector3(radius, radius, 1f);
            var colour = new Color(1f, 1f, 1f, alpha);
            if (_heroRing.color != colour)
                _heroRing.color = colour;
        }

        // The Coil Anchor's ring where it was laid, its reach, while it lives.
        private void RefreshAnchor(bool alive)
        {
            SigilZone coil = alive && _ability != null ? _ability.Anchor : null;
            if (coil == null || !coil.IsLive)
            {
                _anchorRing.Hide();
                return;
            }
            _anchorRing.Place(new Vector3(coil.X, ArenaFloor.WorldY(coil.Y), 0f), coil.Radius,
                .55f + .3f * Mathf.Abs(Mathf.Sin(Time.time * 20f)));
        }

        // The kindled target's stacks over its body, one flame a stack, each a drawing apart.
        private void RefreshKindle(bool alive)
        {
            int stacks = alive && _beacon != null ? _beacon.KindleStacks : 0;
            Health target = _beacon != null ? _beacon.KindleTarget as Health : null;
            if (target == null || !target.gameObject.activeInHierarchy)
                stacks = 0;
            float top = stacks > 0 ? TopOf(target) : 0f;
            int frame = (int)(Time.time * KindleFramesASecond);
            for (int i = 0; i < _pips.Length; i++)
            {
                bool shown = i < stacks;
                if (_pips[i].enabled != shown)
                    _pips[i].enabled = shown;
                if (!shown)
                    continue;
                _pips[i].sprite = _flames[(frame + i) % _flames.Length];
                Vector3 at = target.transform.position;
                float x = at.x + (i - (stacks - 1) * .5f) * PipGap;
                _pips[i].transform.position = new Vector3(x, at.y + top + PipLift, at.z);
                SortOver(_pips[i], target, 6);
            }
        }

        // The flare's mark under the marked enemy while it holds.
        private void RefreshMark(bool alive)
        {
            Health marked = alive && _beacon != null ? _beacon.Marked : null;
            bool shown = marked != null && marked.gameObject.activeInHierarchy;
            if (_markRing.enabled != shown)
                _markRing.enabled = shown;
            if (!shown)
                return;
            _markRing.transform.position = marked.transform.position;
            float scale = MarkRingRadius + .06f * Mathf.Sin(Time.time * 6f);
            _markRing.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void PlacePulse(Pulse pulse)
        {
            float t = 1f - Mathf.Clamp01(pulse.Left / pulse.Seconds);
            pulse.Ring.Place(pulse.Fixed ? pulse.At : pulse.Follow.transform.position, Mathf.Lerp(pulse.From, pulse.To, t),
                1f - t * .8f);
        }

        // The line from the conductor's floor point (lifted to a body's middle) to the struck enemy's middle.
        private void PlaceArc(Arc arc)
        {
            var from = new Vector3(arc.FromX, ArenaFloor.WorldY(arc.FromY) + ArcLift, 0f);
            Vector3 to = arc.To.transform.position + new Vector3(0f, ArcLift, 0f);
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                arc.Renderer.enabled = false;
                return;
            }
            arc.Transform.position = new Vector3(from.x, from.y, to.z);
            arc.Transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
            Sprite bolt = length < ShortBolt ? _boltShort[0] : _boltLong[0];
            if (arc.Renderer.sprite != bolt)
                arc.Renderer.sprite = bolt;
            // It strikes over to its mirror image halfway, as lightning flickers.
            arc.Renderer.flipY = arc.Left < ArcSeconds * .5f;
            arc.Transform.localScale = new Vector3(length / bolt.bounds.size.x, 1f, 1f);
            arc.Renderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(arc.Left / ArcSeconds) * .5f + .5f);
            SortOver(arc.Renderer, arc.To, 5);
            if (!arc.Renderer.enabled)
                arc.Renderer.enabled = true;
        }

        // A body's top over its feet: its look's body renderer, else its first sprite; half a unit without either.
        private static float TopOf(Health enemy)
        {
            SpriteRenderer body = BodyOf(enemy);
            return body != null ? body.bounds.max.y - enemy.transform.position.y : .5f;
        }

        private static SpriteRenderer BodyOf(Health enemy) =>
            enemy.TryGetComponent(out EnemyLookView look) && look.Body != null ? look.Body : null;

        // Just above the body it rides on, as the bleed's marks are (BleedMarksView).
        private static void SortOver(SpriteRenderer renderer, Health enemy, int above)
        {
            SpriteRenderer body = BodyOf(enemy);
            if (body == null)
                return;
            if (renderer.sortingLayerID != body.sortingLayerID)
                renderer.sortingLayerID = body.sortingLayerID;
            int order = body.sortingOrder + above;
            if (renderer.sortingOrder != order)
                renderer.sortingOrder = order;
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                if (_bastion != null)
                    _bastion.Flared -= OnFlared;
                if (_voltwright != null)
                    _voltwright.Arced -= OnArced;
                if (_ability != null)
                {
                    _ability.Flared -= OnSignalFlare;
                    _ability.SkillUsed -= OnSkillUsed;
                    _ability.Thrown -= OnThrown;
                    _ability.Barraged -= OnBarraged;
                }
                _subscribed = false;
            }
            if (_heroRing != null)
                Destroy(_heroRing.gameObject);
            foreach (Sprite[] sprites in new[] { _moltenRing, _emberRing, _cyanRing, _ochreRing, _haloRing, _guardRing, _overclockRing,
                _beaconRing, _flames, _boltLong, _boltShort, _haloWake, _volley })
                if (sprites != null)
                    foreach (Sprite sprite in sprites)
                        if (sprite != null)
                            Destroy(sprite);
        }
    }
}
