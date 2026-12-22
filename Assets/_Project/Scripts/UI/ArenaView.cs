using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // The foundry arena chosen in `19`: an optional imported cavern behind the procedural floating forge platform,
    // built at startup as children of this object. It also makes the camera draw sprites higher on
    // the screen first, so a nearer combatant overlaps a farther one. Final art replaces the child views, not the game.
    public sealed class ArenaView : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        // Draws vertex colours and sprites; the built-in Sprites-Default material does.
        [SerializeField] private Material _material;
        // Optional imported environment plate; the procedural void remains a fallback for isolated art tests.
        [SerializeField] private Sprite _cavernBackdrop;
        [SerializeField] private PlatformMaterialSet _platformMaterials;
        [SerializeField] private Sprite _furnaceSprite;
        // The platform top on the arena floor, in floor units with the hero at the origin: its near corner behind the hero,
        // its far corner beyond the deepest pack slot, and its half-width at the side corners.
        [SerializeField] private float _nearCorner = -3f;
        [SerializeField] private float _farCorner = 14f;
        [SerializeField, Min(0.5f)] private float _halfWidth = 3.3f;
        // The backdrop draws at this order and the platform just above it; every combatant sprite sits higher.
        [SerializeField] private int _sortingOrder = -20;

        private bool _regionResolved;
        private bool _wideRegion;
        private bool _foundryRegion;
        public bool IsFoundryRegion { get { _ = IsWideRegionPreview; return _foundryRegion; } }
        public FoundryRegionView Region { get; private set; }
        public bool IsWideRegionPreview
        {
            get
            {
                // Resolve once, including when combat asks before this view's Awake. No file IO per frame.
                if (!_regionResolved) { _wideRegion = DevelopmentStart.WideRegionPreview(); _foundryRegion=DevelopmentStart.FoundryRegion(); _regionResolved = true; }
                return _wideRegion;
            }
        }
        // The floor in play: docs/65 B4a's open map while a run plays on it (ShowOpenMap), else the arena as built - the
        // foundry court, the wide preview or the hall's rhombus.
        public ArenaGeometry Geometry => OpenMap != null ? _openGeometry : BuiltGeometry;
        private ArenaGeometry BuiltGeometry => IsFoundryRegion ? ArenaGeometry.Foundry : IsWideRegionPreview ? new ArenaGeometry(-27, 27, 18) :
            new ArenaGeometry(_nearCorner, _farCorner, _halfWidth);

        // docs/65 step B4a: the open map a run plays (development/open-map.txt, EncounterController.DecideOpenMap), shown in
        // place of the court - its greybox built under this view (OpenMapView), the court's own geometry hidden, the floor
        // in play for every walk, pursuit and spawn (Geometry) and for every lift (FoundrySurface). Null on the court. The
        // court stays built for the boss room the stair will lead to (B4b), so IsFoundryRegion stays true.
        public OpenMap OpenMap { get; private set; }
        public OpenMapView OpenMapView { get; private set; }
        public bool IsOpenMapShown => OpenMap != null;
        // Whether the open map in play carries the court's sites - docs/65's open phase, a phase on the court's floor 1 whose
        // altars and pit hold until its stair - rather than its own (docs/66 M1's new floor, whose altars stand on the map).
        public bool HoldsCourtSites => OpenMap != null && ReferenceEquals(_openGeometry.Sites, FoundryMap.Court);
        private ArenaGeometry _openGeometry;

        // Shows a run's open map, once a scene: before this view's Awake too (CombatSetup.Awake may initialise the encounter
        // first), when the court is hidden as soon as it is built. sites are the floor's rooms on it (docs/66 M0,
        // IFloorSites: an OpenMapSites from the map's layout), carried by Geometry with the map; null keeps the court's -
        // docs/65's open phase, a phase on the court's floor 1 whose rooms the court plays after the stair.
        // hall: the enclosed floor's key (NewFloorStart), whose painted stone it wears; null, or a floor without any, the greybox.
        public void ShowOpenMap(OpenMap map, IFloorSites sites = null, string hall = null)
        {
            if (map == null)
                throw new System.ArgumentNullException(nameof(map));
            if (OpenMap != null)
                throw new System.InvalidOperationException("The arena already shows an open map.");
            OpenMap = map;
            _openGeometry = OpenMapView.Framing(map, sites ?? FoundryMap.Court);
            FoundrySurface.ShowOpenMap(map, this);
            OpenMapView = Child<OpenMapView>("Open Map");
            OpenMapView.Build(map, _material, _platformMaterials != null ? _platformMaterials.HallFor(hall) : default, hall, _camera);
            SetCourtShown(false);
        }

        // docs/65 step B4b: the stair held hands the floor to the court, the boss room (EncounterController.SwapToBoss). The
        // open map's greybox goes dark (built, never shown again), the court's own geometry shows, and the court is the floor
        // in play for every walk, pursuit, spawn and lift (Geometry, FoundrySurface); the court's pit and altars, which hold
        // while an open map is shown (IsOpenMapShown), run again. Nothing when no open map is shown.
        public void HideOpenMap()
        {
            if (OpenMap == null)
                return;
            OpenMap = null;
            if (OpenMapView != null)
                OpenMapView.gameObject.SetActive(false);
            FoundrySurface.HideOpenMap(this);
            SetCourtShown(true);
            DecorateCourt();
        }

        // The court's own geometry - the region's meshes and dressing, the pit's sparks and haze - on show or hidden. The
        // region itself stays awake: its depth pass places the actors on whatever floor is in play (FoundryVisibilityView).
        private void SetCourtShown(bool shown)
        {
            if (Region != null)
            {
                Transform region = Region.transform;
                for (int i = 0; i < region.childCount; i++)
                {
                    GameObject child = region.GetChild(i).gameObject;
                    // The first-use warm-up draws once, unseen, whatever floor is in play.
                    if (child.name == FoundryVisibilityView.WarmUpName)
                        continue;
                    if (child.activeSelf != shown)
                        child.SetActive(shown);
                }
            }
            if (_atmosphere != null && _atmosphere.gameObject.activeSelf != shown)
                _atmosphere.gameObject.SetActive(shown);
            if (CourtDecor != null && CourtDecor.gameObject.activeSelf != shown)
                CourtDecor.gameObject.SetActive(shown);
        }

        // The court's decor for the floor in play (FloorDecorSet, Resources/Decor/<theme>): what lies on its ground and past
        // its rim. Its page is loaded with the scene for the run's first floor and ahead of the change for the next one
        // (PrepareFloorTheme); a floor without a set, or a court an open map hides, has none.
        public FloorDecorView CourtDecor { get; private set; }
        private ResourceRequest _decorAhead;
        private FloorTheme _decorAheadOf;

        private void DecorateCourt()
        {
            if (Region == null || OpenMap != null)
                return;
            string key = FloorDecorView.KeyOf(Theme);
            // Loaded ahead: asking a request in flight for its asset finishes it at once.
            var set = _decorAhead != null && _decorAheadOf == Theme ? _decorAhead.asset as FloorDecorSet : null;
            _decorAhead = null;
            if (set == null || !set.IsValid)
                set = FloorDecorView.Load(key);
            if (set == null && CourtDecor == null)
                return;
            if (CourtDecor == null)
                CourtDecor = Child<FloorDecorView>("Court decor");
            CourtDecor.Show(set, true, _material, _camera);
        }

        // Whether the court's own geometry is on show (for tests).
        internal bool IsCourtShown
        {
            get
            {
                if (_atmosphere != null && !_atmosphere.gameObject.activeSelf)
                    return false;
                if (Region == null)
                    return false;
                Transform region = Region.transform;
                for (int i = 0; i < region.childCount; i++)
                {
                    GameObject child = region.GetChild(i).gameObject;
                    if (child.name != FoundryVisibilityView.WarmUpName && child.activeSelf)
                        return true;
                }
                return false;
            }
        }
        public Material Material => _material;
        public PlatformMaterialSet PlatformMaterials => _platformMaterials;
        // The foundry's own cavern plate, the backdrop floor 1 wears (the map choice's preview of the Foundry).
        public Sprite CavernBackdrop => _cavernBackdrop;
        public int GroundEffectSortingOrder => _sortingOrder + 7;
        public VoidBackdropView Backdrop { get; private set; }
        public ForgePlatformView Platform { get; private set; }
        public FoundrySceneryView Scenery { get; private set; }
        // The lowest renderer of the arena; every sprite in the scene draws above it.
        public MeshRenderer ArenaRenderer => Backdrop != null ? Backdrop.SkyRenderer : null;

        // True when the floor point lies on the platform's top.
        public bool IsOnPlatform(float floorX, float floorY) => Geometry.IsOnPlatform(floorX, floorY);

        private void Awake()
        {
            _awoken = true;
            // An open map a restart's old scene left in play goes now; this scene's own, if it shows one, stays.
            FoundrySurface.ForgetOtherOwners(this);
            Build();
            // An open map shown before this Awake (CombatSetup.Awake initialised the encounter first): the court just built
            // is hidden at once.
            if (OpenMap != null)
                SetCourtShown(false);
            // A dress asked for before this Awake (a run that starts on an ice floor: CombatSetup.Awake's EnterFloor can
            // run first), put on now that there is something to dress.
            if (_themeAsked)
            {
                _themeAsked = false;
                ApplyFloorTheme(_askedTheme);
            }
            // A dress put on just now decorated the court already.
            if (CourtDecor == null)
                DecorateCourt();
        }

        private void Build()
        {
            if (_camera == null || _material == null || !(_farCorner > _nearCorner))
            {
                Debug.LogError("ArenaView needs a camera, a vertex-colour material and a far corner beyond the near corner.", this);
                enabled = false;
                return;
            }

            _camera.transparencySortMode = TransparencySortMode.CustomAxis;
            _camera.transparencySortAxis = Vector3.up;

            // The arena as built, never the open map a run may already show: the backdrop frames the court's cavern.
            ArenaGeometry geometry = BuiltGeometry;
            Backdrop = Child<VoidBackdropView>("Void Backdrop");
            using (PerformanceMarkers.BuildBackdrop.Auto())
                Backdrop.Build(geometry, _material, _sortingOrder, _cavernBackdrop, _camera);
            if(IsFoundryRegion)
            {
                Region=Child<FoundryRegionView>("Playable Foundry");
                Region.Build(this,_furnaceSprite);
                // A preparation asked for before this Awake (CombatSetup.Awake's EnterFloor can run first).
                HandOverPreparation();
                _atmosphere=Child<FoundryAtmosphereView>("Foundry atmosphere");
                _atmosphere.Build(_material);
                return;
            }
            Platform = Child<ForgePlatformView>("Forge Platform");
            using (PerformanceMarkers.BuildPlatform.Auto())
                Platform.Build(geometry, _material, _sortingOrder + 5, _platformMaterials);
            if (IsWideRegionPreview && _furnaceSprite != null && _platformMaterials != null && _platformMaterials.IsValid)
            {
                Scenery = Child<FoundrySceneryView>("Foundry Scenery");
                Scenery.Build(geometry, _furnaceSprite, _platformMaterials.Floor, _sortingOrder + 6);
            }
        }

        // The floor's dress (FloorTheme): the region re-tints its own meshes and the backdrop's plate is tinted; Foundry
        // restores exactly what Awake built, and asking for the theme already on show does nothing.
        public FloorTheme Theme { get; private set; }

        // A floor ahead whose dress is not this one (EncounterController, as a floor starts): the region works it out over
        // the coming frames - colours graded off the main thread, textures loaded asynchronously - so the change itself
        // only binds it. Nothing on show changes.
        // The request is kept until the region exists: CombatSetup.Awake enters floor 1 (and asks for floor 2's dress)
        // before this view's own Awake has built the region whenever Unity happens to wake CombatSetup first.
        public void PrepareFloorTheme(FloorTheme theme)
        {
            if (theme == Theme)
                return;
            _preparing = theme;
            _preparationAsked = true;
            _decorAheadOf = theme;
            _decorAhead = Resources.LoadAsync<FloorDecorSet>(FloorDecorSet.Folder + FloorDecorView.KeyOf(theme));
            HandOverPreparation();
        }
        public bool IsFloorThemeReady(FloorTheme theme) => Region == null || Region.IsThemePrepared(theme);
        // True from the request until the region has the dress ready; false once awake with no region to dress.
        public bool IsPreparingFloorTheme => Region != null ? Region.IsPreparingTheme || (_preparationAsked && !Region.IsThemePrepared(_preparing))
            : _preparationAsked && !_awoken;
        private void HandOverPreparation()
        {
            if (!_preparationAsked || Region == null)
                return;
            if (_preparing != Theme)
                Region.PrepareTheme(_preparing, _platformMaterials);
        }
        private bool _awoken;
        private bool _themeAsked;
        private FloorTheme _askedTheme;
        private bool _preparationAsked;
        private FloorTheme _preparing;
        public void ApplyFloorTheme(FloorTheme theme)
        {
            // Before Awake nothing is built yet: kept, and put on as Awake ends (Theme changes then).
            if (!_awoken)
            {
                _askedTheme = theme;
                _themeAsked = theme != Theme;
                return;
            }
            if (theme == Theme)
                return;
            using (PerformanceMarkers.ThemeApply.Auto())
                DressFloor(theme);
        }

        private void DressFloor(FloorTheme theme)
        {
            Theme = theme;
            // The dress asked to be prepared is now on: the request is fulfilled. Leaving it later releases it
            // (FoundryRegionView.Release), so it must not read as still preparing.
            if (_preparationAsked && _preparing == theme)
                _preparationAsked = false;
            if (Region != null)
                Region.ApplyTheme(theme, _platformMaterials);
            DecorateCourt();
            using var backdrop = PerformanceMarkers.ThemeBackdrop.Auto();
            if (_atmosphere != null)
                _atmosphere.SetTheme(theme);
            // The hero's contact patch widens on the ice and in the garden so the Vanguard keeps his footing against the
            // slate and the ash loam (docs/49 7.1, docs/51 7.1), and is its own width again on the foundry: the shadow's
            // width scale, which its Refresh fits inside the floor every frame. The scale this once set on the shadow's
            // transform lasted only until that frame's LateUpdate refitted it. Every enemy's patch keeps its own width.
            // The hero found once (a scene search is not free inside the change's frame), again only if it went.
            ContactShadowView shadow = _heroShadow;
            if (shadow == null)
            {
                var hero = FindFirstObjectByType<HeroLookView>();
                Transform patch = hero != null ? hero.transform.Find("Contact Shadow") : null;
                if (patch != null && patch.TryGetComponent(out ContactShadowView found))
                    shadow = _heroShadow = found;
            }
            if (shadow != null)
                shadow.WidthScale = FoundryRegionView.HeroShadowScale(theme);
            if (Backdrop != null && Backdrop.CavernRenderer != null)
            {
                SpriteRenderer plate = Backdrop.CavernRenderer;
                if (!_cavernColourKept) { _cavernColour = plate.color; _cavernSprite = plate.sprite; _cavernColourKept = true; }
                bool themed = theme != FloorTheme.Foundry;
                Sprite painted = themed && _platformMaterials != null ? _platformMaterials.BackdropFor(theme) : null;
                // The floor's own painting where it exists (the same size and framing as the cavern's), else the cavern
                // tinted for the floor.
                plate.sprite = painted != null ? painted : _cavernSprite;
                plate.color = themed && painted == null ? FoundryRegionView.Backdrop(theme, _cavernColour) : _cavernColour;
                Backdrop.FrameCavern();
            }
        }
        // The Descent landing on floor 2 (EncounterController.EnterFloor): a short frost creep over the camera, once a run.
        // Made on first use, so floor 1 never builds it; never a child of the region, so the region's budget is unchanged.
        public FrostTransitionView FrostTransition { get; private set; }
        public bool PlayFrostTransition()
        {
            if (_frostPlayed || _camera == null || _material == null)
                return false;
            using var transition = PerformanceMarkers.ThemeTransition.Auto();
            _frostPlayed = true;
            if (FrostTransition == null)
            {
                var frost = new GameObject(FrostTransitionView.ObjectName);
                frost.transform.SetParent(_camera.transform, false);
                FrostTransition = frost.AddComponent<FrostTransitionView>();
                FrostTransition.Build(_camera, _material);
            }
            FrostTransition.Play();
            return true;
        }
        // Only the first floor's descent onto the frozen second floor shows the frost.
        public static bool FrostsOnEntry(int floorNumber, FloorTheme theme) => floorNumber == 2 && theme == FloorTheme.Ice;
        // The Descent landing on floor 3 (EncounterController.EnterFloor): the frost melting into ash (docs/51 question 6),
        // once a run, made on first use and never a child of the region, as the frost is.
        public GloamTransitionView GloamTransition { get; private set; }
        public bool PlayGloamTransition()
        {
            if (_gloamPlayed || _camera == null || _material == null)
                return false;
            using var transition = PerformanceMarkers.ThemeTransition.Auto();
            _gloamPlayed = true;
            if (GloamTransition == null)
            {
                var melt = new GameObject(GloamTransitionView.ObjectName);
                melt.transform.SetParent(_camera.transform, false);
                GloamTransition = melt.AddComponent<GloamTransitionView>();
                GloamTransition.Build(_camera, _material);
            }
            GloamTransition.Play();
            return true;
        }
        // Only the second floor's descent onto the garden shows the melt.
        public static bool MeltsOnEntry(int floorNumber, FloorTheme theme) => floorNumber == 3 && theme == FloorTheme.Gloam;
        private bool _gloamPlayed;
        private bool _frostPlayed;
        private FoundryAtmosphereView _atmosphere;
        private ContactShadowView _heroShadow;
        private Color _cavernColour;
        private Sprite _cavernSprite;
        private bool _cavernColourKept;

        private void OnDestroy() => FoundrySurface.HideOpenMap(this);

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }
    }
}
