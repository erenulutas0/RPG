using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // docs/71 step A2 (2026-12-10): the Starved Astronomer in the scene, held to the simulation that fitted him (docs/71
    // sections 12 and 12.11; DescentSimulation.Astronomer.cs behind FoundryLevers.NewFloorAstronomer). The placed
    // Observatory's gate (Floor_AshenObservatory, "The Dome") holds his definition in the Warden stand-in's place with its two
    // Cinder Mites, at the simulation's share (AstronomerGateShare 3.4) with the rule's own blow and sextant; his definition
    // is the simulation's body (StarvedAstronomer: 300, the Glass Rod's 5 every 1.8 s at reach 1.7, a walk of 0.9); his
    // prefab is a variant of the Warden's carrying StarvedAstronomer, the greybox look (EnemyLook.Astronomer) and the
    // Warden's 50 % enrage; the scene's numbers are the rule's, which the simulation plays at its default levers, the beam's
    // table built here to the checksum CombatChecks pins; the view's beam stops at a wall; and no other floor names him.
    // EditMode only: the assets.
    public sealed class AstronomerSceneTests
    {
        private const string Observatory = "Assets/_Project/Data/Floors/Floor_AshenObservatory.asset";
        private const string Choir = "Assets/_Project/Data/Floors/Floor_ChoirOfGears.asset";
        private const string Definition = "Assets/_Project/Data/Enemies/Enemy_StarvedAstronomer.asset";
        private const string RodPath = "Assets/_Project/Data/Weapons/Weapon_GlassRod.asset";
        private const string AstronomerId = "enemy_starved_astronomer";

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        // The simulation's six stages as the scene plays them: Nine at the Choir's gate, the Astronomer at the Observatory's.
        private static DescentSimulation.FoundryLevers Levers() => new DescentSimulation.FoundryLevers
        {
            Floors = DescentSimulation.PlacedFinaleFloor, NewFloorsPlaced = true, NewFloorsTiered = true, NewFloorsFinaleRaised = true,
            NewFloorBoss = DescentSimulation.NewFloorBoss.Own, NewFloorAstronomer = true, NewFloorEnemies = true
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
        public void TheObservatorysGateHoldsTheAstronomerAtTheSimulationsShare()
        {
            FloorDefinition asset = Load<FloorDefinition>(Observatory);
            DescentSimulation.FoundryLevers levers = Levers();
            DescentSimulation.FoundryFloor floor = SimulationFloor(DescentSimulation.PlacedObservatoryFloor, levers);
            // Room for room, wave for wave, enemy for enemy (his numbers against the simulation's body among them), the gate's
            // share and scales.
            FoundrySimulationSceneValueTests.AssertFloor(asset, floor, wraiths: true);

            int boss = Array.IndexOf(floor.Kinds, RoomKind.Boss);
            RoomDefinition gate = asset.RoomAt(boss);
            Assert.That(gate.DisplayName, Is.EqualTo("The Dome"));
            Assert.That(gate.WaveAt(0).EnemyAt(0), Is.SameAs(Load<EnemyDefinition>(Definition)), "the Astronomer at the Observatory's gate");
            Assert.That(floor.Rooms[boss][0][0], Is.SameAs(DescentSimulation.StarvedAstronomer));
            Assert.That(gate.WaveAt(0).EnemyCount, Is.EqualTo(3));
            Assert.That(gate.WaveAt(0).EnemyAt(1).Id, Is.EqualTo("enemy_void_moth"), "his escort the Void Moths (docs/72 section 8)");
            Assert.That(gate.WaveAt(0).EnemyAt(2).Id, Is.EqualTo("enemy_void_moth"));

            // His share and the rule's own blow and sextant, as the simulation's floor carries them and its levers read them.
            Assert.That(asset.FoundryGateHealthShare, Is.EqualTo(DescentSimulation.AstronomerGateShare).And.EqualTo(3.4f));
            Assert.That(asset.FoundryGateBlowScale, Is.Zero, "his spot and beam at the rule's own blow (today's frame)");
            Assert.That(asset.FoundryGateWeaponScale, Is.EqualTo(DescentSimulation.MothHordeSextantScale).And.EqualTo(1.5f),
                "his sextant gives back what the floor's moths ease (docs/72 section 8.11)");
            Assert.That((levers.AstronomerHealthShare, levers.AstronomerBlowScale, levers.AstronomerWeaponScale), Is.EqualTo((0f, 0f, 0f)),
                "the simulation's defaults: his fitted share, his blow at 1, the sextant the moths'");
            DescentSimulation.FoundryLevers played = DescentSimulation.LaterFloorLevers(levers, floor);
            Assert.That(played.WardenHealthShare, Is.EqualTo(WardenRule.GateHealthShareOn(asset.FoundryGateHealthShare)));
            Assert.That(played.WardenBlowScale, Is.EqualTo(WardenRule.GateBlowScaleOn(asset.FoundryGateBlowScale)).And.EqualTo(1f));
            Assert.That(played.WardenWeaponScale, Is.EqualTo(WardenRule.GateWeaponScaleOn(asset.FoundryGateWeaponScale)).And.EqualTo(1.5f));
            // His spot's and beam's pay through the one body each the simulation's fight calls (the floor's blow scale 1).
            Assert.That(AstronomerRule.SpotDamage(400f, AstronomerRule.SpotShare, played.WardenBlowScale),
                Is.EqualTo(MyrrRule.SnareDamage(400f, WardenRule.BlowShare(.1f, 1f))));
            Assert.That(AstronomerRule.BeamDamage(400f, AstronomerRule.BeamShare, played.WardenBlowScale),
                Is.EqualTo(MyrrRule.SnareDamage(400f, WardenRule.BlowShare(.12f, 1f))));
        }

        [Test]
        public void HisDefinitionIsTheSimulationsBody()
        {
            EnemyDefinition astronomer = Load<EnemyDefinition>(Definition);
            DescentSimulation.Enemy body = DescentSimulation.StarvedAstronomer;
            Assert.That(astronomer.Id, Is.EqualTo(AstronomerId).And.EqualTo(BossBark.AstronomerId));
            Assert.That(astronomer.DisplayName, Is.EqualTo(body.Name).And.EqualTo("Starved Astronomer"));
            Assert.That(astronomer.MaximumHealth, Is.EqualTo(body.Health).And.EqualTo(300f));
            Assert.That(astronomer.MoveSpeed, Is.EqualTo(body.Speed).And.EqualTo(.9f));
            Assert.That((astronomer.GoldReward, astronomer.ExperienceReward), Is.EqualTo((body.Gold, body.Experience)));
            Assert.That(astronomer.Weapon, Is.SameAs(Load<WeaponDefinition>(RodPath)), "his sextant is the Glass Rod's numbers");
            Assert.That((astronomer.Weapon.Damage, astronomer.Weapon.Interval, astronomer.Weapon.Range, astronomer.Weapon.InitialDelay),
                Is.EqualTo((body.Damage, body.Interval, body.Reach, body.InitialDelay)));
            Assert.That((body.Damage, body.Interval, body.Reach), Is.EqualTo((5f, 1.8f, 1.7f)));
            Assert.That(AstronomerRule.FeetReach, Is.EqualTo(RegentRule.FeetReach).And.EqualTo(1.5f), "his feet the Regent's");
            Assert.That(body.EnrageAt, Is.EqualTo(AstronomerRule.PhaseTwoAt), "phase two at half");
        }

        [Test]
        public void HisPrefabIsAGreyboxVariantOfTheWardensWithHisRule()
        {
            EnemyDefinition astronomer = Load<EnemyDefinition>(Definition);
            Health prefab = astronomer.Prefab;
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.name, Is.EqualTo("StarvedAstronomer"));
            Assert.That(prefab.GetComponent<StarvedAstronomer>(), Is.Not.Null, "WardenSlamService turns his lens off it");
            Assert.That(prefab.GetComponent<ChoirmasterNine>(), Is.Null);
            Assert.That(prefab.GetComponent<RootmotherMyrr>(), Is.Null);
            Assert.That(prefab.GetComponent<GlassRegent>(), Is.Null);
            Assert.That(prefab.GetComponent<AttackController>(), Is.Not.Null, "his sextant");
            var enrage = prefab.GetComponent<EnrageBehaviour>();
            Assert.That(enrage, Is.Not.Null);
            Assert.That(new SerializedObject(enrage).FindProperty("_healthFraction").floatValue,
                Is.EqualTo(DescentSimulation.StarvedAstronomer.EnrageAt).And.EqualTo(AstronomerRule.PhaseTwoAt), "phase two at half");
            Assert.That(PrefabUtility.GetPrefabAssetType(prefab.gameObject), Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(prefab.gameObject).name, Is.EqualTo("ForgeWarden"),
                "the Warden's machinery (Myrr's and Nine's route)");
            var look = prefab.GetComponent<EnemyLookView>();
            Assert.That(look, Is.Not.Null);
            Assert.That(look.Look, Is.EqualTo(EnemyLook.Astronomer), "the greybox under his painted set");
            Assert.That((int)EnemyLook.Astronomer, Is.EqualTo(7), "appended: every serialized look keeps its number");
            Assert.That(new SerializedObject(look).FindProperty("_paintedArt").objectReferenceValue, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<Cryptforge.Art.EnemyArtSet>("Assets/_Project/Art/Characters/StarvedAstronomer/StarvedAstronomerArtSet.asset"))
                .And.Not.Null, "A3's painted set (DeliveredBossArtSetTests)");
        }

        // The scene plays the rule's numbers (WardenSlamService's lens and clock, AshTideService's called tide) - the
        // simulation's default levers; the beam's table this runtime built is the table CombatChecks pins.
        [Test]
        public void TheScenePlaysTheRulesNumbersTheSimulationsDefaults()
        {
            var levers = new AstronomerLevers();
            Assert.That((levers.BeamReach, levers.BeamWidth, levers.TurnSeconds, levers.TurnSecondsPhaseTwo),
                Is.EqualTo((AstronomerRule.BeamReach, AstronomerRule.BeamWidth, AstronomerRule.TurnSeconds, AstronomerRule.TurnSecondsPhaseTwo)));
            Assert.That((levers.WedgeDegrees, levers.WedgeDegreesPhaseTwo, levers.BeamShare, levers.FlareSeconds),
                Is.EqualTo((AstronomerRule.WedgeDegrees, AstronomerRule.WedgeDegreesPhaseTwo, AstronomerRule.BeamShare, AstronomerRule.FlareSeconds)));
            Assert.That((levers.Reverses, levers.PassTenths, levers.Occluded, levers.SpacingSeconds, levers.DwellSeconds, levers.BeamFrom),
                Is.EqualTo((true, AstronomerRule.PassTenths, AstronomerRule.Occluded, AstronomerRule.SpacingSeconds, AstronomerRule.DwellSeconds, 0f)));
            Assert.That((levers.SpotEvery, levers.SpotEveryPhaseTwo, levers.SpotTelegraph, levers.SpotRadius, levers.SpotShare),
                Is.EqualTo((AstronomerRule.SpotEvery, AstronomerRule.SpotEveryPhaseTwo, AstronomerRule.SpotTelegraph, AstronomerRule.SpotRadius, AstronomerRule.SpotShare)));
            Assert.That((levers.Calls, levers.CallWarningSeconds, levers.CallRiseUnitsPerSecond, levers.CallLineY, levers.CallEbbUnitsPerSecond, levers.DrainsWhileRising),
                Is.EqualTo((true, AstronomerRule.CallWarningSeconds, AstronomerRule.CallRiseUnitsPerSecond, AstronomerRule.CallLineY, AstronomerRule.CallEbbUnitsPerSecond, false)));
            Assert.That(levers.FeetReach, Is.EqualTo(AstronomerRule.FeetReach));
            Assert.That((AstronomerRule.DwellSeconds, AstronomerRule.SpacingSeconds, AstronomerRule.Occluded), Is.EqualTo((.4f, 1f, true)),
                "A1b's rows, the lead's dwell (docs/71 12.11)");
            Assert.That(AstronomerRule.CallLineY, Is.EqualTo(35f), "the owner's permanent squeeze to the middle terrace's top");
            Assert.That(new DescentSimulation.FoundryLevers().AstronomerLevers, Is.Null, "the simulation's default is the rule's");

            // The beam's table built by this runtime (the Editor's Mono): the checksum CombatChecks pins (.NET).
            Assert.That(AstronomerRule.TableChecksum(), Is.EqualTo(AstronomerRule.UnitTableChecksum));

            // The scene's called tide is the simulation's: CalledTide on the floor's AshTide at AshTideRule's defaults.
            var tide = new AshTide(new AshTideLevers(), AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            var called = new CalledTide(tide);
            Assert.That((called.LineY, called.WarningSeconds, called.RiseUnitsPerSecond, called.EbbUnitsPerSecond, called.DrainsWhileRising),
                Is.EqualTo((35f, 3f, 2.5f, 4f, false)));
            Assert.That(new DescentSimulation.FoundryLevers().NewFloorAsh, Is.Null, "the simulation's placed Observatory plays the defaults too");
        }

        // The view draws the beam stopped at the first solid cell along it (the strike reads the shadow at the hero,
        // LensSweep.Shaded): west from beside the north-west telescope it stops at the telescope's face; over the open north
        // terrace it reaches its whole 6.
        [Test]
        public void TheBeamsLightStopsAtAWall()
        {
            OpenMap map = AshenObservatoryLayout.Layout.Build();
            float west = LensSweepView.LitLength(map, -15f, 45.5f, -1f, 0f, AstronomerRule.BeamReach);
            Assert.That(west, Is.EqualTo(2f).Within(AstronomerRule.BeamReach / 50f), "the telescope's east face at x -17");
            Assert.That(LensSweepView.LitLength(map, 8f, 40f, 1f, 0f, AstronomerRule.BeamReach), Is.EqualTo(AstronomerRule.BeamReach),
                "the open north terrace");
            Assert.That(AstronomerRule.Shaded(map, -20.2f, 45.5f, -15f, 45.5f), Is.True, "a walker behind it is in its shadow");
        }

        // Only the placed Observatory names him: the Choir keeps Nine, and no shipped or development floor holds him.
        [Test]
        public void OnlyTheObservatoryNamesHim()
        {
            FloorDefinition choir = Load<FloorDefinition>(Choir);
            for (int room = 0; room < choir.RoomCount; room++)
                if (choir.RoomAt(room).Kind == RoomKind.Boss)
                    Assert.That(choir.RoomAt(room).WaveAt(0).EnemyAt(0).Id, Is.EqualTo("enemy_choirmaster_nine"), "the Choir's own boss");
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(FloorDefinition), new[] { "Assets/_Project" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var floor = AssetDatabase.LoadAssetAtPath<FloorDefinition>(path);
                if (path == Observatory)
                    continue;
                for (int room = 0; room < floor.RoomCount; room++)
                    for (int wave = 0; floor.RoomAt(room) != null && wave < floor.RoomAt(room).WaveCount; wave++)
                        for (int e = 0; e < floor.RoomAt(room).WaveAt(wave).EnemyCount; e++)
                            Assert.That(floor.RoomAt(room).WaveAt(wave).EnemyAt(e).Id, Is.Not.EqualTo(AstronomerId), $"{path} room {room}");
                for (int role = 0; role < floor.HordeRoleCount; role++)
                    Assert.That(floor.HordeRoleAt(role).Id, Is.Not.EqualTo(AstronomerId), path);
            }
        }
    }
}
