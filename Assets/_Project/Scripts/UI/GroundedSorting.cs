using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cryptforge.UI
{
    // Sort whole actors by their floor root, not the changing bounds of body/weapon sprites.
    // Independent groups keep health bars and contact shadows in their existing global layers.
    internal static class GroundedSorting
    {
        // The combatant rank: hero, enemies and ground drops attach their roots at this order.
        internal const int ActorOrder = 1;
        private const int FloorPruneFloor = 64;
        private static readonly List<Transform> ActorRoots = new List<Transform>();
        // The actors' children that lie on the floor - every contact shadow (ContactShadowView) and the hero's ability ring
        // (AbilityRingView) - each with its renderer, recorded once as it attaches (AttachFloor). The foundry's depth pass
        // (FoundryVisibilityView) asks this for a child's role on every render, where it asked every child for a
        // ContactShadowView and a SpriteRenderer and the hero for its ring by name. Destroyed ones stay until the record
        // has doubled since it was last pruned, as FoundryVisibilityView's silhouette registry does.
        private static readonly Dictionary<Transform, SpriteRenderer> FloorSprites = new Dictionary<Transform, SpriteRenderer>();
        private static readonly List<Transform> GoneFloors = new List<Transform>();
        private static int _floorPruneAt = FloorPruneFloor;

        // Every actor root attached so far, for presentation that depth-tests actors against scenery
        // (FoundryVisibilityView). Destroyed roots stay as null entries until a reader or the next attach prunes them.
        internal static List<Transform> Actors => ActorRoots;

        // Floor sprites recorded, destroyed ones not yet pruned among them. For tests.
        internal static int FloorCount => FloorSprites.Count;

        // Every spawn attaches its root, bar and contact shadow, none of which has a group yet: TryGetComponent, since a
        // failed GetComponent allocates in the Editor.
        internal static SortingGroup Attach(Transform root, int layer, int order)
        {
            if (!root.TryGetComponent(out SortingGroup group)) group = root.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = layer;
            group.sortingOrder = order;
            group.sortAtRoot = true;
            if (order == ActorOrder && !ActorRoots.Contains(root))
            {
                ActorRoots.RemoveAll(actor => actor == null);
                ActorRoots.Add(root);
            }
            return group;
        }

        // A child of an actor that lies on the floor (a contact shadow, the ability ring), attached as Attach does and
        // recorded with its renderer. Attaching it again records it again.
        internal static SortingGroup AttachFloor(Transform floor, SpriteRenderer renderer, int layer, int order)
        {
            if (FloorSprites.Count >= _floorPruneAt)
            {
                PruneFloors();
                _floorPruneAt = Mathf.Max(FloorPruneFloor, FloorSprites.Count * 2);
            }
            FloorSprites[floor] = renderer;
            return Attach(floor, layer, order);
        }

        // Whether this child lies on the floor and, when it does, its renderer (null if that has gone). A dictionary read:
        // it allocates nothing, and for a live child it asks the engine for nothing.
        internal static bool IsFloor(Transform child, out SpriteRenderer renderer) =>
            FloorSprites.TryGetValue(child, out renderer);

        private static void PruneFloors()
        {
            foreach (KeyValuePair<Transform, SpriteRenderer> floor in FloorSprites)
                if (floor.Key == null)
                    GoneFloors.Add(floor.Key);
            foreach (Transform gone in GoneFloors)
                FloorSprites.Remove(gone);
            GoneFloors.Clear();
        }
    }
}
