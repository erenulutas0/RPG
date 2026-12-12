using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, docs/71 N2: Choirmaster Nine's count over him while he is fought (WardenSlamService.Count) - his
    // "nine lights", nine dots in a row over his health bar, one lit a beat (NineCount.BeatsLit), the ninth swelling ember
    // through his breath - so the count reads where he stands as well as on the bell's dais (BellView), the phone's view
    // being 9 x 28 floor units and the dais often off it (docs/71 2.3). Flat dots: his painted set (N3) carries the nine
    // lights on his chest too, but a drawing cannot count. Built once, as he is first fought; a frame sets a position, colours and a scale (nothing allocated).
    [DefaultExecutionOrder(100)]
    public sealed class NineView : MonoBehaviour
    {
        internal const int Lights = ChoirmasterRule.CountBeats;
        // A dot's radius, the row's spacing and its height over his feet: over the greybox's 60-texel body and its bar, or
        // over the bar of his painted set (Clearance past the set's VisualTop).
        internal const float LightRadius = .07f;
        internal const float Spacing = .19f;
        internal const float Height = 2.3f;
        internal const float Clearance = .42f;
        // Over every actor's group (GroundedSorting.ActorOrder) in their layer.
        internal const int Order = 40;
        private static readonly Color Dim = new Color(.35f, .28f, .2f, .85f);
        private static readonly Color Lit = new Color(1f, .78f, .38f, 1f);
        private static readonly Color Ninth = new Color(1f, .4f, .16f, 1f);

        private WardenSlamService _service;
        private Transform _holder;
        private float _height = Height;
        private Mesh _dot;
        private readonly MeshRenderer[] _lights = new MeshRenderer[Lights];
        private readonly Material[] _materials = new Material[Lights];

        // For tests and captures: whether the row shows, and the beats lit on it.
        public bool IsShown => _holder != null && _holder.gameObject.activeSelf;
        public int ShownLit { get; private set; }

        internal void Initialize(WardenSlamService service) => _service = service;

        private void LateUpdate() => Refresh();

        // The frame's look (internal for the allocation test).
        internal void Refresh()
        {
            Health boss = _service != null && _service.KeepsCount ? _service.Boss : null;
            NineCount count = _service != null ? _service.Count : null;
            // Hidden behind the result screen too (docs/71 15.8), as the service withdraws his mark at the run's end.
            if (boss == null || count == null || !enabled || _service.RunEnded)
            {
                ShownLit = 0;
                if (_holder != null && _holder.gameObject.activeSelf)
                    _holder.gameObject.SetActive(false);
                return;
            }
            if (_holder == null)
                Build(boss);
            if (!_holder.gameObject.activeSelf)
                _holder.gameObject.SetActive(true);
            Vector3 p = boss.transform.position;
            _holder.position = new Vector3(p.x, p.y + _height, 0f);
            int lit = count.BeatsLit;
            ShownLit = lit;
            float breath = count.IsBreathing ? count.BreathProgress : 0f;
            for (int k = 0; k < Lights; k++)
            {
                bool ninth = k == Lights - 1;
                Color colour = k < lit ? Lit : Dim;
                float scale = 1f;
                if (ninth && breath > 0f)
                {
                    colour = Color.Lerp(Lit, Ninth, breath);
                    scale = 1f + breath;
                }
                _materials[k].color = colour;
                // The floor's disc is drawn half as tall (the open map's projection): doubled in y, a round dot.
                _lights[k].transform.localScale = new Vector3(scale, scale * 2f, 1f);
            }
        }

        private void Build(Health boss)
        {
            var arena = FindFirstObjectByType<ArenaView>();
            Material sprites = SharedSpriteMaterial.For(arena);
            _holder = new GameObject("Nine Count (docs/71 N2)").transform;
            _holder.SetParent(transform, false);
            int layer = 0;
            var look = boss.GetComponent<EnemyLookView>();
            if (look != null && look.Body != null)
                layer = look.Body.sortingLayerID;
            if (look != null && look.PaintedArt != null)
                _height = look.PaintedArt.VisualTop + Clearance;
            _dot = FloorRuleShapes.Disc("Nine Light", LightRadius, 12, 255, 255);
            for (int k = 0; k < Lights; k++)
            {
                _lights[k] = FloorRuleShapes.Renderer(_holder, "Nine Light " + (k + 1), _dot, sprites, Order, out _materials[k]);
                _lights[k].sortingLayerID = layer;
                _lights[k].transform.localPosition = new Vector3((k - (Lights - 1) * .5f) * Spacing, 0f, 0f);
            }
        }

        private void OnDestroy()
        {
            if (_dot != null)
                Destroy(_dot);
            foreach (Material material in _materials)
                if (material != null)
                    Destroy(material);
        }
    }
}
