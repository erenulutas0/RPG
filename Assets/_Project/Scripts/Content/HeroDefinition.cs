using Cryptforge.Art;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.Content
{
    // What a hero carries that no card gives: Ember Memory is the Cinder Arcanist's (docs/45) - every hit the hero lands
    // sets one Burn stack on the struck enemy (BurnRule), which a fall then passes to its neighbours. Quicksilver Stride is
    // the Riftblade's (docs/46, built 2026-12-06): every 2.5 floor units walked, at most once in 1.2 s, its Daggers' next
    // strike crits (MomentumRule), and every crit of its Daggers opens a Bleed on what it struck (BleedRule). The three
    // after it are docs/69's new heroes' (designed and measured in the simulation 2026-12-06; built in the scene 2026-12-07
    // behind development/bastion.txt, voltwright.txt and beaconkeeper.txt, Resources/DevelopmentHeroes): Retort the
    // Bastion's (what its armour keeps off is banked in the Cinder Saw's halo, which flares at a threshold, BastionRule),
    // Conductive the Voltwright's (every Magma Mortar shell arcs to the nearest enemies outside its blast, VoltwrightRule),
    // Beacon the Beaconkeeper's (the Forge Bow aims at the heaviest elite or gate boss in reach and kindles a target it keeps
    // shooting, BeaconkeeperRule). The scene plays each through its kit (HeroKits). Append, never renumber: the assets store
    // the number.
    public enum HeroPassive
    {
        None = 0,
        EmberMemory = 1,
        QuicksilverStride = 2,
        Retort = 3,
        Conductive = 4,
        Beacon = 5
    }

    [CreateAssetMenu(menuName = "Cryptforge/Hero Definition")]
    public sealed class HeroDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        // The character's own name under the class on the select screen (docs/44 section 11): "Ilya Kest".
        [SerializeField] private string _subtitle;
        // What the hero does, in one line, on the map choice's hero card (MapChoiceView): "Every hit burns...".
        [SerializeField] private string _role;
        [SerializeField, Min(1f)] private float _maximumHealth;
        // The hero's own weapon (docs/63, its signature weapon): every run starts with it - Ilya's crucible Staff since
        // 2026-10-29, the Vanguard's Sword since 2026-11-22, and the forge sells no other since 2026-11-23. In the run it may
        // still take any weapon a card offers; under the weapon roster another hero's own weapon is never one of them.
        [SerializeField] private WeaponDefinition _startingWeapon;
        // The active ability the hero fires by touch.
        [SerializeField] private AbilityDefinition _ability;
        // docs/57's skills 2 and 3 (the owner's answers 2026-11-18): the Vanguard's Iron Resolve and Shield Rush, Ilya's
        // Flame Sigil and Cinder Ward. Phase 4 opens them (the first clear of floors 2 and 3, then the Forge); until then a
        // run carries them only where a development file asks (DevelopmentStart.SkillSlots). Empty for a hero without.
        [SerializeField] private AbilityDefinition _secondAbility;
        [SerializeField] private AbilityDefinition _thirdAbility;
        [SerializeField] private HeroPassive _passive = HeroPassive.None;
        // Open from the first run (the Vanguard), or unlocked by clearing _unlockFloor carrying _unlockWeapon: The Foundry
        // (floor 1) for Ilya and the Staff, the Quicksilver Vaults (floor 2) for the Riftblade and the Daggers (docs/46).
        // Under the weapon roster - every foundry run since docs/63 section 15 - no card hands another hero's own weapon
        // over, so when _unlockWeapon is the hero's own (Ilya's Staff, the Riftblade's Daggers) any clear of that floor
        // unlocks it (HeroUnlock.UnlocksOnFoundryClear); with the open catalogue (development/weapon-roster.txt "off") and
        // in the legacy hall the run must carry it, as before.
        [SerializeField] private bool _unlockedFromStart = true;
        [SerializeField] private WeaponDefinition _unlockWeapon;
        [SerializeField, Min(1)] private int _unlockFloor = 1;
        // docs/69's new heroes: the feat a run must do beside clearing _unlockFloor (HeroUnlock.FeatDone; no weapon asked) -
        // the Bastion a Warden slam taken on The Foundry's clear, the Voltwright five strikes that each fell three on the
        // Vaults', the Beaconkeeper three elites felled within 10 s each on the Gardens'. None for every other hero.
        [SerializeField] private HeroUnlockFeat _unlockFeat = HeroUnlockFeat.None;
        // docs/69's new heroes' bodies (built 2026-12-07): the walk against every hero's (1; the Bastion's 0.85 through
        // BastionRule.Walk, CombatSetup), a plate of armour on HeroStats' pool from the run's start (0; the Bastion's), and
        // the contact shadow's width under the hero in world units (0: the family's, HeroLookView; the Bastion's bell is
        // twice the Vanguard's width, docs/68).
        [SerializeField, Min(0.1f)] private float _walkFactor = 1f;
        [SerializeField, Min(0f)] private float _baseArmor;
        [SerializeField, Min(0f)] private float _footprint;
        // The select screen's line for a locked hero, and the hero's three lines (docs/44 section 2).
        [SerializeField] private string _unlockHint;
        [SerializeField] private string _selectLine;
        [SerializeField] private string _deathLine;
        [SerializeField] private string _victoryLine;
        // The hero's own pre-rendered look, rendered from one Blender model in eight facings: Ilya's (docs/45), the
        // Vanguard's (docs/08) and the Riftblade's (docs/46, "Nix's art"). Empty, the hero wears the painted Vanguard
        // (HeroLookView).
        [SerializeField] private RenderedCharacterArtSet _renderedArt;
        // The hero as the forge's chooser pictures it (HeroChoiceView): one of its own standing frames. Empty, the
        // chooser shows the name alone.
        [SerializeField] private Sprite _portrait;

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Subtitle => _subtitle ?? string.Empty;
        public string Role => _role ?? string.Empty;
        public float MaximumHealth => _maximumHealth;
        public WeaponDefinition StartingWeapon => _startingWeapon;
        public AbilityDefinition Ability => _ability;
        // The hero's skill in slot 1 (Ability), 2 or 3; null for an empty slot or any other number.
        public AbilityDefinition SkillAt(int slot) =>
            slot == 1 ? _ability : slot == 2 ? _secondAbility : slot == 3 ? _thirdAbility : null;
        public HeroPassive Passive => _passive;
        public bool UnlockedFromStart => _unlockedFromStart;
        public WeaponDefinition UnlockWeapon => _unlockWeapon;
        // The floor whose clear unlocks the hero, carrying UnlockWeapon: 1 (The Foundry) unless the asset says otherwise.
        public int UnlockFloor => _unlockFloor < 1 ? 1 : _unlockFloor;
        public HeroUnlockFeat UnlockFeat => _unlockFeat;
        public float WalkFactor => _walkFactor > 0f ? _walkFactor : 1f;
        public float BaseArmor => _baseArmor > 0f ? _baseArmor : 0f;
        public float Footprint => _footprint > 0f ? _footprint : 0f;
        public string UnlockHint => _unlockHint ?? string.Empty;
        public string SelectLine => _selectLine ?? string.Empty;
        public string DeathLine => _deathLine ?? string.Empty;
        public string VictoryLine => _victoryLine ?? string.Empty;
        public RenderedCharacterArtSet RenderedArt => _renderedArt;
        public Sprite Portrait => _portrait;
    }
}
