using UnityEngine;

namespace Cryptforge.Combat
{
    // Choirmaster Nine in the scene (ChoirmasterRule, NineCount; docs/71 section 2, step N2 2026-12-10): on his prefab, it
    // tells WardenSlamService that this gate boss keeps his count instead of a slam clock - the downbeat's ring at the hero's
    // spot on beats 2 and 4, the breath, the toll on the ninth beat - and conducts the floor's bell (BellService's conductor
    // mode: the bell's own clock held from his reveal to his fall, the bell rung on his count, his waves read by
    // ChoirmasterRule.TollReach, the hush in phase two). His baton is held through his marks and breaths, never for a hero at
    // his feet (ChoirmasterRule.FeetReach). His look is his painted set's (N3; EnemyLook.Choirmaster the greybox under it), his count
    // drawn on the dais (BellView) and over him (NineView). Off the Choir's gate - the hall arena, a swarm's ladder - nothing
    // reads it and he fights as authored.
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class ChoirmasterNine : MonoBehaviour
    {
    }
}
