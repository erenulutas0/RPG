using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // docs/71 step N2 (2026-12-10): Choirmaster Nine in the scene, held to the simulation that fitted him (docs/71 sections 11
    // and 11.11; DescentSimulation.Nine.cs behind FoundryLevers.NewFloorBoss). The placed Choir's gate (Floor_ChoirOfGears,
    // "The Belfry") holds his definition in the Warden stand-in's place with its two Cinder Mites, at the simulation's share
    // (NineGateShare 3.5) with his baton's scale (NineGateWeaponScale 2.5) and the rule's own blow; his definition is the
    // simulation's body (ChoirmasterNine: 300, the Grafting Hook's 5.5 every 1.8 s at reach 1.7, a walk of 0.8); his prefab is
    // a variant of the Warden's carrying ChoirmasterNine, the greybox look (EnemyLook.Choirmaster) and the Warden's 50 %
    // enrage; the scene's numbers are the rule's, which the simulation plays at its default levers; and no other floor names
    // him. EditMode only: the assets.
    public sealed class NineSceneTests
    {
        private const string Choir = "Assets/_Project/Data/Floors/Floor_ChoirOfGears.asset";
        private const string Observatory = "Assets/_Project/Data/Floors/Floor_AshenObservatory.asset";
        private const string Definition = "Assets/_Project/Data/Enemies/Enemy_ChoirmasterNine.asset";
        private const string HookPath = "Assets/_Project/Data/Weapons/Weapon_GraftingHook.asset";
        private const string NineId = "enemy_choirmaster_nine";

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        // The simulation's six stages as the scene plays them, Nine at the Choir's gate.
        private static DescentSimulation.FoundryLevers Levers() => new DescentSimulation.FoundryLevers
        {
            Floors = DescentSimulation.PlacedFinaleFloor, NewFloorsPlaced = true, NewFloorsTiered = true, NewFloorsFinaleRaised = true,
            NewFloorBoss = DescentSimulation.NewFloorBoss.Own, NewFloorEnemies = true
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
        public void TheChoirsGateHoldsNineAtTheSimulationsShareAndBaton()
        {
            FloorDefinition asset = Load<FloorDefinition>(Choir);
            DescentSimulation.FoundryLevers levers = Levers();
            DescentSimulation.FoundryFloor floor = SimulationFloor(DescentSimulation.PlacedChoirFloor, levers);
            // Room for room, wave for wave, enemy for enemy (Nine's numbers against the simulation's body among them), the
            // gate's share and scales.
            FoundrySimulationSceneValueTests.AssertFloor(asset, floor, wraiths: true);

            int boss = Array.IndexOf(floor.Kinds, RoomKind.Boss);
            RoomDefinition gate = asset.RoomAt(boss);
            Assert.That(gate.DisplayName, Is.EqualTo("The Belfry"));
            Assert.That(gate.WaveAt(0).EnemyAt(0), Is.SameAs(Load<EnemyDefinition>(Definition)), "Nine at the Choir's gate");
            Assert.That(floor.Rooms[boss][0][0], Is.SameAs(DescentSimulation.ChoirmasterNine));
            Assert.That(gate.WaveAt(0).EnemyCount, Is.EqualTo(3));
            Assert.That(gate.WaveAt(0).EnemyAt(1).Id, Is.EqualTo("enemy_tin_chorister"), "his escort two of his choir (docs/72 10)");
            Assert.That(gate.WaveAt(0).EnemyAt(2).Id, Is.EqualTo("enemy_tin_chorister"));

            // His share, his baton and the rule's own blow, as the simulation's floor carries them and its levers read them.
            Assert.That(asset.FoundryGateHealthShare, Is.EqualTo(DescentSimulation.NineGateShare).And.EqualTo(3.5f));
            Assert.That(asset.FoundryGateWeaponScale, Is.EqualTo(DescentSimulation.NineGateWeaponScale).And.EqualTo(2.5f));
            Assert.That(asset.FoundryGateBlowScale, Is.Zero, "his toll and downbeat at the rule's own blow (today's frame)");
            DescentSimulation.FoundryLevers played = DescentSimulation.LaterFloorLevers(levers, floor);
            Assert.That(played.WardenHealthShare, Is.EqualTo(WardenRule.GateHealthShareOn(asset.FoundryGateHealthShare)));
            Assert.That(played.WardenBlowScale, Is.EqualTo(WardenRule.GateBlowScaleOn(asset.FoundryGateBlowScale)).And.EqualTo(1f));
            Assert.That(played.WardenWeaponScale, Is.EqualTo(WardenRule.GateWeaponScaleOn(asset.FoundryGateWeaponScale)).And.EqualTo(2.5f));
            // His baton's hardening through the one body both sides call: the floor's multiplier times 2.5, a float.
            float floorDamage = asset.ClimbDamageAt(DescentSimulation.PlacedChoirFloor);
            Assert.That(WardenRule.GateWeaponMultiplier(floorDamage, WardenRule.GateWeaponScaleOn(asset.FoundryGateWeaponScale)),
                Is.EqualTo((float)(floorDamage * 2.5f)));
        }

        [Test]
        public void NinesDefinitionIsTheSimulationsBody()
        {
            EnemyDefinition nine = Load<EnemyDefinition>(Definition);
            DescentSimulation.Enemy body = DescentSimulation.ChoirmasterNine;
            Assert.That(nine.Id, Is.EqualTo(NineId).And.EqualTo(BossBark.NineId));
            Assert.That(nine.DisplayName, Is.EqualTo(body.Name).And.EqualTo("Choirmaster Nine"));
            Assert.That(nine.MaximumHealth, Is.EqualTo(body.Health).And.EqualTo(300f));
            Assert.That(nine.MoveSpeed, Is.EqualTo(body.Speed).And.EqualTo(.8f), "slow: the hero leaves him in the open at the breath");
            Assert.That((nine.GoldReward, nine.ExperienceReward), Is.EqualTo((body.Gold, body.Experience)));
            Assert.That(nine.Weapon, Is.SameAs(Load<WeaponDefinition>(HookPath)), "his baton is the Grafting Hook's numbers");
            Assert.That((nine.Weapon.Damage, nine.Weapon.Interval, nine.Weapon.Range, nine.Weapon.InitialDelay),
                Is.EqualTo((body.Damage, body.Interval, body.Reach, body.InitialDelay)));
            Assert.That((body.Damage, body.Interval, body.Reach), Is.EqualTo((5.5f, 1.8f, 1.7f)));
            Assert.That(ChoirmasterRule.FeetReach, Is.GreaterThan(nine.Weapon.Range), "his feet a tenth past his reach (N1b)");
        }

        [Test]
        public void NinesPrefabIsAVariantOfTheWardensWithHisRuleAndHisPaintedSet()
        {
            EnemyDefinition nine = Load<EnemyDefinition>(Definition);
            Health prefab = nine.Prefab;
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.name, Is.EqualTo("ChoirmasterNine"));
            Assert.That(prefab.GetComponent<ChoirmasterNine>(), Is.Not.Null, "WardenSlamService reads his count off it");
            Assert.That(prefab.GetComponent<RootmotherMyrr>(), Is.Null);
            Assert.That(prefab.GetComponent<GlassRegent>(), Is.Null);
            Assert.That(prefab.GetComponent<AttackController>(), Is.Not.Null, "his baton");
            var enrage = prefab.GetComponent<EnrageBehaviour>();
            Assert.That(enrage, Is.Not.Null);
            Assert.That(new SerializedObject(enrage).FindProperty("_healthFraction").floatValue,
                Is.EqualTo(DescentSimulation.ChoirmasterNine.EnrageAt).And.EqualTo(ChoirmasterRule.PhaseTwoAt), "phase two at half");
            Assert.That(PrefabUtility.GetPrefabAssetType(prefab.gameObject), Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(prefab.gameObject).name, Is.EqualTo("ForgeWarden"),
                "the Warden's machinery (Myrr's route)");
            var look = prefab.GetComponent<EnemyLookView>();
            Assert.That(look, Is.Not.Null);
            Assert.That(look.Look, Is.EqualTo(EnemyLook.Choirmaster), "the greybox under his painted set");
            Assert.That(new SerializedObject(look).FindProperty("_paintedArt").objectReferenceValue, Is.SameAs(
                AssetDatabase.LoadAssetAtPath<Cryptforge.Art.EnemyArtSet>("Assets/_Project/Art/Characters/ChoirmasterNine/ChoirmasterNineArtSet.asset"))
                .And.Not.Null, "N3's painted set (DeliveredBossArtSetTests)");
        }

        // The scene plays the rule's numbers (WardenSlamService, BellService) - the simulation's default levers.
        [Test]
        public void TheScenePlaysTheRulesNumbersTheSimulationsDefaults()
        {
            var levers = new ChoirmasterLevers();
            Assert.That((levers.BeatSeconds, levers.BeatSecondsPhaseTwo), Is.EqualTo((ChoirmasterRule.BeatSeconds, ChoirmasterRule.BeatSecondsPhaseTwo)));
            Assert.That((levers.DownbeatRadius, levers.DownbeatShare, levers.DownbeatTelegraph),
                Is.EqualTo((ChoirmasterRule.DownbeatRadius, ChoirmasterRule.DownbeatShare, ChoirmasterRule.DownbeatTelegraph)));
            Assert.That((levers.TollShare, levers.TollOnNine, levers.TollOnEnemies),
                Is.EqualTo((ChoirmasterRule.TollShare, ChoirmasterRule.TollOnNine, ChoirmasterRule.TollOnEnemies)));
            Assert.That(ChoirmasterRule.TollOnNine, Is.EqualTo(.03f), "the bell strikes him in the open (docs/71 11.2's 0.03)");
            Assert.That((levers.FeetReach, levers.BatonRecovery, levers.BatonHold, levers.Hush, levers.OutsideShelters),
                Is.EqualTo((ChoirmasterRule.FeetReach, ChoirmasterRule.RecoverySeconds, 2, ChoirmasterRule.Hush, false)));
            Assert.That(new DescentSimulation.FoundryLevers().NineLevers, Is.Null, "the simulation's default is the rule's");
        }

        // Only the placed Choir names him: the Observatory's gate holds its own boss (the Starved Astronomer since docs/71 A2),
        // and no shipped or development floor holds him.
        [Test]
        public void OnlyTheChoirNamesNine()
        {
            FloorDefinition observatory = Load<FloorDefinition>(Observatory);
            int gate = -1;
            for (int room = 0; room < observatory.RoomCount; room++)
                if (observatory.RoomAt(room).Kind == RoomKind.Boss)
                    gate = room;
            Assert.That(observatory.RoomAt(gate).WaveAt(0).EnemyAt(0).Id, Is.EqualTo("enemy_starved_astronomer"), "the Observatory's own boss");
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(FloorDefinition), new[] { "Assets/_Project" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var floor = AssetDatabase.LoadAssetAtPath<FloorDefinition>(path);
                if (path == Choir)
                    continue;
                for (int room = 0; room < floor.RoomCount; room++)
                    for (int wave = 0; floor.RoomAt(room) != null && wave < floor.RoomAt(room).WaveCount; wave++)
                        for (int e = 0; e < floor.RoomAt(room).WaveAt(wave).EnemyCount; e++)
                            Assert.That(floor.RoomAt(room).WaveAt(wave).EnemyAt(e).Id, Is.Not.EqualTo(NineId), $"{path} room {room}");
                for (int role = 0; role < floor.HordeRoleCount; role++)
                    Assert.That(floor.HordeRoleAt(role).Id, Is.Not.EqualTo(NineId), path);
            }
        }
    }
}
