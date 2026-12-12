using Cryptforge.Combat;
using Cryptforge.Localisation;
using UnityEngine;

namespace Cryptforge.Content
{
    [CreateAssetMenu(menuName = "Cryptforge/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField, Min(1f)] private float _maximumHealth;
        // Enemies attack through the same WeaponDefinition → WeaponRuntime path as the hero.
        [SerializeField] private WeaponDefinition _weapon;
        // Presentation and components; the prefab must carry Health, Targeting and AttackController.
        [SerializeField] private Health _prefab;
        // Base gold before the floor modifier.
        [SerializeField, Min(0)] private int _goldReward;
        // Experience per kill; packs make small enemies cheap so level-ups keep a steady pace.
        [SerializeField, Min(0)] private int _experienceReward;
        // Floor units per second while walking in; the weapon's range is how close it gets before it stops to attack.
        [SerializeField, Min(0f)] private float _moveSpeed;
        // docs/72's Void Moth: it flies straight at the hero, over every ledge, stair and solid cell (PackMotion.SetFlying).
        [SerializeField] private bool _flies;

        public string Id => _id;
        // Localisation key <id>.name (ContentKeys); the field is the English.
        public string DisplayName => Loc.Text(_nameKey ??= ContentKeys.Key(_id, ContentKeys.Name), _displayName);
        [System.NonSerialized] private string _nameKey;
        public float MaximumHealth => _maximumHealth;
        public WeaponDefinition Weapon => _weapon;
        public Health Prefab => _prefab;
        public int GoldReward => _goldReward;
        public int ExperienceReward => _experienceReward;
        public float MoveSpeed => _moveSpeed;
        public bool Flies => _flies;
    }
}
