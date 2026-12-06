using Cryptforge.Localisation;
using UnityEngine;

namespace Cryptforge.Content
{
    // How the foundry region dresses a floor: Foundry is floor 1's look, Ice floor 2's cold re-tint (docs/49), Gloam floor 3's
    // overgrown dusk re-tint (docs/51), both through FoundryRegionTheme.
    public enum FloorTheme { Foundry = 0, Ice = 1, Gloam = 2 }

    // One Descent floor: rooms in order ending at the floor boss, a scaling tier, an optional modifier, and the floor
    // reached by descending from its checkpoint (none on the final floor).
    [CreateAssetMenu(menuName = "Cryptforge/Floor Definition")]
    public sealed class FloorDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private RoomDefinition[] _rooms;
        [SerializeField, Min(0.1f)] private float _enemyHealthMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float _enemyDamageMultiplier = 1f;
        // A floor of the climb takes its tier from its height (ClimbScaling) instead of the two authored multipliers.
        [SerializeField] private bool _climbScaled;
        // On the foundry, how many surge waves each combat room sends after its authored ones (HallSurgeRule). The hall
        // arena and the Descent simulation play the authored waves only.
        [SerializeField, Min(0)] private int _foundryHallSurges;
        // On the foundry, the floor clock (HordeClock) the gate waits for: the room before the gate boss holds once
        // cleared until the clock reads this many seconds, the horde pressing on meanwhile (V0.1 decision, the owner
        // 2026-11-02: a 4-6 minute floor). Zero, the gate opens as the room clears.
        [SerializeField, Min(0f)] private float _foundryGateNotBeforeSeconds;
        // On the foundry, how many more elite rooms - copies of the floor's first - stand before its gate boss (V0.1, the
        // owner 2026-11-02). The hall arena and the Descent play the authored rooms only.
        [SerializeField, Min(0)] private int _foundryExtraElites;
        // On the foundry, the gate boss's health against its authored on this floor (WardenRule.GateHealthShareOn): zero
        // takes WardenRule.GateHealthShare. Floor 1 sets 10 and floor 2 11 since docs/63 section 18.6 (the weapon roster's
        // gate fights back in docs/41 step 4's 45-65 s), floor 3 its own 4.7 (docs/64). The hall arena never reads it.
        [SerializeField, Min(0f)] private float _foundryGateHealthShare;
        // On the foundry, the gate boss's blow against its rule's on this floor (WardenRule.GateBlowScaleOn): zero keeps
        // the rule's own - the Warden's slam, the Regent's lane, Myrr's roots. docs/63 section 17: a share raised for a
        // longer fight takes the blow down by the old share over the new - floor 1 0.85 (8.5 / 10) and floor 2 7 / 11 since
        // section 18.6, floor 3 none. The hall arena never reads it.
        [SerializeField, Min(0f)] private float _foundryGateBlowScale;
        // On the foundry, the gate boss's own weapon (the Warden's hammer, the Regent's rod, Myrr's hook) against its
        // authored damage on this floor, before the floor's hardening (WardenRule.GateWeaponScaleOn): zero keeps it.
        // docs/63 section 17.3: with the blow scale, the boss's harm a second scaled as a whole - floors 1 and 2 as their
        // blow since section 18.6, floor 3 none.
        [SerializeField, Min(0f)] private float _foundryGateWeaponScale;
        // On the foundry, the roles of the floor's continuous horde (HordeDirector), lightest first: the director weights
        // the early roles in the floor's opening and the later ones as it presses. None, no horde.
        [SerializeField] private EnemyDefinition[] _foundryHorde;
        [SerializeField] private FloorModifierDefinition _modifier;
        [SerializeField] private FloorDefinition _nextFloor;
        [SerializeField] private FloorTheme _theme;

        public string Id => _id;
        // Localisation key <id>.name (ContentKeys); the field is the English.
        public string DisplayName => Loc.Text(_nameKey ??= ContentKeys.Key(_id, ContentKeys.Name), _displayName);
        [System.NonSerialized] private string _nameKey;
        public int RoomCount => _rooms?.Length ?? 0;
        public float EnemyHealthMultiplier => _enemyHealthMultiplier;
        public float EnemyDamageMultiplier => _enemyDamageMultiplier;
        public bool ClimbScaled => _climbScaled;
        public int FoundryHallSurges => _foundryHallSurges;
        public float FoundryGateNotBeforeSeconds => _foundryGateNotBeforeSeconds;
        public int FoundryExtraElites => _foundryExtraElites;
        public float FoundryGateHealthShare => _foundryGateHealthShare;
        public float FoundryGateBlowScale => _foundryGateBlowScale;
        public float FoundryGateWeaponScale => _foundryGateWeaponScale;
        public int HordeRoleCount => _foundryHorde?.Length ?? 0;
        public EnemyDefinition HordeRoleAt(int index) => _foundryHorde[index];
        public FloorModifierDefinition Modifier => _modifier;
        public FloorDefinition NextFloor => _nextFloor;
        public FloorTheme Theme => _theme;

        public RoomDefinition RoomAt(int index) => _rooms[index];
    }
}
