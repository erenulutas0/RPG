using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Economy
{
    // Rewards on the ground (docs/27, S6d): in the Descent a kill's experience and gold fall where the enemy fell, and the
    // hero picks them up by walking over them.
    public static class DropRule
    {
        // How close the hero's feet must come to a drop, in floor units, to pick it up. Chosen by the owner from the three
        // docs/37 measured: at one unit a drop lies just outside where an enemy stops to strike, so nothing falls into the
        // hero's lap - a hero who stands never picks anything up and loses the Descent, and one who walks to its kills
        // finishes it more surely than the game before drops did. At two, a standing hero picked up four in five anyway and
        // walking changed nothing, which is what the criterion written for this constant would have shipped.
        public const float PickupRadius = 1f;

        // One body for the distance, never inlined, so the scene's assembly and the simulation's pick up on the same frame.
        public static bool IsWithinReach(float heroX, float heroY, float dropX, float dropY) =>
            ArenaFloor.FloorDistanceSquared(heroX, heroY, dropX, dropY) <= PickupRadius * PickupRadius;

        // As above at another radius: a hero whose gear widens its reach (docs/54 section 20, GroundDrops.PickupRadius).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool IsWithinReach(float heroX, float heroY, float dropX, float dropY, float radius) =>
            ArenaFloor.FloorDistanceSquared(heroX, heroY, dropX, dropY) <= radius * radius;

        // docs/67's magnet (2026-12-07; ProgressionLever.MagnetRadius, GroundDrops.SetMagnet): while the floor's gate boss
        // stands - from its walk out of the gate to the floor's sweep - the drops that fall (the boss room's kills) are picked
        // up from this far, so they drift to the hero through the fight rather than lie until the gate. The drops already
        // lying as the boss walks out, the halls and the gate's wait keep the hero's own reach: a hero who leaves its drops is
        // not handed them at the gate. Swept at 2, 3 and 4 (docs/67 section 14): 3 closes the careful pilot's droughts at the
        // gate (floors over 60 s 11.6 % -> 0.3 % on seeds 1-60), 2 leaves some, 4 adds nothing.
        public const float MagnetRadius = 3f;

        // A reach under the magnet: the wider of the hero's own (PickupRadius, or the gear's) and the magnet's, 0 for none.
        // One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float MagnetReach(float pickupRadius, float magnetRadius) =>
            magnetRadius > pickupRadius ? magnetRadius : pickupRadius;

        // docs/67's sweep share (GroundDrops.CollectAll with a share): the experience swept, rounded once to the nearest.
        // One body, never inlined; the product cast to float before it becomes an integer (the Editor's Mono reckons wider).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int SweptExperience(int experience, float share)
        {
            if (experience < 0)
                throw new ArgumentOutOfRangeException(nameof(experience));
            return (int)((float)(experience * share) + .5f);
        }
    }

    // The drops lying on a floor, in the order they fell. Collecting pays the run exactly what the kill would have paid;
    // pure, so the scene and the Descent simulation hold the same drops and pick them up in the same order.
    public sealed partial class GroundDrops
    {
        public readonly struct Drop
        {
            public float X { get; }
            public float Y { get; }
            public int Experience { get; }
            public int Gold { get; }
            // Its place among every drop this floor's GroundDrops has held, from 0 in the order they fell: which fell after
            // the magnet came on (docs/67's magnet). Never read by the pay or the views.
            public int Serial { get; }

            public Drop(float x, float y, int experience, int gold) : this(x, y, experience, gold, 0)
            {
            }

            public Drop(float x, float y, int experience, int gold, int serial)
            {
                X = x;
                Y = y;
                Experience = experience;
                Gold = gold;
                Serial = serial;
            }
        }

        private readonly RunState _run;
        private readonly List<Drop> _drops = new List<Drop>();
        // Drops added so far (the next one's Serial), and the first Serial the magnet pulls.
        private int _added;
        private int _magnetFrom;

        public GroundDrops(RunState run)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
        }

        public int Count => _drops.Count;
        public Drop At(int index) => _drops[index];

        // How close the hero's feet must come to a drop: DropRule.PickupRadius, or wider by the gear's pickup-radius line
        // (docs/54 section 20), set once as the run begins (GearStats.Apply). The scene and the simulation both pick up
        // through CollectNear, so both read it.
        public float PickupRadius { get; private set; } = DropRule.PickupRadius;

        public void SetPickupRadius(float radius)
        {
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(radius));
            PickupRadius = radius;
        }

        // docs/67's magnet (DropRule.MagnetRadius): while the floor's gate boss stands - set as it walks out and taken away
        // at the floor's sweep, by EncounterController.SpawnWave and CombatSetup.OnFloorCleared in the scene, the
        // simulation's GateMagnet and SweepDrops - the drops that fall from the moment it came on (the boss room's kills)
        // are picked up from this radius; the drops already lying as it came on keep the hero's own reach and wait for its
        // feet or the sweep. 0, every run without docs/67's lever, is no magnet: CollectNear reads PickupRadius alone, as
        // before.
        public float MagnetRadius { get; private set; }

        public void SetMagnet(float radius)
        {
            if (float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0f)
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (radius > 0f && MagnetRadius <= 0f)
                _magnetFrom = _added;
            MagnetRadius = radius;
        }

        // Whether the magnet pulls this drop: it is on, and the drop fell since it came on.
        public bool IsPulled(Drop drop) => MagnetRadius > 0f && drop.Serial >= _magnetFrom;

        // How close the hero's feet must come to this drop now: the magnet's reach for a drop it pulls (the wider of it and
        // the hero's own), PickupRadius for any other.
        public float ReachOf(Drop drop) => IsPulled(drop) ? DropRule.MagnetReach(PickupRadius, MagnetRadius) : PickupRadius;

        // A drop fell. Raised after it lies, for whatever shows it.
        public event Action<Drop> Dropped;
        // A drop is about to pay the run - raised before the experience and gold are added, so a recorder can tell
        // kill gold from any other gold - and then it is gone.
        public event Action<Drop> Collecting;
        // The drops changed: one fell, some were picked up, or the floor was swept.
        public event Action Changed;

        public void Add(float x, float y, int experience, int gold)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            if (experience < 0)
                throw new ArgumentOutOfRangeException(nameof(experience));
            if (gold < 0)
                throw new ArgumentOutOfRangeException(nameof(gold));

            var drop = new Drop(x, y, experience, gold, _added++);
            _drops.Add(drop);
            Dropped?.Invoke(drop);
            Changed?.Invoke();
        }

        // Picks up every drop within reach of the hero, oldest first, and returns how many. Nothing is picked up once the
        // run has ended: what lies on the floor at a death was never the hero's.
        public int CollectNear(float heroX, float heroY)
        {
            if (_run.HasEnded || _drops.Count == 0)
                return 0;

            int collected = 0;
            for (int i = 0; i < _drops.Count;)
            {
                Drop drop = _drops[i];
                float reach = MagnetRadius > 0f ? ReachOf(drop) : PickupRadius;
                if (!(reach == DropRule.PickupRadius
                        ? DropRule.IsWithinReach(heroX, heroY, drop.X, drop.Y)
                        : DropRule.IsWithinReach(heroX, heroY, drop.X, drop.Y, reach)))
                {
                    i++;
                    continue;
                }
                _drops.RemoveAt(i);
                Pay(drop);
                collected++;
            }
            if (collected > 0)
                Changed?.Invoke();
            return collected;
        }

        // The floor's last enemy has fallen: everything still lying flies to the hero, oldest first, so a floor pays at its
        // end exactly what its kills paid.
        public int CollectAll()
        {
            if (_run.HasEnded || _drops.Count == 0)
                return 0;

            int collected = _drops.Count;
            var sweep = new List<Drop>(_drops);
            _drops.Clear();
            foreach (Drop drop in sweep)
                Pay(drop);
            Changed?.Invoke();
            return collected;
        }

        // docs/67 (ProgressionLever.SweepExperienceShare): the floor's end as CollectAll, every drop's gold whole but only this
        // share of the experience still lying - summed, then rounded once (DropRule.SweptExperience) - so a hero who left its
        // drops on the floor does not have the whole of them handed over at the gate. A share of 1 is CollectAll itself.
        public int CollectAll(float experienceShare)
        {
            if (float.IsNaN(experienceShare) || experienceShare < 0f || experienceShare > 1f)
                throw new ArgumentOutOfRangeException(nameof(experienceShare));
            if (experienceShare == 1f)
                return CollectAll();
            if (_run.HasEnded || _drops.Count == 0)
                return 0;

            int collected = _drops.Count;
            var sweep = new List<Drop>(_drops);
            _drops.Clear();
            int experience = 0;
            foreach (Drop drop in sweep)
            {
                experience += drop.Experience;
                Pay(new Drop(drop.X, drop.Y, 0, drop.Gold));
            }
            _run.AddExperience(DropRule.SweptExperience(experience, experienceShare));
            Changed?.Invoke();
            return collected;
        }

        private void Pay(Drop drop)
        {
            Collecting?.Invoke(drop);
            _run.AddExperience(drop.Experience);
            _run.AddGold(drop.Gold);
        }
    }
}
