using Cryptforge.Combat;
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
        // takes WardenRule.GateHealthShare. Floors 1-5 set 15, 13.5, 7.2, 4.4 and 3.7 since docs/82 section 9 (every
        // hero's gate fights in docs/41 step 4's 45-65 s). The hall arena never reads it.
        [SerializeField, Min(0f)] private float _foundryGateHealthShare;
        // On the foundry, the gate boss's blow against its rule's on this floor (WardenRule.GateBlowScaleOn): zero keeps
        // the rule's own - the Warden's slam, the Regent's lane, Myrr's roots. docs/63 section 17: a share raised for a
        // longer fight takes the blow down - floors 1-5 0.4, 0.36, 0.46, 0.56 and 0.64 since docs/82 section 9, softer than the
        // share's ratio alone. The hall arena never reads it.
        [SerializeField, Min(0f)] private float _foundryGateBlowScale;
        // On the foundry, the gate boss's own weapon (the Warden's hammer, the Regent's rod, Myrr's hook) against its
        // authored damage on this floor, before the floor's hardening (WardenRule.GateWeaponScaleOn): zero keeps it.
        // docs/63 section 17.3: with the blow scale, the boss's harm a second scaled as a whole - each floor's as its blow,
        // but the Choir's 1.4: 0.56 of the 2.5 Nine's rare baton was fitted at (docs/71 N1b).
        [SerializeField, Min(0f)] private float _foundryGateWeaponScale;
        // On the foundry, the roles of the floor's continuous horde (HordeDirector), lightest first: the director weights
        // the early roles in the floor's opening and the later ones as it presses. None, no horde.
        [SerializeField] private EnemyDefinition[] _foundryHorde;
        [SerializeField] private FloorModifierDefinition _modifier;
        [SerializeField] private FloorDefinition _nextFloor;
        [SerializeField] private FloorTheme _theme;
        // docs/71 M3, the new floors placed as floors 4 and 5 (development/floors-4-5.txt, DevelopmentStart.FloorsFourFive):
        // the floor a run goes down to from this one when the switch is on, in place of _nextFloor (the Gloam Gardens' is the
        // Choir of Gears); null, or the switch off, keeps _nextFloor. EncounterController.NextFloorOf is the one reader.
        [SerializeField] private FloorDefinition _placedNextFloor;
        // docs/71 M3: the new floor's map this floor plays on (NewFloorStart's key, "choir" or "observatory"), its rooms at
        // the map's sites and its rule its hazard's (the bell, the ash tide); empty for the court. Read only with the switch.
        [SerializeField] private string _newFloorMap;
        // docs/71 section 10 (B0b): a climb-scaled floor's tier grows by this factor a floor above _tierFromFloor instead of
        // ClimbScaling.Growth (ClimbScaling.HealthAbove / DamageAbove, the simulation's FoundryFloor.TierGrowth); zero keeps
        // ClimbScaling's own tier. Floors 4 and 5: x1.05 above floor 3.
        [SerializeField, Min(0f)] private float _tierGrowth;
        [SerializeField, Min(0)] private int _tierFromFloor;
        // docs/71 section 9.5: a floor that is not climb-scaled, played higher than the floor its two multipliers were
        // authored at, carries them up by ClimbScaling.Raised (x1.4 a floor) - the Final Swarm authored at floor 4 and played
        // at floor 6 with the new floors placed (x1.96), the simulation's FoundryLevers.NewFloorsFinaleRaised. Zero, or the
        // floor played at or below it, keeps them as authored.
        [SerializeField, Min(0)] private int _authoredAtFloor;
        // docs/72: the Choir's Husher, who now and then walks in in the next Grunt's place (HusherRule.IsDue); none elsewhere.
        [SerializeField] private EnemyDefinition _hordeHusher;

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
        // docs/72: the enemy that now and then walks in in the horde's Grunt's place (the Choir's Husher), null for none.
        public EnemyDefinition HordeHusher => _hordeHusher;
        public FloorModifierDefinition Modifier => _modifier;
        public FloorDefinition NextFloor => _nextFloor;
        public FloorTheme Theme => _theme;
        public FloorDefinition PlacedNextFloor => _placedNextFloor;
        // Null for the court (an empty field).
        public string NewFloorMap => string.IsNullOrEmpty(_newFloorMap) ? null : _newFloorMap;
        public float TierGrowth => _tierGrowth;
        public int TierFromFloor => _tierFromFloor;
        public int AuthoredAtFloor => _authoredAtFloor;

        // The floor's climb tiers at the height it is played (floorNumber): ClimbScaling's own, or the growth above a floor
        // (B0b), through the one never-inlined body each the simulation's FoundryFloor.ClimbHealth / ClimbDamage read.
        public float ClimbHealthAt(int floorNumber) => _tierGrowth > 0f
            ? ClimbScaling.HealthAbove(floorNumber, _tierFromFloor, _tierGrowth)
            : ClimbScaling.Health(floorNumber);

        public float ClimbDamageAt(int floorNumber) => _tierGrowth > 0f
            ? ClimbScaling.DamageAbove(floorNumber, _tierFromFloor, _tierGrowth)
            : ClimbScaling.Damage(floorNumber);

        // The authored (not climb-scaled) multipliers at the height the floor is played: raised by ClimbScaling.Raised for
        // the floors above _authoredAtFloor, as authored otherwise.
        public float AuthoredHealthAt(int floorNumber) => _authoredAtFloor > 0 && floorNumber > _authoredAtFloor
            ? ClimbScaling.Raised(_enemyHealthMultiplier, floorNumber - _authoredAtFloor)
            : _enemyHealthMultiplier;

        public float AuthoredDamageAt(int floorNumber) => _authoredAtFloor > 0 && floorNumber > _authoredAtFloor
            ? ClimbScaling.Raised(_enemyDamageMultiplier, floorNumber - _authoredAtFloor)
            : _enemyDamageMultiplier;

        public RoomDefinition RoomAt(int index) => _rooms[index];
    }
}
