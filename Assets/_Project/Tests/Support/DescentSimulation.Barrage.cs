using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/69 section 13 (2026-12-08): the Voltwright's skill 2, the Barrage, in the foundry simulation - a research skill
    // beside docs/69's proposals (KitSkillKind.Barrage on NewHeroKit.Skill2, NewHeroesResearch's `barrage` word), played as
    // if forged from the run's start, as 5.8 read the others. Through BarrageRule's bodies: the densest point within the
    // Mortar's reach (Denser, InBlast), each shell's damage scaled by the Mortar's build (SkillRule.Scaled) and a gate boss's
    // share (OnGateBoss), the pilot's moment (FiresNow). Read by nothing unless a kit carries the skill: the default batch is
    // byte-identical (docs/69 13.5).
    internal static partial class DescentSimulation
    {
        // The Barrage as designed (BarrageRule): the salvo - every shell on the densest point.
        public static KitSkill Barrage() => new KitSkill
        {
            Kind = KitSkillKind.Barrage, Shells = BarrageRule.Shells, Damage = BarrageRule.ShellDamage, Cooldown = BarrageRule.Cooldown,
            Crowd = BarrageRule.Crowd, BossShare = BarrageRule.GateBossShare
        };

        internal sealed partial class KitSkill
        {
            // The Barrage: its shells a press; each next shell on the densest point of the enemies none has struck (the
            // research's spread) rather than all on one (the salvo); each shell arcing as the Mortar's own (Conductive's
            // jumps and share, Overclock's more; the research's lever); the timing pilot's crowd; a gate boss's share. Its
            // blast and reach are the Mortar's own (0 here), or these when set.
            public int Shells;
            public bool Spread;
            public bool Conducts;
            public int Crowd;
            public float BossShare = 1f;
        }

        internal sealed partial class FoundryResult
        {
            // The Barrage on this floor: shells fired, the enemy-hits they landed (an enemy a shell), what they and their
            // arcs took off (both inside SkillDealt), and the arcs' jumps.
            public int BarrageShells;
            public int BarrageHits;
            public float BarrageDealt;
            public int BarrageArcJumps;
            public float BarrageArcDealt;
        }

        private sealed partial class FoundryRun
        {
            private readonly List<Foe> _barrageStruck = new List<Foe>(16);
            private readonly List<Foe> _barrageShell = new List<Foe>(16);

            // The weapon the Barrage fires: the hero's own (Tess's Mortar), else the first.
            private WeaponRuntime BarrageMortar()
            {
                for (int slot = 0; slot < _loadout.Count; slot++)
                    if (_loadout.At(slot).WeaponId == _heroDefinition.Weapon.Id)
                        return _loadout.At(slot).Runtime;
                return _loadout.Primary;
            }

            private float BarrageReach(KitSkill skill)
            {
                if (skill.Reach > 0f)
                    return skill.Reach;
                WeaponRuntime mortar = BarrageMortar();
                return mortar != null ? mortar.TargetReach : 0f;
            }

            private float BarrageBlast(KitSkill skill)
            {
                if (skill.Radius > 0f)
                    return skill.Radius;
                WeaponRuntime mortar = BarrageMortar();
                return mortar != null ? mortar.SplashRadius : 0f;
            }

            // The densest point within reach of the hero (BarrageRule.Denser): the candidate centre whose blast holds the most
            // living enemies not in skip, the nearer to the hero on a tie, the earlier on a second. Null with none in reach.
            private Foe Densest(float reach, float blast, List<Foe> skip, out int densest)
            {
                Foe best = null;
                densest = 0;
                float bestDistance = 0f;
                float x = HeroX, y = HeroY;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe centre = TargetAt(i);
                    if (!IsValid(centre) || !SkillRule.Within(centre.X, centre.Y, x, y, reach))
                        continue;
                    int count = 0;
                    for (int j = 0; j < TargetCount; j++)
                    {
                        Foe foe = TargetAt(j);
                        if (IsValid(foe) && (skip == null || !skip.Contains(foe)) && BarrageRule.InBlast(foe.X, foe.Y, centre.X, centre.Y, blast))
                            count++;
                    }
                    float d = ArenaFloor.FloorDistanceSquared(centre.X, centre.Y, x, y);
                    if (BarrageRule.Denser(count, d, best != null, densest, bestDistance))
                    {
                        best = centre;
                        densest = count;
                        bestDistance = d;
                    }
                }
                return best;
            }

            // The timing pilot's moment: the densest point holds the skill's crowd.
            private bool BarrageTimed(KitSkill skill) =>
                Densest(BarrageReach(skill), BarrageBlast(skill), null, out int densest) != null &&
                BarrageRule.FiresNow(densest, skill.Crowd);

            // The clumsy pilot's: any enemy within the Mortar's reach.
            private bool BarrageOnCooldown(KitSkill skill) => Acquire(BarrageReach(skill)) != null;

            // A press: each shell onto its centre, damage (already scaled by the build) to every living enemy within its
            // blast, a gate boss its share; the shell's arcs after it with the research's lever.
            private void FireBarrage(int index, KitSkill skill, float damage)
            {
                float reach = BarrageReach(skill), blast = BarrageBlast(skill);
                _barrageStruck.Clear();
                Foe centre = Densest(reach, blast, null, out _);
                if (centre == null)
                    return;
                float cx = centre.X, cy = centre.Y;
                for (int s = 0; s < skill.Shells; s++)
                {
                    if (s > 0 && skill.Spread)
                    {
                        Foe next = Densest(reach, blast, _barrageStruck, out int fresh);
                        if (next != null && fresh > 0)
                        {
                            centre = next;
                            cx = next.X;
                            cy = next.Y;
                        }
                    }
                    _barrageShell.Clear();
                    for (int i = 0; i < TargetCount; i++)
                    {
                        Foe foe = TargetAt(i);
                        if (IsValid(foe) && BarrageRule.InBlast(foe.X, foe.Y, cx, cy, blast))
                            _barrageShell.Add(foe);
                    }
                    _result.BarrageShells++;
                    float landing = 0f;
                    for (int i = 0; i < _barrageShell.Count; i++)
                    {
                        Foe foe = _barrageShell[i];
                        if (!IsValid(foe))
                            continue;
                        float amount = BarrageRule.OnGateBoss(damage, foe.GateBoss, skill.BossShare);
                        float before = foe.Health.Current;
                        KitSkillHit(index, foe, amount);
                        _result.BarrageHits++;
                        _result.BarrageDealt += before - foe.Health.Current;
                        if (ReferenceEquals(foe, centre))
                            landing = amount;
                        if (!_barrageStruck.Contains(foe))
                            _barrageStruck.Add(foe);
                    }
                    if (skill.Conducts && !_kit.PassiveOff)
                        BarrageArcs(index, landing > 0f ? landing : damage, centre, cx, cy);
                }
                _barrageShell.Clear();
                _barrageStruck.Clear();
            }

            // A shell's arcs (the research's lever), as Conductive's (Arcs): its blast's enemies and its centre conduct; each
            // jump takes the living enemy nearest any conductor within the arc's reach, never one this shell struck, for the
            // arc's share of the shell's landing (a gate boss its share) - the skill's work.
            private void BarrageArcs(int index, float landing, Foe centre, float cx, float cy)
            {
                int jumps = _kit.ArcJumps;
                if (_ability != null && _ability.Kind == AbilityKind.Overclock && _ability.IsActive)
                    jumps += _kit.OverclockJumps;
                float damage = VoltwrightRule.ArcDamage(landing, _kit.ArcShare);
                if (jumps <= 0 || damage <= 0f)
                    return;
                _arcStruck.Clear();
                _arcX.Clear();
                _arcY.Clear();
                _arcStruck.Add(centre);
                _arcX.Add(cx);
                _arcY.Add(cy);
                for (int i = 0; i < _barrageShell.Count; i++)
                {
                    Foe struck = _barrageShell[i];
                    if (ReferenceEquals(struck, centre))
                        continue;
                    _arcStruck.Add(struck);
                    _arcX.Add(struck.X);
                    _arcY.Add(struck.Y);
                }
                for (int j = 0; j < jumps; j++)
                {
                    Foe next = null;
                    float best = 0f;
                    for (int i = 0; i < TargetCount; i++)
                    {
                        Foe candidate = TargetAt(i);
                        if (!IsValid(candidate) || _arcStruck.Contains(candidate))
                            continue;
                        float d = float.PositiveInfinity;
                        for (int k = 0; k < _arcX.Count; k++)
                            d = System.Math.Min(d, ArenaFloor.FloorDistanceSquared(candidate.X, candidate.Y, _arcX[k], _arcY[k]));
                        if (!VoltwrightRule.WithinArc(d, _kit.ArcReach))
                            continue;
                        if (next == null || d < best)
                        {
                            next = candidate;
                            best = d;
                        }
                    }
                    if (next == null)
                        return;
                    _arcStruck.Add(next);
                    _arcX.Add(next.X);
                    _arcY.Add(next.Y);
                    float before = next.Health.Current;
                    KitSkillHit(index, next, VoltwrightRule.OnGateBoss(damage, next.GateBoss, _kit.BossShare));
                    _result.BarrageArcJumps++;
                    _result.BarrageArcDealt += before - next.Health.Current;
                }
            }
        }
    }
}
