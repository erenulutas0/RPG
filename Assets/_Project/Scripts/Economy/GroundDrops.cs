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
    public sealed class GroundDrops
    {
        public readonly struct Drop
        {
            public float X { get; }
            public float Y { get; }
            public int Experience { get; }
            public int Gold { get; }

            public Drop(float x, float y, int experience, int gold)
            {
                X = x;
                Y = y;
                Experience = experience;
                Gold = gold;
            }
        }

        private readonly RunState _run;
        private readonly List<Drop> _drops = new List<Drop>();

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

            var drop = new Drop(x, y, experience, gold);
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
                if (!(PickupRadius == DropRule.PickupRadius
                        ? DropRule.IsWithinReach(heroX, heroY, drop.X, drop.Y)
                        : DropRule.IsWithinReach(heroX, heroY, drop.X, drop.Y, PickupRadius)))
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
