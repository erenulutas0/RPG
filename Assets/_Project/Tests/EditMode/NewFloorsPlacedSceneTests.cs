using System;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // docs/71 M3 (docs/66 M3), the new floors placed as floors 4 and 5 in the scene behind development/floors-4-5.txt, held
    // to the simulation's six-stage chain as the levers define it (FoundryLevers.NewFloorsPlaced with NewFloorsTiered and
    // NewFloorsFinaleRaised, DescentSimulation.NewFloorsPlaced.cs): the Gloam Gardens go on to Floor_ChoirOfGears only with
    // the switch (FloorDefinition.PlacedNextFloor), the Choir to Floor_AshenObservatory, the Observatory to the Final Swarm;
    // each new floor is the simulation's placed floor - the Gardens' rooms and horde with the Forge Warden in Myrr's place,
    // its two Cinder Mites kept, the 3:00 hold, the stand-in's share at the rule's own blow and hammer, its map and rule -
    // at B0b's tier through ClimbScaling's one body each; the finale is raised at floor 6 by the body the lever reads; the
    // rules play their fitted numbers; the switch is a development file; the map choice describes the new starts. EditMode
    // only: the assets and the scene's MonoBehaviours.
    public sealed class NewFloorsPlacedSceneTests
    {
        private const string Floors = "Assets/_Project/Data/Floors/";
        private const string FirstFloor = Floors + "Floor_EmberHalls.asset";
        private const string Gardens = Floors + "Floor_GloamGardens.asset";
        private const string Choir = Floors + "Floor_ChoirOfGears.asset";
        private const string Observatory = Floors + "Floor_AshenObservatory.asset";
        private const string Finale = Floors + "Floor_FinalSwarm.asset";

        private static FloorDefinition Load(string path)
        {
            var floor = AssetDatabase.LoadAssetAtPath<FloorDefinition>(path);
            Assert.That(floor, Is.Not.Null, path);
            return floor;
        }

        // The simulation's six stages as the scene plays them: placed, at B0b's tier, the finale raised (docs/71 section 8's
        // answer 5).
        private static DescentSimulation.FoundryLevers PlacedLevers() => new DescentSimulation.FoundryLevers
        {
            Floors = DescentSimulation.PlacedFinaleFloor, NewFloorsPlaced = true, NewFloorsTiered = true, NewFloorsFinaleRaised = true
        };

        private static DescentSimulation.FoundryFloor SimulationFloor(int number, DescentSimulation.FoundryLevers levers)
        {
            DescentSimulation.FoundryFloor floor = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers);
            while (floor != null && floor.FloorNumber != number)
                floor = floor.Next;
            Assert.That(floor, Is.Not.Null, $"the simulation's floor {number}");
            return floor;
        }

        [Test]
        public void TheGardensGoOnToTheNewFloorsOnlyWithTheSwitch()
        {
            FloorDefinition first = Load(FirstFloor), gardens = Load(Gardens), choir = Load(Choir), observatory = Load(Observatory),
                finale = Load(Finale);
            Assert.That(gardens.NextFloor, Is.SameAs(finale), "without the switch the Gardens go on to the finale, as shipped");
            Assert.That(gardens.PlacedNextFloor, Is.SameAs(choir), "with it, to the Choir of Gears");
            Assert.That((choir.NextFloor, choir.PlacedNextFloor), Is.EqualTo((observatory, (FloorDefinition)null)));
            Assert.That((observatory.NextFloor, observatory.PlacedNextFloor), Is.EqualTo((finale, (FloorDefinition)null)));
            Assert.That((finale.NextFloor, finale.PlacedNextFloor), Is.EqualTo(((FloorDefinition)null, (FloorDefinition)null)));
            for (FloorDefinition floor = first; floor != null; floor = floor.NextFloor)
            {
                Assert.That(floor.NewFloorMap, Is.Null, floor.Id + " plays the court");
                Assert.That(floor.TierGrowth, Is.Zero, floor.Id + " keeps ClimbScaling's own tier");
                if (floor != gardens)
                    Assert.That(floor.PlacedNextFloor, Is.Null, floor.Id);
            }

            // A deeper start walks the chain with the switch or without it (EncounterController.DescentFloor), and so does
            // the round of the districts the floors above add (LaterHalls), as the simulation's chain counts them.
            Assert.That(EncounterController.DescentFloor(first, 4, false, out int reached, out _), Is.SameAs(finale));
            Assert.That(reached, Is.EqualTo(4), "the shipped climb's floor 4 is the finale");
            Assert.That(EncounterController.DescentFloor(first, 4, out reached, out _), Is.SameAs(finale), "the old call is the shipped climb's");
            DescentSimulation.FoundryLevers levers = PlacedLevers();
            int simulationHalls = 0;
            DescentSimulation.FoundryFloor walked = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers);
            var expected = new[] { first, first.NextFloor, gardens, choir, observatory, finale };
            for (int number = 1; number <= 6; number++, walked = walked.Next)
            {
                Assert.That(EncounterController.DescentFloor(first, number, true, out reached, out int halls), Is.SameAs(expected[number - 1]));
                Assert.That((reached, halls), Is.EqualTo((number, simulationHalls)), $"floor {number}'s halls before it");
                Assert.That(walked.FloorNumber, Is.EqualTo(number));
                Assert.That(walked.Id, Is.EqualTo(expected[number - 1].Id), $"the simulation's floor {number}");
                simulationHalls += DescentSimulation.LaterHalls(walked);
            }
            Assert.That(walked, Is.Null, "the finale is the last stage");
            Assert.That(EncounterController.DescentFloor(first, 9, true, out reached, out _), Is.SameAs(finale));
            Assert.That(reached, Is.EqualTo(6));
        }

        // Each new floor against the simulation's placed floor: the Gardens' rooms, kinds, waves and horde (the floor's gate
        // boss in Myrr's place with her two Mites: Choirmaster Nine on the Choir since docs/71 N2, the simulation's
        // FoundryLevers.NewFloorBoss; the Starved Astronomer on the Observatory since docs/71 A2, FoundryLevers.
        // NewFloorAstronomer), the 3:00 hold, the gate's share and scales (Nine's 3.5 with his baton at 2.5, NineSceneTests;
        // the Astronomer's 3.4 at the rule's own blow and sextant, AstronomerSceneTests), its map, sites and rule, and its
        // tier - B0b's x1.05 above floor 3 - through ClimbScaling's one body each,
        // to the bit; the boss's own growth ClimbScaling.Boss's at the floor's number.
        [TestCase(4, Choir, "Choir of Gears", NewFloorStart.Choir, "The Belfry")]
        [TestCase(5, Observatory, "Ashen Observatory", NewFloorStart.Observatory, "The Dome")]
        public void ANewFloorIsTheSimulationsPlacedFloor(int number, string path, string name, string key, string gate)
        {
            FloorDefinition asset = Load(path);
            DescentSimulation.FoundryLevers levers = PlacedLevers();
            // docs/71 N2 and A2: the scene plays each floor's own boss (the simulation's levers on).
            levers.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            levers.NewFloorAstronomer = true;
            // docs/72: ...and its own enemies.
            levers.NewFloorEnemies = true;
            DescentSimulation.FoundryFloor floor = SimulationFloor(number, levers);
            FoundrySimulationSceneValueTests.AssertFloor(asset, floor, wraiths: true);
            Assert.That(asset.DisplayName, Is.EqualTo(name));
            Assert.That(asset.Theme, Is.EqualTo(FloorTheme.Foundry), "greybox: the court's own dress under the map");
            Assert.That(asset.Modifier, Is.Null);

            // Its map and rule (docs/66 M1's NewFloorStart, the simulation's FoundryFloor.Layout and Rule).
            Assert.That(asset.NewFloorMap, Is.EqualTo(key));
            Assert.That(NewFloorStart.KeyFromSwitch(asset.NewFloorMap), Is.EqualTo(key));
            Assert.That(DescentSimulation.KeyOf(floor.Rule), Is.EqualTo(key));
            Assert.That(NewFloorStart.Layout(key), Is.SameAs(floor.Layout));
            Assert.That(NewFloorStart.Hazard(key), Is.EqualTo(key == NewFloorStart.Choir ? FloorHazard.Bell : FloorHazard.AshTide));

            // Its gate: the floor's boss out of G with two small ones - Nine on the Choir at his fitted share and baton
            // (docs/71 11, 11.11), the Starved Astronomer on the Observatory at his (docs/71 12.5), both refitted with softer
            // blows and weapons in docs/82 section 9.
            int boss = Array.IndexOf(floor.Kinds, RoomKind.Boss);
            Assert.That(asset.RoomAt(boss).DisplayName, Is.EqualTo(gate));
            bool nine = number == 4;
            Assert.That(asset.RoomAt(boss).WaveAt(0).EnemyAt(0).Id, Is.EqualTo(nine ? "enemy_choirmaster_nine" : "enemy_starved_astronomer"),
                nine ? "Choirmaster Nine at the Choir's gate" : "the Starved Astronomer at the Observatory's");
            Assert.That(asset.RoomAt(boss).WaveAt(0).EnemyCount, Is.EqualTo(3), "its escort of two");
            Assert.That(floor.Rooms[boss][0][0], Is.SameAs(nine ? DescentSimulation.ChoirmasterNine : DescentSimulation.StarvedAstronomer));
            float share = nine ? DescentSimulation.NineGateShare : DescentSimulation.AstronomerGateShare;
            Assert.That(asset.FoundryGateHealthShare, Is.EqualTo(share));
            Assert.That(asset.FoundryGateBlowScale, Is.EqualTo(nine ? DescentSimulation.NineGateBlowScale : DescentSimulation.AstronomerGateBlowScale));
            Assert.That(asset.FoundryGateWeaponScale, Is.EqualTo(nine ? DescentSimulation.NineGateWeaponScale : DescentSimulation.AstronomerGateWeaponScale),
                "his baton's scale, his sextant's");
            Assert.That(DescentSimulation.LaterFloorLevers(levers, floor).WardenHealthShare,
                Is.EqualTo(WardenRule.GateHealthShareOn(asset.FoundryGateHealthShare)));
            Assert.That(DescentSimulation.LaterFloorLevers(levers, floor).WardenBlowScale,
                Is.EqualTo(WardenRule.GateBlowScaleOn(asset.FoundryGateBlowScale)));
            Assert.That(DescentSimulation.LaterFloorLevers(levers, floor).WardenWeaponScale,
                Is.EqualTo(WardenRule.GateWeaponScaleOn(asset.FoundryGateWeaponScale)));
            Assert.That(asset.FoundryGateNotBeforeSeconds, Is.EqualTo(DescentSimulation.FloorThreeGateSeconds), "the Gardens' 3:00");
            int elite = Array.IndexOf(floor.Kinds, RoomKind.Elite);
            Assert.That(asset.RoomAt(elite).WaveAt(0).EnemyAt(0).Id, Is.EqualTo(nine ? "enemy_bell_thrall" : "enemy_lens_stalker"), "its elite post's own (docs/72)");
            Assert.That(asset.HordeRoleAt(0).Id, Is.EqualTo(nine ? "enemy_tin_chorister" : "enemy_void_moth"));
            Assert.That(asset.RoomAt(boss).WaveAt(0).EnemyAt(1).Id, Is.EqualTo(nine ? "enemy_tin_chorister" : "enemy_void_moth"),
                "the moths escort the Observatory's boss, two Choristers the Choir's");
            AssertItsOwnCrowd(asset, nine);
            AssertHusher(asset, nine);

            // Its tier: the growth above a floor the simulation's floor carries, read by the same never-inlined bodies.
            Assert.That((asset.TierGrowth, asset.TierFromFloor), Is.EqualTo((floor.TierGrowth, floor.TierFromFloor)));
            Assert.That((asset.TierGrowth, asset.TierFromFloor),
                Is.EqualTo((DescentSimulation.PlacedTierGrowth, DescentSimulation.PlacedTierFrom)), "B0b's x1.05 above floor 3");
            Assert.That(asset.ClimbHealthAt(number), Is.EqualTo(floor.ClimbHealth), "health tier, to the bit");
            Assert.That(asset.ClimbDamageAt(number), Is.EqualTo(floor.ClimbDamage), "damage tier, to the bit");
            Assert.That(asset.ClimbHealthAt(number), Is.EqualTo(ClimbScaling.HealthAbove(number, 3, 1.05f)));
            Assert.That(asset.ClimbHealthAt(number), Is.LessThan(ClimbScaling.Health(number)), "below ClimbScaling's x1.4 tier");
            Assert.That(asset.EnemyHealthMultiplier, Is.EqualTo(floor.ClimbHealth).Within(1e-5f), "the authored copy of the tier");
            Assert.That(asset.EnemyDamageMultiplier, Is.EqualTo(floor.ClimbDamage).Within(1e-5f));
            Assert.That(asset.AuthoredHealthAt(number), Is.EqualTo(asset.EnemyHealthMultiplier), "not raised: it is climb-scaled");
        }

        // docs/72 sections 10-11: every body on the two floors is their own - none of floor 1's lava creatures or floor 3's Wraith
        // is left in a wave or in the horde, and each of a floor's creatures stands somewhere on it.
        private static void AssertItsOwnCrowd(FloorDefinition asset, bool choir)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int room = 0; room < asset.RoomCount; room++)
                for (int wave = 0; wave < asset.RoomAt(room).WaveCount; wave++)
                    for (int e = 0; e < asset.RoomAt(room).WaveAt(wave).EnemyCount; e++)
                        seen.Add(asset.RoomAt(room).WaveAt(wave).EnemyAt(e).Id);
            Assert.That(seen, Is.EquivalentTo(choir
                ? new[] { "enemy_tin_chorister", "enemy_bellows_drudge", "enemy_ticker", "enemy_cog_penitent", "enemy_bell_thrall",
                    "enemy_choirmaster_nine" }
                : new[] { "enemy_void_moth", "enemy_ash_scribe", "enemy_arc_hound", "enemy_fallen_star", "enemy_lens_stalker",
                    "enemy_starved_astronomer" }));
            Assert.That(new[] { asset.HordeRoleAt(0).Id, asset.HordeRoleAt(1).Id, asset.HordeRoleAt(2).Id },
                Is.EqualTo(choir
                    ? new[] { "enemy_tin_chorister", "enemy_bellows_drudge", "enemy_ticker" }
                    : new[] { "enemy_void_moth", "enemy_ash_scribe", "enemy_arc_hound" }));
        }

        // docs/72 section 3: the Choir's horde has its Husher, the Grunt's body at HusherRule's scales as the simulation reads
        // them (HordeBody); no other floor has one.
        private static void AssertHusher(FloorDefinition asset, bool choir)
        {
            if (!choir)
            {
                Assert.That(asset.HordeHusher, Is.Null);
                return;
            }
            EnemyDefinition husher = asset.HordeHusher, grunt = asset.HordeRoleAt(1);
            Assert.That((husher.Id, grunt.Id), Is.EqualTo(("enemy_husher", "enemy_bellows_drudge")));
            Assert.That(husher.MaximumHealth, Is.EqualTo(HusherRule.Scaled(grunt.MaximumHealth, HusherRule.HealthScale)));
            Assert.That(husher.Weapon.Damage, Is.EqualTo(HusherRule.Scaled(grunt.Weapon.Damage, HusherRule.DamageScale)));
            Assert.That((husher.Weapon.Interval, husher.Weapon.Range, husher.Weapon.InitialDelay),
                Is.EqualTo((grunt.Weapon.Interval, grunt.Weapon.Range, grunt.Weapon.InitialDelay)));
            Assert.That((husher.MoveSpeed, husher.GoldReward, husher.ExperienceReward),
                Is.EqualTo((grunt.MoveSpeed, grunt.GoldReward, grunt.ExperienceReward)));
        }

        // Every shipped floor's tier reads exactly what it read before (ClimbScaling.Health / Damage by its number, or its
        // authored multipliers): the new bodies change nothing without a growth or a height above the authored one.
        [Test]
        public void TheShippedFloorsTiersAreUnchanged()
        {
            FloorDefinition floor = Load(FirstFloor);
            for (int number = 1; floor != null; number++, floor = floor.NextFloor)
            {
                if (floor.ClimbScaled)
                {
                    Assert.That(floor.ClimbHealthAt(number), Is.EqualTo(ClimbScaling.Health(number)), floor.Id);
                    Assert.That(floor.ClimbDamageAt(number), Is.EqualTo(ClimbScaling.Damage(number)), floor.Id);
                }
                else
                {
                    Assert.That(floor.AuthoredHealthAt(number), Is.EqualTo(floor.EnemyHealthMultiplier), floor.Id);
                    Assert.That(floor.AuthoredDamageAt(number), Is.EqualTo(floor.EnemyDamageMultiplier), floor.Id);
                    Assert.That(floor.AuthoredHealthAt(1), Is.EqualTo(floor.EnemyHealthMultiplier), "a development start keeps it");
                }
            }
        }

        // The finale at floor 6 (docs/71 section 8's answer 5: raised with its new height): its authored 1 / 0.92 carried two
        // floors up by ClimbScaling.Raised, the body the simulation's NewFloorsFinaleRaised reads, to the bit (1.96 / 1.8032,
        // floor 3's climb tier); at floor 4, where the shipped climb plays it, as authored.
        [Test]
        public void TheFinaleIsRaisedAtFloorSixAsTheLeverReadsIt()
        {
            FloorDefinition finale = Load(Finale);
            DescentSimulation.FoundryFloor raised = SimulationFloor(DescentSimulation.PlacedFinaleFloor, PlacedLevers());
            Assert.That(finale.Id, Is.EqualTo(raised.Id));
            Assert.That((finale.ClimbScaled, raised.ClimbScaled), Is.EqualTo((false, false)));
            Assert.That(finale.AuthoredAtFloor, Is.EqualTo(DescentSimulation.FinaleFloor), "authored at the shipped climb's floor 4");
            Assert.That(finale.AuthoredHealthAt(6), Is.EqualTo(raised.EnemyHealthMultiplier), "health raised, to the bit");
            Assert.That(finale.AuthoredDamageAt(6), Is.EqualTo(raised.EnemyDamageMultiplier), "damage raised, to the bit");
            Assert.That(finale.AuthoredHealthAt(6), Is.EqualTo(1.96f).Within(1e-5f));
            Assert.That(finale.AuthoredDamageAt(6), Is.EqualTo(1.8032f).Within(1e-5f));
            Assert.That(finale.AuthoredHealthAt(DescentSimulation.FinaleFloor), Is.EqualTo(finale.EnemyHealthMultiplier));
            Assert.That(finale.AuthoredDamageAt(DescentSimulation.FinaleFloor), Is.EqualTo(finale.EnemyDamageMultiplier));
            DescentSimulation.FoundryLevers kept = PlacedLevers();
            kept.NewFloorsFinaleRaised = false;
            Assert.That(SimulationFloor(DescentSimulation.PlacedFinaleFloor, kept).EnemyHealthMultiplier, Is.EqualTo(finale.EnemyHealthMultiplier));
        }

        // The floors' rules at their fitted numbers: the scene's services play BellRule's and AshTideRule's defaults (BellLevers,
        // AshTideLevers), which are docs/66 M2's fit (the bell 2.0 s / 16 s / 12 u/s / 7 %), and the simulation's placed
        // floors play the same (no research lever: NewFloorBell and NewFloorAsh null); the ash's last minute counts back from
        // the floor's own gate (3:00), as the simulation's floor levers give it.
        [Test]
        public void TheRulesPlayTheirFittedNumbers()
        {
            var bell = new BellLevers();
            Assert.That((bell.WarningSeconds, bell.PeriodSeconds, bell.WaveSpeed, bell.HeroShare), Is.EqualTo((2f, 16f, 12f, .07f)));
            DescentSimulation.FoundryLevers levers = PlacedLevers();
            Assert.That((levers.NewFloorBell, levers.NewFloorAsh), Is.EqualTo(((BellLevers)null, (AshTideLevers)null)),
                "the simulation's placed floors play the defaults too");
            var ash = new AshTideLevers();
            Assert.That((ash.FirstTideSeconds, ash.CycleSeconds, ash.DrainPerSecond, ash.HeroPaceShare),
                Is.EqualTo((AshTideRule.FirstTideSeconds, AshTideRule.CycleSeconds, AshTideRule.DrainPerSecond, AshTideRule.HeroPaceShare)));
            FloorDefinition observatory = Load(Observatory);
            DescentSimulation.FoundryFloor floor = SimulationFloor(5, levers);
            Assert.That(NewFloorStart.FloorLength(observatory.FoundryGateNotBeforeSeconds),
                Is.EqualTo(DescentSimulation.LaterFloorLevers(levers, floor).GateNotBeforeSeconds), "the tide's floor length");
            Assert.That(NewFloorStart.FloorLength(observatory.FoundryGateNotBeforeSeconds), Is.EqualTo(180f));
        }

        // The map choice's cards for the new floors: their lines and the levels a start there begins at.
        [Test]
        public void TheMapChoiceDescribesTheNewStarts()
        {
            Language? before = Loc.Override;
            try
            {
                Loc.Override = Language.English;
                Assert.That(MapChoiceView.Describe(4, true), Does.Contain("pillar's shadow").And.Contain("Floor 4. Start at level 53"));
                Assert.That(MapChoiceView.Describe(5, true), Does.Contain("Ash floods").And.Contain("Floor 5. Start at level 60"));
                Assert.That(MapChoiceView.Describe(3, true), Is.EqualTo(MapChoiceView.Describe(3)), "the Gardens' card as shipped");
            }
            finally
            {
                Loc.Override = before;
            }
        }

        // Floors 4 and 5 have shipped (docs/95): the foundry's climb has six stages in every build. In the Editor and a development
        // build development/floors-4-5.txt says "off" to that, and a file that names another ground for floor 1 comes before it
        // unless this one says "on". The profile points at a temporary folder.
        [Test]
        public void TheSixStagesHaveShippedAndAFileTakesThemAway()
        {
            string folder = Path.Combine(Path.GetTempPath(), "cryptforge-floors-4-5-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, DevelopmentStart.FolderName));
            ProfileLocation.DirectoryOverride = folder;
            try
            {
                DevelopmentStart.DevelopmentBuildOverride = true;
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "no file");
                Assert.That(DevelopmentStart.FloorsFourFivePath, Does.EndWith("floors-4-5.txt"));
                File.WriteAllText(DevelopmentStart.FloorsFourFivePath, string.Empty);
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "an empty file");
                File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "off");
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.False, "off");
                File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "any other text");
                File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.False, "the foundry's only");
                File.Delete(DevelopmentStart.RegionPreviewPath);
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True);
                foreach (string ground in new[] { DevelopmentStart.NewFloorPath, DevelopmentStart.OpenMapPath, DevelopmentStart.OutworksPath })
                {
                    File.WriteAllText(ground, "A");
                    Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "this file's \"on\" comes before " + ground);
                    File.Delete(DevelopmentStart.FloorsFourFivePath);
                    Assert.That(DevelopmentStart.FloorsFourFive(), Is.False, "the run is that file's: " + ground);
                    DevelopmentStart.DevelopmentBuildOverride = false;
                    Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "a release build ignores it: " + ground);
                    DevelopmentStart.DevelopmentBuildOverride = true;
                    File.Delete(ground);
                    File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
                }
                File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "off");
                DevelopmentStart.DevelopmentBuildOverride = false;
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "a release build ignores it");
            }
            finally
            {
                DevelopmentStart.DevelopmentBuildOverride = null;
                ProfileLocation.DirectoryOverride = null;
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        // docs/71 13.7: the floor-indexed unlocks hold at floors 4-6 - every hero the roster unlocks by a floor's clear
        // (CombatSetup.UnlockHeroesForFloor, by floor number) names one of floors 1-3, the same floors on both chains, so the
        // Choir of Gears, the Ashen Observatory and the placed finale unlock nothing, as the shipped finale does not; and
        // the skills' floors (HeroSkillUnlock) are floors 2 and 3, read from the shipped depth record.
        [Test]
        public void NoUnlockNamesAFloorPastTheGardens()
        {
            string[] guids = AssetDatabase.FindAssets("t:HeroDefinition", new[] { "Assets/_Project" });
            Assert.That(guids, Is.Not.Empty);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var hero = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
                Assert.That(hero, Is.Not.Null, path);
                Assert.That(hero.UnlockFloor, Is.InRange(DescentStart.FirstFloor, DescentStart.DeepestStart), path);
            }
            for (int slot = HeroSkillUnlock.FirstSlot; slot <= HeroSkillUnlock.LastSlot; slot++)
                Assert.That(HeroSkillUnlock.OpeningFloor(slot), Is.InRange(0, DescentStart.DeepestStart), $"skill {slot}");
        }
    }
}
