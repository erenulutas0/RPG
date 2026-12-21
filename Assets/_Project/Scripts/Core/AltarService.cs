using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Progression;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // The foundry's altars in the scene (AltarRule): reads where the hero stands each frame, and when it has stayed on
    // an unused altar long enough, raises the run's difficulty and grants a bonus upgrade, whose offer opens as a level-up's
    // does. Each floor's altars answer again. Nothing happens off the foundry, while a choice is open, or once the run ended.
    //
    // The floor's own services run after every strike of the frame, where the simulation steps them (DescentSimulation.
    // Foundry's frame: the weapons, the skills, the burns, then these): the altars (10), the pit (11), the great bell (12),
    // the ash (13), then the chest (14) and the autopilot (15). While they shared the weapons' order Unity ran them before
    // or after the AttackControllers as it pleased, so a kill two of them could claim went to either (docs/80 d2).
    [DefaultExecutionOrder(10)]
    public sealed class AltarService : MonoBehaviour
    {
        private CombatSetup _setup;
        private Transform _hero;
        private ArenaView _arena;
        private AltarField _field;
        private IFloorSites _sites;
        private int _floor;

        public AltarField Field => _field;
        public bool IsActive => _field != null;
        // The sites the field stands on (docs/66 M0, IFloorSites): the arena's as the run began or as its map last changed.
        public IFloorSites Sites => _sites;
        // Raised once per altar taken, after the cost is applied and before the grant.
        public event Action<int> Taken;
        // docs/66 M1: the floor in play changed map (a new floor's floor 1 left for the court) and the field was built again on
        // the new sites, fresh; AltarView draws its sigils again.
        public event Action FieldRebuilt;

        internal void Initialize(CombatSetup setup, Transform hero)
        {
            _setup = setup;
            _hero = hero;
            var arena = _arena = FindFirstObjectByType<ArenaView>();
            if (arena == null || !arena.IsFoundryRegion)
                return;
            // The floor's altars on its sites (docs/66 M0, IFloorSites: the court's FoundryMap.AltarSite), as the arena
            // carries them when the run begins: the court's, or a new floor's map's own (docs/66 M1). A floor on another map
            // builds its own as it comes into play (Update), as the simulation's descent does (AltarsOn).
            Build(arena.Geometry.Sites);
            _floor = setup.Encounters.FloorNumber;
        }

        // The field on the floor's sites, every altar unused.
        private void Build(IFloorSites sites)
        {
            _sites = sites;
            var x = new float[sites.AltarCount];
            var y = new float[sites.AltarCount];
            for (int i = 0; i < x.Length; i++)
                sites.AltarSite(i, out x[i], out y[i]);
            _field = new AltarField(x, y);
        }

        private float HeroX => _hero.position.x;
        private float HeroY => ArenaFloor.FloorY(_hero.position.y);

        private void Update()
        {
            // docs/65 B4a: the court's altars hold while a run plays docs/65's open phase on the open map (its map carries
            // the court's sites); docs/66 M1's new floor plays its own.
            if (_field == null || _setup.Run.HasEnded || (_arena != null && _arena.HoldsCourtSites))
                return;
            // docs/66 M1: the floor in play's sites are no longer the field's (a new floor's map left for the court): the
            // floor's altars are built again on them, fresh, as a floor on another map begins (the simulation's AltarsOn).
            IFloorSites sites = _arena != null ? _arena.Geometry.Sites : null;
            if (sites != null && !ReferenceEquals(sites, _sites))
            {
                Build(sites);
                _floor = _setup.Encounters.FloorNumber;
                FieldRebuilt?.Invoke();
            }
            else if (_setup.Encounters.FloorNumber != _floor)
            {
                _floor = _setup.Encounters.FloorNumber;
                _field.Reset();
            }
            float x = HeroX, y = HeroY;
            if (Time.deltaTime <= 0f || _setup.Choices.IsOpen)
                return;
            int taken = _field.Step(x, y, Time.deltaTime);
            if (taken < 0)
                return;
            _setup.HeroStats.AddModifier(UpgradeStat.Difficulty, new StatModifier(ModifierOperation.Flat, AltarRule.DifficultyCost));
            // Reported before the grant, whose offer follows it in the run's log.
            Taken?.Invoke(taken);
            _setup.Run.GrantBonusUpgrade();
        }
    }
}
