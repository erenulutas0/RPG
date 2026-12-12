using UnityEngine;

namespace Cryptforge.Combat
{
    // The Starved Astronomer in the scene (AstronomerRule, LensSweep, CalledTide; docs/71 section 3, step A2 2026-12-10): on
    // his prefab, it tells WardenSlamService that this gate boss keeps the Warden's clock tuned to his sun spot
    // (AstronomerRule.SpotEvery / SpotEveryPhaseTwo / SpotTelegraph, the gold ring at the hero's spot) and turns his lens
    // (LensSweep: the beam, dark and still while a spot is marked, reversing after each turn in phase two), and that at half
    // his health he calls the Observatory's ash to the called line (AshTideService's called tide, CalledTide), held until he
    // falls. His sextant is held from each spot's mark to the recovery after its burn - never for a hero at his feet as the
    // mark went down - and a second either side of his other landings (AstronomerRule.SextantHeld). His look is the
    // painted set over the greybox's (EnemyLook.Astronomer, docs/71 17), his beam drawn by LensSweepView. Off the Observatory's gate - the
    // hall arena, a swarm's ladder - nothing reads it and he fights as authored.
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class StarvedAstronomer : MonoBehaviour
    {
    }
}
