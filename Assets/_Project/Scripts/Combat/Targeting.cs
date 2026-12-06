using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    public sealed class Targeting : MonoBehaviour
    {
        [SerializeField] private Health[] _candidates;

        // The encounter owner supplies candidates explicitly; there are still no scene searches or registries.
        // On equal distance the earlier candidate wins, so a pack is fought in its spawn order.
        public void SetCandidates(Health[] candidates) => _candidates = candidates;

        public Health Acquire(float range)
        {
            Health nearest = null;
            float nearestDistanceSquared = range * range;
            if (_candidates == null)
                return null;

            for (int i = 0; i < _candidates.Length; i++)
            {
                Health candidate = _candidates[i];
                if (!IsValid(candidate))
                    continue;

                float distanceSquared = FloorDistanceSquared(candidate.transform.position, transform.position);
                if (nearest == null ? distanceSquared <= nearestDistanceSquared : distanceSquared < nearestDistanceSquared)
                {
                    nearest = candidate;
                    nearestDistanceSquared = distanceSquared;
                }
            }

            return nearest;
        }

        // Fills results with the other living candidates within radius of center, nearest first (earlier on ties).
        public void CollectNear(Health center, float radius, List<IDamageable> results)
        {
            results.Clear();
            if (_candidates == null || center == null)
                return;

            float radiusSquared = radius * radius;
            Vector3 origin = center.transform.position;
            for (int i = 0; i < _candidates.Length; i++)
            {
                Health candidate = _candidates[i];
                if (candidate == center || !IsValid(candidate))
                    continue;

                float distanceSquared = FloorDistanceSquared(candidate.transform.position, origin);
                if (distanceSquared > radiusSquared)
                    continue;

                int insertAt = results.Count;
                while (insertAt > 0 && FloorDistanceSquared(((Health)results[insertAt - 1]).transform.position, origin) > distanceSquared)
                    insertAt--;
                results.Insert(insertAt, candidate);
            }
        }

        // Fills results with the living candidates within radius of a floor point, nearest first (earlier on ties): docs/57's
        // glyph, which stands where it was drawn, and the Rush's path, read round its middle.
        public void CollectWithin(float floorX, float floorY, float radius, List<IDamageable> results)
        {
            results.Clear();
            if (_candidates == null)
                return;
            float radiusSquared = radius * radius;
            for (int i = 0; i < _candidates.Length; i++)
            {
                Health candidate = _candidates[i];
                if (!IsValid(candidate))
                    continue;
                Vector3 position = candidate.transform.position;
                float distanceSquared = ArenaFloor.FloorDistanceSquared(position.x, ArenaFloor.FloorY(position.y), floorX, floorY);
                if (distanceSquared > radiusSquared)
                    continue;
                int insertAt = results.Count;
                while (insertAt > 0)
                {
                    Vector3 before = ((Health)results[insertAt - 1]).transform.position;
                    if (ArenaFloor.FloorDistanceSquared(before.x, ArenaFloor.FloorY(before.y), floorX, floorY) <= distanceSquared)
                        break;
                    insertAt--;
                }
                results.Insert(insertAt, candidate);
            }
        }

        // The heaviest living candidate within range of this one - the most maximum health, the nearest on a tie (the earlier
        // on a tie of both) - or null: docs/69's Signal Flare's target, the simulation's AcquireHeaviest.
        public Health Heaviest(float range)
        {
            if (_candidates == null)
                return null;
            Health heaviest = null;
            float rangeSquared = range * range, heaviestDistance = 0f;
            for (int i = 0; i < _candidates.Length; i++)
            {
                Health candidate = _candidates[i];
                if (!IsValid(candidate))
                    continue;
                float distanceSquared = FloorDistanceSquared(candidate.transform.position, transform.position);
                if (distanceSquared > rangeSquared)
                    continue;
                if (heaviest == null || candidate.Maximum > heaviest.Maximum ||
                    (candidate.Maximum == heaviest.Maximum && distanceSquared < heaviestDistance))
                {
                    heaviest = candidate;
                    heaviestDistance = distanceSquared;
                }
            }
            return heaviest;
        }

        // The candidates by index, the fallen and the hidden as null: docs/69's kits walk them (the Voltwright's arcs, the
        // Beacon's aim) without a list of their own.
        public int CandidateCount => _candidates != null ? _candidates.Length : 0;

        public Health LivingCandidateAt(int index)
        {
            Health candidate = _candidates != null && index >= 0 && index < _candidates.Length ? _candidates[index] : null;
            return IsValid(candidate) ? candidate : null;
        }

        private bool IsValid(Health candidate) =>
            candidate != null && candidate.transform != transform && candidate.isActiveAndEnabled && candidate.IsAlive;

        // Reach and splash are measured on the arena floor, not on the screen, and through the one function the Descent
        // simulation measures with, so a near-tie between two candidates resolves the same way in both.
        private static float FloorDistanceSquared(Vector3 position, Vector3 origin) =>
            ArenaFloor.FloorDistanceSquared(position.x, ArenaFloor.FloorY(position.y), origin.x, ArenaFloor.FloorY(origin.y));
    }
}
