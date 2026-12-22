using System;
using System.Collections.Generic;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/75 section 10 (step 2a): a climb cut at a gate, its state captured through the game's explicit capture only,
    // and a fresh run built at the floor below the gate the way a resume builds it, the state restored into it and played
    // on. Compiled by Tools/CombatChecks alone: the game's capture and restore are internal to Project.Gameplay.
    //
    // What the game's classes hold goes through ClimbStateData. What the simulation holds itself - its stand-in for the
    // scene's MonoBehaviours (the chest's index, the walk step's heading), its fixed-step clock and its pilot's hands and
    // dice - is carried apart (CarrySimulation), field by field, and listed, so it is never mistaken for the game's.
    internal static partial class DescentSimulation
    {
        // A climb stopped after the gate's Descend, the live run kept.
        public sealed class ClimbCut
        {
            internal object Run;
            public int Gate;
        }

        public static ClimbCut CutAtGate(FoundryHero hero, int seed, FoundryLevers levers, int gate)
        {
            var run = new FoundryRun(hero ?? Vanguard(), FoundryFloorOne(), levers ?? new FoundryLevers(), seed, null);
            return run.PlayToGate(gate) ? new ClimbCut { Run = run, Gate = gate } : null;
        }

        // The game's part of the cut, through each class's CaptureClimb alone.
        public static ClimbStateData CaptureState(ClimbCut cut) => ((FoundryRun)cut.Run).CaptureClimb();

        // What a fresh run below the gate holds before any restore, captured alike: what a piece of the state would be had its
        // restore been left out (ClimbRestoreResearch).
        public static ClimbStateData CaptureFresh(FoundryHero hero, int seed, FoundryLevers levers, int gate) =>
            ((FoundryRun)FreshBelowGate(hero, seed, levers, gate)).CaptureClimb();

        // A fresh run at the floor below the gate, nothing restored: the run as the resume builds it.
        internal static object FreshBelowGate(FoundryHero hero, int seed, FoundryLevers levers, int gate)
        {
            var run = new FoundryRun(hero ?? Vanguard(), FoundryFloorOne(), levers ?? new FoundryLevers(), seed, null);
            run.BuildBelowGate(gate);
            return run;
        }

        // The resume: a fresh run below the gate, the game's state restored into it and the simulation's own part carried,
        // before its first frame; PlayOn plays the climb on from it. `skip` names restores, and the simulation's fields, left
        // out, for the proof that each is needed.
        public static object RestoreBelowGate(FoundryHero hero, int seed, FoundryLevers levers, int gate, ClimbStateData state,
            ClimbCut simulationFrom, ICollection<string> skip = null)
        {
            var run = (FoundryRun)FreshBelowGate(hero, seed, levers, gate);
            run.RestoreClimb(state, skip);
            run.CarrySimulation((FoundryRun)simulationFrom.Run, skip);
            return run;
        }

        public static FoundryResult PlayOn(object restored) => ((FoundryRun)restored).Resume();

        // The climb played whole, exactly as RunFoundry plays it, handed over at each gate after its Descend: one climb to
        // cut at every gate (docs/73 task 62), where CutAtGate plays the floors above again for each.
        public static FoundryResult PlayThroughGates(FoundryHero hero, int seed, FoundryLevers levers, Action<ClimbCut> atGate) =>
            new FoundryRun(hero ?? Vanguard(), FoundryFloorOne(), levers ?? new FoundryLevers(), seed, null).PlayThroughGates(atGate);

        // A restored run's one floor, then its gate's Descend: the floor's result, and the climb cut again below it - null
        // once the climb has ended. A climb killed at every gate is a chain of these.
        public static (FoundryResult floor, ClimbCut next) PlayToNextGate(object restored, int gate)
        {
            var run = (FoundryRun)restored;
            FoundryResult floor = run.PlayFloorToItsGate(out bool descended);
            return (floor, descended ? new ClimbCut { Run = run, Gate = gate + 1 } : null);
        }

        internal static List<string> Differences(object a, object b, int limit = 400) => GraphDiff.Compare(a, b, limit);

        // The simulation's fields its CarrySimulation copied for the last run it carried, by name.
        internal static IReadOnlyList<string> CarriedLast(object restored) => ((FoundryRun)restored).Carried;

        private sealed partial class FoundryRun
        {
            internal readonly List<string> Carried = new List<string>();

            // The deeper start: the floors above walked through without a frame played, as EncounterController.Initialize
            // starts a run at a deeper floor (DescentFloor, hallsBefore) - the Descends' structure without their fights.
            internal void BuildBelowGate(int gate)
            {
                for (int g = 1; g <= gate; g++)
                    Descend();
                _checkpointFloors = gate;
                _checkpointLast = new FoundryResult();
            }

            // Play's loop, with each gate handed over after its Descend.
            internal FoundryResult PlayThroughGates(Action<ClimbCut> atGate)
            {
                if (!BeginOpenMap() && !BeginOutworks())
                    AdvanceFloor();
                FoundryResult first = PlayFloor(), last = first;
                for (int floors = 1; floors < _runLevers.Floors && last.Cleared && _authored.Next != null; floors++)
                {
                    Descend();
                    atGate(new ClimbCut { Run = this, Gate = floors });
                    last.NextFloor = PlayFloor();
                    last = last.NextFloor;
                }
                return first;
            }

            internal FoundryResult PlayFloorToItsGate(out bool descended)
            {
                FoundryResult floor = PlayFloor();
                _checkpointFloors++;
                descended = _checkpointFloors < _runLevers.Floors && floor.Cleared && _authored.Next != null;
                if (descended)
                    Descend();
                return floor;
            }

            internal ClimbStateData CaptureClimb()
            {
                var state = new ClimbStateData();
                _run.CaptureClimb(state);
                _upgrades.CaptureClimb(state);
                state.hallsOnEarlierFloors = _hallsOnEarlierFloors;
                state.heroStats = _heroStats.CaptureClimb();
                state.healthState = _heroHealth.CaptureClimb();
                state.staminaState = _stamina.CaptureClimb();
                state.motion = _heroMotion.CaptureClimb();
                var abilities = new List<ClimbStateData.AbilityData>
                {
                    _ability != null ? _ability.CaptureClimb() : new ClimbStateData.AbilityData()
                };
                if (_skills != null)
                    foreach (AbilityRuntime skill in _skills)
                        abilities.Add(skill != null ? skill.CaptureClimb() : new ClimbStateData.AbilityData());
                state.abilities = abilities.ToArray();
                if (_stride != null)
                    state.momentum = _stride.CaptureClimb();
                state.dashes = new[] { DashOf(_dash), DashOf(_rush), DashOf(_kitDash) };
                if (_retort != null)
                    state.retort = _retort.CaptureClimb();
                if (_kindles != null)
                {
                    state.kindles = new ClimbStateData.KindleData[_kindles.Length];
                    for (int i = 0; i < _kindles.Length; i++)
                        state.kindles[i] = _kindles[i] != null ? _kindles[i].CaptureClimb() : new ClimbStateData.KindleData();
                }
                state.pitSecondsBits = _pit.CaptureClimb();
                state.drops = _drops.CaptureClimb();
                state.encounter = _fight.CaptureClimb();
                if (_mines != null)
                    state.mines = _mines.CaptureClimb();
                return state;
            }

            private static ClimbStateData.DashData DashOf(HeroDash dash) => dash != null ? dash.CaptureClimb() : new ClimbStateData.DashData();

            // The resume's order (docs/75 section 10): the run's numbers, the stat sheet (its binding sets the maximums), the
            // cards and weapons, then what the binding cannot set - the health held, the bar, where the hero stands - and the
            // clocks and counters.
            internal void RestoreClimb(ClimbStateData state, ICollection<string> skip)
            {
                bool Do(string name) => skip == null || !skip.Contains(name);

                if (state.hallsOnEarlierFloors != _hallsOnEarlierFloors)
                    throw new InvalidOperationException($"The deeper start opened {_hallsOnEarlierFloors} halls; the checkpoint {state.hallsOnEarlierFloors}.");
                if (Do("RunState"))
                    _run.RestoreClimb(state);
                if (Do("HeroStats"))
                    _heroStats.RestoreClimb(state.heroStats);
                if (Do("UpgradeService"))
                    _upgrades.RestoreClimb(state);
                if (Do("HealthState"))
                    _heroHealth.RestoreClimb(state.healthState);
                if (Do("HeroStamina"))
                    _stamina.RestoreClimb(state.staminaState);
                if (Do("HeroMotion"))
                    _heroMotion.RestoreClimb(state.motion);
                if (Do("AbilityRuntime"))
                {
                    if (_ability != null)
                        _ability.RestoreClimb(state.abilities[0]);
                    for (int i = 0; _skills != null && i < _skills.Length; i++)
                        if (_skills[i] != null)
                            _skills[i].RestoreClimb(state.abilities[1 + i]);
                }
                if (_stride != null && Do("MomentumState"))
                    _stride.RestoreClimb(state.momentum);
                if (Do("HeroDash"))
                {
                    if (_dash != null)
                        _dash.RestoreClimb(state.dashes[0]);
                    if (_rush != null)
                        _rush.RestoreClimb(state.dashes[1]);
                    if (_kitDash != null)
                        _kitDash.RestoreClimb(state.dashes[2]);
                }
                if (_retort != null && Do("RetortState"))
                    _retort.RestoreClimb(state.retort);
                if (_kindles != null && Do("KindleState"))
                {
                    for (int i = 0; i < _kindles.Length && i < state.kindles.Length; i++)
                    {
                        if (!state.kindles[i].held)
                            continue;
                        _kindles[i] = _kindles[i] ?? new KindleState(_kit.KindleStacks);
                        _kindles[i].RestoreClimb(state.kindles[i]);
                    }
                }
                if (Do("PitEruptionClock"))
                    _pit.RestoreClimb(state.pitSecondsBits);
                if (Do("GroundDrops"))
                    _drops.RestoreClimb(state.drops);
                if (Do("EncounterProgress"))
                    _fight.RestoreClimb(state.encounter);
                if (state.mines.held && Do("EmberMineField"))
                {
                    // The field as the first lay makes it (LayMines), then its count set back.
                    _mineSpec = _levers.Mines ?? new MineSpec();
                    _mines = new EmberMineField(_mineSpec.Cap, _mineSpec.ArmSeconds, _mineSpec.LifeSeconds);
                    _mines.RestoreClimb(state.mines);
                }
            }

            // The simulation's own fields the fresh build did not make alike, copied from the cut: its value fields (its
            // clocks, the pilot's aims and lapses, the chest's index and reward, the walk step's heading), its pilot's dice and
            // its research clocks, by value. Fields holding the game's objects are never copied: their state came through
            // ClimbStateData. Leftovers of the floor above (its enemies, packs and scratch lists) are not carried.
            internal void CarrySimulation(FoundryRun from, ICollection<string> skip)
            {
                bool Do(string name) => skip == null || !skip.Contains(name);
                Carried.Clear();
                foreach (FieldInfo f in typeof(FoundryRun).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                {
                    if (f.Name == nameof(_checkpointFloors) || f.Name == nameof(Carried))
                        continue;
                    if (!f.FieldType.IsValueType && f.FieldType != typeof(string))
                        continue;
                    object theirs = f.GetValue(from), mine = f.GetValue(this);
                    if (GraphDiff.Compare(theirs, mine, 1).Count == 0)
                        continue;
                    Carried.Add(f.Name);
                    if (Do(f.Name))
                        f.SetValue(this, theirs);
                }
                // The pilot's dice run on across the gates (docs/75 section 5): the game has no such stream.
                if (from._dice != null)
                    Carry(nameof(_dice), CopyInto(from._dice, _dice, Do(nameof(_dice))));
                if (from._active != null)
                    Carry(nameof(_active), CopyInto(from._active, _active, Do(nameof(_active))));
                for (int i = 0; from._kitClocks != null && i < from._kitClocks.Length; i++)
                    if (from._kitClocks[i] != null)
                        Carry(nameof(_kitClocks), CopyInto(from._kitClocks[i], _kitClocks[i], Do(nameof(_kitClocks))));
                if (from._kitSkillSince != null)
                    Carry(nameof(_kitSkillSince), CopyArray(from._kitSkillSince, _kitSkillSince, Do(nameof(_kitSkillSince))));
                if (from._skillSince != null)
                    Carry(nameof(_skillSince), CopyArray(from._skillSince, _skillSince, Do(nameof(_skillSince))));
                // The floor below's result noted where the floor began, with the hero where it stood (NoteFloorStart).
                NoteFloorStart();
            }

            private void Carry(string name, bool differed)
            {
                if (differed && !Carried.Contains(name))
                    Carried.Add(name);
            }

            // A simulation object's fields by value (its own types, holding numbers only); whether they differed.
            private static bool CopyInto(object from, object into, bool copy)
            {
                if (GraphDiff.Compare(from, into, 1).Count == 0)
                    return false;
                for (Type t = from.GetType(); copy && t != null && t != typeof(object); t = t.BaseType)
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    {
                        object value = f.GetValue(from);
                        if (f.FieldType.IsValueType)
                            f.SetValue(into, value);
                        else
                            CopyInto(value, f.GetValue(into), true);
                    }
                return true;
            }

            private static bool CopyArray(float[] from, float[] into, bool copy)
            {
                if (GraphDiff.Compare(from, into, 1).Count == 0)
                    return false;
                if (copy)
                    Array.Copy(from, into, from.Length);
                return true;
            }
        }
    }
}
