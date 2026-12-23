using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/70's three shared weapons in the scene (built 2026-12-07 behind development/shared-weapons.txt; docs/70 "Built in
    // the scene"): with the switch the Gravity Anvil, Ember Mines and the Searing Lance are in the pool - the cards a run draws
    // from are the simulation's catalogue with the three in, a card taken joins the hero's attack - and each does its job in a
    // fight placed by hand: the anvil dazes what it crushes (an elite half, the gate boss never), the lance pierces the line
    // behind its target (x1.5 on an elite), a mine laid round the hero bursts on the enemy that steps on it. A frame with eight
    // mines on the floor allocates nothing. Without the switch the catalogue is as shipped and none of the three can be had.
    public sealed class SharedWeaponsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Frame = 1f / 60f;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Shared weapons cleanup " + System.Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // The foundry (the roster's catalogue), with shared-weapons.txt holding switchText (null: no file), the run's hero
        // starting with startWeapon where named, and docs/69's three heroes' files (and nix.txt) where asked.
        private static IEnumerator Load(string switchText, string startWeapon = null, bool sixHeroes = false, int seed = 0)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (switchText != null)
                File.WriteAllText(DevelopmentStart.SharedWeaponsPath, switchText);
            TestProfile.StartWith(startWeapon);
            if (sixHeroes)
            {
                File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
                File.WriteAllText(DevelopmentStart.BastionPath, "on");
                File.WriteAllText(DevelopmentStart.VoltwrightPath, "on");
                File.WriteAllText(DevelopmentStart.BeaconkeeperPath, "on");
            }
            if (seed != 0)
                File.WriteAllText(DevelopmentStart.RunSeedPath, seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Time.timeScale = 1;
            Time.captureDeltaTime = Frame;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
        }

        private static CombatSetup Setup => Object.FindFirstObjectByType<CombatSetup>();
        private static AttackController HeroAttack => Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<AttackController>();
        private static string[] Catalogue(CombatSetup setup) => setup.Upgrades.WeaponCards.Select(c => c.Id).ToArray();

        // The encounter and every attack off, the hero unfallable, and its targets these dummies alone (floor offsets from the
        // hero), so a test places its own fight.
        private static Health[] Dummies(float health, params Vector2[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            CombatSetup setup = Setup;
            setup.HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            Health hero = HeroAttack.GetComponent<Health>();
            hero.Heal(1000000f);
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Shared weapon dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(health);
                dummies[i].transform.position = hero.transform.position +
                    new Vector3(offsets[i].x, ArenaFloor.WorldY(offsets[i].y), 0f);
            }
            hero.GetComponent<Targeting>().SetCandidates(dummies);
            return dummies;
        }

        private static IEnumerator Strike(AttackController attack, int strikes = 1)
        {
            int before = attack.AttackCount;
            attack.enabled = true;
            for (int i = 0; i < 600 && attack.AttackCount < before + strikes; i++)
                yield return null;
            attack.enabled = false;
            Assert.That(attack.AttackCount, Is.EqualTo(before + strikes), "the weapon struck");
        }

        private static float DazeLeft(Health enemy) => enemy.TryGetComponent(out SlowStatus slow) ? slow.State.DazeLeft : 0f;

        // Without the file (or with "off") the scene's catalogue is the shipped one, even with docs/69's three heroes on the
        // roster (their signatures then empty the pool, docs/69 11.1), nothing of the three is wired, and a start weapon naming
        // one of them is no weapon the scene holds.
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSwitchTheCatalogueIsAsShipped([Values(null, "off")] string switchText,
            [Values(false, true)] bool sixHeroes)
        {
            yield return Load(switchText, GravityAnvilRule.WeaponId, sixHeroes);
            CombatSetup setup = Setup;
            Assert.That(setup.SharedWeaponsJoined, Is.False);
            Assert.That((setup.Shared, setup.SharedView, HeroAttack.Shared), Is.EqualTo(((SharedWeaponsKit)null,
                (SharedWeaponsView)null, (SharedWeaponsKit)null)));
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo("weapon_sword"), "start-weapon.txt cannot name what the scene lacks");
            var levers = new DescentSimulation.FoundryLevers { SharedWeapons = SharedWeaponsJoin.Never };
            if (sixHeroes)
            {
                levers.RiftbladeOnRoster = true;
                levers.NewHeroesOnRoster = SharedWeaponPool.NewHeroIds;
            }
            Assert.That(Catalogue(setup), Is.EqualTo(DescentSimulation.CatalogueFor("weapon_sword", levers).Select(w => w.Id).ToArray()));
            Assert.That(Catalogue(setup), Is.EqualTo(sixHeroes ? new[] { "weapon_sword" }
                : new[] { "weapon_sword", "weapon_daggers", WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }));
            foreach (string id in SharedWeaponPool.WeaponIds)
                Assert.That(Catalogue(setup), Does.Not.Contain(id));
            LogAssert.NoUnexpectedReceived();
        }

        // With the file the three are in the pool after the shipped weapons: the shipped roster's cards (the Vanguard's Sword,
        // the Daggers, the Mortar, the Bow, the Saw, then the three) and the six-hero roster's (its Sword, then the three) - the
        // simulation's catalogue with SharedWeapons Always, in its order. A new weapon taken from the six-hero roster's offers
        // is one of the three and joins the hero's attack.
        [UnityTest, Timeout(180000)]
        public IEnumerator WithTheSwitchTheCardsHoldTheThreeAndOneTakenJoinsTheAttack([Values(false, true)] bool sixHeroes)
        {
            yield return Load("on", sixHeroes: sixHeroes, seed: 7070);
            CombatSetup setup = Setup;
            Assert.That(setup.SharedWeaponsJoined, Is.True);
            Assert.That(HeroAttack.Shared, Is.SameAs(setup.Shared).And.Not.Null);
            var levers = new DescentSimulation.FoundryLevers { SharedWeapons = SharedWeaponsJoin.Always };
            if (sixHeroes)
            {
                levers.RiftbladeOnRoster = true;
                levers.NewHeroesOnRoster = SharedWeaponPool.NewHeroIds;
            }
            string[] expected = DescentSimulation.CatalogueFor("weapon_sword", levers).Select(w => w.Id).ToArray();
            Assert.That(Catalogue(setup), Is.EqualTo(expected), "the simulation's catalogue with the three in, in its order");
            Assert.That(Catalogue(setup), Is.EqualTo((sixHeroes ? new[] { "weapon_sword" }
                : new[] { "weapon_sword", "weapon_daggers", WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId })
                .Concat(SharedWeaponPool.WeaponIds).ToArray()));
            if (!sixHeroes)
            {
                LogAssert.NoUnexpectedReceived();
                yield break;
            }

            HeroAttack.enabled = false;
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            UpgradeService upgrades = setup.Upgrades;
            for (int i = 0; i < 120 && upgrades.Loadout.Count < 2; i++)
            {
                if (upgrades.CurrentOffer == null)
                    setup.Run.GrantBonusUpgrade();
                UpgradeOffer offer = upgrades.CurrentOffer;
                int take = 0;
                for (int slot = 0; slot < offer.Choices.Count; slot++)
                    if (offer.Choices[slot].Category == OfferCategory.NewWeapon)
                    {
                        take = slot;
                        break;
                    }
                Assert.That(setup.Choices.TrySelect(setup.Choices.Current, take), Is.True);
            }
            Assert.That(upgrades.Loadout.Count, Is.EqualTo(2), "a new weapon taken within 120 offers");
            string taken = upgrades.Loadout.At(1).WeaponId;
            Assert.That(SharedWeaponPool.WeaponIds, Does.Contain(taken));
            Assert.That(new[] { GravityAnvilRule.WeaponId, EmberMineRule.WeaponId }, Does.Contain(taken),
                "the crowd-weapon guarantee hands the Vanguard the Anvil or the Mines first");
            Assert.That(HeroAttack.WeaponCount, Is.EqualTo(2), "it joined the hero's attack");
            LogAssert.NoUnexpectedReceived();
        }

        // The Gravity Anvil: its strike crushes its target and every enemy in its ring for the full blow and pins them -
        // GravityAnvilRule.DazeSeconds each, an elite half, a gate boss none - and an enemy outside the ring is untouched.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheAnvilDazesWhatItCrushes()
        {
            yield return Load("on", GravityAnvilRule.WeaponId);
            CombatSetup setup = Setup;
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo(GravityAnvilRule.WeaponId));
            Health[] dummies = Dummies(10000f, new Vector2(2f, 0f), new Vector2(3f, 0f), new Vector2(3.5f, .5f), new Vector2(2.5f, 1f),
                new Vector2(9f, 0f));
            Health target = dummies[0], plain = dummies[1], elite = dummies[2], boss = dummies[3], far = dummies[4];
            SharedWeaponsKit kit = setup.Shared;
            kit.IsElite = enemy => ReferenceEquals(enemy, elite);
            kit.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            yield return Strike(HeroAttack);
            float blow = setup.Weapon.Damage;
            foreach (Health struck in new[] { target, plain, elite })
                Assert.That(10000f - struck.Current, Is.EqualTo(blow).Within(1e-3f), struck.name + ": the full blow");
            Assert.That(far.Current, Is.EqualTo(10000f), "outside the ring");
            Assert.That(DazeLeft(target), Is.EqualTo(GravityAnvilRule.DazeSeconds).Within(.05f), "pinned");
            Assert.That(DazeLeft(plain), Is.EqualTo(GravityAnvilRule.DazeSeconds).Within(.05f), "its ring pinned");
            Assert.That(DazeLeft(elite), Is.EqualTo(GravityAnvilRule.DazeSeconds * GravityAnvilRule.EliteDazeShare).Within(.05f),
                "an elite half");
            Assert.That(DazeLeft(boss), Is.Zero, "a gate boss never");
            Assert.That(DazeLeft(far), Is.Zero);
            Assert.That(kit.AnvilDazed, Is.EqualTo(3));
            Assert.That(target.GetComponent<SlowStatus>().IsDazed, Is.True, "no walk, no swing");
            yield return null;
            Assert.That(setup.SharedView.ShownAnvils, Is.GreaterThan(0), "the anvil drops");
            UnityEngine.Rendering.SortingGroup anvil = setup.SharedView.ShownAnvil;
            Assert.That(anvil.sortingOrder, Is.EqualTo(GroundedSorting.ActorOrder), "it sorts with the actors");
            Assert.That(target.transform.position.y - anvil.transform.position.y, Is.InRange(.001f, .05f), "just before its target");
            Assert.That(setup.SharedView.ShownRings, Is.GreaterThan(0), "its ring");
            Assert.That(setup.SharedView.ShownDazeMarks, Is.EqualTo(3), "a daze mark over each pinned enemy");
            for (int i = 0; i < 60; i++)
                yield return null;
            Assert.That(DazeLeft(target), Is.Zero, "the pin runs out");
            LogAssert.NoUnexpectedReceived();
        }

        // The Searing Lance: the full thrust on its target and PierceFraction of it on the two enemies on the line behind it
        // within its reach - x1.5 on an elite (EliteRule.EliteShareOf through the loadout) - and nothing off the line or past it.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheLancePiercesTwoInALine()
        {
            yield return Load("on", SearingLanceRule.WeaponId);
            CombatSetup setup = Setup;
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo(SearingLanceRule.WeaponId));
            Assert.That(setup.Weapon.EliteShare, Is.EqualTo(SearingLanceRule.EliteShare));
            Health[] dummies = Dummies(10000f, new Vector2(2f, 0f), new Vector2(3f, .2f), new Vector2(3.8f, -.2f),
                new Vector2(3f, 1.5f), new Vector2(5.5f, 0f));
            Health target = dummies[0], behind = dummies[1], elite = dummies[2], aside = dummies[3], past = dummies[4];
            HeroAttack.Elites = new List<IDamageable> { elite };
            yield return Strike(HeroAttack);
            float thrust = setup.Weapon.Damage;
            Assert.That(10000f - target.Current, Is.EqualTo(thrust).Within(1e-3f), "the thrust");
            Assert.That(10000f - behind.Current, Is.EqualTo(thrust * SearingLanceRule.PierceFraction).Within(1e-3f), "pierced");
            Assert.That(10000f - elite.Current,
                Is.EqualTo(thrust * SearingLanceRule.PierceFraction * SearingLanceRule.EliteShare).Within(1e-3f), "pierced, x1.5");
            Assert.That(aside.Current, Is.EqualTo(10000f), "off the line");
            Assert.That(past.Current, Is.EqualTo(10000f), "past the lance's reach");
            Assert.That(setup.Shared.LancePierced, Is.EqualTo(2));
            yield return null;
            Assert.That(setup.SharedView.ShownStreaks, Is.GreaterThan(0), "the streak");
            LogAssert.NoUnexpectedReceived();
        }

        // Ember Mines: with an enemy within its reach the weapon lays a mine on the ring round the hero (EmberMineRule.Spot); it
        // arms, and an enemy stepping on it sets it off - the burst lands on every enemy within its blast - and the mine is gone.
        [UnityTest, Timeout(120000)]
        public IEnumerator AMineBurstsOnAnEnemyThatStepsOnIt()
        {
            yield return Load("on", EmberMineRule.WeaponId);
            CombatSetup setup = Setup;
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo(EmberMineRule.WeaponId));
            Health[] dummies = Dummies(10000f, new Vector2(4.5f, 0f), new Vector2(-4.5f, 3f));
            Health walker = dummies[0], bystander = dummies[1];
            AttackController attack = HeroAttack;
            attack.enabled = true;
            for (int i = 0; i < 120 && (attack.Mines == null || attack.Mines.Count == 0 || !attack.Mines.IsArmed(0)); i++)
                yield return null;
            attack.enabled = false;
            Assert.That(attack.Mines.Count, Is.GreaterThan(0), "a mine laid");
            Assert.That(attack.Mines.IsArmed(0), Is.True, "and armed");
            Vector3 hero = attack.transform.position;
            EmberMineRule.Spot(0, hero.x, ArenaFloor.FloorY(hero.y), EmberMineRule.RingRadius, out float x, out float y);
            Assert.That((attack.Mines.X(0), attack.Mines.Y(0)), Is.EqualTo((x, y)), "on the ring round the hero");
            Assert.That(walker.Current, Is.EqualTo(10000f), "nothing yet: no one stepped on it");
            Assert.That(setup.SharedView.ShownStuds, Is.EqualTo(attack.Mines.Count), "each mine a stud");
            int mines = attack.Mines.Count;
            walker.transform.position = new Vector3(x, ArenaFloor.WorldY(y), walker.transform.position.z);
            attack.enabled = true;
            yield return null;
            attack.enabled = false;
            Assert.That(10000f - walker.Current, Is.EqualTo(setup.Weapon.Damage).Within(1e-3f), "the burst");
            Assert.That(bystander.Current, Is.EqualTo(10000f), "outside the blast");
            Assert.That(setup.Shared.MinesBurst, Is.EqualTo(1));
            Assert.That(attack.Mines.Count, Is.EqualTo(mines - 1), "the mine is spent");
            yield return null;
            Assert.That(setup.SharedView.ShownRings, Is.GreaterThan(0), "the burst's ring");
            LogAssert.NoUnexpectedReceived();
        }

        // A frame with the field full - eight mines, none stepped on - and the view placing them allocates nothing: the field's
        // fixed pool, the targeting's checks, the studs' renderers. GC.Alloc samples on this thread, as NewHeroesFlowTests counts.
        [UnityTest, Timeout(120000)]
        public IEnumerator AFrameWithEightMinesAllocatesNothing()
        {
            yield return Load("on", EmberMineRule.WeaponId);
            CombatSetup setup = Setup;
            Dummies(1000000f, new Vector2(4.5f, 0f));
            AttackController attack = HeroAttack;
            attack.enabled = true;
            for (int i = 0; i < 60 * 12 && (attack.Mines == null || attack.Mines.Count < EmberMineRule.Cap); i++)
                yield return null;
            attack.enabled = false;
            Assert.That(attack.Mines.Count, Is.EqualTo(EmberMineRule.Cap), "eight mines on the floor");
            System.Action frame = () => attack.Step(Frame);
            System.Action look = () => setup.SharedView.Refresh(Frame);
            frame();
            look();
            int total = 0;
            var report = new System.Text.StringBuilder();
            foreach (var (name, action) in new[] { ("attacker", frame), ("view", look) })
            {
                int count = Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total += count;
            }
            TestContext.Out.WriteLine("GC.Alloc samples a frame with eight mines: " + report);
            Assert.That(attack.Mines.Count, Is.EqualTo(EmberMineRule.Cap));
            Assert.That(setup.SharedView.ShownStuds, Is.EqualTo(EmberMineRule.Cap));
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        private static int Allocations(System.Action action)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }
    }
}
