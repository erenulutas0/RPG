using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/63's weapon roster measured (section 9): each hero's own weapon kept to that hero and the shared pool - the
    // Daggers, the Magma Mortar and the Forge Bow - for both (FoundryLevers.WeaponRoster, DescentSimulation.WeaponRoster.cs)
    // against the shipped catalogue, every playing cohort and both heroes down the whole climb (floors 1-3 and the finale),
    // with human hands, on the exploration seeds 1-2000 only (docs/56 rule 1: no confirmation block is spent here). Each
    // option plays the same seeds as `shipped`, so every row reads against today:
    //
    // - completion by cohort (the finale walked out of), the change in points against `shipped` (paired, docs/56's read:
    //   Tools/BalanceRule/paired_bootstrap.py reads weapon-roster.csv for the bootstrap CI);
    // - each weapon's pick rate (runs that took it; offers that showed it as a new weapon, and of those runs the share that
    //   took it) and damage share (of the weapons' damage, in the runs that held it and over all runs), and the climb's
    //   kills by weapon, so no weapon dominates unseen;
    // - the decomposition: `exclusive` (each hero's own kept to it, no new weapon: the Vanguard holds the Sword and the
    //   Daggers, Ilya the Staff and the Daggers) and `open` (all five weapons for both heroes, no exclusivity), and the A/A
    //   probe from floor 1 (`aa-f1`: the shipped game with one unread draw of the pilot's dice).
    // - phase 2 (docs/63 section 13): the lead's two candidates, `p2-c2` (a second shared crowd weapon, the Cinder Saw) and
    //   `p2-c1` (the crowd-weapon guarantee), and both (`p2-c1c2`), each beside c-mortar15's Mortar; each hero's own weapon's
    //   share of its damage (Ilya's Staff must stay her main damage) and the runs that held a crowd weapon.
    // - the floor fixes of 2026-12-04 (FloorFixesBefore, below): `pit-lane-before` puts the game before them back on the
    //   same seeds - the pit's warning kept through a stop, the Regent's lane round at both ends - and `pit-before` and
    //   `lane-before` each part alone; paired_bootstrap.py reads them flipped, shipped minus before.
    // - the fairness bundle of 2026-12-05 (FairnessBefore, below): `fair-before` puts the game before it back on the same
    //   seeds - skill 1's cooldown running through the boss's reveal, the forge's frozen horde striking on - and
    //   `skill1-before` and `forge-before` each part alone; paired_bootstrap.py reads them flipped, shipped minus before.
    //
    // Since the switch (docs/63 section 15) `shipped` is the roster as it ships - the crowd-weapon guarantee, the Magma
    // Mortar as built and the Cinder Saw striking 8, `p3-saw8` run for run - and `legacy` the open catalogue every hero drew
    // from before (the Sword, the Staff and the Daggers for both heroes, no guarantee: `shipped` before the switch). Read
    // the options against `legacy` for what `shipped` meant in sections 9-14; every phase-1 and phase-2 option turns the
    // guarantee off unless it names it, so each still reads the runs it read.
    //
    // Since the roster's companions shipped with it (docs/63 section 18.6) `shipped` was the roster with C4 and C5a - floor
    // 1's Forge Warden at share 10 with its slam and its hammer x 8.5 / 10, floor 2's Glass Regent at share 11 with its lane
    // and its rod x 7 / 11 (`c4~f2=11:blow:weapon` run for run) - and since docs/82 section 9.7 it is the roster with that
    // section's softer gates and floor 1's softer pit, as the floor assets carry them; `roster-pre-c4` is the
    // roster before both (`shipped` of sections 15-18: the gates as the open catalogue measured them, DescentSimulation's
    // GatesBeforeC4), `aa-f1-pre-c4` its A/A. `c4` is still C4 alone (`roster-pre-c4~f1=10:blow:weapon`, the Regent at 7
    // unscaled), `legacy` the open catalogue with its own gates (8.5 and 7, unscaled), and every option written before
    // section 18.6 plays those gates too (Before), so sections 9-18's reads replay by their names but `shipped`'s and
    // `aa-f1`'s, which read as `roster-pre-c4` and `aa-f1-pre-c4`. The floor fixes' options (`pit-lane-before` and its two
    // halves) are the shipped game with the fixes undone, whatever it ships.
    //
    // Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~WeaponRosterResearch"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; the probe refuses a seed past 2000 unless
    // ROSTER_CONFIRM names the fresh block it reads, "<first>-<last>", for one candidate beside `shipped` and the A/A),
    // FOUNDRY_PARALLEL (the processors), FOUNDRY_OUT (the repository's TestResults), FOUNDRY_REALISM (typical; slow;
    // frame-perfect for none), ROSTER_OPTIONS (comma separated option keys; legacy,shipped by default, "all" for every one;
    // a key may change a phase-2 candidate's numbers, "p2-c2~saw=5/0.2/2.5~mortar=30", a gate boss's share,
    // "shipped~f1=10", or turn the shared weapons' evolutions on, "shipped~evo", or build on section 17.8's C4, "c4~f2=11:blow:weapon",
    // see Named),
    // ROSTER_COHORTS (comma separated cohort names; careful, standing, first-card, clumsy, auto-farmer). Writes
    // weapon-roster.md and weapon-roster.csv (a row a run), rewritten after each option.
    //
    // docs/63 section 16 (2026-11-25), the roster's companions: the report and the CSV also hold each gate boss's fight on
    // floors 1-3 (the Forge Warden, the Glass Regent, Rootmother Myrr: FoundryResult.WardenSeconds) and floor 1's
    // evolutions as the V0.1 gate's synergy row reads them; FOUNDRY_REALISM=frame-perfect with the careful cohort plays the
    // gate's own pilot (FoundryBatch.Shipped(), whose floor 1 is foundry-gate.md's batch run for run).
    [Explicit("docs/63's measurement: run it by name.")]
    public sealed class WeaponRosterResearch
    {
        // The six hero weapons in the scene's order (CombatSetup._weapons, then _rosterWeapons; phase 2 added the Cinder Saw).
        private static readonly string[] WeaponIds =
        {
            DescentSimulation.SwordId, DescentSimulation.StaffId, DescentSimulation.DaggersId, WeaponRoster.MagmaMortarId,
            WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId
        };

        private static readonly string[] Short = { "sword", "staff", "daggers", "mortar", "bow", "saw" };

        // The bases a change is read against: `shipped`, and `legacy` - the catalogue `shipped` was before the switch
        // (docs/63 section 15) - when it was run. A confirmation may read either beside its one candidate. docs/63 section 18:
        // `c4` too, section 17.8's confirmed Warden that ships with the roster, the base a floor-2 candidate named on it
        // ("c4~f2=11:blow:weapon") is read against; and since section 18.6 `roster-pre-c4`, the roster before C4 and C5a
        // (`shipped` until then), the base sections 15-18 read their candidates against.
        private static readonly string[] Bases = { "shipped", "legacy", "c4", "roster-pre-c4" };

        // docs/63 section 17.8's C4, confirmed on 19201-22400 and shipped with the roster: floor 1's Forge Warden at share 10,
        // its slam and its hammer by 8.5 / 10, on the roster before it (the Glass Regent at 7, unscaled). `c4` plays it
        // through the same parse, so it is this option run for run - `shipped~f1=10:blow:weapon` as sections 17 and 18 read it.
        private const string C4Key = "roster-pre-c4~f1=10:blow:weapon";

        private sealed class Option
        {
            public string Key;
            public string What;
            public Action<DescentSimulation.FoundryLevers> Set = _ => { };
        }

        // A copy of a shipped weapon with its numbers changed, for a candidate.
        private static DescentSimulation.HeroWeapon Tuned(DescentSimulation.HeroWeapon weapon, Action<DescentSimulation.HeroWeapon> set)
        {
            DescentSimulation.HeroWeapon copy = weapon.Copy();
            set(copy);
            return copy;
        }

        private static IEnumerable<Option> Options()
        {
            yield return new Option
            {
                Key = "shipped",
                What = "the shipped game: the roster (section 15: the crowd-weapon guarantee, the Magma Mortar as built (34 / 1.8 s, blast 2.5) and the Cinder Saw striking 8 every 0.2 s within 2.0, `p3-saw8`) with docs/82 section 9.7's gates - floor 1's Forge Warden at share 15, its slam and its hammer x 0.4; floor 2's Glass Regent at 13.5, its lane and its rod x 0.36; floor 3's Rootmother Myrr at 7.2, her roots and her hook x 0.46 - and floor 1's pit at half its harm (`c4~f2=11:blow:weapon` was `shipped` from docs/63 section 18.6 until then)"
            };
            yield return new Option
            {
                Key = "legacy",
                What = "the open catalogue before the switch: the Sword, the Staff and the Daggers for both heroes, no guarantee (FoundryLevers.WeaponRoster and CrowdWeaponGuarantee off), the Forge Warden at 8.5 and the Glass Regent at 7, unscaled (DescentSimulation.LegacyLevers; `shipped` before docs/63 section 15)",
                Set = Legacy
            };
            yield return new Option
            {
                Key = "aa-f1", What = "A/A: the shipped game, one unread draw of the pilot's dice on entering floor 1",
                Set = l => l.NudgeFloor = 1
            };
            // docs/63 section 18.6: the roster before C4 and C5a - `shipped` of sections 15-18, `p3-saw8` run for run - and
            // its A/A, so the reads made before it replay by name.
            yield return new Option
            {
                Key = "roster-pre-c4",
                What = "the roster as docs/63 section 15 shipped it, before C4 and C5a: the crowd-weapon guarantee, the Mortar as built and the Saw striking 8 (`p3-saw8`), the Forge Warden at 8.5 and the Glass Regent at 7, unscaled (GatesBeforeC4; `shipped` of sections 15-18), run for run",
                Set = Before(_ => { })
            };
            yield return new Option
            {
                Key = "aa-f1-pre-c4", What = "A/A: the roster before C4 and C5a (`roster-pre-c4`), one unread draw of the pilot's dice on entering floor 1 (`aa-f1` of sections 15-18)",
                Set = Before(l => l.NudgeFloor = 1)
            };
            // docs/63 section 18: the base a floor-2 candidate is read against (Named's lambda runs only as a run is set up,
            // so Options() does not call itself).
            yield return new Option
            {
                Key = "c4",
                What = "C4 (docs/63 17.8, confirmed on 19201-22400, shipped with the roster until docs/82): floor 1's Forge Warden at share 10, its slam and its hammer x 8.5 / 10, the Glass Regent at 7 unscaled - `" + C4Key + "` (`shipped~f1=10:blow:weapon` as sections 17-18 read it), run for run",
                Set = l => Named(C4Key).Set(l)
            };
            // Phase 1's readings (docs/63 section 9) keep their pool - the five weapons, the Mortar at 2.5 every 1.8 s, no Cinder
            // Saw (PhaseOne) - so they read the same runs they read on 2026-11-23 whatever phase 2 adds to RosterWeapons.
            yield return new Option
            {
                Key = "roster", What = "docs/63's roster as built in phase 1: each hero's own weapon its alone (Vanguard Sword, Ilya Staff), the Daggers, the Magma Mortar (34 / 1.8 s, reach 4, blast 2.5 at full damage) and the Forge Bow (25 / 1.2 s, reach 5, a crit every 4th) shared",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne();
                })
            };
            yield return new Option
            {
                Key = "exclusive", What = "decomposition: each hero's own weapon its alone and no new weapon (Vanguard: Sword + Daggers; Ilya: Staff + Daggers)",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = DescentSimulation.WeaponCatalogue();
                })
            };
            yield return new Option
            {
                Key = "open", What = "decomposition: all five weapons for both heroes, no exclusivity (the new weapons added to today's catalogue)",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne();
                    l.RosterSignatureIds = new string[0];
                })
            };
            yield return new Option
            {
                Key = "roster-no-bow", What = "decomposition: the roster without the Forge Bow",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne().Where(w => w.Id != WeaponRoster.ForgeBowId).ToArray();
                })
            };
            yield return new Option
            {
                Key = "roster-no-mortar", What = "decomposition: the roster without the Magma Mortar",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne().Where(w => w.Id != WeaponRoster.MagmaMortarId).ToArray();
                })
            };
            // Candidates (exploration only), one design reason written before the read (docs/63 section 9): under the roster
            // the Staff is Ilya's alone, and in today's runs it deals about two thirds of the Vanguard's weapon damage (seeds
            // 1-20's probe: 65 %); the shared pool's area weapon has to carry that job for the Vanguard. The Staff covers
            // 24 / 1.1 s x 75 % over a 3.5 circle, about 200 (damage a second times the circle's squared radius); the Mortar
            // as built 34 / 1.8 s x 100 % over 2.5, about 118. `c-blast3` widens the blast to 3.0 (170); `c-mortar15` also
            // fires every 1.5 s (204, the Staff's output at a slower, heavier cadence).
            foreach ((string key, string what, float radius, float interval) in new[]
                     {
                         ("c-blast3", "the roster with the Mortar's blast at 3.0 (area output about 170 against the Staff's 200)", 3f, 1.8f),
                         ("c-mortar15", "the roster with the Mortar's blast at 3.0 every 1.5 s (area output about 204: the Staff's, heavier and slower)", 3f, 1.5f)
                     })
            {
                float r = radius, s = interval;
                yield return new Option
                {
                    Key = key, What = what,
                    Set = Before(l =>
                    {
                        NoGuarantee(l);
                        l.RosterPool = MortarAt(r, s, PhaseOne());
                    })
                };
            }
            // Read after `roster` (seeds 1-2000): the Vanguard's runs that were offered the Mortar and passed it completed 2 %,
            // those that took it 53 % - its Sword, the Daggers and the Bow hold no crowd. Two readings of that, written before
            // their read: `pref-area` is the roster as built with a pilot that, when it takes a new weapon, takes the area weapon
            // first (the card order is otherwise the cohort's own; the first-card cohort, which scores nothing, is unchanged):
            // how much of the cost is the autopilot passing the only crowd weapon, which a player on a horde floor would not.
            // `c-sweep` gives the Vanguard's own Sword the crowd: the sweep FoundryBatch.SwordLevers measured in 2026-11-04's
            // research (every enemy within 2.5 of the hero takes 60 %, reach 2.5) - a signature that carries its hero, as Ilya's
            // Staff carries Ilya; simulation only (the scene's Sword is not reshaped). `c-sweep-m15` adds c-mortar15's Mortar.
            yield return new Option
            {
                Key = "pref-area", What = "the roster as built, the pilot taking the area weapon (the Magma Mortar) first among new weapons",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne();
                    AutopilotCohort cohort = l.Cohort;
                    l.Picker = (pick, upgrades) => AreaFirst(cohort, pick, upgrades);
                })
            };
            yield return new Option
            {
                Key = "c-sweep", What = "the roster as built with the Vanguard's Sword sweeping (every enemy within 2.5 of the hero takes 60 %, reach 2.5)",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = PhaseOne();
                    Sweep(l);
                })
            };
            yield return new Option
            {
                Key = "c-sweep-m15", What = "c-sweep with c-mortar15's Mortar (blast 3.0 every 1.5 s)",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = MortarAt(3f, 1.5f, PhaseOne());
                    Sweep(l);
                })
            };

            // Phase 2 (docs/63 section 13, 2026-11-23): the lead's two candidates of section 10, both on c-mortar15's Mortar
            // (blast 3.0 every 1.5 s), each with its design reason written before its read. The roster failed because the
            // Vanguard's runs that never hold the Mortar - 43 % of them - finish 2 %: its Sword, the Daggers and the Bow hold no
            // crowd, and the Staff that held it today is Ilya's alone.
            // - `p2-c2` removes that failure by the pool's shape: a second shared crowd weapon, the Cinder Saw (an aura round
            //   the hero, docs/40 section 5.2's 5 every 0.2 s within 2 units), so two of the Vanguard's four shared choices
            //   hold a crowd and a run that passes one is still likely to take the other.
            // - `p2-c1` removes it by a rule: UpgradeService's crowd-weapon guarantee (while a hero holds no crowd weapon and a
            //   slot is free, every new-weapon card is one), so the first new weapon the Vanguard takes holds a crowd; Ilya's
            //   Staff already does, so Ilya is untouched. The pool is phase 1's five, the Mortar at c-mortar15.
            // - `p2-c1c2` both: the guarantee picks between two crowd weapons.
            yield return new Option
            {
                Key = "p2-c2", What = "C2: the roster with c-mortar15's Mortar (blast 3.0 every 1.5 s) and the Cinder Saw (an aura: 5 every 0.2 s to every enemy within 2 of the hero) shared",
                Set = Before(l =>
                {
                    NoGuarantee(l);
                    l.RosterPool = MortarAt(3f, 1.5f, PhaseTwoSaw());
                })
            };
            yield return new Option
            {
                Key = "p2-c1", What = "C1: phase 1's roster with c-mortar15's Mortar and the crowd-weapon guarantee (no Saw)",
                Set = Before(l =>
                {
                    l.WeaponRoster = true;
                    l.RosterPool = MortarAt(3f, 1.5f, PhaseOne());
                    l.CrowdWeaponGuarantee = true;
                })
            };
            yield return new Option
            {
                Key = "p2-c1c2", What = "C1 + C2: the roster with c-mortar15's Mortar and the Cinder Saw, and the crowd-weapon guarantee",
                Set = Before(l =>
                {
                    l.WeaponRoster = true;
                    l.RosterPool = MortarAt(3f, 1.5f, PhaseTwoSaw());
                    l.CrowdWeaponGuarantee = true;
                })
            };
            foreach (Option next in NextCandidates())
                yield return next;
            foreach (Option before in FloorFixesBefore())
                yield return before;
            foreach (Option before in FairnessBefore())
                yield return before;
        }

        // The fairness bundle of 2026-12-05 (docs/21; docs/57 section 14.12), shipped since and on from floor 1: the boss's
        // reveal holds skill 1's cooldown as it holds skills 2 and 3 (AbilityRuntime.Tick's held), and the horde the forge
        // holds frozen holds its strikes through the pick and the advance delay's second after it (HordeRule.HoldsStrike).
        // Each option puts the game before them back on the same seeds through research levers that are off by default, so
        // `shipped` against it reads the bundle paired (paired_bootstrap.py flips it: shipped minus before). `fair-before`
        // is both; `skill1-before` and `forge-before` one each, for the decomposition.
        private static IEnumerable<Option> FairnessBefore()
        {
            yield return new Option
            {
                Key = "fair-before",
                What = "the game before 2026-12-05's fairness bundle: skill 1's cooldown running through the boss's reveal, the forge's frozen horde striking on",
                Set = l =>
                {
                    l.SkillOneThroughReveal = true;
                    l.FrozenHordeStrikes = true;
                }
            };
            yield return new Option
            {
                Key = "skill1-before", What = "skill 1's cooldown running through the boss's reveal, as before 2026-12-05 (the forge as shipped)",
                Set = l => l.SkillOneThroughReveal = true
            };
            yield return new Option
            {
                Key = "forge-before", What = "the forge's frozen horde striking on, as before 2026-12-05 (skill 1 as shipped)",
                Set = l => l.FrozenHordeStrikes = true
            };
        }

        // The floor fixes of 2026-12-04 (docs/21; the rules in docs/48 section 4 and docs/50 section 6), shipped since and on
        // from floor 1: the pit's warning starts over, whole, after a stop that fell inside it (PitEruptionClock.Stop), and
        // the Glass Regent's lane is square at both ends, as its stripe is drawn (RegentRule.InLane). Each option puts the
        // game before them back on the same seeds through research levers that are off by default, so `shipped` against it
        // reads the fixes paired (paired_bootstrap.py flips it: shipped minus before). `pit-lane-before` is both; `pit-before`
        // and `lane-before` one each, for the decomposition.
        private static IEnumerable<Option> FloorFixesBefore()
        {
            yield return new Option
            {
                Key = "pit-lane-before",
                What = "the game before 2026-12-04's floor fixes: the pit's warning kept through a stop, the Regent's lane round at both ends",
                Set = l =>
                {
                    l.PitWarningHeldThroughStop = true;
                    l.RegentLaneRoundEnds = true;
                }
            };
            yield return new Option
            {
                Key = "pit-before", What = "the pit's warning kept through a stop, as before 2026-12-04 (the Regent's lane as shipped)",
                Set = l => l.PitWarningHeldThroughStop = true
            };
            yield return new Option
            {
                Key = "lane-before", What = "the Regent's lane round at both ends, as before 2026-12-04 (the pit as shipped)",
                Set = l => l.RegentLaneRoundEnds = true
            };
        }

        // An option by its key: one of Options(), or - for exploring a candidate's numbers on the exploration seeds - a base
        // option with the Cinder Saw's or the Mortar's numbers changed, "<base>~saw=<damage>/<interval>/<radius>",
        // "<base>~blast=<radius>/<interval>" and "<base>~mortar=<damage>", applied in order (for example
        // "p2-c2~saw=5/0.2/2.5~mortar=30"). "<base>~warden-f3" puts the Forge Warden back at floor 3's gate
        // (FoundryLevers.GloamWarden), as every read before Rootmother Myrr shipped (docs/64 section 16) played it, so a
        // block read then - section 14's confirmation, main 8921a7b1 - can be read again run for run ("p3-saw8~warden-f3",
        // "shipped~warden-f3"). docs/63 section 16: "<base>~f1=<share>", "~f2=<share>" and "~f3=<share>" set the gate
        // bosses' health shares - the Forge Warden's on floor 1, the Glass Regent's on floor 2, Rootmother Myrr's on floor 3
        // ("shipped~f1=10~f2=9.5") - and "<base>~evo" turns the shared weapons' evolutions on (FoundryLevers.RosterEvolutions).
        // docs/63 section 17: ":blow" after a share scales that boss's blow by the shipped share over the new one
        // ("shipped~f1=11.5:blow~f2=11:blow", the cost-neutral fight), ":blow=<scale>" names a scale (GateShare).
        // docs/63 section 18: `c4` (17.8's C4) is a base like `shipped`, so a floor-2 candidate on top of it is
        // "c4~f2=11:blow:weapon" - `roster-pre-c4~f1=10:blow:weapon~f2=11:blow:weapon` run for run - read against `c4`.
        // Since section 18.6 sections 15-18's `shipped~...` options read as "roster-pre-c4~..." (17's C2
        // "roster-pre-c4~f1=10:blow", its C3 "roster-pre-c4~f1=11.5:blow:weapon~f2=11:blow:weapon").
        private static Option Named(string key)
        {
            Option known = Options().FirstOrDefault(o => o.Key == key);
            if (known != null)
                return known;
            string[] parts = key.Split('~');
            Option baseOption = Options().FirstOrDefault(o => o.Key == parts[0]);
            if (baseOption == null || parts.Length < 2)
                throw new ArgumentException($"No option {key}.");
            var changes = new List<Action<DescentSimulation.FoundryLevers>>();
            var what = new StringBuilder(baseOption.What);
            for (int i = 1; i < parts.Length; i++)
            {
                // docs/63 section 17: a gate boss's share with its blow, "f1=11.5:blow" (the blow by the shipped share over this
                // one: the cost-neutral fight), "f1=11.5:blow=0.8" or "f1=11.5:blow=8.5/11.5" (a scale named, or as a ratio).
                if (GateShare(key, parts[i], changes, what))
                    continue;
                string[] pair = parts[i].Split('=');
                // docs/63 section 16: "~evo" for the shared weapons' evolutions as designed, "~evo=force/precision/tempo" with
                // the tomes the Mortar, the Bow and the Saw evolve with named (the 1-200 probe's first pairing), "none" for a
                // weapon left without one ("~evo=none/precision/tempo").
                if (pair[0] == "evo")
                {
                    string[] tomes = pair.Length == 2 ? pair[1].Split('/').Select(t => t == "none" ? null : "tome_" + t).ToArray() : null;
                    if (tomes != null && (tomes.Length != 3 || tomes.Any(t => t != null && DescentSimulation.Tomes().All(known => known.Id != t))))
                        throw new ArgumentException($"Option {key}: {parts[i]} names three tomes, the Mortar's, the Bow's and the Saw's.");
                    changes.Add(l =>
                    {
                        l.RosterEvolutions = true;
                        l.RosterEvolutionTomeIds = tomes;
                    });
                    what.Append("; the shared weapons' evolutions (Magma Eruption with " + (tomes != null ? tomes[0] ?? "none" : "Reach") +
                                ", Shatter Arrow with " + (tomes != null ? tomes[1] ?? "none" : "Precision") + ", Spark Shower with " +
                                (tomes != null ? tomes[2] ?? "none" : "Tempo") + ")");
                    continue;
                }
                float[] n = pair.Length == 2
                    ? pair[1].Split('/').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray()
                    : new float[0];
                if (pair[0] == "saw" && n.Length == 3)
                {
                    float d = n[0], s = n[1], r = n[2];
                    changes.Add(l => l.RosterPool = SawAt(d, s, r, l.RosterPool ?? DescentSimulation.RosterWeapons()));
                    what.Append(string.Format(CultureInfo.InvariantCulture, "; the Saw at {0} every {1} s within {2}", d, s, r));
                }
                else if (pair[0] == "blast" && n.Length == 2)
                {
                    float r = n[0], s = n[1];
                    changes.Add(l => l.RosterPool = MortarAt(r, s, l.RosterPool ?? DescentSimulation.RosterWeapons()));
                    what.Append(string.Format(CultureInfo.InvariantCulture, "; the Mortar's blast {0} every {1} s", r, s));
                }
                else if (pair[0] == "warden-f3" && pair.Length == 1)
                {
                    changes.Add(l => l.GloamWarden = true);
                    what.Append("; the Forge Warden at floor 3's gate (GloamWarden, every read before 2026-11-25's Myrr)");
                }
                else if (pair[0] == "mortar" && n.Length == 1)
                {
                    float d = n[0];
                    changes.Add(l => l.RosterPool = (l.RosterPool ?? DescentSimulation.RosterWeapons())
                        .Select(w => w.Id == WeaponRoster.MagmaMortarId ? Tuned(w, m => m.Damage = d) : w).ToArray());
                    what.Append(string.Format(CultureInfo.InvariantCulture, "; the Mortar's damage {0}", d));
                }
                // docs/63 section 16: Magma Eruption's tiers scaled (with "~evo"), for Ilya's guard: "shipped~evo~mortarevo=0.5".
                else if (pair[0] == "mortarevo" && n.Length == 1 && n[0] > 0f)
                {
                    float scale = n[0];
                    changes.Add(l => l.RosterEvolutionMortarScale = scale);
                    what.Append(string.Format(CultureInfo.InvariantCulture, "; Magma Eruption's tiers x{0}", scale));
                }
                else
                {
                    throw new ArgumentException($"Option {key}: {parts[i]} is not saw=D/I/R, blast=R/I, mortar=D, warden-f3, f1=S[:blow[=B]][:weapon[=W]] (f2, f3 alike) or evo.");
                }
            }
            return new Option
            {
                Key = key, What = what.ToString(),
                Set = l =>
                {
                    baseOption.Set(l);
                    foreach (Action<DescentSimulation.FoundryLevers> change in changes)
                        change(l);
                }
            };
        }

        // docs/63 sections 16 and 17: "f1=<share>", "f2=<share>" or "f3=<share>" - the Forge Warden's health share on floor 1
        // (WardenHealthShare), the Glass Regent's on floor 2 (RegentHealthShare), Rootmother Myrr's on floor 3
        // (MyrrHealthShare) - and after it, section 17's cost-neutral fight, ":blow" for the boss's blow (WardenBlowScale,
        // RegentBlowScale, MyrrBlowScale: the slam, the lane, the roots) scaled by the measured share over the new one, or
        // ":blow=<scale>" and ":blow=<a>/<b>" for a scale named; section 17.3's ":weapon" the same for the boss's own weapon
        // (WardenWeaponScale, RegentWeaponScale, MyrrWeaponScale: the hammer, the rod, the hook; the scene's
        // FloorDefinition.FoundryGateWeaponScale). The measured share is the one the open catalogue's fight was measured at
        // and the roster first shipped (`shipped` of sections 16-18): WardenRule.GateHealthShare 8.5, FloorTwoRegentShare 7,
        // FloorThreeMyrrShare 4.7 - so "~f1=10:blow:weapon" is C4's 0.85 and "~f2=11:blow:weapon" C5a's 7 / 11 on any base.
        // A scale not named is 1 on any base, the boss docs/63's reads named: the floors' own scales are docs/82's, for their own
        // shares.
        // False for any other part.
        private static bool GateShare(string key, string part, List<Action<DescentSimulation.FoundryLevers>> changes, StringBuilder what)
        {
            string[] segments = part.Split(':');
            string[] head = segments[0].Split('=');
            if (head.Length != 2 || (head[0] != "f1" && head[0] != "f2" && head[0] != "f3"))
                return false;
            string floor = head[0];
            if (!float.TryParse(head[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float share) || !(share > 0f))
                throw new ArgumentException($"Option {key}: {part} names no share above 0.");
            float measured = floor == "f1" ? WardenRule.GateHealthShare
                : floor == "f2" ? DescentSimulation.FloorTwoRegentShare
                : DescentSimulation.FloorThreeMyrrShare;
            float blow = 1f, weapon = 1f;
            for (int s = 1; s < segments.Length; s++)
            {
                string[] pair = segments[s].Split('=');
                if ((pair[0] != "blow" && pair[0] != "weapon") || pair.Length > 2)
                    throw new ArgumentException($"Option {key}: {segments[s]} is not blow or weapon, =<scale> or =<a>/<b>.");
                float scale = measured / share;
                if (pair.Length == 2)
                {
                    float[] n = pair[1].Split('/').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                    scale = n.Length == 1 ? n[0] : n.Length == 2 ? n[0] / n[1] : float.NaN;
                }
                if (!(scale > 0f) || float.IsInfinity(scale))
                    throw new ArgumentException($"Option {key}: {segments[s]} names no scale above 0.");
                if (pair[0] == "blow")
                    blow = scale;
                else
                    weapon = scale;
            }
            changes.Add(l =>
            {
                if (floor == "f1")
                {
                    l.WardenHealthShare = share;
                    l.WardenBlowScale = blow;
                    l.WardenWeaponScale = weapon;
                }
                else if (floor == "f2")
                {
                    l.RegentHealthShare = share;
                    l.RegentBlowScale = blow;
                    l.RegentWeaponScale = weapon;
                }
                else
                {
                    l.MyrrHealthShare = share;
                    l.MyrrBlowScale = blow;
                    l.MyrrWeaponScale = weapon;
                }
            });
            what.Append(string.Format(CultureInfo.InvariantCulture, "; floor {0}'s gate boss at share {1}", floor.Substring(1), share));
            if (blow != 1f)
                what.Append(string.Format(CultureInfo.InvariantCulture, ", its blow x{0:0.000}", blow));
            if (weapon != 1f)
                what.Append(string.Format(CultureInfo.InvariantCulture, ", its own weapon x{0:0.000}", weapon));
            return true;
        }

        // Phase 2's next candidate (docs/63 section 13.6), written after the 1-200 probes and before its 1-2000 read: one
        // Mortar cannot serve both heroes - strong enough for the Vanguard it out-deals Ilya's Staff where it is held, weak
        // enough for her Staff it leaves the Vanguard short - while the Saw's circle round the hero serves the hero who
        // stands in the crowd (at 2.0 it barely touches Ilya's Staff). So: the guarantee, the Mortar as built (phase 1's
        // 2.5 every 1.8 s, which leaves Ilya's Staff first), and the Saw striking harder within the same 2.0 - harder rather
        // than wider, since widening it to 2.5 brought it level with her Staff. `p3-saw8` and `p3-saw10` are the same
        // settings as the 1-2000 read's "p2-c1c2~blast=2.5/1.8~saw=8/0.2/2" and "...~saw=10/0.2/2".
        private static IEnumerable<Option> NextCandidates()
        {
            foreach (float damage in new[] { 8f, 10f })
            {
                float d = damage;
                yield return new Option
                {
                    Key = "p3-saw" + d.ToString(CultureInfo.InvariantCulture),
                    What = string.Format(CultureInfo.InvariantCulture,
                        "C1 + C2 with the Mortar as built (2.5 every 1.8 s) and the Saw {0} every 0.2 s within 2.0", d),
                    Set = Before(l => DescentSimulation.SawCandidate(l, d))
                };
            }
        }

        // Phase 2's read pool: the six hero weapons with the Cinder Saw at the numbers C2 was read at (docs/40's 5 every 0.2 s
        // within 2.0), so p2-c2 and p2-c1c2 read what they read whatever the asset's Saw becomes.
        private static DescentSimulation.HeroWeapon[] PhaseTwoSaw() => SawAt(5f, .2f, 2f, DescentSimulation.RosterWeapons());

        // Phase 1's pool (docs/63 section 7): the five hero weapons, the Magma Mortar at its phase-1 numbers (blast 2.5 every
        // 1.8 s), no Cinder Saw.
        private static DescentSimulation.HeroWeapon[] PhaseOne() =>
            MortarAt(2.5f, 1.8f, DescentSimulation.RosterWeapons().Where(w => w.Id != WeaponRoster.CinderSawId).ToArray());

        private static DescentSimulation.HeroWeapon[] MortarAt(float radius, float interval, DescentSimulation.HeroWeapon[] pool) =>
            DescentSimulation.MortarAt(radius, interval, pool);

        // A pool with the Cinder Saw's numbers changed (exploration of its numbers only).
        private static DescentSimulation.HeroWeapon[] SawAt(float damage, float interval, float radius, DescentSimulation.HeroWeapon[] pool) =>
            DescentSimulation.SawAt(damage, interval, radius, pool);

        // The open catalogue before the switch, with the gates it was measured with (DescentSimulation.LegacyLevers' levers):
        // `legacy`.
        private static void Legacy(DescentSimulation.FoundryLevers levers)
        {
            levers.WeaponRoster = false;
            levers.CrowdWeaponGuarantee = false;
            DescentSimulation.GatesBeforeC4(levers);
        }

        // An option written before C4 and C5a shipped with the roster (docs/63 section 18.6): it plays the gates of floors 1
        // and 2 as they were then (DescentSimulation.GatesBeforeC4: the Forge Warden at 8.5, the Glass Regent at 7, both
        // unscaled), and then its own levers, so it reads the runs it read. A gate share named after it ("~f1=10:blow")
        // still sets its floor's boss.
        private static Action<DescentSimulation.FoundryLevers> Before(Action<DescentSimulation.FoundryLevers> set) => l =>
        {
            DescentSimulation.GatesBeforeC4(l);
            set(l);
        };

        // The roster without the crowd-weapon guarantee, as phase 1 and phase 2's C2 read it while the guarantee was off by
        // default (docs/63 sections 9 and 13): every option that does not name the guarantee starts here, so it reads the
        // runs it read before the switch turned the guarantee on.
        private static void NoGuarantee(DescentSimulation.FoundryLevers levers)
        {
            levers.WeaponRoster = true;
            levers.CrowdWeaponGuarantee = false;
        }

        // FoundryBatch.SwordLevers' "Sweep 2.5 round the hero, 60%".
        private static void Sweep(DescentSimulation.FoundryLevers levers)
        {
            levers.SwordReach = 2.5f;
            levers.SwordSweepRadius = 2.5f;
            levers.SwordSweepShare = .6f;
        }

        // The cohort's own pick (AutopilotCohort.Pick); when that is a new weapon and the offer also shows the Mortar as one,
        // the Mortar instead.
        private static int AreaFirst(AutopilotCohort cohort, DescentSimulation.FoundryPick pick, UpgradeService upgrades)
        {
            int own = cohort.Pick(pick.Offer, pick.Low, upgrades);
            if (pick.Offer.Choices[own].Category != OfferCategory.NewWeapon)
                return own;
            for (int i = 0; i < pick.Offer.Choices.Count; i++)
            {
                UpgradeOption card = pick.Offer.Choices[i];
                if (card.Category == OfferCategory.NewWeapon && card.Id == WeaponRoster.MagmaMortarId)
                    return i;
            }
            return own;
        }

        private sealed class RunRead
        {
            public string Option;
            public string Cohort;
            public string Hero;
            public int Seed;
            public string[] Outcomes = new string[4];
            public bool Completed;
            public int FloorsCleared;
            public int DiedOn;
            public float Seconds;
            // Per weapon (WeaponIds' order): held at any point of the climb, the floor it was first held on (1-4, 0 never),
            // the offers that showed it as a new weapon, and the damage it dealt over the climb.
            public bool[] Held = new bool[WeaponIds.Length];
            public int[] FirstFloor = new int[WeaponIds.Length];
            public int[] Offered = new int[WeaponIds.Length];
            public float[] Dealt = new float[WeaponIds.Length];
            public int[] Kills = new int[WeaponIds.Length];
            public int WeaponsAtEnd;
            public int WeaponsAfterFloorOne;
            // docs/63 section 16: each gate boss's own fight on floors 1-3 (FoundryResult.WardenSeconds, from walking out of
            // the gate to its fall; -1 where it never fell), and the floor each weapon evolved by (1-4, 0 never). Floor 1's
            // evolution and its procs' kills, as the V0.1 gate's synergy row reads them (FoundryGate.SynergyRow).
            public float[] Gate = { -1f, -1f, -1f };
            public int[] EvolvedFloor = new int[WeaponIds.Length];
            public bool FloorOneCleared;
            public bool FloorOneEvolved;
            public int FloorOneProcKills;
            // docs/63 section 17: each gate fight on floors 1-3 as the hero stood in it - whether the boss walked out on it,
            // its health as it did (a share of its maximum), whether it died there and to what, and what it lost there by
            // source, each a share of its maximum at the gate: the boss's blow (the slam, the lane, the roots), the boss's
            // own weapon, the horde, the pit and the escort (floor 2's and 3's two Mites).
            public bool[] GateReached = new bool[3];
            public float[] GateHealth = new float[3];
            public bool[] GateDied = new bool[3];
            public string[] GateKiller = new string[3];
            public float[][] GateTaken = { new float[GateHarms.Length], new float[GateHarms.Length], new float[GateHarms.Length] };
            // The fairness bundle of 2026-12-05 (FairnessBefore), over the climb: the seconds of the boss's reveals that found
            // skill 1 cooling (held since; run off its cooldown before), and the frozen horde's strikes on the hero at the
            // forge and what they took (none since).
            public float RevealSkillOne;
            public int ForgeStrikes;
            public float ForgeTaken;
        }

        // What a gate fight takes from the hero, by source (RunRead.GateTaken's order).
        private static readonly string[] GateHarms = { "blow", "weapon", "horde", "pit", "escort" };

        [Test]
        public void TheWeaponRosterProbe()
        {
            int count = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            // docs/56 rule 1: explore on seeds 1-2000; a confirmation reads one fresh block once, named in ROSTER_CONFIRM as
            // "<first>-<last>" (the block docs/56 section 10 records), with `shipped`, at most one candidate and the A/A.
            string confirm = Environment.GetEnvironmentVariable("ROSTER_CONFIRM");
            if (string.IsNullOrEmpty(confirm))
            {
                Assert.That(first >= 1 && first + count - 1 <= 2000, Is.True,
                    "docs/63's probe: the exploration seeds 1-2000 only (docs/56 rule 1); a confirmation names its block in ROSTER_CONFIRM.");
            }
            else
            {
                Assert.That(confirm, Is.EqualTo($"{first}-{first + count - 1}"), "The confirmation reads exactly the block it names.");
                Assert.That(first, Is.GreaterThan(2000), "A confirmation block is fresh: past the exploration seeds.");
                string[] read = List(Environment.GetEnvironmentVariable("ROSTER_OPTIONS") ?? string.Empty);
                Assert.That(read.Count(o => !Bases.Contains(o) && !o.StartsWith("aa-", StringComparison.Ordinal)), Is.EqualTo(1),
                    "One candidate a confirmation (docs/56 rule 4), beside `shipped` (and `legacy`, the catalogue before the switch, `c4`, the base of a floor-2 candidate named on it, or `roster-pre-c4`, the roster before C4 and C5a) and the A/A.");
            }
            int parallel = Setting("FOUNDRY_PARALLEL", Environment.ProcessorCount);
            int[] seeds = FoundryBatch.Seeds(first, count);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string optionWord = Environment.GetEnvironmentVariable("ROSTER_OPTIONS") ?? "legacy,shipped";
            Option[] options = optionWord == "all" ? Options().ToArray() : List(optionWord).Select(Named).ToArray();
            Assert.That(options.Length, Is.GreaterThan(0), "an option named exists");
            string[] cohorts = List(Environment.GetEnvironmentVariable("ROSTER_COHORTS") ?? "careful,standing,first-card,clumsy,auto-farmer");
            string pilot = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = pilot == "frame-perfect" ? null : PilotRealism.Named(pilot);
            string hands = realism != null ? realism.Name : "frame-perfect";
            var heroes = new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };

            var reads = new List<RunRead>();
            foreach (Option option in options)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                foreach (AutopilotCohort cohort in AutopilotCohort.Cohorts.Where(c => cohorts.Contains(c.Name)))
                foreach (DescentSimulation.FoundryHero hero in heroes)
                {
                    DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, realism)
                        .Copy($"cohort {cohort.Name}, {option.Key}, {hands}");
                    option.Set(levers);
                    levers.LogsPicks = true;
                    var cell = new RunRead[seeds.Length];
                    Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallel) }, i =>
                        cell[i] = Read(option.Key, cohort.Name, hero.Name, seeds[i],
                            DescentSimulation.RunFoundry(hero, seeds[i], levers, DescentSimulation.GloamChain(levers))));
                    reads.AddRange(cell);
                }
                TestContext.Progress.WriteLine($"{option.Key}: {watch.Elapsed.TotalSeconds:0} s");
                File.WriteAllText(Path.Combine(output, "weapon-roster.csv"), Csv(reads, hands));
                File.WriteAllText(Path.Combine(output, "weapon-roster.md"), Report(reads, options, cohorts, first, count, hands));
            }
            Assert.That(reads.Count, Is.EqualTo(options.Length * cohorts.Length * heroes.Length * count), "every seed ran");
        }

        private static int IndexOf(string weaponId) => Array.IndexOf(WeaponIds, weaponId);

        private static RunRead Read(string option, string cohort, string hero, int seed, DescentSimulation.FoundryResult run)
        {
            var read = new RunRead { Option = option, Cohort = cohort, Hero = hero, Seed = seed };
            int index = 0;
            for (DescentSimulation.FoundryResult floor = run; floor != null && index < 4; floor = floor.NextFloor, index++)
            {
                bool finale = FoundryBatch.IsFinale(floor);
                read.Outcomes[index] = finale && floor.WalkedOut ? "WalkedOut" : floor.Outcome.ToString();
                read.Seconds += floor.FloorSeconds;
                if (floor.Cleared)
                    read.FloorsCleared++;
                if (finale && floor.WalkedOut)
                    read.Completed = true;
                if (floor.Outcome == DescentSimulation.FoundryOutcome.Died)
                    read.DiedOn = index + 1;
                if (!finale && index < read.Gate.Length && floor.WardenSeconds >= 0f)
                    read.Gate[index] = floor.WardenSeconds;
                if (!finale && index < read.Gate.Length && floor.HeroMaximumAtGate > 0f)
                {
                    float maximum = floor.HeroMaximumAtGate;
                    read.GateReached[index] = true;
                    read.GateHealth[index] = floor.HeroHealthAtGate / maximum;
                    read.GateDied[index] = floor.DiedAtWarden;
                    read.GateKiller[index] = floor.DiedAtWarden ? floor.Killer : null;
                    float[] taken = read.GateTaken[index];
                    taken[0] = floor.TakenFromSlams / maximum;
                    taken[1] = floor.TakenFromWarden / maximum;
                    taken[2] = floor.FightTakenFromHorde / maximum;
                    taken[3] = floor.FightTakenFromPit / maximum;
                    taken[4] = floor.FightTakenFromEscort / maximum;
                }
                if (index == 0)
                {
                    read.FloorOneCleared = floor.Cleared;
                    read.FloorOneEvolved = floor.WeaponWork.Any(work => work.EvolvedAt >= 0f);
                    if (floor.Kills != null)
                        read.FloorOneProcKills = floor.Kills.Count(kill => kill.Proc);
                }
                foreach (DescentSimulation.FoundryWeaponWork work in floor.WeaponWork)
                {
                    int w = IndexOf(work.Id);
                    if (w < 0)
                        continue;
                    if (!read.Held[w])
                        read.FirstFloor[w] = index + 1;
                    read.Held[w] = true;
                    read.Dealt[w] += work.Dealt;
                    if (work.EvolvedAt >= 0f && read.EvolvedFloor[w] == 0)
                        read.EvolvedFloor[w] = index + 1;
                }
                if (floor.Kills != null)
                    foreach (DescentSimulation.FoundryKill kill in floor.Kills)
                    {
                        int w = IndexOf(kill.By);
                        if (w >= 0)
                            read.Kills[w]++;
                    }
                if (floor.PickLog != null)
                    foreach (DescentSimulation.FoundryPick pick in floor.PickLog)
                        for (int c = 0; c < pick.Offer.Choices.Count; c++)
                        {
                            UpgradeOption card = pick.Offer.Choices[c];
                            int w = card.Category == OfferCategory.NewWeapon ? IndexOf(card.Id) : -1;
                            if (w >= 0)
                                read.Offered[w]++;
                        }
                read.RevealSkillOne += floor.RevealSkillOneSeconds;
                read.ForgeStrikes += floor.ForgeHordeStrikes;
                read.ForgeTaken += floor.ForgeTakenFromHorde;
                int held = floor.WeaponWork.Count;
                read.WeaponsAtEnd = held;
                if (index == 0)
                    read.WeaponsAfterFloorOne = held;
            }
            return read;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The report
        // ---------------------------------------------------------------------------------------------------------------

        private static string Pct(double part, double whole) =>
            whole <= 0 ? "-" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static string Pts(double value) => (value >= 0 ? "+" : string.Empty) + value.ToString("0.00", CultureInfo.InvariantCulture);

        private static string Report(List<RunRead> reads, Option[] options, string[] cohorts, int first, int count, string hands)
        {
            var text = new StringBuilder();
            text.AppendLine("## docs/63: the weapon roster in the simulation");
            text.AppendLine();
            text.AppendLine($"Seeds {first}-{first + count - 1} (exploration; docs/56 rule 1), both heroes, {hands} hands, the whole climb (floors 1-3 and the finale). " +
                            "Every option plays the same seeds as `shipped` (the roster since docs/63 section 15, with docs/82 section 9.7's gates; `roster-pre-c4` the roster before them, `legacy` the open catalogue before it). Completion: the finale walked out of.");
            text.AppendLine();
            text.AppendLine("| Option | What |");
            text.AppendLine("|---|---|");
            foreach (Option option in options)
                text.AppendLine($"| {option.Key} | {option.What} |");
            text.AppendLine();

            // Each change against every base that was run: `shipped`, and `legacy` (the catalogue `shipped` was before the
            // switch, docs/63 section 15) for what sections 9-14 read against `shipped`.
            string[] bases = Bases.Where(b => reads.Any(r => r.Option == b)).ToArray();
            string against = bases.Length == 0 ? "`shipped`" : string.Join(" and ", bases.Select(b => $"`{b}`"));
            text.AppendLine($"### Completion by cohort (both heroes), and the change against {against} in points");
            text.AppendLine();
            text.AppendLine("| Option | " + string.Join(" | ", cohorts) + " |");
            text.AppendLine("|---|" + string.Concat(cohorts.Select(_ => "---|")));
            foreach (Option option in options)
            {
                var cells = new List<string>();
                foreach (string cohort in cohorts)
                {
                    RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Cohort == cohort).ToArray();
                    double rate = mine.Length == 0 ? double.NaN : 100.0 * mine.Count(r => r.Completed) / mine.Length;
                    var changes = new List<string>();
                    foreach (string baseKey in bases)
                    {
                        RunRead[] based = reads.Where(r => r.Option == baseKey && r.Cohort == cohort).ToArray();
                        if (option.Key != baseKey && based.Length == mine.Length && mine.Length > 0)
                            changes.Add((bases.Length > 1 ? baseKey + " " : string.Empty) +
                                        Pts(rate - 100.0 * based.Count(r => r.Completed) / based.Length));
                    }
                    string change = changes.Count == 0 ? string.Empty : " (" + string.Join("; ", changes) + ")";
                    cells.Add(mine.Length == 0 ? "-" : rate.ToString("0.0", CultureInfo.InvariantCulture) + " %" + change);
                }
                text.AppendLine($"| {option.Key} | {string.Join(" | ", cells)} |");
            }
            text.AppendLine();

            text.AppendLine("### By hero: completion, floors cleared (mean), weapons held after floor 1 and at the end (mean)");
            text.AppendLine();
            string changeColumns = bases.Length <= 1 ? "Change (pts)" : string.Join(" | ", bases.Select(b => $"Change against {b} (pts)"));
            text.AppendLine($"| Option | Hero | Cohort | Completed | {changeColumns} | Floors cleared | Weapons after floor 1 | Weapons at the end |");
            text.AppendLine("|---|---|---|---|" + string.Concat(Enumerable.Repeat("---|", Math.Max(1, bases.Length))) + "---|---|---|");
            foreach (Option option in options)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            foreach (string cohort in cohorts)
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort == cohort).ToArray();
                if (mine.Length == 0)
                    continue;
                double rate = 100.0 * mine.Count(r => r.Completed) / mine.Length;
                var changes = new List<string>();
                foreach (string baseKey in bases.Length == 0 ? new[] { "shipped" } : bases)
                {
                    RunRead[] based = reads.Where(r => r.Option == baseKey && r.Hero == hero && r.Cohort == cohort).ToArray();
                    changes.Add(option.Key == baseKey || based.Length != mine.Length ? "-"
                        : Pts(rate - 100.0 * based.Count(r => r.Completed) / based.Length));
                }
                text.AppendLine($"| {option.Key} | {hero} | {cohort} | {Pct(mine.Count(r => r.Completed), mine.Length)} | {string.Join(" | ", changes)} | " +
                                $"{mine.Average(r => r.FloorsCleared).ToString("0.00", CultureInfo.InvariantCulture)} | " +
                                $"{mine.Average(r => r.WeaponsAfterFloorOne).ToString("0.00", CultureInfo.InvariantCulture)} | " +
                                $"{mine.Average(r => r.WeaponsAtEnd).ToString("0.00", CultureInfo.InvariantCulture)} |");
            }
            text.AppendLine();

            // The fairness bundle of 2026-12-05 (FairnessBefore): what the two holds touch in these runs.
            text.AppendLine("### The reveal's hold on skill 1 and the forge's frozen horde (the fairness bundle of 2026-12-05)");
            text.AppendLine();
            text.AppendLine("Reveal seconds with skill 1 cooling: the boss's reveals' seconds that found skill 1 cooling down, a run, summed over the climb (held since 2026-12-05: each a second later that it readies; " +
                            "in `fair-before` and `skill1-before` they ran off its cooldown). Forge strikes: the frozen horde's strikes on the hero through the forge's pick and its second (none since), the runs with any, and the health they took.");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Cohort | Reveal seconds with skill 1 cooling (mean a run) | Runs with any | Forge strikes | Runs with any | Health taken |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (Option option in options)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            foreach (string cohort in cohorts)
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort == cohort).ToArray();
                if (mine.Length == 0)
                    continue;
                text.AppendLine($"| {option.Key} | {hero} | {cohort} | {mine.Average(r => r.RevealSkillOne).ToString("0.000", CultureInfo.InvariantCulture)} | " +
                                $"{Pct(mine.Count(r => r.RevealSkillOne > 0f), mine.Length)} | {mine.Sum(r => r.ForgeStrikes)} | " +
                                $"{Pct(mine.Count(r => r.ForgeStrikes > 0), mine.Length)} | {mine.Sum(r => (double)r.ForgeTaken).ToString("0.0", CultureInfo.InvariantCulture)} |");
            }
            text.AppendLine();

            text.AppendLine("### Each weapon: pick rate and damage share");
            text.AppendLine();
            text.AppendLine("Held: runs that held it at any point (its own hero always). Offered: runs whose offers showed it as a new weapon at least once; taken: of those, the runs that took it. " +
                            "Share among holders: its damage over all its holders' weapon damage, summed over those runs. Share overall: its damage over all weapon damage. Kills: its share of the weapons' kills. " +
                            "An even share is a third once three are held.");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Weapon | Held | Offered | Taken when offered | First floor held (mean) | Share among holders | Share overall | Kills share |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (Option option in options)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero).ToArray();
                if (mine.Length == 0)
                    continue;
                double all = mine.Sum(r => (double)r.Dealt.Sum());
                double kills = mine.Sum(r => (double)r.Kills.Sum());
                for (int w = 0; w < WeaponIds.Length; w++)
                {
                    RunRead[] holders = mine.Where(r => r.Held[w]).ToArray();
                    RunRead[] offered = mine.Where(r => r.Offered[w] > 0).ToArray();
                    if (holders.Length == 0 && offered.Length == 0)
                        continue;
                    double holdersAll = holders.Sum(r => (double)r.Dealt.Sum());
                    text.AppendLine($"| {option.Key} | {hero} | {Short[w]} | {Pct(holders.Length, mine.Length)} | {Pct(offered.Length, mine.Length)} | " +
                                    $"{Pct(offered.Count(r => r.Held[w]), offered.Length)} | " +
                                    $"{(holders.Length == 0 ? "-" : holders.Average(r => r.FirstFloor[w]).ToString("0.00", CultureInfo.InvariantCulture))} | " +
                                    $"{Pct(holders.Sum(r => (double)r.Dealt[w]), holdersAll)} | {Pct(mine.Sum(r => (double)r.Dealt[w]), all)} | " +
                                    $"{Pct(mine.Sum(r => (double)r.Kills[w]), kills)} |");
                }
            }
            text.AppendLine();

            // docs/63 phase 2's guard (section 13): Ilya's own Staff must stay her main damage, so a shared weapon that
            // out-damages it is read here, overall and in the runs that hold that weapon.
            text.AppendLine("### Each hero's own weapon: its share of the hero's weapon damage, and the runs it led");
            text.AppendLine();
            text.AppendLine("Own share: the signature's damage over all the hero's weapon damage (all cohorts but the auto-farmer). Top other: the shared weapon with the largest share overall. " +
                            "Led: the runs in which the signature dealt more than any other weapon. Against each shared weapon, in the runs that hold it: the signature's share and that weapon's.");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Own share | Top other (share) | Led | " + string.Join(" | ", Short.Skip(2).Select(s => $"With {s}: own / {s}")) + " |");
            text.AppendLine("|---|---|---|---|---|" + string.Concat(Short.Skip(2).Select(_ => "---|")));
            foreach (Option option in options)
            foreach ((string hero, int own) in new[] { ("Vanguard", 0), ("Ilya", 1) })
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort != "auto-farmer").ToArray();
                if (mine.Length == 0)
                    continue;
                double all = mine.Sum(r => (double)r.Dealt.Sum());
                int top = -1;
                double topShare = -1;
                for (int w = 0; w < WeaponIds.Length; w++)
                {
                    if (w == own)
                        continue;
                    double share = mine.Sum(r => (double)r.Dealt[w]);
                    if (share > topShare)
                    {
                        topShare = share;
                        top = w;
                    }
                }
                int led = mine.Count(r => Enumerable.Range(0, WeaponIds.Length).All(w => w == own || r.Dealt[own] > r.Dealt[w]));
                var cells = new List<string>();
                for (int w = 2; w < WeaponIds.Length; w++)
                {
                    RunRead[] holders = mine.Where(r => r.Held[w]).ToArray();
                    double holdersAll = holders.Sum(r => (double)r.Dealt.Sum());
                    cells.Add(holders.Length == 0 || w == own ? "-"
                        : $"{Pct(holders.Sum(r => (double)r.Dealt[own]), holdersAll)} / {Pct(holders.Sum(r => (double)r.Dealt[w]), holdersAll)}");
                }
                text.AppendLine($"| {option.Key} | {hero} | {Pct(mine.Sum(r => (double)r.Dealt[own]), all)} | {Short[top]} ({Pct(topShare, all)}) | " +
                                $"{Pct(led, mine.Length)} | {string.Join(" | ", cells)} |");
            }
            text.AppendLine();

            // The failure phase 1 found (section 9.2): a hero that never holds a crowd weapon - the Staff, the Mortar or the
            // Saw - almost never finishes. Both candidates of phase 2 aim at that share of runs.
            int[] crowd = { Array.IndexOf(Short, "staff"), Array.IndexOf(Short, "mortar"), Array.IndexOf(Short, "saw") };
            text.AppendLine("### Runs that held a crowd weapon (the Staff, the Mortar or the Saw) and runs that never did, by cohort");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Cohort | Held one | Held one: completed | Never: completed | First held on floor (mean) |");
            text.AppendLine("|---|---|---|---|---|---|---|");
            foreach (Option option in options)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            foreach (string cohort in cohorts)
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort == cohort).ToArray();
                if (mine.Length == 0)
                    continue;
                RunRead[] held = mine.Where(r => crowd.Any(w => r.Held[w])).ToArray();
                RunRead[] never = mine.Where(r => !crowd.Any(w => r.Held[w])).ToArray();
                string firstHeld = held.Length == 0 ? "-"
                    : held.Average(r => crowd.Where(w => r.Held[w]).Min(w => r.FirstFloor[w])).ToString("0.00", CultureInfo.InvariantCulture);
                text.AppendLine($"| {option.Key} | {hero} | {cohort} | {Pct(held.Length, mine.Length)} | {Pct(held.Count(r => r.Completed), held.Length)} | " +
                                $"{Pct(never.Count(r => r.Completed), never.Length)} of {never.Length} | {firstHeld} |");
            }
            text.AppendLine();

            text.AppendLine("### Completion with and without each shared weapon (all cohorts pooled)");
            text.AppendLine();
            text.AppendLine("A weapon that dominates shows as a large gap: runs that held it completing far more often than the runs offered it that did not take it. Not causal (a run that lives longer is offered more); read beside the share.");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Weapon | Held: completed | Offered, not taken: completed |");
            text.AppendLine("|---|---|---|---|---|");
            foreach (Option option in options.Where(o => o.Key != "legacy" && !o.Key.StartsWith("aa-", StringComparison.Ordinal)))
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero).ToArray();
                for (int w = 2; w < WeaponIds.Length; w++)
                {
                    RunRead[] held = mine.Where(r => r.Held[w]).ToArray();
                    RunRead[] passed = mine.Where(r => r.Offered[w] > 0 && !r.Held[w]).ToArray();
                    if (held.Length == 0 && passed.Length == 0)
                        continue;
                    text.AppendLine($"| {option.Key} | {hero} | {Short[w]} | {Pct(held.Count(r => r.Completed), held.Length)} of {held.Length} | " +
                                    $"{Pct(passed.Count(r => r.Completed), passed.Length)} of {passed.Length} |");
                }
            }
            text.AppendLine();

            // docs/63 section 16: the gate bosses' fights - the Forge Warden (floor 1), the Glass Regent (floor 2) and
            // Rootmother Myrr (floor 3) - from walking out of the gate to falling, over the fights the boss fell in, against
            // docs/41 step 4's (and docs/40 section 9.6's) 45-65 s.
            text.AppendLine("### The gate bosses' fights (docs/63 section 16): P10 / P50 / P90 s and the share in 45-65 s, over the fights the boss fell in");
            text.AppendLine();
            text.AppendLine("| Option | Cohort | Hero | Floor 1, the Forge Warden | Floor 2, the Glass Regent | Floor 3, Rootmother Myrr |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (Option option in options)
            foreach (string cohort in cohorts)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort == cohort).ToArray();
                if (mine.Length == 0)
                    continue;
                var cells = new List<string>();
                for (int f = 0; f < 3; f++)
                {
                    double[] fights = mine.Where(r => r.Gate[f] >= 0f).Select(r => (double)r.Gate[f]).ToArray();
                    cells.Add(fights.Length == 0 ? "-"
                        : $"{S(FoundryBatch.Percentile(fights, 10))} / **{S(FoundryBatch.Percentile(fights, 50))}** / {S(FoundryBatch.Percentile(fights, 90))} " +
                          $"({Pct(fights.Count(s => s >= 45.0 && s <= 65.0), fights.Length)} in band, {fights.Length})");
                }
                text.AppendLine($"| {option.Key} | {cohort} | {hero} | {string.Join(" | ", cells)} |");
            }
            text.AppendLine();

            // docs/63 section 17: what each gate fight took from the hero, by source, and the deaths there - where a longer
            // fight's cost comes from.
            text.AppendLine("### The gate fights' harm (docs/63 section 17): deaths at the gate and what a fight took, by source");
            text.AppendLine();
            text.AppendLine("Over the runs whose hero met the floor's gate boss: those runs, the hero's health then (mean share of its maximum), the deaths in the fight (both heroes), " +
                            "the mean share of the hero's maximum lost in a fight to each source, and who dealt the deaths (the three most).");
            text.AppendLine();
            text.AppendLine("| Option | Cohort | Floor | Fights | Health at the gate | Died there | " + string.Join(" | ", GateHarms.Select(h => $"Lost to the {h}")) + " | Killers |");
            text.AppendLine("|---|---|---|---|---|---|" + string.Concat(GateHarms.Select(_ => "---|")) + "---|");
            foreach (Option option in options)
            foreach (string cohort in cohorts)
            for (int f = 0; f < 3; f++)
            {
                RunRead[] met = reads.Where(r => r.Option == option.Key && r.Cohort == cohort && r.GateReached[f]).ToArray();
                if (met.Length == 0)
                    continue;
                string killers = string.Join(", ", met.Where(r => r.GateDied[f]).GroupBy(r => r.GateKiller[f] ?? "?")
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3).Select(g => $"{g.Key} {g.Count()}"));
                text.AppendLine($"| {option.Key} | {cohort} | {f + 1} | {met.Length} | {Pct(met.Sum(r => (double)r.GateHealth[f]), met.Length)} | " +
                                $"{met.Count(r => r.GateDied[f])} | " +
                                string.Join(" | ", Enumerable.Range(0, GateHarms.Length).Select(h => Pct(met.Sum(r => (double)r.GateTaken[f][h]), met.Length))) +
                                $" | {killers} |");
            }
            text.AppendLine();

            // docs/63 section 16: evolutions, as the V0.1 gate's synergy row reads floor 1 (the clears that evolved a weapon
            // by the floor's end, and the procs' kills), and over the climb by weapon.
            text.AppendLine("### Evolutions (docs/63 section 16): floor 1's clears that evolved a weapon (the gate's synergy row), and each weapon's evolution over the climb");
            text.AppendLine();
            text.AppendLine("Floor 1: of its clears, those whose loadout evolved by the floor's end, and the runs whose procs (pulse, splinter, burst) felled anything there. " +
                            "By weapon: of the runs that held it, the share that evolved it, on any floor of the climb.");
            text.AppendLine();
            text.AppendLine("| Option | Hero | Cohort | Floor 1 clears evolved | Proc kills on floor 1 | Evolutions a run (climb) | " + string.Join(" | ", Short.Select(s => $"{s} evolved")) + " |");
            text.AppendLine("|---|---|---|---|---|---|" + string.Concat(Short.Select(_ => "---|")));
            foreach (Option option in options)
            foreach (string hero in new[] { "Vanguard", "Ilya" })
            foreach (string cohort in cohorts)
            {
                RunRead[] mine = reads.Where(r => r.Option == option.Key && r.Hero == hero && r.Cohort == cohort).ToArray();
                if (mine.Length == 0)
                    continue;
                RunRead[] clears = mine.Where(r => r.FloorOneCleared).ToArray();
                var cells = new List<string>();
                for (int w = 0; w < WeaponIds.Length; w++)
                {
                    RunRead[] holders = mine.Where(r => r.Held[w]).ToArray();
                    cells.Add(holders.Length == 0 ? "-" : Pct(holders.Count(r => r.EvolvedFloor[w] > 0), holders.Length));
                }
                text.AppendLine($"| {option.Key} | {hero} | {cohort} | {Pct(clears.Count(r => r.FloorOneEvolved), clears.Length)} of {clears.Length} | " +
                                $"{Pct(mine.Count(r => r.FloorOneProcKills > 0), mine.Length)} | " +
                                $"{mine.Average(r => (double)r.EvolvedFloor.Count(f => f > 0)).ToString("0.00", CultureInfo.InvariantCulture)} | {string.Join(" | ", cells)} |");
            }
            text.AppendLine();
            return text.ToString();
        }

        private static string S(double seconds) => double.IsNaN(seconds) ? "-" : seconds.ToString("0.0", CultureInfo.InvariantCulture);

        private static string Csv(List<RunRead> reads, string hands)
        {
            var csv = new StringBuilder();
            csv.Append("realism,option,cohort,hero,seed,f1_outcome,f2_outcome,f3_outcome,finale_outcome,floors_cleared,died_on,climb_s,weapons_f1,weapons_end");
            foreach (string s in Short)
                csv.Append($",{s}_held,{s}_first_floor,{s}_offered,{s}_dealt,{s}_kills");
            // docs/63 section 16: the gate bosses' fights (empty where the boss never fell), floor 1's synergy reading and
            // the floor each weapon evolved by.
            csv.Append(",f1_gate_s,f2_gate_s,f3_gate_s,f1_cleared,f1_evolved,f1_proc_kills");
            foreach (string s in Short)
                csv.Append($",{s}_evolved_floor");
            // docs/63 section 17: each gate fight's health at the gate, death and killer, and what it took by source (shares
            // of the hero's maximum at the gate; empty where the hero never met that gate).
            for (int f = 1; f <= 3; f++)
            {
                csv.Append($",f{f}_gate_health,f{f}_gate_died,f{f}_gate_killer");
                foreach (string h in GateHarms)
                    csv.Append($",f{f}_gate_{h}");
            }
            csv.Append(",reveal_s1_s,forge_strikes,forge_taken");
            csv.AppendLine();
            foreach (RunRead r in reads)
            {
                csv.Append(string.Join(",", hands, r.Option, r.Cohort, r.Hero, r.Seed.ToString(CultureInfo.InvariantCulture),
                    r.Outcomes[0] ?? string.Empty, r.Outcomes[1] ?? string.Empty, r.Outcomes[2] ?? string.Empty, r.Outcomes[3] ?? string.Empty,
                    r.FloorsCleared.ToString(CultureInfo.InvariantCulture), r.DiedOn.ToString(CultureInfo.InvariantCulture),
                    r.Seconds.ToString("0.0", CultureInfo.InvariantCulture), r.WeaponsAfterFloorOne.ToString(CultureInfo.InvariantCulture),
                    r.WeaponsAtEnd.ToString(CultureInfo.InvariantCulture)));
                for (int w = 0; w < WeaponIds.Length; w++)
                    csv.Append($",{(r.Held[w] ? 1 : 0)},{r.FirstFloor[w]},{r.Offered[w]},{r.Dealt[w].ToString("0", CultureInfo.InvariantCulture)},{r.Kills[w]}");
                foreach (float gate in r.Gate)
                    csv.Append(',').Append(gate >= 0f ? gate.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty);
                csv.Append($",{(r.FloorOneCleared ? 1 : 0)},{(r.FloorOneEvolved ? 1 : 0)},{r.FloorOneProcKills}");
                foreach (int floor in r.EvolvedFloor)
                    csv.Append(',').Append(floor.ToString(CultureInfo.InvariantCulture));
                for (int f = 0; f < 3; f++)
                {
                    if (!r.GateReached[f])
                    {
                        csv.Append(',', 3 + GateHarms.Length);
                        continue;
                    }
                    csv.Append(',').Append(r.GateHealth[f].ToString("0.000", CultureInfo.InvariantCulture))
                        .Append(',').Append(r.GateDied[f] ? 1 : 0)
                        .Append(',').Append((r.GateKiller[f] ?? string.Empty).Replace(',', ' '));
                    foreach (float taken in r.GateTaken[f])
                        csv.Append(',').Append(taken.ToString("0.000", CultureInfo.InvariantCulture));
                }
                csv.Append($",{r.RevealSkillOne.ToString("0.000", CultureInfo.InvariantCulture)},{r.ForgeStrikes},{r.ForgeTaken.ToString("0.00", CultureInfo.InvariantCulture)}");
                csv.AppendLine();
            }
            return csv.ToString();
        }

        private static string[] List(string text) =>
            text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out int value) && value > 0 ? value : fallback;

        private static string RepositoryRoot()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? TestContext.CurrentContext.TestDirectory;
        }
    }
}
