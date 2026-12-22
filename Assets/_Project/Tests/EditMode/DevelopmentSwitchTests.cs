using System;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Save;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // The development folder's switches (DevelopmentStart) and their one gate (the review of 2026-12-04): the Editor and a
    // development build act on every file, a release build - the platform's answer stood in for by DevelopmentBuildOverride -
    // on none, gate-arrival.txt included. It was the one switch that read its file in a release build, so a file a
    // development APK left on the phone kept the map choice shut and played the arrival. The profile points at a temporary
    // folder, so the Editor's own development files are never read or written.
    public sealed class DevelopmentSwitchTests
    {
        private string _folder;

        [SetUp]
        public void PointTheProfileAtATemporaryFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-development-start-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_folder, DevelopmentStart.FolderName));
            ProfileLocation.DirectoryOverride = _folder;
        }

        [TearDown]
        public void RestoreTheBuildAndTheProfile()
        {
            DevelopmentStart.DevelopmentBuildOverride = null;
            ProfileLocation.DirectoryOverride = null;
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        // Every file a device session sets, each to a value its switch acts on ("off" for what has shipped, docs/95): the run a
        // release build starts is a player's all the same - the map choice, the foundry, the authored floor, a fresh seed, skill
        // 1 alone, the six heroes, floors 4 and 5.
        [Test]
        public void AReleaseBuildIgnoresEveryDevelopmentFileTheGateArrivalIncluded()
        {
            FloorDefinition[] proofs = Resources.LoadAll<FloorDefinition>(DevelopmentStart.ResourcesFolder);
            Assert.That(proofs, Is.Not.Empty, "A development floor for start-floor.txt to name.");
            string proofId = proofs[0].Id;
            Assert.That(proofId, Is.Not.Empty);
            var authored = ScriptableObject.CreateInstance<FloorDefinition>();
            try
            {
                Write(DevelopmentStart.GateArrivalPath, "enabled");
                Write(DevelopmentStart.AutopilotPath, "standing");
                Write(DevelopmentStart.HordeProbePath, "40");
                Write(DevelopmentStart.FloorClockPath, "250");
                Write(DevelopmentStart.SkillsPath, "3");
                Write(DevelopmentStart.OutworksPath, "on");
                Write(DevelopmentStart.JumpButtonPath, "on");
                Write(DevelopmentStart.OpenMapPath, "B");
                Write(DevelopmentStart.NewFloorPath, "observatory");
                Write(DevelopmentStart.WeaponRosterPath, "on");
                Write(DevelopmentStart.HeroPath, "hero_ilya");
                Write(DevelopmentStart.RiftbladePath, "off");
                Write(DevelopmentStart.BastionPath, "off");
                Write(DevelopmentStart.VoltwrightPath, "off");
                Write(DevelopmentStart.BeaconkeeperPath, "off");
                Write(DevelopmentStart.FloorsFourFivePath, "off");
                Write(DevelopmentStart.ProgressionPath, "on");
                Write(DevelopmentStart.SharedWeaponsPath, "off");
                Write(DevelopmentStart.ResumePath, "off");
                Write(DevelopmentStart.FirstRunPath, "new 1");
                Write(DevelopmentStart.ArenaSixHeroesPath, "on");
                Write(DevelopmentStart.AchievementsPath, "off");
                Write(DevelopmentStart.HudClearPath, "on");
                Write(DevelopmentStart.SoundPath, "on");
                Write(DevelopmentStart.SettingsPath, "off");
                Write(DevelopmentStart.DailyPath, "on");
                Write(DevelopmentStart.GoalsPath, "on");
                Write(DevelopmentStart.PaintedFramesPath, string.Empty);
                Write(DevelopmentStart.PuppetPath, string.Empty);
                Write(DevelopmentStart.StartWeaponPath, "weapon_staff");
                Write(DevelopmentStart.AdsPath, "Skipped");
                Write(DevelopmentStart.MapChoicePath, "off");
                Write(DevelopmentStart.StartFloorPath, proofId);
                Write(DevelopmentStart.RunSeedPath, "1234");

                Assert.That(DevelopmentStart.GateArrival(), Is.True, "The Editor, as the platform answers, reads the files.");

                DevelopmentStart.DevelopmentBuildOverride = true;
                Assert.That((DevelopmentStart.GateArrival(), DevelopmentStart.Autopilot(), DevelopmentStart.AutopilotMode()),
                    Is.EqualTo((true, true, "standing")));
                Assert.That((DevelopmentStart.HordeProbe(), DevelopmentStart.FloorClockStart(), DevelopmentStart.SkillSlots()),
                    Is.EqualTo((40, 250f, 3)));
                Assert.That((DevelopmentStart.Outworks(), DevelopmentStart.WeaponRoster(), DevelopmentStart.PaintedFrames(),
                    DevelopmentStart.Puppet()), Is.EqualTo((true, true, true, true)));
                Assert.That(DevelopmentStart.JumpButton(), Is.True, "The jump probe's button (docs/62 section 13).");
                Assert.That(DevelopmentStart.OpenMapSwitch(), Is.EqualTo("B"), "The open map's layout (docs/65 B4a).");
                Assert.That(DevelopmentStart.NewFloorSwitch(), Is.EqualTo("observatory"), "The new floor (docs/66 M1).");
                Assert.That(DevelopmentStart.Riftblade(), Is.False, "The Riftblade off the roster (docs/46).");
                Assert.That((DevelopmentStart.Bastion(), DevelopmentStart.Voltwright(), DevelopmentStart.Beaconkeeper()),
                    Is.EqualTo((false, false, false)), "docs/69's three off the roster.");
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.False, "The climb of four stages.");
                Assert.That(DevelopmentStart.Progression(), Is.True, "docs/67's progression lever.");
                Assert.That((DevelopmentStart.SharedWeapons(), DevelopmentStart.SharedWeaponsWhen()),
                    Is.EqualTo((false, Cryptforge.Progression.SharedWeaponsJoin.Never)), "docs/70's three out of the pool.");
                Assert.That(DevelopmentStart.Resume(), Is.False, "No checkpoint.");
                Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.True, "The local arena under the six heroes' table.");
                Assert.That(DevelopmentStart.Achievements(), Is.False, "docs/76's achievements off.");
                Assert.That(DevelopmentStart.HudClear(), Is.True, "The HUD's readability fixes.");
                Assert.That(DevelopmentStart.Sound(), Is.True, "The sounds.");
                Assert.That(DevelopmentStart.Settings(), Is.False, "The screens with their own rows.");
                Assert.That(DevelopmentStart.Daily(), Is.True, "The trial of the day.");
                Assert.That(DevelopmentStart.Goals(), Is.True, "The near goals.");
                Assert.That((DevelopmentStart.HeroId(), DevelopmentStart.StartWeaponId(), DevelopmentStart.AdsOutcome()),
                    Is.EqualTo(("hero_ilya", "weapon_staff", "skipped")));
                Assert.That((DevelopmentStart.MapChoiceOff(), DevelopmentStart.NamesStartFloor(), DevelopmentStart.AllHeroesOpen()),
                    Is.EqualTo((true, true, true)));
                Assert.That(DevelopmentStart.OffersMapChoice(), Is.False);
                Assert.That(DevelopmentStart.TryRunSeed(out int chosen), Is.True);
                Assert.That(chosen, Is.EqualTo(1234));
                Assert.That(DevelopmentStart.FirstFloor(authored).Id, Is.EqualTo(proofId));

                Assert.That((DevelopmentStart.FirstRun(), DevelopmentStart.FirstRunReplay()), Is.EqualTo((true, "new 1")),
                    "The new player's guidance, this profile taken for a new player's.");

                DevelopmentStart.DevelopmentBuildOverride = false;
                Assert.That((DevelopmentStart.FirstRun(), DevelopmentStart.FirstRunReplay()), Is.EqualTo((true, (string)null)),
                    "The guidance has shipped; nobody is taken for a new player by a file.");
                Assert.That(DevelopmentStart.GateArrival(), Is.False, "No arrival in a release build.");
                Assert.That(DevelopmentStart.OffersMapChoice(), Is.True, "A release build's run starts on the map choice.");
                Assert.That((DevelopmentStart.Autopilot(), DevelopmentStart.AutopilotMode()), Is.EqualTo((false, string.Empty)));
                Assert.That((DevelopmentStart.HordeProbe(), DevelopmentStart.FloorClockStart(), DevelopmentStart.SkillSlots()),
                    Is.EqualTo((0, 0f, 1)));
                // The weapon roster ships on (docs/63 section 15): a release build reads no file, so it plays the roster - its
                // "off" file is a development switch, and the file's "on" changes nothing there.
                Assert.That((DevelopmentStart.Outworks(), DevelopmentStart.WeaponRoster(), DevelopmentStart.PaintedFrames(),
                    DevelopmentStart.Puppet()), Is.EqualTo((false, true, false, false)));
                Assert.That(DevelopmentStart.JumpButton(), Is.False, "No jump button, and no jump, in a release build.");
                Assert.That(DevelopmentStart.OpenMapSwitch(), Is.Null, "No open map in a release build.");
                Assert.That(DevelopmentStart.NewFloorSwitch(), Is.Null, "No new floor in a release build.");
                // What has shipped (docs/95 decisions 10, 12, 13, 15 and 24): on, though each file says "off".
                Assert.That(DevelopmentStart.Riftblade(), Is.True, "The Riftblade ships.");
                Assert.That((DevelopmentStart.Bastion(), DevelopmentStart.Voltwright(), DevelopmentStart.Beaconkeeper()),
                    Is.EqualTo((true, true, true)), "docs/69's three ship.");
                for (int i = 0; i < DevelopmentStart.DevelopmentHeroResourcePaths.Length; i++)
                    Assert.That(DevelopmentStart.DevelopmentHeroOn(i), Is.True, DevelopmentStart.DevelopmentHeroResourcePaths[i]);
                Assert.That(DevelopmentStart.FloorsFourFive(), Is.True, "Floors 4 and 5 ship.");
                Assert.That((DevelopmentStart.SharedWeapons(), DevelopmentStart.SharedWeaponsWhen()),
                    Is.EqualTo((true, Cryptforge.Progression.SharedWeaponsJoin.Always)), "docs/70's three ship with them.");
                Assert.That((DevelopmentStart.Resume(), DevelopmentStart.Achievements(), DevelopmentStart.Settings()),
                    Is.EqualTo((true, true, true)), "So do the kept climb, the achievements and the settings page.");
                Assert.That(DevelopmentStart.Progression(), Is.False, "No progression lever in a release build: today's game.");
                Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.False, "The shipped arena's table in a release build.");
                Assert.That(Cryptforge.Arena.ArenaTables.Local(DevelopmentStart.ArenaSixHeroes()),
                    Is.SameAs(Cryptforge.Arena.ArenaRules.Current));
                Assert.That(DevelopmentStart.HudClear(), Is.False, "The screens as shipped in a release build.");
                Assert.That(DevelopmentStart.Sound(), Is.False, "A release build is as silent as it shipped.");
                Assert.That(DevelopmentStart.Daily(), Is.False, "No trial of the day in a release build.");
                Assert.That(DevelopmentStart.Goals(), Is.False, "And the result screen.");
                Assert.That((DevelopmentStart.HeroId(), DevelopmentStart.StartWeaponId(), DevelopmentStart.AdsOutcome()),
                    Is.EqualTo(((string)null, (string)null, (string)null)));
                Assert.That((DevelopmentStart.MapChoiceOff(), DevelopmentStart.NamesStartFloor(), DevelopmentStart.AllHeroesOpen()),
                    Is.EqualTo((false, false, false)), "Every hero locked as the profile says, too.");
                Assert.That(DevelopmentStart.TryRunSeed(out int none), Is.False);
                Assert.That(none, Is.Zero);
                Assert.That(DevelopmentStart.FirstFloor(authored), Is.SameAs(authored));
            }
            finally
            {
                Object.DestroyImmediate(authored);
            }
        }

        // The arena previews and the depth proof, which keep the foundry's switches off in a development build: a release
        // build plays the foundry whatever they say, offers its map, and never plays the arrival.
        [TestCase("wide")]
        [TestCase("hall")]
        public void AReleaseBuildPlaysTheFoundryWhateverThePreviewAndTheDepthProofSay(string region)
        {
            Write(DevelopmentStart.RegionPreviewPath, region);
            Write(DevelopmentStart.DepthProofPath, "enabled");
            Write(DevelopmentStart.GateArrivalPath, "enabled");

            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That((DevelopmentStart.WideRegionPreview(), DevelopmentStart.HallRegion(), DevelopmentStart.FoundryRegion(),
                DevelopmentStart.DepthProof()), Is.EqualTo((region == "wide", region == "hall", false, true)));
            Assert.That((DevelopmentStart.GateArrival(), DevelopmentStart.OffersMapChoice()), Is.EqualTo((false, false)));

            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That((DevelopmentStart.WideRegionPreview(), DevelopmentStart.HallRegion(), DevelopmentStart.FoundryRegion(),
                DevelopmentStart.DepthProof()), Is.EqualTo((false, false, true, false)));
            Assert.That((DevelopmentStart.GateArrival(), DevelopmentStart.OffersMapChoice()), Is.EqualTo((false, true)));
        }

        // docs/65 B4a's open-map.txt: its first line names the layout ("A", "B", "C"; any other text A, OpenMapStart), read
        // only on the foundry; no file, or nothing in it, is no open map.
        [TestCase("A", "A")]
        [TestCase("c", "C")]
        [TestCase("on", "A")]
        [TestCase("  B  \n", "B")]
        public void TheOpenMapsFileNamesItsLayout(string text, string key)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch()), Is.Null, "No file, no open map.");
            Write(DevelopmentStart.OpenMapPath, text);
            Assert.That(OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch()), Is.EqualTo(key));
            Write(DevelopmentStart.OpenMapPath, "   ");
            Assert.That(DevelopmentStart.OpenMapSwitch(), Is.Null, "Nothing in it, no open map.");
            Write(DevelopmentStart.OpenMapPath, text);
            Write(DevelopmentStart.RegionPreviewPath, "hall");
            Assert.That(DevelopmentStart.OpenMapSwitch(), Is.Null, "Only on the foundry.");
        }

        // docs/66 M1's new-floor.txt: its first line names the floor ("choir" or "observatory", either case; any other text
        // the Choir, NewFloorStart), read only on the foundry; no file, or nothing in it, is no new floor.
        [TestCase("choir", "choir")]
        [TestCase("Observatory", "observatory")]
        [TestCase("on", "choir")]
        [TestCase("  OBSERVATORY  \n", "observatory")]
        public void TheNewFloorsFileNamesTheFloor(string text, string key)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch()), Is.Null, "No file, no new floor.");
            Assert.That(Path.GetFileName(DevelopmentStart.NewFloorPath), Is.EqualTo("new-floor.txt"));
            Write(DevelopmentStart.NewFloorPath, text);
            Assert.That(NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch()), Is.EqualTo(key));
            Write(DevelopmentStart.NewFloorPath, "   ");
            Assert.That(DevelopmentStart.NewFloorSwitch(), Is.Null, "Nothing in it, no new floor.");
            Write(DevelopmentStart.NewFloorPath, text);
            Write(DevelopmentStart.RegionPreviewPath, "hall");
            Assert.That(DevelopmentStart.NewFloorSwitch(), Is.Null, "Only on the foundry.");
            DevelopmentStart.DevelopmentBuildOverride = false;
            Write(DevelopmentStart.RegionPreviewPath, "foundry");
            Assert.That(DevelopmentStart.NewFloorSwitch(), Is.Null, "A release build ignores it.");
        }

        // docs/46's Riftblade has shipped (docs/95): it is on the roster until nix.txt says "off", and in a release build whatever
        // the file says. Its definition is where the roster loads it from, with its own numbers.
        [TestCase("on", true)]
        [TestCase("nix", true)]
        [TestCase("   ", true)]
        [TestCase("off", false)]
        [TestCase("  off \n", false)]
        public void TheRiftbladeIsOnTheRosterUntilItsFileSaysOff(string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(DevelopmentStart.Riftblade(), Is.True, "No file, the Riftblade.");
            Write(DevelopmentStart.RiftbladePath, text);
            Assert.That(DevelopmentStart.Riftblade(), Is.EqualTo(on));
            Assert.That(Path.GetFileName(DevelopmentStart.RiftbladePath), Is.EqualTo("nix.txt"));
            var riftblade = Resources.Load<HeroDefinition>(DevelopmentStart.RiftbladeResourcePath);
            Assert.That(riftblade, Is.Not.Null, "Resources/" + DevelopmentStart.RiftbladeResourcePath);
            Assert.That((riftblade.Id, riftblade.MaximumHealth, riftblade.Passive), Is.EqualTo(("hero_riftblade", 85f,
                HeroPassive.QuicksilverStride)));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That(DevelopmentStart.Riftblade(), Is.True, "A release build ignores it.");
        }

        // docs/67's progression.txt: any text in it but "off" turns the progression lever on; no file, nothing in it or "off"
        // leaves today's game.
        [TestCase("on", true)]
        [TestCase("farm", true)]
        [TestCase("off", false)]
        [TestCase("   ", false)]
        public void TheProgressionFileTurnsTheLeverOn(string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(DevelopmentStart.Progression(), Is.False, "No file, today's game.");
            Write(DevelopmentStart.ProgressionPath, text);
            Assert.That(DevelopmentStart.Progression(), Is.EqualTo(on));
            Assert.That(Path.GetFileName(DevelopmentStart.ProgressionPath), Is.EqualTo("progression.txt"));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That(DevelopmentStart.Progression(), Is.False, "A release build ignores it.");
        }

        // docs/69's three new heroes have shipped (docs/95), a file each: "off" in it takes that hero off the roster, and that hero
        // alone; no file, nothing in it or any other text leaves it there. Its definition is where the roster loads it from
        // (Resources/DevelopmentHeroes), with docs/69's numbers; a release build ignores the file.
        [TestCase("bastion.txt", "on", true)]
        [TestCase("bastion.txt", "off", false)]
        [TestCase("voltwright.txt", "  off \n", false)]
        [TestCase("voltwright.txt", "   ", true)]
        [TestCase("beaconkeeper.txt", "on", true)]
        [TestCase("beaconkeeper.txt", "off", false)]
        public void EachNewHeroIsOnTheRosterUntilItsFileSaysOff(string file, string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            int index = file == DevelopmentStart.BastionFileName ? 1 : file == DevelopmentStart.VoltwrightFileName ? 2 : 3;
            for (int i = 0; i < DevelopmentStart.DevelopmentHeroResourcePaths.Length; i++)
                Assert.That(DevelopmentStart.DevelopmentHeroOn(i), Is.True, "No file, every hero: " + i);
            string path = index == 1 ? DevelopmentStart.BastionPath
                : index == 2 ? DevelopmentStart.VoltwrightPath : DevelopmentStart.BeaconkeeperPath;
            Assert.That(Path.GetFileName(path), Is.EqualTo(file));
            Write(path, text);
            for (int i = 0; i < DevelopmentStart.DevelopmentHeroResourcePaths.Length; i++)
                Assert.That(DevelopmentStart.DevelopmentHeroOn(i), Is.EqualTo(on || i != index), "this hero's file, this hero alone: " + i);
            Assert.That((DevelopmentStart.Bastion(), DevelopmentStart.Voltwright(), DevelopmentStart.Beaconkeeper()),
                Is.EqualTo((on || index != 1, on || index != 2, on || index != 3)));
            string resource = DevelopmentStart.DevelopmentHeroResourcePaths[index];
            var hero = Resources.Load<HeroDefinition>(resource);
            Assert.That(hero, Is.Not.Null, "Resources/" + resource);
            (string, float, HeroPassive) expected = index == 1
                ? ("hero_bastion", 130f, HeroPassive.Retort)
                : index == 2 ? ("hero_voltwright", 80f, HeroPassive.Conductive) : ("hero_beaconkeeper", 90f, HeroPassive.Beacon);
            Assert.That((hero.Id, hero.MaximumHealth, hero.Passive), Is.EqualTo(expected));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That(DevelopmentStart.DevelopmentHeroOn(index), Is.True, "A release build ignores it.");
        }

        // docs/70's three shared weapons have shipped (docs/95): the Gravity Anvil, Ember Mines and the Searing Lance are in the
        // pool - SharedWeaponPool's Always, whatever the roster - until shared-weapons.txt says "off", which is Never: the older
        // pool, even with all three new heroes on the roster (their signatures then empty it, as docs/69 11.1 says). The pool is
        // SharedWeaponPool.Pool over the scene's order; a release build ignores the file.
        [TestCase("on", true)]
        [TestCase("   ", true)]
        [TestCase("off", false)]
        [TestCase("  off \n", false)]
        public void TheThreeSharedWeaponsAreInThePoolUntilTheirFileSaysOff(string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(DevelopmentStart.SharedWeapons(), Is.True, "No file, all of them.");
            Assert.That(DevelopmentStart.SharedWeaponsWhen(), Is.EqualTo(Cryptforge.Progression.SharedWeaponsJoin.Always));
            string[] six = { "hero_vanguard", "hero_cinder_arcanist", "hero_bastion", "hero_voltwright", "hero_beaconkeeper" };
            Write(DevelopmentStart.SharedWeaponsPath, text);
            Assert.That(Path.GetFileName(DevelopmentStart.SharedWeaponsPath), Is.EqualTo("shared-weapons.txt"));
            Assert.That(DevelopmentStart.SharedWeapons(), Is.EqualTo(on));
            Assert.That(DevelopmentStart.SharedWeaponsWhen(), Is.EqualTo(on ? Cryptforge.Progression.SharedWeaponsJoin.Always
                : Cryptforge.Progression.SharedWeaponsJoin.Never));
            Assert.That(Cryptforge.Progression.SharedWeaponPool.Joins(DevelopmentStart.SharedWeaponsWhen(), six), Is.EqualTo(on),
                "With the six heroes on the roster.");
            Assert.That(Cryptforge.Progression.SharedWeaponPool.Joins(DevelopmentStart.SharedWeaponsWhen(),
                new[] { "hero_vanguard", "hero_cinder_arcanist" }), Is.EqualTo(on), "And on the shipped roster.");
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That((DevelopmentStart.SharedWeapons(), DevelopmentStart.SharedWeaponsWhen()),
                Is.EqualTo((true, Cryptforge.Progression.SharedWeaponsJoin.Always)), "A release build ignores it.");
        }

        // docs/73 task 68: a development hero's definition is found by its id for its art, its switch on or off, and no other id
        // names one: the arena then falls back to the painted Vanguard.
        [Test]
        public void ADevelopmentHerosDefinitionIsFoundByItsId()
        {
            DevelopmentStart.DevelopmentBuildOverride = false;
            foreach (string id in new[] { "hero_riftblade", "hero_bastion", "hero_voltwright", "hero_beaconkeeper" })
            {
                string path = DevelopmentStart.DevelopmentHeroResourcePath(id);
                Assert.That(DevelopmentStart.DevelopmentHeroResourcePaths, Does.Contain(path), id);
                var hero = UnityEngine.Resources.Load<Cryptforge.Content.HeroDefinition>(path);
                Assert.That(hero, Is.Not.Null, path);
                Assert.That(hero.Id, Is.EqualTo(id), path);
                Assert.That(hero.RenderedArt != null && hero.RenderedArt.IsValid, Is.True, id + "'s own rendered set");
            }
            foreach (string id in new[] { null, string.Empty, "hero_vanguard", "hero_cinder_arcanist", "bastion", "hero_none" })
                Assert.That(DevelopmentStart.DevelopmentHeroResourcePath(id), Is.Null, id ?? "null");
        }

        // docs/73 task 51's arena-six.txt (docs/74 section 12): any text in it but "off" has the local arena fight under the
        // six heroes' table, ArenaTables.Local(true); no file, nothing in it or "off" is ArenaRules.Current itself, the very
        // object every default reads. A release build ignores the file.
        [TestCase("on", true)]
        [TestCase("six", true)]
        [TestCase("  yes \n", true)]
        [TestCase("off", false)]
        [TestCase("   ", false)]
        public void TheArenaSixFileHasTheLocalArenaFightUnderTheSixHeroesTable(string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.False, "No file, the shipped table.");
            Assert.That(Cryptforge.Arena.ArenaTables.Local(DevelopmentStart.ArenaSixHeroes()), Is.SameAs(Cryptforge.Arena.ArenaRules.Current));
            Write(DevelopmentStart.ArenaSixHeroesPath, text);
            Assert.That(Path.GetFileName(DevelopmentStart.ArenaSixHeroesPath), Is.EqualTo("arena-six.txt"));
            Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.EqualTo(on));
            Assert.That(Cryptforge.Arena.ArenaTables.Local(DevelopmentStart.ArenaSixHeroes()),
                Is.SameAs(on ? Cryptforge.Arena.ArenaRules.SixHeroes : Cryptforge.Arena.ArenaRules.Current));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.False, "A release build ignores it.");
        }

        // hud-clear.txt (ArtDirection/2026-12-17/hud-audit): any text in it but "off" has the HUD, the Forge and the Anvil use
        // HudLayout.Clear; a release build ignores the file.
        [TestCase("on", true)]
        [TestCase("  yes \n", true)]
        [TestCase("off", false)]
        [TestCase("   ", false)]
        public void TheHudClearFileTurnsTheReadabilityFixesOn(string text, bool on)
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(DevelopmentStart.HudClear(), Is.False, "No file, the screens as shipped.");
            Write(DevelopmentStart.HudClearPath, text);
            Assert.That(Path.GetFileName(DevelopmentStart.HudClearPath), Is.EqualTo("hud-clear.txt"));
            Assert.That(DevelopmentStart.HudClear(), Is.EqualTo(on));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That(DevelopmentStart.HudClear(), Is.False, "A release build ignores it.");
        }

        // docs/55 section 11.5's arena.txt, behind the one gate since 2026-12-22: a release build answers as if it were not there.
        [Test]
        public void TheArenasEntryIsIgnoredByAReleaseBuild()
        {
            DevelopmentStart.DevelopmentBuildOverride = true;
            Assert.That(UI.ArenaDevelopmentEntry.Requested(out _), Is.False, "No file.");
            Write(DevelopmentStart.ArenaEntryPath, "Open now");
            Assert.That(Path.GetFileName(DevelopmentStart.ArenaEntryPath), Is.EqualTo("arena.txt"));
            Assert.That(UI.ArenaDevelopmentEntry.Requested(out Cryptforge.Arena.ArenaMode mode), Is.True);
            Assert.That(mode, Is.EqualTo(Cryptforge.Arena.ArenaMode.Open));
            DevelopmentStart.DevelopmentBuildOverride = false;
            Assert.That((UI.ArenaDevelopmentEntry.Requested(out _), DevelopmentStart.ArenaEntry()), Is.EqualTo((false, (string)null)));
        }

        // docs/95's other four: the kept climb (resume.txt), the new player's guidance (first-run.txt), the achievements
        // (achievements.txt) and the settings page (settings.txt) are on until their file says "off", in a release build always.
        [TestCase("on", true)]
        [TestCase("   ", true)]
        [TestCase("off", false)]
        public void WhatHasShippedIsOnUntilItsFileSaysOff(string text, bool on)
        {
            (string Path, string File, System.Func<bool> Answer)[] shipped =
            {
                (DevelopmentStart.ResumePath, "resume.txt", DevelopmentStart.Resume),
                (DevelopmentStart.FirstRunPath, "first-run.txt", DevelopmentStart.FirstRun),
                (DevelopmentStart.AchievementsPath, "achievements.txt", DevelopmentStart.Achievements),
                (DevelopmentStart.SettingsPath, "settings.txt", DevelopmentStart.Settings)
            };
            foreach ((string path, string file, System.Func<bool> answer) in shipped)
            {
                DevelopmentStart.DevelopmentBuildOverride = true;
                Assert.That(answer(), Is.True, "No file: " + file);
                Write(path, text);
                Assert.That(Path.GetFileName(path), Is.EqualTo(file));
                Assert.That(answer(), Is.EqualTo(on), file);
                DevelopmentStart.DevelopmentBuildOverride = false;
                Assert.That(answer(), Is.True, "A release build ignores " + file);
            }
        }

        private static void Write(string path, string text) => File.WriteAllText(path, text);
    }
}
