using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only: each unused altar as a glowing sigil on the floor - an ember ring, an inner ring and a flame
    // glyph - with a hold arc while the hero stays on it and the bargain spelled out when the hero is near.
    // A taken altar goes dark. AltarService owns the hold and the grant.
    [DefaultExecutionOrder(100)]
    public sealed class AltarView : MonoBehaviour
    {
        private const int Segments = 48;
        private const float LabelReach = 3f;
        private AltarService _service;
        private PrototypeTextDefinition _text;
        private ArenaView _arena;
        private Transform _hero;
        private Material _material;
        private GameObject[] _sigils;
        private LineRenderer _progress;
        private TextMesh _label;
        // What the label was last given. TextMesh.text is read from the native text, a new string on every read, so the
        // view never reads it back: a frame with an altar's bargain on show then allocates nothing.
        private string _shownInstruction;
        private bool _instructionShown;
        private readonly Vector3[] _arc = new Vector3[Segments + 1];
        public bool IsShown(int altar) => _sigils != null && _sigils[altar].activeSelf;
        public float ShownProgress { get; private set; }

        internal void Initialize(AltarService service, PrototypeTextDefinition text, Transform hero)
        {
            _service = service; _text = text; _hero = hero;
            if (!service.IsActive) return;
            _arena = FindFirstObjectByType<ArenaView>();
            _material = SharedSpriteMaterial.For(_arena);
            BuildSigils();
            // docs/66 M1: a new floor's map left for the court builds the court's altars again (AltarService.FieldRebuilt).
            service.FieldRebuilt += OnFieldRebuilt;
            _progress = Line("Altar Hold", transform, new Color(1f, .82f, .5f), .055f); _progress.useWorldSpace = true;
            var labelObject = new GameObject("Altar Instruction"); labelObject.transform.SetParent(transform, false);
            _label = labelObject.AddComponent<TextMesh>(); _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.GetComponent<MeshRenderer>().sharedMaterial = _label.font.material;
            _label.GetComponent<MeshRenderer>().sortingOrder = 100;
            _label.anchor = TextAnchor.MiddleCenter; _label.alignment = TextAlignment.Center; _label.fontSize = 48; _label.characterSize = .04f;
            _label.color = new Color(1f, .86f, .62f, 1);
            Refresh();
        }

        // A sigil at each of the field's altars. The court's altars stand on the court's ramp whatever floor is in play
        // (FoundrySurface.CourtLift: hidden through docs/65's open phase, on the court after it); docs/66 M1's new floor's
        // stand on its map, lifted by its ground (FoundrySurface.Lift: the Observatory's north terrace).
        private void BuildSigils()
        {
            var ember = new Color(1f, .55f, .22f, 1); var violet = new Color(.72f, .5f, 1f, 1);
            AltarField field = _service.Field;
            bool onMap = _arena != null && _arena.IsOpenMapShown && !_arena.HoldsCourtSites;
            _sigils = new GameObject[field.Count];
            for (int i = 0; i < _sigils.Length; i++)
            {
                var sigil = new GameObject("Altar Sigil " + i); sigil.transform.SetParent(transform, false);
                Ring(sigil.transform, ember, .05f, AltarRule.Radius);
                Ring(sigil.transform, violet, .03f, AltarRule.Radius * .62f);
                var glyph = Line("Altar Flame", sigil.transform, ember, .04f);
                glyph.positionCount = 5;
                glyph.SetPositions(new[]{Project(new Vector2(-.16f,-.12f)),Project(new Vector2(-.06f,.12f)),Project(new Vector2(0,-.02f)),
                    Project(new Vector2(.06f,.16f)),Project(new Vector2(.16f,-.12f))});
                Vector3 p = new Vector3(field.XOf(i), ArenaFloor.WorldY(field.YOf(i)), 0);
                if (_arena != null && _arena.IsFoundryRegion)
                    p.y += onMap ? FoundrySurface.Lift(p, _arena.transform.position) : FoundrySurface.CourtLift(p, _arena.transform.position);
                sigil.transform.position = p;
                _sigils[i] = sigil;
            }
        }

        // The field built again on a new floor's sites: the old sigils go, the new ones stand.
        private void OnFieldRebuilt()
        {
            if (_sigils != null)
                for (int i = 0; i < _sigils.Length; i++)
                    if (_sigils[i] != null)
                        Destroy(_sigils[i]);
            BuildSigils();
            Refresh();
        }

        private void OnDestroy()
        {
            if (_service != null)
                _service.FieldRebuilt -= OnFieldRebuilt;
        }

        private void Ring(Transform parent, Color colour, float width, float radius)
        {
            var ring = Line("Altar Ring", parent, colour, width);
            ring.positionCount = Segments + 1;
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * Mathf.PI * 2 / Segments;
                ring.SetPosition(i, Project(new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius)));
            }
        }

        private LineRenderer Line(string name, Transform parent, Color colour, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(parent, false);
            line.sharedMaterial = _material; line.useWorldSpace = false; line.startColor = line.endColor = colour;
            line.startWidth = line.endWidth = width; line.sortingOrder = 0; line.numCapVertices = 2; return line;
        }

        private static Vector3 Project(Vector2 floor) => new Vector3(floor.x, ArenaFloor.WorldY(floor.y), 0);
        private void LateUpdate()
        {
            using (PerformanceMarkers.LateAltar.Auto())
                Refresh();
        }

        internal void Refresh()
        {
            if (_sigils == null) return;
            var field = _service.Field;
            float heroX = _hero.position.x, heroY = ArenaFloor.FloorY(_hero.position.y);
            int nearest = -1; float best = LabelReach * LabelReach;
            // docs/65 B4a: the court's altars are the court's, hidden while a run plays docs/65's open phase on the open map
            // (AltarService holds); docs/66 M1's new floor shows its own.
            bool court = _arena == null || !_arena.HoldsCourtSites;
            for (int i = 0; i < _sigils.Length; i++)
            {
                bool shown = enabled && court && !field.IsUsed(i);
                _sigils[i].SetActive(shown);
                if (!shown) continue;
                float dx = heroX - field.XOf(i), dy = heroY - field.YOf(i), d = dx * dx + dy * dy;
                if (d < best) { best = d; nearest = i; }
            }
            int standing = field.Standing;
            ShownProgress = standing >= 0 ? Mathf.Clamp01(field.Held / AltarRule.DwellSeconds) : 0;
            _progress.enabled = ShownProgress > 0;
            if (_progress.enabled)
            {
                Vector3 centre = _sigils[standing].transform.position;
                for (int i = 0; i <= Segments; i++)
                {
                    float a = Mathf.PI / 2 - i * (Mathf.PI * 2 / Segments) * ShownProgress;
                    _arc[i] = centre + Project(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * AltarRule.Radius * 1.12f);
                }
                _progress.positionCount = _arc.Length; _progress.SetPositions(_arc);
            }
            _label.gameObject.SetActive(nearest >= 0);
            if (nearest < 0) return;
            _label.transform.position = _sigils[nearest].transform.position + Vector3.down * .62f;
            string instruction = _text.AltarInstruction;
            if (!_instructionShown || _shownInstruction != instruction)
            {
                _label.text = instruction;
                _shownInstruction = instruction;
                _instructionShown = true;
            }
        }
    }
}
