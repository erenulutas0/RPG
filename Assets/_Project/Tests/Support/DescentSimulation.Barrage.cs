using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/69's skills 2 and 3 of the Voltwright in the foundry simulation: the Barrage (designed 2026-12-08, docs/69 section
    // 13) and the Coil Anchor (docs/69 3.2, read as skill 3 in 5.8 and section 13), built 2026-12-09 as AbilityKind.Barrage and
    // CoilAnchor (docs/69 section 14) and carried, as docs/57's skills are, where FoundryLevers.Skills says so (SkillsOf) - the
    // research's KitSkill bodies of 2026-12-08 moved onto docs/57's path (Timed / OnCooldown / UseSkill in
    // DescentSimulation.HeroSkills.cs). Through the bodies the scene's AbilityController and DevelopmentAutopilot call:
    // BarrageRule.Densest (the densest point within the Mortar's reach), InBlast, OnGateBoss and FiresNow, SkillRule.Scaled
    // (each shell scaled by the Mortar's build), SigilZone and SkillRule.SlowOn (the coil). Read by nothing unless a run
    // carries the skills: the default batch is byte-identical (docs/69 14.4).
    //
    // The research's variants stay levers of the simulation alone (FoundryLevers.BarrageSpread, BarrageArcs, BarrageCrowd,
    // BarrageBossShare; NewHeroesResearch's spread, shellarcs, crowd and shellboss words): each next shell on the densest
    // point of the enemies none has struck, the shells arcing as the Mortar's own, the timing pilot's crowd, a gate boss's
    // share - the scene's Barrage is the salvo at BarrageRule's numbers.
    internal static partial class DescentSimulation
    {
        // Data/Abilities/Ability_Barrage.asset: 3 shells of 34 (scaled by the Mortar's build) at once onto the densest point
        // within the Mortar's reach, each to every enemy within its blast, every 12 s; Radius the Mortar's authored reach (the
        // press reads the Mortar's own), acting at once (Duration 0).
        public static HeroAbility Barrage() => new HeroAbility
        {
            Kind = AbilityKind.Barrage, Damage = BarrageRule.ShellDamage, Radius = BarrageRule.MortarReach, Cooldown = BarrageRule.Cooldown,
            Duration = 0f, Amount = BarrageRule.Shells
        };

        // Data/Abilities/Ability_CoilAnchor.asset: a coil of 2.5 at the hero's feet for 5 s, every tick slowing the enemies
        // inside 35 % and shocking them for 4 (scaled by the first weapon), every 20 s.
        public static HeroAbility CoilAnchor() => new HeroAbility
        {
            Kind = AbilityKind.CoilAnchor, Damage = VoltwrightRule.CoilAnchorDamage, Radius = VoltwrightRule.CoilAnchorReach,
            Cooldown = VoltwrightRule.CoilAnchorCooldown, Duration = VoltwrightRule.CoilAnchorSeconds, Amount = VoltwrightRule.CoilAnchorSlow
        };

        internal sealed partial class FoundryLevers
        {
            // docs/69 section 13's Barrage variants (research; each default the scene's salvo): each next shell on the densest
            // point of the enemies none has struck (the spread), each shell arcing as the Mortar's own (Conductive's jumps and
            // share, Overclock's more; the arcs the skill's work), the timing pilot's crowd at the densest point, and a gate
            // boss's share of a shell. The shells, their damage and cooldown are the asset's, retuned through TuneSkill.
            public bool BarrageSpread;
            public bool BarrageArcs;
            public int BarrageCrowd = BarrageRule.Crowd;
            public float BarrageBossShare = BarrageRule.GateBossShare;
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
            // The living targets in the targets' order and their floor points, for BarrageRule.Densest (grown, never shrunk).
            private readonly List<Foe> _barrageFoes = new List<Foe>(32);
            private float[] _barrageX = new float[32];
            private float[] _barrageY = new float[32];
            private bool[] _barrageSkip = new bool[32];
            // The Coil Anchor's coil, its slot and its shock (scaled at the press).
            private SigilZone _anchor;
            private int _anchorSlot = -1;
            private float _anchorDamage;

            // The weapon the Barrage fires (AbilityController.BarrageWeapon): the hero's own (Tess's Mortar), else the first.
            private WeaponRuntime BarrageMortar()
            {
                for (int slot = 0; slot < _loadout.Count; slot++)
                    if (_loadout.At(slot).WeaponId == _heroDefinition.Weapon.Id)
                        return _loadout.At(slot).Runtime;
                return _loadout.Primary;
            }

            private float BarrageReach()
            {
                WeaponRuntime mortar = BarrageMortar();
                return mortar != null ? mortar.TargetReach : 0f;
            }

            // The densest point within reach of the hero (BarrageRule.Densest over the living targets, in the targets' order):
            // the centre's enemy, null with none in reach. skipStruck: the research's spread - the enemies a shell of this
            // press already struck count for nothing.
            private Foe Densest(float reach, float blast, bool skipStruck, out int densest)
            {
                _barrageFoes.Clear();
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe))
                        _barrageFoes.Add(foe);
                }
                int count = _barrageFoes.Count;
                if (_barrageX.Length < count)
                {
                    int size = System.Math.Max(count, _barrageX.Length * 2);
                    _barrageX = new float[size];
                    _barrageY = new float[size];
                    _barrageSkip = new bool[size];
                }
                for (int i = 0; i < count; i++)
                {
                    Foe foe = _barrageFoes[i];
                    _barrageX[i] = foe.X;
                    _barrageY[i] = foe.Y;
                    _barrageSkip[i] = skipStruck && _barrageStruck.Contains(foe);
                }
                int best = BarrageRule.Densest(_barrageX, _barrageY, skipStruck ? _barrageSkip : null, count, HeroX, HeroY, reach, blast,
                    out densest);
                Foe centre = best >= 0 ? _barrageFoes[best] : null;
                _barrageFoes.Clear();
                return centre;
            }

            // The timing pilot's moment (DevelopmentAutopilot.Timed): the densest point within the Mortar's reach holds the
            // crowd (BarrageRule.FiresNow).
            private bool BarrageTimed()
            {
                WeaponRuntime mortar = BarrageMortar();
                return mortar != null && Densest(mortar.TargetReach, mortar.SplashRadius, false, out int densest) != null &&
                       BarrageRule.FiresNow(densest, _runLevers.BarrageCrowd);
            }

            // A press (AbilityController.Barrage): the densest point within the Mortar's reach, then each shell onto it at once,
            // the skill's damage scaled by the Mortar's build to every living enemy within its blast, a gate boss its share;
            // each shell gathers its blast anew. The research's spread and arcs with their levers.
            private void FireBarrage(int index, AbilityRuntime skill)
            {
                WeaponRuntime mortar = BarrageMortar();
                if (mortar == null)
                    return;
                float reach = mortar.TargetReach, blast = mortar.SplashRadius;
                float damage = SkillRule.Scaled(skill.Damage, mortar.Damage, mortar.BaseDamage);
                _barrageStruck.Clear();
                Foe centre = Densest(reach, blast, false, out _);
                if (centre == null)
                    return;
                float cx = centre.X, cy = centre.Y;
                int shells = BarrageRule.ShellsOf(skill.Amount);
                for (int s = 0; s < shells; s++)
                {
                    if (s > 0 && _runLevers.BarrageSpread)
                    {
                        Foe next = Densest(reach, blast, true, out int fresh);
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
                        float amount = BarrageRule.OnGateBoss(damage, foe.GateBoss, _runLevers.BarrageBossShare);
                        float before = foe.Health.Current;
                        KitSkillHit(index, foe, amount);
                        _result.BarrageHits++;
                        _result.BarrageDealt += before - foe.Health.Current;
                        if (ReferenceEquals(foe, centre))
                            landing = amount;
                        if (!_barrageStruck.Contains(foe))
                            _barrageStruck.Add(foe);
                    }
                    if (_runLevers.BarrageArcs && _kit != null && !_kit.PassiveOff)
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

            // The Coil Anchor at the press (AbilityController's CoilAnchor): the coil at the hero's feet, its shock the skill's
            // damage scaled by the first weapon (SkillDamage).
            private void LayAnchor(int index, AbilityRuntime skill)
            {
                _anchor ??= new SigilZone();
                _anchor.Begin(HeroX, HeroY, skill.Radius, skill.Duration, skill.Amount);
                _anchorSlot = index;
                _anchorDamage = SkillDamage(skill);
            }

            // One tick of the coil (AbilityController.AnchorTick): every enemy inside slowed (half on a gate boss) to the next
            // tick and shocked.
            private void AnchorTick()
            {
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !_anchor.Contains(foe.X, foe.Y))
                        continue;
                    Touch(foe).ApplySlow(SkillRule.SlowOn(_anchor.Slow, foe.GateBoss), SigilZone.HoldSeconds);
                    _result.KitSlowed++;
                    KitSkillHit(_anchorSlot, foe, _anchorDamage);
                }
            }
        }
    }
}
