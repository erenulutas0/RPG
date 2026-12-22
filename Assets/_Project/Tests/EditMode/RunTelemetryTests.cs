using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Analytics;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The run recorder against the real pure services, an in-memory store and a hand-stepped clock. The scene's own
    // reactions (ending the run on Extract, paying kills, opening the checkpoint) are simulated in the order CombatSetup
    // subscribes them, after the recorder, so the tests pin the cause-then-effect order the log must show.
    public sealed class RunTelemetryTests
    {
        private const string Floor1 = "floor_ember_halls";
        private const string Floor2 = "floor_sunken_vaults";

        private static UpgradeOption Damage() =>
            new UpgradeOption("upgrade_damage", "Tempered Edge", "+{0:0} damage per hit", UpgradeStat.Damage,
                new StatModifier(ModifierOperation.Flat, 5f), 5);

        private static UpgradeOption Speed() =>
            new UpgradeOption("upgrade_attack_speed", "Quickened Grip", "+{0:0}% attack speed", UpgradeStat.AttackSpeed,
                new StatModifier(ModifierOperation.Percent, 0.5f), 5);

        private static UpgradeOption Health() =>
            new UpgradeOption("upgrade_health", "Vital Surge", "+{0:0} maximum health", UpgradeStat.MaxHealth,
                new StatModifier(ModifierOperation.Flat, 20f), 5);

        // The keys every line of these events has always had, in order. Category mode appends its own after them, so a
        // legacy line and the front of a category line read the same.
        private static readonly string[] Envelope = { "v", "seq", "t", "st", "session", "run", "event" };
        private static readonly string[] OfferKeys =
            With(Envelope, "choice_ids", "run_level", "pending", "offer_index", "choice_rarities");
        private static readonly string[] SelectionKeys =
            With(Envelope, "upgrade_id", "choice_slot", "run_level", "stacks", "offer_index", "rarity");
        private static readonly string[] RunEndKeys = With(Envelope,
            "result", "cause", "floors_completed", "rooms_completed", "run_level", "kills", "horde_kills", "upgrades_applied",
            "pulses", "gold", "gold_banked", "gold_lost", "active_sec", "choice_sec", "pause_sec", "background_sec", "hero_hp",
            "hero_max_hp");
        // Schema 2 (docs/57 5.3): every run_end ends with skill 1's uses, after every key schema 1 wrote.
        private const string SkillOneUses = "skill_1_uses";
        // run_start's keys on every run, skill 1 alone (its id is ability_id).
        private static readonly string[] RunStartKeys = With(Envelope,
            "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed");

        private static string[] With(string[] keys, params string[] more)
        {
            var all = new string[keys.Length + more.Length];
            keys.CopyTo(all, 0);
            more.CopyTo(all, keys.Length);
            return all;
        }

        private static ForgeOption Mend() =>new ForgeOption("forge_mend", "Mend", "Restore {0:0}% health", ForgeEffect.Heal, 0.4f);

        private static ForgeOption Temper() =>
            new ForgeOption("forge_temper", "Temper", "Gain {0:0} extra upgrade choice", ForgeEffect.BonusUpgrade, 1f);

        [Test]
        public void AnExtractedRunIsLoggedInCauseThenEffectOrderAndEndsOnce()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            Assert.That(telemetry.Session.LastSequence, Is.EqualTo(1), "Creating the recorder writes nothing.");

            scene.Recorder.Begin();
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Kill("enemy_grunt", 10, 3);
            UpgradeOffer firstOffer = scene.Upgrades.CurrentOffer;
            Assert.That(scene.PickUpgrade(1), Is.True);
            Assert.That(scene.Upgrades.TrySelect(firstOffer, 0), Is.False, "A stale tap is not a second selection.");
            scene.Kill("enemy_brute", 0, 2);
            scene.GoldChest(10);

            // The encounter opens the forge before it reports the forge room.
            scene.Forge.Open(new[] { Mend(), Temper() });
            scene.Room(1, Floor1, 2, RoomKind.Forge, null);
            ForgeOffer visit = scene.Forge.CurrentOffer;
            Assert.That(scene.Forge.TrySelect(visit, 1), Is.True);
            Assert.That(scene.Forge.TrySelect(visit, 0), Is.False);
            Assert.That(scene.PickUpgrade(0), Is.True);

            scene.Room(1, Floor1, 3, RoomKind.Boss, "enemy_warden");
            scene.Room(1, Floor1, 3, RoomKind.Boss, "enemy_grunt");
            scene.Kill("enemy_warden", 5, 20);
            scene.ClearFloor(1, Floor1, false);
            CheckpointOffer checkpoint = scene.Checkpoint.CurrentOffer;
            Assert.That(scene.Choose(CheckpointKind.Extract), Is.True);

            // Nothing after the end reaches the log: a repeated end, stale taps, late notifications, disposal.
            scene.Run.End(RunOutcome.Defeat);
            Assert.That(scene.Checkpoint.TrySelect(checkpoint, 0), Is.False);
            scene.Room(2, Floor2, 1, RoomKind.Combat, "enemy_grunt");
            scene.Kill("enemy_grunt", 10, 5);
            scene.Recorder.RecordFloorCleared(2, Floor2);
            scene.Recorder.RecordAbilityUsed();
            scene.Recorder.Dispose();

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "first_kill", "upgrade_offered", "upgrade_selected", "chest_opened",
                "currency_earned", "currency_earned", "room_complete",
                "room_start", "upgrade_offered", "forge_selected", "upgrade_selected",
                "room_complete",
                "room_start", "boss_start", "currency_earned", "room_complete", "boss_end", "floor_complete",
                "extract_choice", "currency_earned", "run_end"
            }));

            Line start = Single(lines, "run_start");
            Assert.That(start.Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            }));
            Assert.That(start.Integer("seed"), Is.EqualTo(0L), "The context's seed, zero when a test names none.");
            Assert.That((start.Text("run"), start.Integer("run_ordinal"), start.Text("hero_id"), start.Text("weapon_id")),
                Is.EqualTo(("s1-1", 1L, "hero_vanguard", "weapon_sword")));
            Assert.That((start.IsNull("relic_id"), start.Text("ability_id"), start.Integer("forge_gold"), start.Integer("deepest_floor")),
                Is.EqualTo((true, "ability_forge_burst", 100L, 0L)));

            List<Line> rooms = All(lines, "room_start");
            Assert.That(rooms[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event", "floor_index", "floor_id", "room_index", "room_kind", "hero_hp",
                "hero_max_hp"
            }));
            Assert.That((rooms[1].Text("floor_id"), rooms[1].Integer("room_index"), rooms[1].Text("room_kind")),
                Is.EqualTo((Floor1, 2L, "forge")));
            Assert.That((rooms[2].Integer("room_index"), rooms[2].Text("room_kind")), Is.EqualTo((3L, "boss")));

            Line firstKill = Single(lines, "first_kill");
            Assert.That((firstKill.Text("enemy_id"), firstKill.Integer("floor_index"), firstKill.Integer("room_index")),
                Is.EqualTo(("enemy_grunt", 1L, 1L)));

            List<Line> offers = All(lines, "upgrade_offered");
            // A legacy run writes none of category mode's keys (docs/42, PR 8).
            Assert.That(offers[0].Keys, Is.EqualTo(OfferKeys));
            Assert.That(All(lines, "upgrade_selected")[0].Keys, Is.EqualTo(SelectionKeys));
            Assert.That((offers[0].Text("choice_ids"), offers[0].Integer("run_level"), offers[0].Integer("pending")),
                Is.EqualTo(("upgrade_damage,upgrade_attack_speed", 1L, 1L)));
            Assert.That((offers[0].Integer("offer_index"), offers[1].Integer("offer_index")), Is.EqualTo((0L, 1L)),
                "Offers are numbered from zero, which names the stream each was drawn from.");
            // Seed 0's first offer under the four-colour odds (RarityTable); it read Common,Common under 70/25/5.
            Assert.That(offers[0].Text("choice_rarities"), Is.EqualTo("Rare,Epic"),
                "A tier per card, beside the ids rather than inside them, so a reader can count tiers without parsing.");
            List<Line> selections = All(lines, "upgrade_selected");
            Assert.That((selections[0].Text("upgrade_id"), selections[0].Integer("choice_slot"), selections[0].Integer("run_level"),
                selections[0].Integer("stacks")), Is.EqualTo(("upgrade_attack_speed", 1L, 1L, 1L)));
            Assert.That((selections[1].Text("upgrade_id"), selections[1].Integer("choice_slot"), selections[1].Integer("stacks")),
                Is.EqualTo(("upgrade_damage", 0L, 1L)));
            Assert.That((selections[0].Integer("offer_index"), selections[1].Integer("offer_index")), Is.EqualTo((0L, 1L)),
                "A pick names the offer it came from.");
            Assert.That(selections[0].Text("rarity"), Is.EqualTo("Epic"), "And the tier it was taken at: slot 1's.");

            // Temper grants the bonus choice inside its effect, so that offer is logged before forge_selected.
            Line forge = Single(lines, "forge_selected");
            Assert.That((forge.Text("option_id"), forge.Integer("choice_slot"), forge.Integer("floor_index")),
                Is.EqualTo(("forge_temper", 1L, 1L)));

            Line bossStart = Single(lines, "boss_start");
            Line bossEnd = Single(lines, "boss_end");
            Assert.That((bossStart.Integer("floor_index"), bossStart.Integer("room_index"), bossStart.Text("enemy_id")),
                Is.EqualTo((1L, 3L, "enemy_warden")), "The first boss seen names the boss room.");
            Assert.That((bossEnd.Text("enemy_id"), bossEnd.Text("result")), Is.EqualTo(("enemy_warden", "defeated")));

            Line floor = Single(lines, "floor_complete");
            Assert.That((floor.Integer("floor_index"), floor.Text("floor_id"), floor.Integer("rooms")), Is.EqualTo((1L, Floor1, 3L)));

            Line extract = Single(lines, "extract_choice");
            Assert.That((extract.Text("choice"), extract.Integer("floor_index"), extract.Integer("gold"), extract.Integer("gold_unsecured")),
                Is.EqualTo(("extract", 1L, 35L, 35L)), "The choice is logged before the scene ends the run.");

            Line end = Single(lines, "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses)));
            Assert.That(end.Integer(SkillOneUses), Is.EqualTo(0L), "The use after the run ended counts for nothing.");
            Assert.That((end.Text("result"), end.Text("cause"), end.Integer("floors_completed"), end.Integer("rooms_completed")),
                Is.EqualTo(("extracted", "extracted", 1L, 3L)));
            Assert.That((end.Integer("run_level"), end.Integer("kills"), end.Integer("upgrades_applied")), Is.EqualTo((1L, 3L, 2L)));
            Assert.That(end.Integer("horde_kills"), Is.EqualTo(0L), "A run without a horde reports none.");
            Assert.That((end.Integer("gold"), end.Integer("gold_banked"), end.Integer("gold_lost")), Is.EqualTo((35L, 35L, 0L)));
            Assert.That(telemetry.Session.RunId, Is.Null);
        }

        // The foundry's category mode (docs/42, PR 8): each offer names its cards' kinds, a weapon picked up is logged with
        // its slot, each pick names its kind and the level it left its weapon or tome at, and run_end reports the build.
        // Every key a legacy line writes keeps its place; category mode's own come after them.
        [Test]
        public void ACategoryRunLogsItsPicksAndBuildAfterEveryLegacyKey()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session, true);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Swarm, "enemy_mite");

            // The first level-up comes from a kill, the rest are granted.
            scene.Kill("enemy_mite", 10, 0);
            UpgradeOffer first = scene.Upgrades.CurrentOffer;
            var firstKinds = new List<string>();
            for (int i = 0; i < first.Choices.Count; i++)
                firstKinds.Add(first.Choices[i].Category.ToString());
            Assert.That(scene.TryTake(card => card.Category == OfferCategory.NewWeapon), Is.True);
            scene.LevelUpTaking(card => card.Category == OfferCategory.NewTome && card.Id == "tome_force", "Force");
            scene.LevelUpTaking(card => card.Category == OfferCategory.TomeUpgrade, "Force's next level");
            scene.LevelUpTaking(card => card.Category == OfferCategory.WeaponUpgrade
                && card.Id.StartsWith("line_daggers", StringComparison.Ordinal), "a Daggers line");
            scene.LevelUpTaking(card => card.Category == OfferCategory.General, "Vital Surge");
            Assert.That(scene.Upgrades.CurrentOffer, Is.Null);
            scene.Die("enemy_mite");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start", "room_start", "first_kill",
                "upgrade_offered", "weapon_acquired", "upgrade_selected",
                "upgrade_offered", "upgrade_selected",
                "upgrade_offered", "upgrade_selected",
                "upgrade_offered", "upgrade_selected",
                "upgrade_offered", "upgrade_selected",
                "room_complete", "run_end"
            }), "A weapon picked up is logged as it joins the loadout, just before the pick that took it.");
            Assert.That(Single(lines, "run_start").Text("weapon_id"), Is.EqualTo("weapon_sword"), "The weapon it started with.");

            List<Line> offers = All(lines, "upgrade_offered");
            Assert.That(offers[0].Keys, Is.EqualTo(With(OfferKeys, "choice_categories")));
            Assert.That(offers[0].Text("choice_categories"), Is.EqualTo(string.Join(",", firstKinds)),
                "A kind per card, in the order of choice_ids.");
            firstKinds.Sort(StringComparer.Ordinal);
            Assert.That(firstKinds, Is.EqualTo(new[] { "General", "NewTome", "NewTome", "NewWeapon", "WeaponUpgrade" }),
                "The first offer shows every card a fresh run can take, so the line names every kind but a tome's level.");

            Line acquired = Single(lines, "weapon_acquired");
            Assert.That(acquired.Keys, Is.EqualTo(With(Envelope, "weapon_id", "slot", "run_level", "floor_index", "room_index")));
            Assert.That((acquired.Text("weapon_id"), acquired.Integer("slot"), acquired.Integer("run_level"),
                acquired.Integer("floor_index"), acquired.Integer("room_index")), Is.EqualTo(("weapon_daggers", 1L, 1L, 1L, 1L)));

            List<Line> picks = All(lines, "upgrade_selected");
            string[] weaponPick = With(SelectionKeys, "category", "weapon_id", "weapon_level");
            string[] tomePick = With(SelectionKeys, "category", "tome_level");
            Assert.That(picks[0].Keys, Is.EqualTo(weaponPick));
            Assert.That((picks[0].Text("upgrade_id"), picks[0].Text("category"), picks[0].Text("weapon_id"),
                picks[0].Integer("weapon_level")), Is.EqualTo(("weapon_daggers", "NewWeapon", "weapon_daggers", 1L)));
            Assert.That(picks[1].Keys, Is.EqualTo(tomePick));
            Assert.That((picks[1].Text("upgrade_id"), picks[1].Text("category"), picks[1].Integer("tome_level")),
                Is.EqualTo(("tome_force", "NewTome", 1L)));
            Assert.That(picks[2].Keys, Is.EqualTo(tomePick));
            Assert.That((picks[2].Text("upgrade_id"), picks[2].Text("category"), picks[2].Integer("tome_level")),
                Is.EqualTo(("tome_force", "TomeUpgrade", 2L)), "The level after the pick.");
            Assert.That(picks[3].Keys, Is.EqualTo(weaponPick));
            Assert.That((picks[3].Text("category"), picks[3].Text("weapon_id"), picks[3].Integer("weapon_level")),
                Is.EqualTo(("WeaponUpgrade", "weapon_daggers", 2L)), "A line names the weapon it levelled.");
            Assert.That(picks[4].Keys, Is.EqualTo(With(SelectionKeys, "category")),
                "A general card's level is its stacks, which every line already writes.");
            Assert.That((picks[4].Text("upgrade_id"), picks[4].Text("category"), picks[4].Integer("stacks")),
                Is.EqualTo(("upgrade_health", "General", 1L)));

            Line end = Single(lines, "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, "weapon_ids", "weapon_levels", "tome_ids", "tome_levels",
                "evolutions", SkillOneUses)));
            Assert.That((end.Text("weapon_ids"), end.Text("weapon_levels")), Is.EqualTo(("weapon_sword,weapon_daggers", "1,2")),
                "Slot order.");
            Assert.That((end.Text("tome_ids"), end.Text("tome_levels")), Is.EqualTo(("tome_force", "2")),
                "Only the tomes held.");
            Assert.That((end.Integer("evolutions"), end.Integer("pulses"), end.Integer("upgrades_applied")),
                Is.EqualTo((0L, 0L, 5L)));
        }

        // An evolution raises no level, so its pick carries the weapon's level as it stood; run_end counts it, and its
        // pulses are every slot's.
        [Test]
        public void ACategoryRunEndCountsItsEvolutionAndEverySlotsPulses()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session, true);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Swarm, "enemy_mite");

            Func<UpgradeOption, bool> daggersLine = card => card.Category == OfferCategory.WeaponUpgrade && !card.IsEvolution
                && card.Id.StartsWith("line_daggers", StringComparison.Ordinal);
            scene.LevelUpTaking(card => card.Category == OfferCategory.NewWeapon, "the Daggers");
            scene.LevelUpTaking(card => card.Category == OfferCategory.NewTome && card.Id == "tome_precision", "Precision");
            scene.LevelUpTaking(card => card.Category == OfferCategory.TomeUpgrade && card.Id == "tome_precision",
                "Precision's next level");
            for (int i = 0; i < 4; i++)
                scene.LevelUpTaking(daggersLine, "a Daggers line");
            Assert.That(scene.Loadout.At(1).Level, Is.EqualTo(5));

            // The evolution is one entry of the Daggers' table now; until it comes up, every other card is taken instead.
            string evolutionId = DescentSimulation.DaggersEvolution().Id;
            bool evolved = false;
            for (int offer = 0; offer < 15 && !evolved; offer++)
            {
                scene.Run.GrantBonusUpgrade();
                evolved = scene.TryTake(card => card.IsEvolution && card.EvolvesFromId == "weapon_daggers");
                if (!evolved)
                    Assert.That(scene.TryTake(card => !card.IsEvolution && !daggersLine(card)), Is.True);
            }
            Assert.That(evolved, Is.True, "The Daggers' evolution came up.");
            Assert.That(scene.Upgrades.CurrentOffer, Is.Null);

            // A pulse on every fourth strike of each weapon: one from each slot.
            for (int slot = 0; slot < scene.Loadout.Count; slot++)
            {
                WeaponRuntime weapon = scene.Loadout.At(slot).Runtime;
                weapon.AddModifier(UpgradeStat.PulseDamage, new StatModifier(ModifierOperation.Flat, 0.5f));
                var target = new HealthState(100000f);
                for (int strike = 0; strike < PulseRule.Every; strike++)
                {
                    weapon.Tick(10f);
                    Assert.That(weapon.TryAttack(target), Is.True);
                }
                Assert.That(weapon.PulsesFired, Is.EqualTo(1));
            }
            scene.Die("enemy_mite");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            List<Line> picks = All(lines, "upgrade_selected");
            Line evolution = picks[picks.Count - 1];
            Assert.That((evolution.Text("upgrade_id"), evolution.Text("category"), evolution.Text("weapon_id"),
                evolution.Integer("weapon_level")), Is.EqualTo((evolutionId, "WeaponUpgrade", "weapon_daggers", 5L)));

            Line end = Single(lines, "run_end");
            Assert.That((end.Integer("evolutions"), end.Integer("pulses")), Is.EqualTo((1L, 2L)));
            Assert.That((end.Text("weapon_ids"), end.Text("weapon_levels")),
                Is.EqualTo(("weapon_sword,weapon_daggers", scene.Loadout.At(0).Level + ",5")));
            Assert.That(end.Text("tome_ids").Split(','), Does.Contain("tome_precision"));
        }

        [Test]
        public void PulsesAreTheOneWeaponsWithoutALoadout()
        {
            var weapon = new WeaponRuntime(10f, 1f, 1f);
            weapon.AddModifier(UpgradeStat.PulseDamage, new StatModifier(ModifierOperation.Flat, 0.5f));
            var target = new HealthState(1000f);
            for (int strike = 0; strike < PulseRule.Every; strike++)
            {
                weapon.Tick(10f);
                Assert.That(weapon.TryAttack(target), Is.True);
            }

            Assert.That(RunTelemetry.PulsesFired(null, weapon), Is.EqualTo(1));
            Assert.That(RunTelemetry.PulsesFired(null, null), Is.Zero);
            Assert.That(RunTelemetry.PulsesFired(new WeaponLoadout(0), weapon), Is.Zero,
                "A loadout's pulses are its slots', and an empty one has none.");
        }

        [Test]
        public void DescendingAndClearingTheFinalFloorLogsFloorCompleteBeforeVictory()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);

            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Boss, "enemy_warden");
            scene.Kill("enemy_warden", 0, 10);
            scene.ClearFloor(1, Floor1, false);
            // The encounter still reports the last room after the floor cleared; a closed room does not start again.
            scene.Room(1, Floor1, 1, RoomKind.Boss, "enemy_warden");
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            scene.Recorder.RecordFloorCleared(1, Floor1);
            // Descending reports the next floor before its first room exists.
            scene.Room(2, Floor2, 0, RoomKind.Combat, null);
            scene.Room(2, Floor2, 1, RoomKind.Boss, "enemy_lich");
            scene.Kill("enemy_lich", 0, 7);
            scene.ClearFloor(2, Floor2, true);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "boss_start", "first_kill", "currency_earned", "room_complete", "boss_end", "floor_complete",
                "extract_choice",
                "room_start", "boss_start", "currency_earned", "room_complete", "boss_end", "floor_complete",
                "currency_earned", "run_end"
            }));

            Line descend = Single(lines, "extract_choice");
            Assert.That((descend.Text("choice"), descend.Integer("gold"), descend.Integer("gold_unsecured")),
                Is.EqualTo(("descend", 10L, 10L)));
            List<Line> rooms = All(lines, "room_start");
            Assert.That((rooms[1].Integer("floor_index"), rooms[1].Text("floor_id"), rooms[1].Integer("room_index")),
                Is.EqualTo((2L, Floor2, 1L)));
            List<Line> floors = All(lines, "floor_complete");
            Assert.That((floors[1].Integer("floor_index"), floors[1].Text("floor_id"), floors[1].Integer("rooms")),
                Is.EqualTo((2L, Floor2, 1L)));

            Line end = Single(lines, "run_end");
            Assert.That((end.Text("result"), end.Text("cause"), end.Integer("floors_completed"), end.Integer("rooms_completed")),
                Is.EqualTo(("victory", "cleared", 2L, 2L)));
            Assert.That((end.Integer("gold"), end.Integer("gold_banked")), Is.EqualTo((17L, 17L)));
        }

        [Test]
        public void ADefeatClosesTheOpenBossRoomAndNamesTheKiller()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);

            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Kill("enemy_grunt", 0, 4);
            scene.Room(1, Floor1, 2, RoomKind.Boss, "enemy_warden");
            scene.Die("enemy_warden");
            scene.Recorder.ApplicationPaused(true);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "first_kill", "currency_earned", "room_complete",
                "room_start", "boss_start", "room_complete", "boss_end",
                "currency_earned", "run_end", "app_background"
            }));

            List<Line> completes = All(lines, "room_complete");
            Assert.That((completes[1].Integer("room_index"), completes[1].Text("result"), completes[1].Number("hero_hp"),
                completes[1].Integer("kills")), Is.EqualTo((2L, "defeat", 0.0, 0L)));
            Assert.That(Single(lines, "boss_end").Text("result"), Is.EqualTo("hero_died"));
            Line bank = All(lines, "currency_earned")[1];
            Assert.That(bank.Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event", "currency", "source", "amount"
            }), "Banked gold belongs to the run, not a room.");
            Assert.That((bank.Text("currency"), bank.Text("source"), bank.Integer("amount")), Is.EqualTo(("forge_gold", "run_bank", 2L)));

            Line end = Single(lines, "run_end");
            Assert.That((end.Text("result"), end.Text("cause"), end.Integer("rooms_completed"), end.Integer("floors_completed")),
                Is.EqualTo(("defeat", "killed_by:enemy_warden", 1L, 0L)));
            Assert.That((end.Integer("gold"), end.Integer("gold_banked"), end.Integer("gold_lost")), Is.EqualTo((4L, 2L, 2L)));
            Line background = Single(lines, "app_background");
            Assert.That((background.Has("run"), background.Bool("run_active")), Is.EqualTo((false, false)),
                "Nothing carries the run id after run_end.");

            // Without a known attacker the cause is plain, and a run with no banked gold reports none.
            var unnamed = new Telemetry();
            var quiet = new Scene(unnamed.Session);
            quiet.Recorder.Begin();
            quiet.Room(1, Floor1, 1, RoomKind.Elite, null);
            quiet.Die(null);
            List<Line> quietLines = unnamed.Lines();
            AssertLogShape(quietLines);
            Assert.That(Events(quietLines), Is.EqualTo(new[] { "session_start", "run_start", "room_start", "room_complete", "run_end" }));
            Assert.That(Single(quietLines, "room_complete").Text("room_kind"), Is.EqualTo("elite"));
            Assert.That(Single(quietLines, "run_end").Text("cause"), Is.EqualTo("killed"));
        }

        // docs/76 section 3.1: a gate boss's boss_end says, after every key it always had, what the boss's own blows took off
        // the hero (boss_harm) and how many of its slams landed (boss_slam_hits) - only inside that fight, and only for a boss
        // the scene named the gate's; the next fight counts from nothing. A boss room the gate sent no boss to (a hall arena)
        // keeps boss_end's keys as they were, and a hero felled in the fight still reads its harm.
        [Test]
        public void AGateBossesBossEndSaysWhatItsOwnBlowsTook()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            string[] bossEndKeys = With(Envelope, "floor_index", "room_index", "enemy_id", "result", "active_sec", "hero_hp", "hero_max_hp");

            scene.Recorder.Begin();
            // Nothing counts outside a gate boss's fight: before any room, in an ordinary room, before the scene names the gate's.
            scene.Recorder.ObserveGateBoss();
            scene.Recorder.RecordGateBossHarm(9f);
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.ObserveGateBoss();
            scene.Recorder.RecordGateBossHarm(9f);
            scene.Recorder.RecordGateBossSlam(true);
            scene.Room(1, Floor1, 2, RoomKind.Boss, "enemy_warden");
            scene.Recorder.RecordGateBossHarm(9f);
            scene.Recorder.RecordGateBossSlam(true);
            scene.Recorder.ObserveGateBoss();
            scene.Recorder.RecordGateBossHarm(12.5f);
            scene.Recorder.RecordGateBossHarm(0f);
            scene.Recorder.RecordGateBossHarm(-3f);
            scene.Recorder.RecordGateBossHarm(float.NaN);
            scene.Recorder.RecordGateBossHarm(7.25f);
            scene.Recorder.RecordGateBossSlam(false);
            scene.Recorder.RecordGateBossSlam(true);
            scene.Recorder.RecordGateBossSlam(true);
            scene.ClearFloor(1, Floor1, false);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            // The next gate boss's fight counts from nothing: unhurt, never slammed.
            scene.Room(2, Floor2, 1, RoomKind.Boss, "enemy_glass_regent");
            scene.Recorder.ObserveGateBoss();
            scene.ClearFloor(2, Floor2, false);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            // A boss room with no gate boss named: the keys stay off.
            scene.Room(3, "floor_gloam_gardens", 1, RoomKind.Boss, "enemy_hall_boss");
            scene.Recorder.RecordGateBossHarm(5f);
            scene.ClearFloor(3, "floor_gloam_gardens", false);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            // A hero felled in the fight: the harm stands on its hero_died line; a harm under a thousandth reads as one.
            scene.Room(4, "floor_four", 1, RoomKind.Boss, "enemy_rootmother_myrr");
            scene.Recorder.ObserveGateBoss();
            scene.Recorder.RecordGateBossHarm(0.0001f);
            scene.Die("enemy_rootmother_myrr");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            List<Line> ends = All(lines, "boss_end");
            Assert.That(ends.Count, Is.EqualTo(4));
            Assert.That(ends[0].Keys, Is.EqualTo(With(bossEndKeys, "boss_harm", "boss_slam_hits")), "appended after every key it had");
            Assert.That((ends[0].Text("result"), ends[0].Number("boss_harm"), ends[0].Integer("boss_slam_hits")),
                Is.EqualTo(("defeated", 19.75, 2L)), "12.5 and 7.25 landed; two slams of three came down on the hero");
            Assert.That((ends[1].Text("enemy_id"), ends[1].Number("boss_harm"), ends[1].Integer("boss_slam_hits")),
                Is.EqualTo(("enemy_glass_regent", 0.0, 0L)));
            Assert.That(ends[2].Keys, Is.EqualTo(bossEndKeys), "a boss the gate did not send out says nothing of harm");
            Assert.That((ends[3].Text("result"), ends[3].Number("boss_harm"), ends[3].Integer("boss_slam_hits")),
                Is.EqualTo(("hero_died", RunTelemetry.BossHarmFloor, 0L)));
        }

        [Test]
        public void WavesAreLoggedInsideTheirRoomWithTheHeroHealthBesideItsMaximum()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;

            recorder.Begin();
            recorder.RecordWaveClear(1, 2, 5);
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.RecordWaveStart(1, 2, 3);
            recorder.Tick(1.5f, 1.5f);
            scene.Hero.Current = 70f;
            recorder.RecordWaveClear(1, 2, 9);
            recorder.RecordWaveClear(1, 2, 9);
            // Between waves the time counts for the room, not for either wave.
            recorder.Tick(0.5f, 0.5f);
            recorder.RecordWaveStart(2, 2, 4);
            recorder.Tick(2f, 2f);
            recorder.RecordWaveClear(2, 2, 12);
            // A health card raises the maximum before the boss.
            scene.Hero.Maximum = 120f;
            scene.Room(1, Floor1, 2, RoomKind.Boss, "enemy_warden");
            recorder.RecordWaveStart(1, 1, 1);
            scene.Hero.Current = 30f;
            scene.Kill("enemy_warden", 0, 5);
            recorder.RecordWaveClear(1, 1, 20);
            scene.ClearFloor(1, Floor1, true);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "wave_start", "wave_clear", "wave_start", "wave_clear", "room_complete",
                "room_start", "boss_start", "wave_start", "first_kill", "wave_clear", "currency_earned", "room_complete", "boss_end",
                "floor_complete", "currency_earned", "run_end"
            }), "A clear without a spawn the recorder saw, and a repeated clear, write nothing.");

            List<Line> starts = All(lines, "wave_start");
            Assert.That(starts[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "floor_index", "room_index", "wave_index", "wave_count", "enemy_count", "hero_hp", "hero_max_hp"
            }));
            Assert.That((starts[0].Integer("wave_index"), starts[0].Integer("wave_count"), starts[0].Integer("enemy_count"),
                starts[0].Number("hero_hp"), starts[0].Number("hero_max_hp")), Is.EqualTo((1L, 2L, 3L, 100.0, 100.0)));
            Assert.That((starts[1].Integer("wave_index"), starts[1].Integer("enemy_count")), Is.EqualTo((2L, 4L)));
            Assert.That((starts[2].Integer("room_index"), starts[2].Integer("wave_index"), starts[2].Integer("wave_count")),
                Is.EqualTo((2L, 1L, 1L)));

            List<Line> clears = All(lines, "wave_clear");
            Assert.That(clears[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "floor_index", "room_index", "wave_index", "wave_count", "active_sec", "enemy_hits", "hero_hp", "hero_max_hp"
            }));
            Assert.That((clears[0].Integer("wave_index"), clears[0].Number("active_sec"), clears[0].Integer("enemy_hits"),
                clears[0].Number("hero_hp"), clears[0].Number("hero_max_hp")), Is.EqualTo((1L, 1.5, 9L, 70.0, 100.0)));
            Assert.That((clears[1].Integer("wave_index"), clears[1].Number("active_sec"), clears[1].Integer("enemy_hits")),
                Is.EqualTo((2L, 2.0, 12L)), "A wave's time starts at its spawn.");
            Assert.That(All(lines, "room_complete")[0].Number("active_sec"), Is.EqualTo(4.0));

            // Health beside its maximum wherever health is reported, so the boss is read as a share of a raised maximum.
            Line bossRoom = All(lines, "room_start")[1];
            Line bossStart = Single(lines, "boss_start");
            Line bossEnd = Single(lines, "boss_end");
            Line end = Single(lines, "run_end");
            Assert.That((bossRoom.Number("hero_hp"), bossRoom.Number("hero_max_hp")), Is.EqualTo((70.0, 120.0)));
            Assert.That((bossStart.Number("hero_hp"), bossStart.Number("hero_max_hp")), Is.EqualTo((70.0, 120.0)));
            Assert.That((clears[2].Number("hero_hp"), clears[2].Number("hero_max_hp")), Is.EqualTo((30.0, 120.0)));
            Assert.That((bossEnd.Number("hero_hp"), bossEnd.Number("hero_max_hp")), Is.EqualTo((30.0, 120.0)));
            Assert.That((end.Number("hero_hp"), end.Number("hero_max_hp")), Is.EqualTo((30.0, 120.0)));
            Assert.That(All(lines, "room_complete")[1].Number("hero_max_hp"), Is.EqualTo(120.0));
        }

        // The foundry's gate holds the cleared room before it for the floor's clock (V0.1): that room's room_complete says
        // how much of its active time was the wait, after every key a room has always had. Time paused while it held is not
        // the wait, and a room that never held keeps exactly the keys it had.
        [Test]
        public void ARoomHeldForTheGateReportsItsWaitAfterEveryOtherKey()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;

            recorder.Begin();
            scene.Room(1, Floor1, 6, RoomKind.Elite, "enemy_captain");
            recorder.Tick(4f, 4f);
            recorder.ObserveGateHold(true);
            recorder.Tick(1.5f, 1.5f);
            Assert.That(scene.Pause.TryPause(), Is.True);
            recorder.Tick(0f, 0.25f);
            Assert.That(scene.Pause.TryResume(), Is.True);
            recorder.Tick(0.5f, 0.5f);
            recorder.ObserveGateHold(false);
            scene.Room(1, Floor1, 7, RoomKind.Boss, "enemy_warden");
            recorder.Tick(2f, 2f);
            scene.Kill("enemy_warden", 0, 5);
            scene.ClearFloor(1, Floor1, true);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            List<Line> rooms = All(lines, "room_complete");
            Assert.That(rooms.Count, Is.EqualTo(2));
            Assert.That(rooms[0].Keys, Is.EqualTo(With(rooms[1].Keys.ToArray(), "gate_hold_sec")),
                "The wait follows every key a room has always had.");
            Assert.That((rooms[0].Number("active_sec"), rooms[0].Number("pause_sec"), rooms[0].Number("gate_hold_sec")),
                Is.EqualTo((6.0, 0.25, 2.0)), "Two of the held room's six active seconds were the wait.");
            Assert.That(rooms[1].Has("gate_hold_sec"), Is.False, "The gate boss's room never held.");
            Assert.That(rooms[1].Number("active_sec"), Is.EqualTo(2.0));
        }

        [Test]
        public void HordeSamplesAreLoggedInsideTheirRoomOnTheActiveClock()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;

            recorder.ObserveHorde(HordeState.Ramp, 1, 4, 0);
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            // A spawn heard before the first observation counts in the first window; that observation starts the cadence.
            recorder.RecordHordeSpawn();
            recorder.ObserveHorde(HordeState.Ramp, 1, 4, 0);
            recorder.RecordWaveStart(1, 2, 3);
            recorder.Tick(2.5f, 2.5f);
            recorder.RecordHordeSpawn();
            recorder.RecordKill("enemy_mite", 0);
            recorder.RecordHordeKill();
            recorder.ObserveHorde(HordeState.Ramp, 1, 4, 3);
            recorder.Tick(2.5f, 2.5f);
            scene.Hero.Current = 80f;
            recorder.ObserveHorde(HordeState.Ramp, 1, 5, 3);
            recorder.ObserveHorde(HordeState.Ramp, 1, 5, 3);
            // The player's pause and an open choice stop the clock, so a frozen run writes no sample however long it lasts.
            recorder.Tick(5f, 5f);
            Assert.That(scene.Pause.TryPause(), Is.True);
            recorder.ObserveHorde(HordeState.Ramp, 2, 5, 3);
            recorder.Tick(0f, 20f);
            recorder.ObserveHorde(HordeState.Ramp, 2, 5, 3);
            Assert.That(scene.Pause.TryResume(), Is.True);
            recorder.ObserveHorde(HordeState.Ramp, 2, 5, 3);
            recorder.RecordWaveClear(1, 2, 9);
            scene.Kill("enemy_grunt", 10, 0);
            Assert.That(scene.Pause.IsChoiceOpen, Is.True);
            recorder.Tick(5f, 5f);
            recorder.ObserveHorde(HordeState.Ramp, 2, 5, 0);
            Assert.That(scene.PickUpgrade(0), Is.True);
            // A long frame writes one sample, and the next is due a whole interval later.
            recorder.Tick(12f, 12f);
            recorder.RecordHordeSpawn();
            recorder.RecordHordeSpawn();
            recorder.RecordHordeSpawn();
            recorder.ObserveHorde(HordeState.Horde, 5, 10, 0);
            recorder.ObserveHorde(HordeState.Horde, 5, 10, 0);
            recorder.Tick(4.5f, 4.5f);
            recorder.ObserveHorde(HordeState.Horde, 5, 10, 0);
            // A released horde takes its unsampled window with it; the next horde starts its own cadence.
            recorder.RecordHordeSpawn();
            recorder.RecordHordeReleased();
            scene.Room(1, Floor1, 2, RoomKind.Combat, "enemy_grunt");
            recorder.ObserveHorde(HordeState.Horde, 0, 10, 0);
            recorder.Tick(0.5f, 0.5f);
            recorder.ObserveHorde(HordeState.Horde, 0, 10, 0);
            recorder.RecordHordeSpawn();
            recorder.RecordKill("enemy_mite", 0);
            recorder.RecordHordeKill();
            recorder.Tick(4.5f, 4.5f);
            recorder.ObserveHorde(HordeState.Pressure, 0, 16, 0);
            recorder.Tick(5f, 5f);
            recorder.ObserveHorde(HordeState.Boss, 1, 6, 1);
            scene.Die("enemy_grunt");
            recorder.Tick(10f, 10f);
            recorder.RecordHordeKill();
            recorder.ObserveHorde(HordeState.Boss, 1, 6, 1);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "wave_start", "first_kill", "horde_sample", "horde_sample", "wave_clear", "upgrade_offered",
                "upgrade_selected", "horde_sample", "room_complete",
                "room_start", "horde_sample", "horde_sample", "room_complete", "run_end"
            }), "Nothing is sampled before the run begins, while it is frozen or after it ends.");

            List<Line> samples = All(lines, "horde_sample");
            Assert.That(samples[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "floor_index", "room_index", "state", "horde_alive", "horde_target", "wave_alive", "horde_spawned_window",
                "horde_kills_window", "hero_hp", "hero_max_hp"
            }));
            Assert.That((samples[0].Integer("floor_index"), samples[0].Integer("room_index"), samples[0].Text("state")),
                Is.EqualTo((1L, 1L, "ramp")));
            Assert.That((samples[0].Integer("horde_alive"), samples[0].Integer("horde_target"), samples[0].Integer("wave_alive")),
                Is.EqualTo((1L, 5L, 3L)));
            Assert.That((samples[0].Integer("horde_spawned_window"), samples[0].Integer("horde_kills_window"),
                samples[0].Number("hero_hp"), samples[0].Number("hero_max_hp")), Is.EqualTo((2L, 1L, 80.0, 100.0)));
            Assert.That((samples[1].Integer("horde_alive"), samples[1].Integer("horde_spawned_window"),
                samples[1].Integer("horde_kills_window")), Is.EqualTo((2L, 0L, 0L)), "Each window starts at the last sample.");
            Assert.That((samples[2].Text("state"), samples[2].Integer("horde_target"), samples[2].Integer("horde_spawned_window")),
                Is.EqualTo(("horde", 10L, 3L)));
            Assert.That((samples[3].Integer("room_index"), samples[3].Text("state"), samples[3].Integer("horde_spawned_window"),
                samples[3].Integer("horde_kills_window")), Is.EqualTo((2L, "pressure", 1L, 1L)));
            Assert.That((samples[4].Text("state"), samples[4].Integer("wave_alive")), Is.EqualTo(("boss", 1L)));

            Line end = Single(lines, "run_end");
            Assert.That((end.Integer("kills"), end.Integer("horde_kills")), Is.EqualTo((3L, 2L)),
                "A horde death after the run ended counts for neither.");
        }

        // Burn (docs/45): a run where something burned ends with its burn kills and spreads, after every other key schema 1
        // wrote (schema 2's skill uses follow them).
        [Test]
        public void ARunThatBurnedEndsWithItsBurnCounts()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);
            recorder.RecordBurnSpread();
            recorder.RecordBurnSpread();
            recorder.RecordBurnKill();
            scene.Die("enemy_grunt");
            recorder.RecordBurnKill();

            Line end = Single(telemetry.Lines(), "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, "burn_kills", "burn_spreads", SkillOneUses)),
                "After every other key schema 1 wrote.");
            Assert.That((end.Integer("burn_kills"), end.Integer("burn_spreads")), Is.EqualTo((1L, 2L)),
                "A burn after the run ended counts for nothing.");
        }

        // docs/46's Riftblade (behind development/nix.txt): a run of a hero with Quicksilver Stride (MomentumCrits set, as
        // CombatSetup sets it for that hero alone) ends with its primed crits, wounds, bleed kills, the hits its dash's guard
        // turned (the gate boss's apart) and the seconds held at the boss's feet - last, after schema 2's skill uses; what
        // comes after the run's end counts for nothing.
        [Test]
        public void ARiftbladeRunEndsWithItsStrideBleedAndDashCounts()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(null);
            int crits = 0;
            RunTelemetryContext context = scene.ContextFor(telemetry.Session);
            context.HeroId = "hero_riftblade";
            context.WeaponId = "weapon_daggers";
            context.AbilityId = "ability_phase_dash";
            context.MomentumCrits = () => crits;
            var recorder = new RunTelemetry(context);
            recorder.Begin();
            recorder.ObserveProgress(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);
            crits = 4;
            recorder.RecordBleedOpened();
            recorder.RecordBleedOpened();
            recorder.RecordBleedOpened();
            recorder.RecordBleedKill();
            recorder.RecordDashTurned(false);
            recorder.RecordDashTurned(true);
            recorder.AddDashHold(.5);
            recorder.AddDashHold(.25);
            recorder.AddDashHold(-1);
            scene.Die("enemy_grunt");
            recorder.RecordBleedOpened();
            recorder.RecordDashTurned(true);
            recorder.AddDashHold(1);

            Line end = Single(telemetry.Lines(), "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses, "momentum_crits", "bleeds_opened", "bleed_kills",
                "dash_turned", "dash_slams_turned", "dash_hold_sec")), "Last, after schema 2's skill uses.");
            Assert.That((end.Integer("momentum_crits"), end.Integer("bleeds_opened"), end.Integer("bleed_kills"),
                end.Integer("dash_turned"), end.Integer("dash_slams_turned"), end.Number("dash_hold_sec")),
                Is.EqualTo((4L, 3L, 1L, 2L, 1L, .75)), "What came after the run's end counts for nothing.");
            recorder.Dispose();
        }

        // docs/69's new heroes (behind their development switches): a run of a kit's hero ends with the kit's keys, written by
        // the context's HeroKitKeys last of all, after the Riftblade's place; a run without it keeps its keys.
        [Test]
        public void ANewHerosRunEndsWithItsKitsKeysLast()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(null);
            RunTelemetryContext context = scene.ContextFor(telemetry.Session);
            context.HeroId = "hero_bastion";
            context.WeaponId = "weapon_cinder_saw";
            context.AbilityId = "ability_molten_guard";
            int flares = 0;
            context.HeroKitKeys = end => end.Add("armor_prevented", 41.5).Add("retort_flares", flares).Add("retort_dealt", 332.0);
            var recorder = new RunTelemetry(context);
            recorder.Begin();
            recorder.ObserveProgress(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);
            flares = 2;
            scene.Die("enemy_grunt");

            Line end = Single(telemetry.Lines(), "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses, "armor_prevented", "retort_flares", "retort_dealt")),
                "Last, after schema 2's skill uses.");
            Assert.That((end.Number("armor_prevented"), end.Integer("retort_flares"), end.Number("retort_dealt")),
                Is.EqualTo((41.5, 2L, 332.0)), "read as the run ends");
            recorder.Dispose();
        }

        // The new player's hints (development/first-run.txt, docs/10 Onboarding): shown and learned, the skill's ability, the
        // first result's step after the run has ended; a returning player's record marks nothing, so no line is written.
        [Test]
        public void AHintShownAndLearnedIsOneLineEach()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            var record = new FirstRunRecord(true);
            record.Marked += recorder.ReportFirstRunHint;
            recorder.Begin();
            recorder.ObserveProgress(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(3f, 1f);
            record.MarkShown(FirstRunRecord.Move);
            record.MarkShown(FirstRunRecord.Move);
            record.MarkLearned(FirstRunRecord.Move);
            record.MarkLearned(FirstRunRecord.SkillKey("ability_forge_burst"));
            scene.Die("enemy_grunt");
            record.MarkShown(FirstRunRecord.AfterRun, "retry");

            List<Line> shown = All(telemetry.Lines(), "hint_shown"), learned = All(telemetry.Lines(), "hint_learned");
            Assert.That(shown.Count, Is.EqualTo(2));
            Assert.That(shown[0].Keys, Is.EqualTo(With(Envelope, "hint", "active_sec", "lifetime_run")));
            Assert.That((shown[0].Text("hint"), shown[0].Number("active_sec")), Is.EqualTo(("move", 3.0)));
            Assert.That(shown[1].Keys, Is.EqualTo(With(Envelope.Where(k => k != "run").ToArray(), "hint", "step", "active_sec",
                "lifetime_run")), "Outside any run, as the Anvil's lines are.");
            Assert.That((shown[1].Text("hint"), shown[1].Text("step")), Is.EqualTo(("after_run", "retry")));
            Assert.That(learned.Count, Is.EqualTo(2));
            Assert.That(learned[0].Keys, Is.EqualTo(With(Envelope, "hint", "was_shown", "active_sec", "lifetime_run")));
            Assert.That(learned[1].Keys, Is.EqualTo(With(Envelope, "hint", "ability_id", "was_shown", "active_sec", "lifetime_run")));
            Assert.That((learned[1].Text("hint"), learned[1].Text("ability_id")), Is.EqualTo(("skill", "ability_forge_burst")));

            var returning = new FirstRunRecord(false);
            returning.Marked += recorder.ReportFirstRunHint;
            returning.MarkShown(FirstRunRecord.Move);
            Assert.That(All(telemetry.Lines(), "hint_shown").Count, Is.EqualTo(2));
        }

        // Every other hero's run_end keeps its keys: without MomentumCrits no Riftblade key is written, whatever was recorded.
        [Test]
        public void NoOtherRunEndCarriesTheRiftbladesKeys()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);
            recorder.RecordBleedOpened();
            recorder.RecordDashTurned(true);
            recorder.AddDashHold(1);
            scene.Die("enemy_grunt");
            Assert.That(Single(telemetry.Lines(), "run_end").Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses)));
        }

        [Test]
        public void ActiveChoicePauseAndBackgroundTimeAreKeptApart()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;

            // Steps are exact binary fractions so every total compares exactly.
            recorder.Tick(8f, 8f);
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1.5f, 1.5f);
            recorder.RecordAbilityUsed();
            Assert.That(scene.Pause.TryPause(), Is.True);
            recorder.Tick(0f, 0.25f);
            Assert.That(scene.Pause.TryResume(), Is.True);
            scene.Kill("enemy_grunt", 10, 0);
            Assert.That(scene.Pause.IsChoiceOpen, Is.True);
            recorder.Tick(0f, 2f);
            recorder.Tick(float.NaN, float.NaN);
            recorder.Tick(-1f, -1f);
            Assert.That(scene.PickUpgrade(0), Is.True);
            recorder.Tick(float.PositiveInfinity, float.PositiveInfinity);
            recorder.Tick(float.NegativeInfinity, float.NegativeInfinity);
            recorder.Tick(0.25f, 0.25f);

            telemetry.Clock.Advance(100);
            recorder.ApplicationPaused(true);
            recorder.ApplicationPaused(true);
            // An editor may keep ticking while the app is away; that time is background time, not play time.
            recorder.Tick(4f, 4f);
            telemetry.Clock.Advance(30);
            recorder.ApplicationPaused(false);
            recorder.ApplicationPaused(false);
            // The resume frame's delta covers the same thirty seconds.
            recorder.Tick(30f, 30f);
            recorder.Tick(0.5f, 0.5f);

            scene.Forge.Open(new[] { Mend(), Temper() });
            scene.Room(1, Floor1, 2, RoomKind.Forge, null);
            recorder.Tick(0f, 1f);
            Assert.That(scene.Forge.TrySelect(scene.Forge.CurrentOffer, 0), Is.True);
            recorder.Tick(0.5f, 0.5f);
            scene.ClearFloor(1, Floor1, false);
            recorder.Tick(0f, 0.75f);
            Assert.That(scene.Choose(CheckpointKind.Extract), Is.True);
            recorder.Tick(16f, 16f);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Single(lines, "first_kill").Number("active_sec"), Is.EqualTo(1.5));
            Assert.That(Single(lines, "ability_used").Number("room_active_sec"), Is.EqualTo(1.5));
            Line background = Single(lines, "app_background");
            Assert.That((background.Bool("run_active"), background.Text("run")), Is.EqualTo((true, "s1-1")));
            Assert.That(Single(lines, "app_foreground").Number("background_sec"), Is.EqualTo(30.0));
            Assert.That(All(lines, "app_background").Count + All(lines, "app_foreground").Count, Is.EqualTo(2),
                "A repeated pause or resume changes nothing.");

            List<Line> rooms = All(lines, "room_complete");
            AssertTimes(rooms[0], 2.25, 2.0, 0.25);
            AssertTimes(rooms[1], 0.5, 1.0, 0.0);
            AssertTimes(Single(lines, "floor_complete"), 2.75, 3.0, 0.25);
            Line end = Single(lines, "run_end");
            AssertTimes(end, 2.75, 3.75, 0.25);
            Assert.That(end.Number("background_sec"), Is.EqualTo(30.0));
        }

        // The review of 2026-12-04: the stopwatch (CLOCK_MONOTONIC on Android) stops while the phone sleeps, so a trip away
        // is timed on the wall clock - never below the stopwatch's (a clock set back), never below zero - in app_foreground,
        // run_end and run_interrupted alike; the run's active, choice and pause seconds stay the frames'.
        [Test]
        public void ABackgroundTripCountsTheTimeThePhoneSlept()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);

            // The phone sleeps: four seconds on the stopwatch, ten minutes on the wall.
            recorder.ApplicationPaused(true);
            telemetry.Clock.Seconds += 4;
            telemetry.Clock.UtcNow = telemetry.Clock.UtcNow.AddMinutes(10);
            recorder.ApplicationPaused(false);
            recorder.Tick(4f, 4f);

            // The device's clock set back an hour during a short trip: the stopwatch's three seconds stand.
            recorder.ApplicationPaused(true);
            telemetry.Clock.Seconds += 3;
            telemetry.Clock.UtcNow = telemetry.Clock.UtcNow.AddHours(-1);
            recorder.ApplicationPaused(false);
            recorder.Tick(3f, 3f);

            // Away again as the scene goes: the open trip counts in run_interrupted.
            recorder.ApplicationPaused(true);
            telemetry.Clock.Seconds += 1;
            telemetry.Clock.UtcNow = telemetry.Clock.UtcNow.AddSeconds(30);
            recorder.Dispose();

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            List<Line> returns = All(lines, "app_foreground");
            Assert.That((returns[0].Number("background_sec"), returns[1].Number("background_sec")), Is.EqualTo((600.0, 3.0)));
            Line interrupted = Single(lines, "run_interrupted");
            Assert.That(interrupted.Number("background_sec"), Is.EqualTo(633.0));
            AssertTimes(interrupted, 1.0, 0.0, 0.0);

            // run_end the same way, a trip still open as the run ends included.
            var ended = new Telemetry();
            var died = new Scene(ended.Session);
            died.Recorder.Begin();
            died.Room(1, Floor1, 1, RoomKind.Combat, null);
            died.Recorder.ApplicationPaused(true);
            ended.Clock.Seconds += 2;
            ended.Clock.UtcNow = ended.Clock.UtcNow.AddSeconds(95);
            died.Die(null);
            Assert.That(Single(ended.Lines(), "run_end").Number("background_sec"), Is.EqualTo(95.0));
        }

        // The follow-up to the review of 2026-12-04: where the clock reads a boot clock (the Android player's elapsedRealtime:
        // ITelemetryClock.BootSeconds), a trip is timed on it - the device's time set forward an hour during a five-second
        // trip adds nothing - in app_foreground and run_end alike, a trip still open as the run ends included; the phone's
        // sleep still counts.
        [Test]
        public void ATripIsTimedOnTheBootClockWhereTheClockReadsOne()
        {
            var telemetry = new Telemetry();
            telemetry.Clock.BootSeconds = 1000;
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);

            // Four seconds on the stopwatch, five on the boot clock, an hour forward on the wall.
            recorder.ApplicationPaused(true);
            telemetry.Clock.Seconds += 4;
            telemetry.Clock.BootSeconds += 5;
            telemetry.Clock.UtcNow = telemetry.Clock.UtcNow.AddHours(1);
            recorder.ApplicationPaused(false);
            recorder.Tick(4f, 4f);

            // Away again as the run ends: ten minutes asleep, two seconds on the stopwatch.
            recorder.ApplicationPaused(true);
            telemetry.Clock.Seconds += 2;
            telemetry.Clock.BootSeconds += 600;
            telemetry.Clock.UtcNow = telemetry.Clock.UtcNow.AddMinutes(10);
            scene.Die(null);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Single(lines, "app_foreground").Number("background_sec"), Is.EqualTo(5.0), "Not the hour the wall clock moved.");
            Assert.That(Single(lines, "run_end").Number("background_sec"), Is.EqualTo(605.0));
        }

        // docs/59 3.3 (the review of 2026-12-04): run_ordinal restarts with each launch, so a session holding the install's
        // counters writes run_start's lifetime_run last (2 is the install's second run), the install's first defeat writes
        // first_death right after its run_end and its first strike at the Anvil first_basma right after its anvil_attempt -
        // each once an install, outside any run - and counts every launch, run, death and strike across launches.
        [Test]
        public void TheInstallsRunsDeathsAndStrikesAreCountedAcrossLaunches()
        {
            var counters = new LifetimeCounters();
            var telemetry = new Telemetry(512, new LifetimeTelemetry(counters));
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.Tick(2f, 2f);
            scene.Die("enemy_grunt");
            scene.Profile.Deposit(500);
            ItemInstance ring = scene.Profile.AddItem(new ItemDrop("item_cinder_ring", "Cinder Ring", GearSlot.Ring, UpgradeRarity.Rare,
                new[] { new EfsunLine(GearStat.Damage, 2), new EfsunLine(GearStat.Luck, 1) }, 1, LootSource.Boss));
            Assert.That(scene.Anvil.TryStrike(ring, false, false, out _), Is.True);
            Assert.That(scene.Anvil.TryStrike(ring, false, false, out _), Is.True);
            scene.Recorder.Dispose();

            // Try again: the launch's second run, and a second death, which writes no second first_death.
            var second = new Scene(telemetry.Session);
            second.Recorder.Begin();
            second.Room(1, Floor1, 1, RoomKind.Combat, null);
            second.Die(null);
            second.Recorder.Dispose();

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "first_open",
                "run_start", "room_start", "room_complete", "run_end", "first_death",
                "currency_spent", "anvil_attempt", "first_basma", "currency_spent", "anvil_attempt",
                "run_start", "room_start", "room_complete", "run_end"
            }));
            Assert.That(lines[0].Integer("launch_ordinal"), Is.EqualTo(1L));
            List<Line> starts = All(lines, "run_start");
            Assert.That(starts[0].Keys, Is.EqualTo(With(RunStartKeys, "lifetime_run")), "Last, after every key a run_start had.");
            Assert.That((starts[0].Integer("lifetime_run"), starts[1].Integer("lifetime_run"), starts[1].Integer("run_ordinal")),
                Is.EqualTo((1L, 2L, 2L)));

            Line death = Single(lines, "first_death");
            Assert.That(death.Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "event", "lifetime_run", "floor_index", "active_sec", "cause"
            }), "Outside any run: the run it ended is the line before it.");
            Assert.That((death.Integer("lifetime_run"), death.Integer("floor_index"), death.Number("active_sec"), death.Text("cause")),
                Is.EqualTo((1L, 1L, 2.0, "killed_by:enemy_grunt")));
            Assert.That(lines[lines.IndexOf(death) - 1].Text("run"), Is.EqualTo("s1-1"));

            Line basma = Single(lines, "first_basma");
            Assert.That(basma.Has("run"), Is.False);
            Assert.That((basma.Text("item_id"), basma.Text("slot"), basma.Integer("level"), basma.Integer("from_level"), basma.Bool("success"),
                basma.Integer("lifetime_run")), Is.EqualTo(("item_cinder_ring", "ring", 1L, 0L, true, 1L)));
            Assert.That((counters.Launches, counters.RunsStarted, counters.Deaths, counters.AnvilAttempts, counters.AnvilSuccesses),
                Is.EqualTo((1, 2, 2, 2, 2)));

            // The next launch over the same counters: its run_ordinal starts again, its lifetime_run goes on.
            var relaunch = new Telemetry(512, new LifetimeTelemetry(counters));
            var third = new Scene(relaunch.Session);
            third.Recorder.Begin();
            third.Room(1, Floor1, 1, RoomKind.Combat, null);
            third.Die(null);
            List<Line> later = relaunch.Lines();
            Assert.That(Events(later), Is.EqualTo(new[] { "session_start", "run_start", "room_start", "room_complete", "run_end" }));
            Assert.That((later[0].Integer("launch_ordinal"), later[1].Integer("run_ordinal"), later[1].Integer("lifetime_run")),
                Is.EqualTo((2L, 1L, 3L)));

            // Counters a newer build holds: the run is unknown, and no first is written.
            var unkept = new Telemetry(512, new LifetimeTelemetry(new LifetimeCounters(), null, false));
            var blind = new Scene(unkept.Session);
            blind.Recorder.Begin();
            blind.Die(null);
            List<Line> blindLines = unkept.Lines();
            Assert.That(Single(blindLines, "run_start").IsNull("lifetime_run"), Is.True);
            Assert.That(blindLines[0].IsNull("launch_ordinal"), Is.True);
            Assert.That(All(blindLines, "first_death").Count + All(blindLines, "first_open").Count, Is.Zero);
        }

        // The follow-up to the review of 2026-12-04: a first's counter is saved as taken the moment it is counted, so its line
        // is on the store as its call returns - first_death with its run_end, first_basma with its strike, which left it in
        // the buffer for the log's next flush (up to 10 s: a force-stop at the Anvil lost it for good). The strikes after it
        // wait for the flush, as every ordinary line does.
        [Test]
        public void EachFirstIsOnTheStoreAsItIsWritten()
        {
            var telemetry = new Telemetry(512, new LifetimeTelemetry(new LifetimeCounters()));
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.Tick(2f, 2f);
            scene.Die("enemy_grunt");
            Assert.That(Last(telemetry.Store.Lines()).Event, Is.EqualTo("first_death"), "On the store with its run_end.");

            scene.Profile.Deposit(500);
            ItemInstance ring = scene.Profile.AddItem(new ItemDrop("item_cinder_ring", "Cinder Ring", GearSlot.Ring, UpgradeRarity.Rare,
                new[] { new EfsunLine(GearStat.Damage, 2), new EfsunLine(GearStat.Luck, 1) }, 1, LootSource.Boss));
            Assert.That(scene.Anvil.TryStrike(ring, false, false, out _), Is.True);
            Assert.That(Events(ParseAll(telemetry.Store.Lines())).GetRange(telemetry.Store.Lines().Count - 3, 3),
                Is.EqualTo(new[] { "currency_spent", "anvil_attempt", "first_basma" }), "On the store as the strike returns, with its lines.");
            Assert.That(telemetry.Session.Log.Buffered, Is.Zero);

            int appends = telemetry.Store.Appends.Count;
            Assert.That(scene.Anvil.TryStrike(ring, false, false, out _), Is.True);
            Assert.That((telemetry.Store.Appends.Count, telemetry.Session.Log.Buffered), Is.EqualTo((appends, 2)),
                "The next strike's currency_spent and anvil_attempt wait for the flush.");
            scene.Recorder.Dispose();
            Assert.That(Events(telemetry.Lines()).FindAll(e => e.StartsWith("first_", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "first_open", "first_death", "first_basma" }), "Each once.");
        }

        [Test]
        public void DisposeUnsubscribesAndInterruptsOnlyARunThatHasNotEnded()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 2, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.Tick(1f, 1f);
            scene.Pause.TryPause();
            scene.Recorder.Tick(0f, 0.5f);
            scene.Recorder.ApplicationPaused(true);
            telemetry.Clock.Advance(8);
            scene.Recorder.ApplicationPaused(false);
            Assert.That(telemetry.Session.Log.Buffered, Is.GreaterThan(0));

            scene.Recorder.Dispose();
            Assert.That(telemetry.Session.Log.Buffered, Is.Zero, "Disposal writes what was buffered.");
            Assert.That(telemetry.Session.RunId, Is.Null);
            long sequence = telemetry.Session.LastSequence;
            int written = telemetry.Store.Lines().Count;

            // Every source the recorder listened to fires again, and every scene call arrives late.
            scene.Pause.TryResume();
            scene.Kill("enemy_grunt", 10, 5);
            Assert.That(scene.PickUpgrade(0), Is.True);
            scene.Forge.Open(new[] { Temper() });
            Assert.That(scene.Forge.TrySelect(scene.Forge.CurrentOffer, 0), Is.True);
            Assert.That(scene.PickUpgrade(1), Is.True);
            scene.Room(1, Floor1, 3, RoomKind.Boss, "enemy_warden");
            scene.GoldChest(10);
            scene.Recorder.RecordAbilityUsed();
            scene.Recorder.Tick(1f, 1f);
            scene.Recorder.ApplicationPaused(true);
            scene.Recorder.ApplicationPaused(false);
            scene.ClearFloor(1, Floor1, false);
            Assert.That(scene.Choose(CheckpointKind.Extract), Is.True);
            Assert.That(scene.Relics.TrySelect(scene.Relics.Relics[0]), Is.True);
            scene.Recorder.Begin();
            scene.Recorder.Dispose();

            Assert.That(telemetry.Session.LastSequence, Is.EqualTo(sequence), "Nothing is emitted after disposal.");
            Assert.That(telemetry.Store.Lines().Count, Is.EqualTo(written));
            Assert.That((scene.Run.Outcome, scene.Profile.OwnedRelicIds.Count), Is.EqualTo((RunOutcome.Extracted, 1)),
                "The game's own reactions still run.");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start", "room_start", "app_background", "app_foreground", "run_interrupted"
            }), "An interrupted run has no room_complete or run_end.");
            Line interrupted = lines[lines.Count - 1];
            Assert.That(interrupted.Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "reason", "floor_index", "room_index", "active_sec", "choice_sec", "pause_sec", "background_sec"
            }));
            Assert.That((interrupted.Text("run"), interrupted.Text("reason"), interrupted.Integer("floor_index"),
                interrupted.Integer("room_index")), Is.EqualTo(("s1-1", "scene_unloaded", 1L, 2L)));
            AssertTimes(interrupted, 1.0, 0.0, 0.5);
            Assert.That(interrupted.Number("background_sec"), Is.EqualTo(8.0));

            // A recorder that never began, or whose run ended, adds nothing when disposed.
            var idle = new Telemetry();
            new Scene(idle.Session).Recorder.Dispose();
            var ended = new Scene(idle.Session);
            ended.Recorder.Begin();
            ended.Room(1, Floor1, 1, RoomKind.Combat, null);
            ended.Die(null);
            ended.Recorder.Dispose();
            List<Line> idleLines = idle.Lines();
            AssertLogShape(idleLines);
            Assert.That(Events(idleLines), Is.EqualTo(new[] { "session_start", "run_start", "room_start", "room_complete", "run_end" }));
        }

        // docs/75 section 12: a climb killed below its gate and resumed in the next launch goes on under the run id its first
        // launch gave it. run_resume stands where run_start would - the floor it goes on at, the floor the climb began on,
        // the hero, the seed, the tier (Forged's too) and the level the gate left - and no run is counted again over the
        // install. Neither first_kill nor a floor above is reported again; the floor below is logged as usual through to
        // run_end, whose counters are the resumed part's. Resume is once, Begin never follows it, and it names its run.
        [Test]
        public void AClimbResumedInALaterLaunchGoesOnUnderItsRunIdWithRunResume()
        {
            var counters = new LifetimeCounters();
            Action<RunTelemetryContext> climb = c =>
            {
                c.Seed = 4242;
                c.Tier = DifficultyTier.Tempered;
            };
            var first = new Telemetry(512, new LifetimeTelemetry(counters));
            var killed = new Scene(first.Session, false, climb);
            killed.Recorder.Begin();
            killed.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            killed.Kill("enemy_grunt", 0, 5);
            killed.ClearFloor(1, Floor1, false);
            Assert.That(killed.Choose(CheckpointKind.Descend), Is.True);
            string runId = killed.Recorder.RunId;
            Assert.That(runId, Is.EqualTo("s1-1"));
            // The app is killed on the way down: the scene goes, and its recorder closes the run as interrupted.
            killed.Recorder.Dispose();
            List<Line> killedLines = first.Lines();
            AssertLogShape(killedLines);
            Assert.That(killedLines[killedLines.Count - 1].Event, Is.EqualTo("run_interrupted"));
            int runsCounted = counters.RunsStarted;
            Assert.That(runsCounted, Is.EqualTo(1));

            // The next launch: the run's state is set back before its log begins (a level taken, the gate's gold secured).
            var second = new Telemetry(512, new LifetimeTelemetry(counters), "s2");
            var resumed = new Scene(second.Session, false, climb);
            resumed.Run.AddExperience(resumed.Run.ExperienceForNextLevel - resumed.Run.Experience);
            Assert.That(resumed.PickUpgrade(0), Is.True);
            resumed.Run.AddGold(5);
            resumed.Run.SecureGold();
            Assert.Throws<ArgumentException>(() => resumed.Recorder.Resume(null, 2));
            Assert.Throws<ArgumentException>(() => resumed.Recorder.Resume(string.Empty, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => resumed.Recorder.Resume(runId, 1), "A climb resumes below a gate.");
            Assert.That(resumed.Recorder.RunId, Is.Null, "A refused resume begins nothing.");

            resumed.Recorder.Resume(runId, 2);
            resumed.Recorder.Resume("s1-9", 3);
            resumed.Recorder.Begin();
            Assert.That((resumed.Recorder.RunId, second.Session.RunId), Is.EqualTo((runId, runId)));
            Assert.That(second.Session.RunOrdinal, Is.Zero, "The run is not this launch's.");
            Assert.That(counters.RunsStarted, Is.EqualTo(runsCounted), "A resume counts no second run over the install.");

            // A floor above reported late is never reported again; the floor below plays out to the Descent's end.
            resumed.Recorder.RecordFloorCleared(1, Floor1);
            resumed.Room(2, Floor2, 1, RoomKind.Combat, "enemy_grunt");
            resumed.Kill("enemy_grunt", 0, 3);
            resumed.ClearFloor(2, Floor2, true);

            List<Line> lines = second.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_resume", "room_start", "currency_earned", "room_complete", "floor_complete",
                "currency_earned", "run_end"
            }), "No run_start, no first_kill, no floor_complete for floor 1.");
            for (int i = 1; i < lines.Count; i++)
                Assert.That(lines[i].Text("run"), Is.EqualTo(runId), "Every line of the resumed part is the run's: " + lines[i].Event);

            Line resume = Single(lines, "run_resume");
            Assert.That(resume.Keys, Is.EqualTo(With(Envelope, "floor_index", "start_floor", "hero_id", "seed", "tier", "run_level")));
            Assert.That((resume.Text("session"), resume.Integer("floor_index"), resume.Integer("start_floor"), resume.Text("hero_id")),
                Is.EqualTo(("s2", 2L, 1L, "hero_vanguard")));
            Assert.That((resume.Integer("seed"), resume.Text("tier"), resume.Integer("run_level")), Is.EqualTo((4242L, "tempered", 1L)));

            Line floor = Single(lines, "floor_complete");
            Assert.That((floor.Integer("floor_index"), floor.Text("floor_id"), floor.Integer("rooms")), Is.EqualTo((2L, Floor2, 1L)));
            Line end = Single(lines, "run_end");
            Assert.That((end.Text("result"), end.Integer("floors_completed"), end.Integer("rooms_completed"), end.Integer("kills")),
                Is.EqualTo(("victory", 1L, 1L, 1L)), "The resumed part's counts.");
            Assert.That((end.Integer("run_level"), end.Integer("gold"), end.Integer("gold_banked")), Is.EqualTo((1L, 8L, 8L)),
                "The run's own numbers, the gate's gold among them.");
            Assert.That(second.Session.RunId, Is.Null, "run_end closes the resumed run on the session.");

            // Forged writes its tier too: run_resume is new, so it has no line of an older run to keep.
            var forged = new Telemetry(512, null, "s3");
            var forgedScene = new Scene(forged.Session);
            forgedScene.Recorder.Resume(runId, 2);
            Assert.That(Single(forged.Lines(), "run_resume").Text("tier"), Is.EqualTo("forged"));
        }

        // docs/75 section 13: the gate's counters carried through the checkpoint (CaptureClimb, then Resume with them), so the
        // resumed run's floor_complete and run_end count the whole climb as an uncut run's would, its first_death names the
        // install's run, and the offer the gate left open is reported once. The run's clock stops at the Descend and goes
        // on at the resume: the killed launch's play on floor 2 after the Descend is lost with it.
        [Test]
        public void AResumedClimbCarriesItsCountersTimesAndInstallRunThroughTheCheckpoint()
        {
            var counters = new LifetimeCounters();
            var first = new Telemetry(512, new LifetimeTelemetry(counters));
            var killed = new Scene(first.Session);
            killed.Recorder.Begin();
            killed.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            killed.Recorder.Tick(10f, 10f);
            killed.Kill("enemy_grunt", 0, 5);
            killed.Kill("enemy_grunt", 0, 5);
            killed.Recorder.RecordAbilityUsed(1);
            killed.ClearFloor(1, Floor1, false);
            killed.Recorder.Tick(3f, 3f);
            Assert.That(killed.Choose(CheckpointKind.Descend), Is.True);
            // An offer open at the Descend (the restore draws it again at its index).
            killed.Run.GrantBonusUpgrade();
            int offerIndex = killed.Upgrades.CurrentOffer.Index;
            ClimbStateData.TelemetryData carried = killed.Recorder.CaptureClimb();
            Assert.That((carried.held, carried.kills, carried.floorsCompleted, carried.roomsCompleted, carried.offerReported),
                Is.EqualTo((true, 2, 1, 1, offerIndex)));
            Assert.That((ClimbBits.Double(carried.activeBits), ClimbBits.Double(carried.choiceBits), ClimbBits.Double(carried.floorChoiceBits)),
                Is.EqualTo((10.0, 3.0, 3.0)), "The run's time, and the floor's since floor 1's floor_complete.");
            Assert.That((carried.lifetimeRunKnown, carried.lifetimeRun), Is.EqualTo((true, 1L)));
            Assert.That(carried.skillUses, Is.EqualTo(new[] { 1, 0, 0 }));
            // The killed launch plays on past the checkpoint, then dies with the app: that play is not the checkpoint's.
            Assert.That(killed.PickUpgrade(0), Is.True);
            killed.Room(2, Floor2, 1, RoomKind.Combat, "enemy_grunt");
            killed.Recorder.Tick(5f, 5f);
            killed.Kill("enemy_grunt", 0, 5);
            string runId = killed.Recorder.RunId;
            killed.Recorder.Dispose();
            Assert.That(Single(first.Lines(), "run_interrupted").Number("active_sec"), Is.EqualTo(15.0));

            // The next launch: the offer drawn again at its index before the log begins, then the counters set back.
            var second = new Telemetry(512, new LifetimeTelemetry(counters), "s2");
            var resumed = new Scene(second.Session);
            resumed.Run.GrantBonusUpgrade();
            Assert.That(resumed.Upgrades.CurrentOffer.Index, Is.EqualTo(offerIndex));
            resumed.Recorder.Resume(runId, 2, carried);
            Assert.That(resumed.PickUpgrade(0), Is.True);
            resumed.Run.GrantBonusUpgrade();
            Assert.That(resumed.PickUpgrade(0), Is.True);
            resumed.Room(2, Floor2, 1, RoomKind.Combat, "enemy_grunt");
            resumed.Recorder.Tick(4f, 4f);
            resumed.Kill("enemy_grunt", 0, 5);
            resumed.Recorder.RecordAbilityUsed(1);
            resumed.ClearFloor(2, Floor2, false);
            Assert.That(resumed.Choose(CheckpointKind.Descend), Is.True);
            resumed.Room(3, "floor_final_swarm", 1, RoomKind.Swarm, null);
            resumed.Recorder.Tick(2f, 2f);
            resumed.Die("enemy_grunt");

            List<Line> lines = second.Lines();
            AssertLogShape(lines);
            List<Line> offers = All(lines, "upgrade_offered");
            Assert.That(offers.Count, Is.EqualTo(1), "The gate's offer was the killed launch's to report; the next one is reported.");
            Assert.That(offers[0].Integer("offer_index"), Is.EqualTo(offerIndex + 1L));
            Assert.That(All(lines, "upgrade_selected")[0].Integer("offer_index"), Is.EqualTo((long)offerIndex), "Its pick is the run's.");

            Line floor = Single(lines, "floor_complete");
            Assert.That((floor.Integer("floor_index"), floor.Number("active_sec"), floor.Number("choice_sec"), floor.Integer("rooms")),
                Is.EqualTo((2L, 4.0, 3.0, 1L)), "The gate's choice counts for the floor below, as an uncut climb's does.");
            Line end = Single(lines, "run_end");
            Assert.That((end.Integer("floors_completed"), end.Integer("rooms_completed"), end.Integer("kills")), Is.EqualTo((2L, 2L, 3L)),
                "The whole climb's, the killed launch's floor 2 left out.");
            Assert.That((end.Number("active_sec"), end.Number("choice_sec"), end.Integer("skill_1_uses")), Is.EqualTo((16.0, 3.0, 2L)),
                "10 s before the Descend and 6 s after the resume; nothing of the kill's gap.");
            Line death = Single(lines, "first_death");
            Assert.That((death.Integer("lifetime_run"), death.Integer("floor_index"), death.Number("active_sec")), Is.EqualTo((1L, 3L, 16.0)),
                "The install's first run, which the first launch counted.");
            Assert.That((counters.RunsStarted, counters.Deaths), Is.EqualTo((1, 1)));

            // Nothing carried (an older checkpoint, or no recorder at the gate): the resumed part's counts, as section 12's.
            var third = new Telemetry(512, null, "s3");
            var bare = new Scene(third.Session);
            bare.Recorder.Resume("s1-7", 2, new ClimbStateData.TelemetryData());
            bare.Die(null);
            Assert.That(Single(third.Lines(), "run_end").Integer("kills"), Is.Zero);

            // Counters no run can hold are refused before anything is written, and the recorder may still resume.
            var fourth = new Telemetry(512, null, "s4");
            var refused = new Scene(fourth.Session);
            var negative = new ClimbStateData.TelemetryData { held = true, kills = -1 };
            Assert.Throws<ArgumentOutOfRangeException>(() => refused.Recorder.Resume("s1-8", 2, negative));
            var notANumber = new ClimbStateData.TelemetryData { held = true, activeBits = ClimbBits.OfDouble(double.NaN) };
            Assert.Throws<ArgumentOutOfRangeException>(() => refused.Recorder.Resume("s1-8", 2, notANumber));
            Assert.That(refused.Recorder.RunId, Is.Null);
            Assert.That(Events(fourth.Lines()), Is.EqualTo(new[] { "session_start" }));
            Assert.That(new Scene(fourth.Session).Recorder.CaptureClimb().held, Is.False, "Nothing recorded, nothing held.");
        }

        [Test]
        public void ARestartedSceneLogsANewRunInTheSameSessionWithoutDuplicates()
        {
            var telemetry = new Telemetry();
            var first = new Scene(telemetry.Session);
            first.Recorder.Begin();
            first.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            first.Kill("enemy_grunt", 10, 2);
            Assert.That(first.PickUpgrade(0), Is.True);
            first.Die("enemy_grunt");
            first.Recorder.Dispose();

            // Try again rebuilds every service; a quit mid-run then interrupts the second run.
            var second = new Scene(telemetry.Session);
            second.Recorder.Begin();
            second.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            second.Kill("enemy_grunt", 10, 2);
            Assert.That(second.PickUpgrade(1), Is.True);
            second.Recorder.Dispose();

            var third = new Scene(telemetry.Session);
            third.Recorder.Begin();
            // The disposed scenes' services keep raising events nobody should hear.
            first.Kill("enemy_grunt", 30, 2);
            second.Kill("enemy_grunt", 30, 2);
            Assert.That(second.PickUpgrade(0), Is.True);
            third.Room(1, Floor1, 1, RoomKind.Combat, null);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start",
                "run_start", "room_start", "first_kill", "upgrade_offered", "upgrade_selected", "currency_earned", "room_complete",
                "currency_earned", "run_end",
                "run_start", "room_start", "first_kill", "upgrade_offered", "upgrade_selected", "run_interrupted",
                "run_start", "room_start"
            }));

            List<Line> starts = All(lines, "run_start");
            Assert.That((starts[0].Text("run"), starts[1].Text("run"), starts[2].Text("run")), Is.EqualTo(("s1-1", "s1-2", "s1-3")));
            Assert.That((starts[0].Integer("run_ordinal"), starts[1].Integer("run_ordinal"), starts[2].Integer("run_ordinal")),
                Is.EqualTo((1L, 2L, 3L)));
            List<Line> selections = All(lines, "upgrade_selected");
            Assert.That((selections[0].Text("run"), selections[0].Text("upgrade_id")), Is.EqualTo(("s1-1", "upgrade_damage")));
            Assert.That((selections[1].Text("run"), selections[1].Text("upgrade_id")), Is.EqualTo(("s1-2", "upgrade_attack_speed")));
        }

        [Test]
        public void ASceneDisposedAfterTheNextRunBeganInterruptsOnlyItsOwnRun()
        {
            // A scene replaced mid-run may be destroyed after the new scene already woke and began its run.
            var telemetry = new Telemetry();
            var old = new Scene(telemetry.Session);
            old.Recorder.Begin();
            old.Room(1, Floor1, 2, RoomKind.Combat, "enemy_grunt");
            var next = new Scene(telemetry.Session);
            next.Recorder.Begin();
            old.Recorder.Dispose();
            Assert.That(telemetry.Session.RunId, Is.EqualTo("s1-2"), "The late disposal leaves the newer run open.");

            next.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            next.Die(null);
            next.Recorder.Dispose();

            List<Line> lines = telemetry.Lines();
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start", "room_start", "run_start", "run_interrupted", "room_start", "room_complete", "run_end"
            }));
            var runs = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                Assert.That(lines[i].Integer("seq"), Is.EqualTo(i + 1));
                runs.Add(lines[i].Has("run") ? lines[i].Text("run") : null);
            }
            Assert.That(runs, Is.EqualTo(new[] { null, "s1-1", "s1-1", "s1-2", "s1-1", "s1-2", "s1-2", "s1-2" }),
                "run_interrupted closes the disposed scene's run, never the run that began after it.");
            Line interrupted = Single(lines, "run_interrupted");
            Assert.That((interrupted.Integer("floor_index"), interrupted.Integer("room_index")), Is.EqualTo((1L, 2L)));
            Assert.That(Single(lines, "run_end").Text("result"), Is.EqualTo("defeat"));
            Assert.That(telemetry.Session.RunId, Is.Null);
        }

        [Test]
        public void CurrencyIsReportedPerRoomAndSourceAndBankedGoldAtRunEnd()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();

            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Kill("enemy_grunt", 0, 4);
            scene.Kill("enemy_grunt", 0, 0);
            scene.Kill("enemy_grunt", 0, 3);
            scene.Hero.Current = 50f;
            scene.HealChest("upgrade_damage", UpgradeRarity.Epic);

            scene.Room(1, Floor1, 2, RoomKind.Combat, "enemy_brute");
            scene.GoldChest(12);
            scene.Kill("enemy_brute", 0, 6);

            scene.Forge.Open(new[] { Mend() });
            scene.Room(1, Floor1, 3, RoomKind.Forge, null);
            Assert.That(scene.Forge.TrySelect(scene.Forge.CurrentOffer, 0), Is.True);
            scene.ClearFloor(1, Floor1, false);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);

            scene.Room(2, Floor2, 1, RoomKind.Combat, "enemy_grunt");
            scene.GoldChest(5);
            scene.Die(null);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start",
                "room_start", "first_kill", "chest_opened", "currency_earned", "room_complete",
                "room_start", "chest_opened", "currency_earned", "currency_earned", "room_complete",
                "room_start", "forge_selected", "room_complete", "floor_complete", "extract_choice",
                "room_start", "chest_opened", "currency_earned", "room_complete", "currency_earned", "run_end"
            }));

            List<Line> chests = All(lines, "chest_opened");
            Assert.That(chests[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "reward", "gold", "heal_fraction", "book", "book_rarity", "hero_hp", "hero_max_hp", "floor_index",
                "room_index"
            }));
            Assert.That((chests[0].Text("book"), chests[0].Text("book_rarity")), Is.EqualTo(("upgrade_damage", "Epic")),
                "A chest that held a book names it and the tier it came at.");
            Assert.That((chests[1].Text("book"), chests[1].Text("book_rarity")), Is.EqualTo(("none", "none")),
                "A chest that held none says so rather than leaving the fields out.");
            Assert.That((chests[0].Text("reward"), chests[0].Integer("gold"), chests[0].Number("heal_fraction"), chests[0].Number("hero_hp")),
                Is.EqualTo(("heal", 0L, 0.25, 75.0)), "A heal chest reports the health after its heal and no gold.");
            Assert.That((chests[1].Text("reward"), chests[1].Integer("gold"), chests[1].Integer("room_index")),
                Is.EqualTo(("gold", 12L, 2L)), "Chest gold is what the run actually gained, apart from kill gold.");

            List<Line> earned = All(lines, "currency_earned");
            AssertEarned(earned[0], "run_gold", "kills", 7, 1, 1);
            AssertEarned(earned[1], "run_gold", "kills", 6, 1, 2);
            AssertEarned(earned[2], "run_gold", "chest", 12, 1, 2);
            AssertEarned(earned[3], "run_gold", "chest", 5, 2, 1);
            Assert.That((earned[4].Text("currency"), earned[4].Text("source"), earned[4].Has("room_index")),
                Is.EqualTo(("forge_gold", "run_bank", false)));

            List<Line> rooms = All(lines, "room_complete");
            Assert.That((rooms[0].Integer("kills"), rooms[0].Integer("gold_kills"), rooms[0].Integer("gold_chests")), Is.EqualTo((3L, 7L, 0L)));
            Assert.That((rooms[1].Integer("kills"), rooms[1].Integer("gold_kills"), rooms[1].Integer("gold_chests")), Is.EqualTo((1L, 6L, 12L)));
            Assert.That((rooms[2].Integer("kills"), rooms[2].Integer("gold_kills"), rooms[2].Integer("gold_chests")), Is.EqualTo((0L, 0L, 0L)));
            Assert.That((rooms[3].Text("result"), rooms[3].Integer("gold_chests")), Is.EqualTo(("defeat", 5L)));

            // 25 was secured at the checkpoint; the defeat loses half of the 5 unsecured, rounded down.
            Line end = Single(lines, "run_end");
            Assert.That((end.Integer("gold"), end.Integer("gold_banked"), end.Integer("gold_lost")), Is.EqualTo((30L, 28L, 2L)));
            Assert.That(earned[4].Integer("amount"), Is.EqualTo(28));
            Assert.That(scene.Profile.Gold - 100, Is.EqualTo(28), "The banked amount is what reached the profile.");
        }

        [Test]
        public void ForgePurchasesAfterTheRunAreLoggedWithoutARunId()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Boss, "enemy_warden");
            scene.Kill("enemy_warden", 0, 20);
            scene.ClearFloor(1, Floor1, false);
            Assert.That(scene.Choose(CheckpointKind.Extract), Is.True);
            Assert.That(scene.Profile.Gold, Is.EqualTo(120));

            RelicOption secondWind = scene.Relics.Relics[0];
            RelicOption counterweight = scene.Relics.Relics[1];
            Assert.That(scene.Relics.TrySelect(counterweight), Is.False, "Unaffordable.");
            Assert.That(scene.Relics.TrySelect(secondWind), Is.True);
            Assert.That(scene.Relics.TrySelect(secondWind), Is.False, "Already equipped.");
            Assert.That(scene.Relics.TrySelect(counterweight), Is.False, "Still unaffordable: 60 of 120 left.");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            // The forge sells relics alone since its weapon rack went (docs/63): no "weapon" spend is ever logged.
            List<Line> spent = All(lines, "currency_spent");
            Assert.That(spent.Count, Is.EqualTo(1));
            Assert.That(spent[0].Keys, Is.EqualTo(new[]
            {
                "v", "seq", "t", "st", "session", "event", "currency", "sink", "item_id", "amount"
            }), "A purchase after the run carries no run id.");
            Assert.That((spent[0].Has("run"), spent[0].Text("currency"), spent[0].Text("sink"), spent[0].Text("item_id"),
                    spent[0].Integer("amount")), Is.EqualTo((false, "forge_gold", "relic", "relic_second_wind", 60L)));
            Assert.That(lines.IndexOf(spent[0]), Is.GreaterThan(lines.IndexOf(Single(lines, "run_end"))));
            Assert.That(scene.Profile.Gold, Is.EqualTo(60));
        }

        // docs/54 section 12: each drop as loot_dropped; the materials the run banked as currency_earned lines just before
        // run_end, after the gold's; what a death took as one loot_lost line.
        [Test]
        public void LootIsLoggedAsItDropsAndBankedBeforeTheRunEnds()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Elite, "enemy_grunt_captain");
            scene.Loot.EliteFelled(1);
            scene.ClearFloor(1, Floor1, false);
            scene.Loot.FloorCleared(1);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            Assert.That(scene.Profile.Gear.Material(MaterialKind.EmberShard), Is.EqualTo(3), "Secured at the Descend, banked at once.");
            scene.Room(2, Floor2, 1, RoomKind.Elite, "enemy_mirror_sentry");
            scene.Loot.EliteFelled(2);
            scene.Loot.EliteFelled(2);
            scene.Die("enemy_mirror_sentry");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            List<Line> materials = All(lines, "loot_dropped").FindAll(l => l.Text("kind") == "material");
            Assert.That(materials.ConvertAll(l => (l.Text("id"), l.Integer("amount"), l.Text("source"), l.Integer("floor_index"))), Is.EqualTo(new[]
            {
                ("ember_shard", 1L, "elite", 1L), ("ember_shard", 2L, "floor_clear", 1L),
                ("quicksilver_bead", 1L, "elite", 2L), ("quicksilver_bead", 1L, "elite", 2L)
            }));
            List<Line> banked = All(lines, "currency_earned").FindAll(l => !l.Has("room_index") && l.Text("currency") != "forge_gold");
            Assert.That(banked.Exists(l => l.Text("currency") == "ember_shard" && l.Integer("amount") == 3), Is.True);
            Assert.That(banked.Exists(l => l.Text("currency") == "quicksilver_bead" && l.Integer("amount") == 1), Is.True,
                "Two unsecured beads, a death takes one.");
            Line lost = Single(lines, "loot_lost");
            Assert.That(lost.Integer("quicksilver_bead"), Is.EqualTo(1L));
            Assert.That(lines.IndexOf(lost), Is.EqualTo(lines.IndexOf(Single(lines, "run_end")) - 1));
            Assert.That(scene.Profile.Gear.Material(MaterialKind.QuicksilverBead), Is.EqualTo(1));
        }

        // The Anvil between runs (docs/54 section 12): a strike as anvil_attempt with its gold as currency_spent (sink
        // anvil); a reroll as efsun_reroll, kept as efsun_kept; none of them carries a run id.
        [Test]
        public void AnvilWorkAfterTheRunIsLoggedWithoutARunId()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Die("enemy_grunt");
            scene.Profile.Deposit(500);
            ItemInstance ring = scene.Profile.AddItem(new ItemDrop("item_cinder_ring", "Cinder Ring", GearSlot.Ring, UpgradeRarity.Rare,
                new[] { new EfsunLine(GearStat.Damage, 2), new EfsunLine(GearStat.Luck, 1) }, 1, LootSource.Boss));
            Assert.That(scene.Anvil.TryStrike(ring, false, false, out _), Is.True);
            Assert.That(scene.Anvil.TryReroll(ring, false), Is.True);
            Assert.That(scene.Anvil.ResolveReroll(true), Is.True);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Line attempt = Single(lines, "anvil_attempt");
            Assert.That(attempt.Has("run"), Is.False);
            Assert.That((attempt.Text("item_id"), attempt.Text("slot"), attempt.Text("rarity"), attempt.Integer("from_level"),
                attempt.Integer("chance"), attempt.Bool("success"), attempt.Integer("gold")), Is.EqualTo(("item_cinder_ring", "ring", "Rare", 0L, 100L, true, 50L)));
            List<Line> spent = All(lines, "currency_spent");
            Assert.That(spent.ConvertAll(l => (l.Text("sink"), l.Integer("amount"))), Is.EqualTo(new[] { ("anvil", 50L), ("efsun", 100L) }));
            Line reroll = Single(lines, "efsun_reroll");
            Assert.That((reroll.Text("paid"), reroll.Integer("cost"), reroll.Text("lines_before")), Is.EqualTo(("gold", 100L, "damage:2|luck:1")));
            Assert.That(Single(lines, "efsun_kept").Text("kept"), Is.EqualTo("new"));
        }

        [Test]
        public void ChoicesBackgroundAndRunEndWriteTheBufferAndOtherEventsWait()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.Tick(0.5f, 0.5f);
            Assert.That(telemetry.Store.Appends, Is.Empty, "Ordinary events are buffered, not written one by one.");

            scene.Kill("enemy_grunt", 10, 1);
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(1), "An open choice writes the buffer.");
            Assert.That(Last(telemetry.Store.Lines()).Event, Is.EqualTo("upgrade_offered"), "The offer that opened the choice is included.");

            Assert.That(scene.PickUpgrade(0), Is.True);
            scene.Kill("enemy_grunt", 0, 1);
            scene.Recorder.Tick(0.5f, 0.5f);
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(1));
            telemetry.Clock.Advance(10);
            scene.Recorder.Tick(0.5f, 0.5f);
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(2), "Ticks write once the log's interval passed.");
            Assert.That(telemetry.Session.Log.Buffered, Is.Zero);

            scene.Recorder.ApplicationPaused(true);
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(3));
            Assert.That(Last(telemetry.Store.Lines()).Event, Is.EqualTo("app_background"));
            scene.Recorder.ApplicationPaused(false);
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(3));

            scene.Die("enemy_grunt");
            Assert.That(telemetry.Store.Appends.Count, Is.EqualTo(4));
            Assert.That(Last(telemetry.Store.Lines()).Event, Is.EqualTo("run_end"));
            AssertLogShape(ParseAll(telemetry.Store.Lines()));
        }

        [Test]
        public void RecordingWithAFailingStoreChangesNoGameplayResultAndReportsTheLoss()
        {
            var plain = new Scene(null);
            PlayDescent(plain);

            var telemetry = new Telemetry(8);
            for (int i = 0; i < 1000; i++)
                telemetry.Store.Failures.Enqueue(new IOException("The disk is full."));
            var recorded = new Scene(telemetry.Session);
            Assert.DoesNotThrow(() => PlayDescent(recorded));

            Assert.That((recorded.Run.Outcome, recorded.Run.Gold, recorded.Run.SecuredGold, recorded.Run.GoldBanked, recorded.Run.GoldLost),
                Is.EqualTo((plain.Run.Outcome, plain.Run.Gold, plain.Run.SecuredGold, plain.Run.GoldBanked, plain.Run.GoldLost)));
            Assert.That((recorded.Run.Level, recorded.Run.UpgradesApplied, recorded.Run.PendingUpgrades, recorded.Run.Experience),
                Is.EqualTo((plain.Run.Level, plain.Run.UpgradesApplied, plain.Run.PendingUpgrades, plain.Run.Experience)));
            Assert.That((recorded.Hero.Current, recorded.Profile.Gold, recorded.Profile.DeepestFloorCleared),
                Is.EqualTo((plain.Hero.Current, plain.Profile.Gold, plain.Profile.DeepestFloorCleared)));
            Assert.That((recorded.Pause.IsFrozen, recorded.Choices.IsOpen), Is.EqualTo((plain.Pause.IsFrozen, plain.Choices.IsOpen)));
            for (int i = 0; i < plain.Upgrades.Pool.Count; i++)
            {
                Assert.That(recorded.Upgrades.StacksOf(recorded.Upgrades.Pool[i]), Is.EqualTo(plain.Upgrades.StacksOf(plain.Upgrades.Pool[i])));
            }
            Assert.That(plain.Run.Outcome, Is.EqualTo(RunOutcome.Defeat), "The script reaches a defeat on the second floor.");

            TelemetryLog log = telemetry.Session.Log;
            Assert.That(telemetry.Store.Appends, Is.Empty);
            Assert.That(log.FailedWrites, Is.GreaterThan(0));
            Assert.That((log.Buffered, log.Dropped > 0), Is.EqualTo((8, true)), "The buffer stays bounded.");

            // Once the store recovers, the next event reports the loss first and the retained lines are written in order.
            telemetry.Store.Failures.Clear();
            long droppedBefore = log.Dropped;
            recorded.Recorder.ApplicationPaused(true);
            List<Line> lines = ParseAll(telemetry.Store.Lines());
            Assert.That(lines.Count, Is.EqualTo(8));
            Line dropped = lines[6];
            Assert.That((dropped.Event, lines[7].Event), Is.EqualTo(("telemetry_dropped", "app_background")));
            Assert.That(dropped.Integer("count"), Is.GreaterThan(0));
            Assert.That(dropped.Integer("failed_writes"), Is.EqualTo(log.FailedWrites));
            Assert.That(log.Dropped, Is.EqualTo(droppedBefore + 2), "Both new lines pushed an old one out of the full buffer.");
            Assert.That(lines[7].Has("run"), Is.False);
            for (int i = 1; i < lines.Count; i++)
                Assert.That(lines[i].Integer("seq"), Is.GreaterThan(lines[i - 1].Integer("seq")));
            recorded.Recorder.Dispose();
        }

        // A run begun on a deeper map (MapChoiceView, DescentStart) says so on run_start, after the keys every run writes,
        // so the V0.1 gate's device rows can set it apart (DevicePull); a floor-1 run's line keeps its keys exactly. The
        // catch-up's level-ups are then the run's own offers and picks.
        [Test]
        public void ARunStartedOnADeeperMapTagsItsStartFloor()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            foreach (int startFloor in new[] { 0, 1 })
            {
                var plain = new Telemetry();
                var plainScene = new Scene(null);
                var plainRecorder = new RunTelemetry(Mutated(plainScene, plain, c => c.StartFloor = startFloor));
                plainRecorder.Begin();
                Line plainStart = Single(plain.Lines(), "run_start");
                Assert.That(plainStart.Keys, Is.EqualTo(runStartKeys), "start floor " + startFloor);
                plainRecorder.Dispose();
            }

            var telemetry = new Telemetry();
            var scene = new Scene(null);
            var recorder = new RunTelemetry(Mutated(scene, telemetry, c => c.StartFloor = 3));
            recorder.Begin();
            Assert.That(DescentStart.CatchUp(scene.Run, 3), Is.EqualTo(44));
            Assert.That(scene.PickUpgrade(0), Is.True);
            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Line start = Single(lines, "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "start_floor")));
            Assert.That(start.Integer("start_floor"), Is.EqualTo(3L));
            Line offered = All(lines, "upgrade_offered")[0];
            Assert.That((offered.Integer("run_level"), offered.Integer("pending")), Is.EqualTo((44L, 44L)),
                "The catch-up's first level-up, offered at the start floor's level with all of them pending.");
            recorder.Dispose();
        }

        // docs/65 B4a: a run on the open map (development/open-map.txt) names its layout on run_start, after the keys every run
        // writes, so a device pull can set it apart; a run on the court keeps its line exactly. An empty key is refused.
        [Test]
        public void ARunOnTheOpenMapNamesItsLayout()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            var court = new Telemetry();
            var courtRecorder = new RunTelemetry(Mutated(new Scene(null), court, c => c.OpenMap = null));
            courtRecorder.Begin();
            Assert.That(Single(court.Lines(), "run_start").Keys, Is.EqualTo(runStartKeys), "The court's line as it was.");
            courtRecorder.Dispose();

            var telemetry = new Telemetry();
            var recorder = new RunTelemetry(Mutated(new Scene(null), telemetry, c => c.OpenMap = "B"));
            recorder.Begin();
            Line start = Single(telemetry.Lines(), "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "open_map")));
            Assert.That(start.Text("open_map"), Is.EqualTo("B"));
            recorder.Dispose();
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.OpenMap = string.Empty)));
        }

        // docs/66 M1: a run whose floor 1 plays a new floor (development/new-floor.txt) names it on run_start as new_floor,
        // after the keys every run writes; a court run's line stays exactly as it was. An empty key is refused.
        [Test]
        public void ARunOnANewFloorNamesIt()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            var court = new Telemetry();
            var courtRecorder = new RunTelemetry(Mutated(new Scene(null), court, c => c.NewFloor = null));
            courtRecorder.Begin();
            Assert.That(Single(court.Lines(), "run_start").Keys, Is.EqualTo(runStartKeys), "The court's line as it was.");
            courtRecorder.Dispose();

            var telemetry = new Telemetry();
            var recorder = new RunTelemetry(Mutated(new Scene(null), telemetry, c => c.NewFloor = "observatory"));
            recorder.Begin();
            Line start = Single(telemetry.Lines(), "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "new_floor")));
            Assert.That(start.Text("new_floor"), Is.EqualTo("observatory"));
            recorder.Dispose();
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.NewFloor = string.Empty)));
        }

        // docs/89: a trial of the day names its kind on run_start as trial, after the keys every run writes; a run of the
        // player's own keeps its line. An empty kind is refused.
        [Test]
        public void ATrialOfTheDayNamesItsKind()
        {
            var own = new Telemetry();
            var ownRecorder = new RunTelemetry(Mutated(new Scene(null), own, c => c.TrialId = null));
            ownRecorder.Begin();
            string[] keys = Single(own.Lines(), "run_start").Keys.ToArray();
            Assert.That(keys, Does.Not.Contain("trial"));
            ownRecorder.Dispose();

            var telemetry = new Telemetry();
            var recorder = new RunTelemetry(Mutated(new Scene(null), telemetry, c => c.TrialId = "trial_glass_hammer"));
            recorder.Begin();
            Line start = Single(telemetry.Lines(), "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(keys, "trial")));
            Assert.That(start.Text("trial"), Is.EqualTo("trial_glass_hammer"));
            recorder.Dispose();
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.TrialId = string.Empty)));
        }

        // docs/71 M3: a run with the new floors placed (development/floors-4-5.txt) says so on run_start (floors_placed, after
        // the keys every run writes) and names the floor it ended on by its id on run_end (floor_id, last) - the Choir of
        // Gears' or the Ashen Observatory's as floor_complete names them; a run without it keeps both lines' keys.
        [Test]
        public void ARunWithTheNewFloorsPlacedNamesTheFloorItEndedOn()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            var shipped = new Telemetry();
            var shippedScene = new Scene(null);
            var shippedRecorder = new RunTelemetry(shippedScene.ContextFor(shipped.Session));
            shippedRecorder.Begin();
            shippedScene.Die("enemy_grunt");
            Assert.That(Single(shipped.Lines(), "run_start").Keys, Is.EqualTo(runStartKeys), "The shipped climb's line as it was.");
            Assert.That(Single(shipped.Lines(), "run_end").Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses)));
            shippedRecorder.Dispose();

            var telemetry = new Telemetry();
            var scene = new Scene(null);
            string floor = "floor_choir_of_gears";
            RunTelemetryContext context = scene.ContextFor(telemetry.Session);
            context.FloorId = () => floor;
            var recorder = new RunTelemetry(context);
            recorder.Begin();
            Line start = Single(telemetry.Lines(), "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "floors_placed")));
            Assert.That(start.Bool("floors_placed"), Is.True);
            recorder.ObserveProgress(5, "floor_ashen_observatory", 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1f, 1f);
            floor = "floor_ashen_observatory";
            scene.Die("enemy_grunt");
            Line end = Single(telemetry.Lines(), "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses, "floor_id")), "Last of all.");
            Assert.That(end.Text("floor_id"), Is.EqualTo("floor_ashen_observatory"), "Read as the run ends.");
            recorder.Dispose();
        }

        // docs/66 M1's floor rules: each toll of the Choir's bell as bell_toll (its number, the floor's clock as it rang, the
        // hero struck, sheltered, outside or never reached, the enemies struck and felled) and each of the Observatory's ash
        // tides as ash_tide (its number, its start, the band, the hero's seconds in it, the drain's damage, the floor's clock
        // now), with the hero's health. Nothing before Begin; a toll without a word for the hero writes nothing.
        [Test]
        public void TheBellsTollsAndTheAshTidesAreLogged()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.RecordBellToll(1, 12f, RunTelemetry.BellHeroStruck, 3, 1);
            recorder.RecordAshTide(0, 40f, false, 1.5f, 9f, 56f);
            recorder.Begin();
            recorder.Tick(2f, 2f);
            scene.Hero.Current = 80f;
            recorder.RecordBellToll(1, 12.25f, RunTelemetry.BellHeroStruck, 4, 2);
            recorder.RecordBellToll(2, 24.5f, RunTelemetry.BellHeroSheltered, 6, 0);
            recorder.RecordBellToll(3, 36f, RunTelemetry.BellHeroOutside, 0, 0);
            recorder.RecordBellToll(4, 48f, RunTelemetry.BellHeroUnread, 1, 1);
            recorder.RecordBellToll(5, 60f, null, 1, 1);
            recorder.RecordAshTide(0, 40f, false, 1.5f, 9f, 57.25f);
            recorder.RecordAshTide(3, 160f, true, 4.5f, 27f, 177f);

            List<Line> lines = telemetry.Lines();
            List<Line> tolls = All(lines, "bell_toll");
            Assert.That(tolls.Count, Is.EqualTo(4), "Nothing before Begin, nothing without a word for the hero.");
            Assert.That(tolls[0].Keys, Is.EqualTo(With(Envelope,
                "toll", "floor_clock", "hero", "enemies_struck", "enemies_killed", "hero_hp", "hero_max_hp", "floor_index",
                "room_index")));
            Assert.That((tolls[0].Integer("toll"), tolls[0].Number("floor_clock"), tolls[0].Text("hero"),
                    tolls[0].Integer("enemies_struck"), tolls[0].Integer("enemies_killed")),
                Is.EqualTo((1L, 12.25, "struck", 4L, 2L)));
            Assert.That(new[] { tolls[1].Text("hero"), tolls[2].Text("hero"), tolls[3].Text("hero") },
                Is.EqualTo(new[] { "sheltered", "outside", "none" }));
            Assert.That(tolls[0].Number("hero_hp"), Is.EqualTo(80.0));

            List<Line> tides = All(lines, "ash_tide");
            Assert.That(tides.Count, Is.EqualTo(2), "Nothing before Begin.");
            Assert.That(tides[0].Keys, Is.EqualTo(With(Envelope,
                "tide", "start", "band", "hero_seconds", "damage", "floor_clock", "hero_hp", "hero_max_hp", "floor_index",
                "room_index")));
            Assert.That((tides[0].Integer("tide"), tides[0].Number("start"), tides[0].Bool("band"), tides[0].Number("hero_seconds"),
                    tides[0].Number("damage"), tides[0].Number("floor_clock")),
                Is.EqualTo((0L, 40.0, false, 1.5, 9.0, 57.25)));
            Assert.That((tides[1].Integer("tide"), tides[1].Bool("band"), tides[1].Number("damage")), Is.EqualTo((3L, true, 27.0)));
        }

        // A run that wears gear says so on run_start (docs/54 section 12): its power index in hundredths of a percent and the
        // weapon's, armour's, amulet's and ring's levels, after the keys every run writes, so a device pull can set geared
        // runs apart from the ungeared runs the simulation measures; an ungeared run's line keeps its keys exactly.
        [Test]
        public void ARunWearingGearSaysSoOnRunStart()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            foreach (GearLoadout ungeared in new[] { null, GearLoadout.None, new GearLoadout(new[]
                     {
                         new ItemInstance(1, "item_foundry_mail", GearSlot.Armour, UpgradeRarity.Common, 0, 0, null)
                     }) })
            {
                var plain = new Telemetry();
                var plainRecorder = new RunTelemetry(Mutated(new Scene(null), plain, c => c.Gear = ungeared));
                plainRecorder.Begin();
                Assert.That(Single(plain.Lines(), "run_start").Keys, Is.EqualTo(runStartKeys), "a +0 armour without lines changes nothing");
                plainRecorder.Dispose();
            }

            var gear = new GearLoadout(new[]
            {
                new ItemInstance(0, "weapon_sword", GearSlot.Weapon, UpgradeRarity.Rare, 9, 0, null),
                new ItemInstance(1, "item_foundry_mail", GearSlot.Armour, UpgradeRarity.Gold, 7, 0, null),
                new ItemInstance(3, "item_cinder_ring", GearSlot.Ring, UpgradeRarity.Gold, 9, 0, null)
            });
            var telemetry = new Telemetry();
            var recorder = new RunTelemetry(Mutated(new Scene(null), telemetry, c => c.Gear = gear));
            recorder.Begin();
            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Line start = Single(lines, "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "gear_power", "gear_levels")));
            Assert.That(start.Integer("gear_power"), Is.EqualTo((long)gear.Power));
            Assert.That(start.Integer("gear_power"), Is.EqualTo(2123L).Within(5L), "+10 % damage, +7 % health, 3 crit points: +21.2 %");
            Assert.That(start.Text("gear_levels"), Is.EqualTo("9,7,-1,9"), "weapon, armour, amulet (empty), ring");
            recorder.Dispose();

            Assert.That(RunTelemetry.GearLevels(new GearLoadout(new[]
            {
                new ItemInstance(2, "item_ember_locket", GearSlot.Amulet, UpgradeRarity.Rare, 4, 0, null)
            })), Is.EqualTo("0,-1,4,-1"), "a weapon the Anvil never touched is +0");
        }

        // A run on a difficulty tier above Forged says which on run_start (docs/54 section 21); a Forged run's line keeps its
        // keys exactly, as before the tiers.
        [Test]
        public void ARunOnATierSaysSoOnRunStart()
        {
            string[] runStartKeys =
            {
                "v", "seq", "t", "st", "session", "run", "event",
                "run_ordinal", "hero_id", "weapon_id", "relic_id", "ability_id", "forge_gold", "deepest_floor", "seed"
            };
            var forged = new Telemetry();
            var forgedRecorder = new RunTelemetry(Mutated(new Scene(null), forged, c => c.Tier = DifficultyTier.Forged));
            forgedRecorder.Begin();
            Assert.That(Single(forged.Lines(), "run_start").Keys, Is.EqualTo(runStartKeys), "Forged writes no tier");
            forgedRecorder.Dispose();

            foreach (DifficultyTier tier in new[] { DifficultyTier.Tempered, DifficultyTier.Inferno, DifficultyTier.Abyssal })
            {
                var telemetry = new Telemetry();
                var recorder = new RunTelemetry(Mutated(new Scene(null), telemetry, c => c.Tier = tier));
                recorder.Begin();
                List<Line> lines = telemetry.Lines();
                AssertLogShape(lines);
                Line start = Single(lines, "run_start");
                Assert.That(start.Keys, Is.EqualTo(With(runStartKeys, "tier")));
                Assert.That(start.Text("tier"), Is.EqualTo(DifficultyTiers.Id(tier)));
                recorder.Dispose();
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.Tier = (DifficultyTier)7)));
        }

        // docs/57 section 5.3: a run carrying skills 2 and 3 names them on run_start after every other key; each use is
        // ability_used under its own skill's id with its slot appended; run_end counts each slot's uses, last.
        [Test]
        public void EachSkillSlotIsLoggedUnderItsOwnIdAndCountedAtRunEnd()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(null);
            var recorder = new RunTelemetry(Mutated(scene, telemetry, c =>
            {
                c.SkillTwoId = "ability_iron_resolve";
                c.SkillThreeId = "ability_shield_rush";
            }));
            recorder.RecordAbilityUsed(2);
            recorder.Begin();
            recorder.ObserveProgress(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(1.5f, 1.5f);
            recorder.RecordAbilityUsed(1);
            recorder.RecordAbilityUsed(2);
            recorder.Tick(0.5f, 0.5f);
            recorder.RecordAbilityUsed();
            recorder.RecordAbilityUsed(3);
            recorder.RecordAbilityUsed(0);
            recorder.RecordAbilityUsed(4);
            scene.Die("enemy_grunt");
            recorder.RecordAbilityUsed(3);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Line start = Single(lines, "run_start");
            Assert.That(start.Keys, Is.EqualTo(With(RunStartKeys, "skill_2_id", "skill_3_id")));
            Assert.That((start.Text("ability_id"), start.Text("skill_2_id"), start.Text("skill_3_id")),
                Is.EqualTo(("ability_forge_burst", "ability_iron_resolve", "ability_shield_rush")));

            List<Line> used = All(lines, "ability_used");
            Assert.That(used.Count, Is.EqualTo(4), "Nothing before Begin, for a slot outside 1-3 or after the end.");
            Assert.That(used[0].Keys, Is.EqualTo(With(Envelope, "ability_id", "floor_index", "room_index", "room_active_sec", "slot")),
                "Schema 1's keys where they were, the slot appended.");
            var pressed = new List<(long, string)>();
            foreach (Line line in used)
                pressed.Add((line.Integer("slot"), line.Text("ability_id")));
            Assert.That(pressed, Is.EqualTo(new[]
            {
                (1L, "ability_forge_burst"), (2L, "ability_iron_resolve"), (1L, "ability_forge_burst"), (3L, "ability_shield_rush")
            }));
            Assert.That((used[1].Integer("floor_index"), used[1].Integer("room_index"), used[1].Number("room_active_sec")),
                Is.EqualTo((1L, 1L, 1.5)));
            Assert.That(used[3].Number("room_active_sec"), Is.EqualTo(2.0));

            Line end = Single(lines, "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, "skill_1_uses", "skill_2_uses", "skill_3_uses")));
            Assert.That((end.Integer("skill_1_uses"), end.Integer("skill_2_uses"), end.Integer("skill_3_uses")),
                Is.EqualTo((2L, 1L, 1L)), "The presses, slot by slot.");
            Assert.That(RunTelemetry.SkillUsesKey(2), Is.EqualTo("skill_2_uses"));
            recorder.Dispose();
        }

        // A run of skill 1 alone keeps run_start's keys exactly as schema 1 wrote them; a slot it does not carry writes no
        // ability_used, and run_end counts skill 1's uses alone.
        [Test]
        public void ARunOfSkillOneAloneKeepsItsStartAndCountsOneSlot()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            scene.Recorder.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            scene.Recorder.RecordAbilityUsed(2);
            scene.Recorder.RecordAbilityUsed(3);
            scene.Recorder.RecordAbilityWasted(2);
            scene.Recorder.RecordAbilityUsed(1);
            scene.Die("enemy_grunt");

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Single(lines, "run_start").Keys, Is.EqualTo(RunStartKeys));
            Assert.That(Single(lines, "ability_used").Integer("slot"), Is.EqualTo(1L));
            Assert.That(All(lines, "ability_wasted"), Is.Empty, "A slot the run does not carry wastes nothing.");
            Line end = Single(lines, "run_end");
            Assert.That(end.Keys, Is.EqualTo(With(RunEndKeys, SkillOneUses)));
            Assert.That(end.Integer(SkillOneUses), Is.EqualTo(1L));

            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.SkillTwoId = "")));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(new Scene(null), new Telemetry(), c => c.SkillThreeId = "")));
        }

        // docs/62 section 13's jump probe: each jump with its way (moving, standing), its input (double_tap, button) and how it
        // landed (ok, edge_stop), and each press it refused with why (cooldown, airborne, not_outworks, rush), on the floor's
        // clock - the device session's count of jumps. Nothing before Begin, nothing without its words.
        [Test]
        public void JumpsAndTheirRefusalsAreLoggedWithTheirWayInputLandingAndReason()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.RecordJump(RunTelemetry.JumpMoving, RunTelemetry.JumpFromDoubleTap, RunTelemetry.JumpLandedOk, 1f);
            recorder.RecordJumpRefused(RunTelemetry.JumpRefusedCooldown, RunTelemetry.JumpFromDoubleTap, 1f);
            recorder.Begin();
            recorder.Tick(2f, 2f);
            scene.Hero.Current = 80f;
            recorder.RecordJump(RunTelemetry.JumpMoving, RunTelemetry.JumpFromDoubleTap, RunTelemetry.JumpLandedOk, 12.5f);
            recorder.RecordJump(RunTelemetry.JumpStanding, RunTelemetry.JumpFromButton, RunTelemetry.JumpLandedEdgeStop, 14f);
            recorder.RecordJumpRefused(RunTelemetry.JumpRefusedCooldown, RunTelemetry.JumpFromDoubleTap, 14.25f);
            recorder.RecordJumpRefused(RunTelemetry.JumpRefusedAirborne, RunTelemetry.JumpFromButton, 14.5f);
            recorder.RecordJumpRefused(RunTelemetry.JumpRefusedRush, RunTelemetry.JumpFromDoubleTap, 15f);
            recorder.RecordJumpRefused(RunTelemetry.JumpRefusedNotOutworks, RunTelemetry.JumpFromDoubleTap, 130f);
            recorder.RecordJumpRefused(null, RunTelemetry.JumpFromButton, 131f);
            recorder.RecordJump(RunTelemetry.JumpMoving, null, RunTelemetry.JumpLandedOk, 131f);

            List<Line> lines = telemetry.Lines();
            List<Line> jumps = All(lines, "jump");
            Assert.That(jumps.Count, Is.EqualTo(2));
            Assert.That(jumps[0].Keys, Is.EqualTo(With(Envelope,
                "direction", "from", "landed", "clock", "hero_hp", "hero_max_hp", "level", "floor_index")));
            Assert.That((jumps[0].Text("direction"), jumps[0].Text("from"), jumps[0].Text("landed"), jumps[0].Number("clock")),
                Is.EqualTo(("moving", "double_tap", "ok", 12.5)));
            Assert.That((jumps[0].Number("hero_hp"), jumps[0].Number("hero_max_hp")), Is.EqualTo((80.0, 100.0)));
            Assert.That((jumps[1].Text("direction"), jumps[1].Text("from"), jumps[1].Text("landed")),
                Is.EqualTo(("standing", "button", "edge_stop")));
            List<Line> refused = All(lines, "jump_refused");
            Assert.That(refused.Count, Is.EqualTo(4));
            Assert.That(refused[0].Keys, Is.EqualTo(With(Envelope, "reason", "from", "clock", "floor_index")));
            Assert.That(new[] { refused[0].Text("reason"), refused[1].Text("reason"), refused[2].Text("reason"), refused[3].Text("reason") },
                Is.EqualTo(new[] { "cooldown", "airborne", "rush", "not_outworks" }));
            Assert.That((refused[1].Text("from"), refused[3].Number("clock")), Is.EqualTo(("button", 130.0)));
        }

        // docs/65 B4b's open phase: each of its moments as open_map_step - its step's name, its index, the phase's clock and
        // the floor's - and the stair's swap as open_map_swap with the phase's account (BossSwap). Nothing before Begin.
        [Test]
        public void TheOpenMapsMomentsAndItsSwapAreLoggedWithBothClocks()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(telemetry.Session);
            RunTelemetry recorder = scene.Recorder;
            recorder.RecordOpenMap(OpenMapMoment.Anvil, 0, 1f, 1f);
            recorder.RecordOpenMapSwap(new BossSwap(1f, true, false, -1f, 0, 0, 0, false, ChallengeState.Ready,
                KeeperState.Fallen, 0f, 0f), 1f);
            recorder.Begin();
            recorder.Tick(2f, 2f);
            scene.Hero.Current = 80f;
            var moments = (OpenMapMoment[])Enum.GetValues(typeof(OpenMapMoment));
            foreach (OpenMapMoment moment in moments)
                recorder.RecordOpenMap(moment, (int)moment, 10f + (int)moment, 12.5f + (int)moment);
            recorder.RecordOpenMapSwap(new BossSwap(171.5f, false, true, 11.5f, 3, 2, 5, true, ChallengeState.Cleared,
                KeeperState.Withdrawn, 0f, 0f), 174f);
            recorder.RecordOpenMapSwap(new BossSwap(130f, true, false, -1f, 4, 3, 6, true, ChallengeState.Cleared,
                KeeperState.Fallen, 0f, 0f, 240), 132f);

            List<Line> lines = telemetry.Lines();
            List<Line> steps = All(lines, "open_map_step");
            Assert.That(steps.Count, Is.EqualTo(moments.Length), "Nothing before Begin.");
            Assert.That(steps[0].Keys, Is.EqualTo(With(Envelope,
                "step", "index", "clock", "floor_clock", "hero_hp", "hero_max_hp", "level", "floor_index")));
            var names = new string[steps.Count];
            for (int i = 0; i < steps.Count; i++)
                names[i] = steps[i].Text("step");
            Assert.That(names, Is.EqualTo(new[]
            {
                "anvil", "chest", "crate", "secret", "challenge_start", "challenge_clear", "challenge_withdrawn",
                "keeper_arrived", "keeper_fell", "keeper_withdrew", "bell", "stair_open"
            }));
            Assert.That((steps[7].Integer("index"), steps[7].Number("clock"), steps[7].Number("floor_clock")),
                Is.EqualTo((7L, 17.0, 19.5)));
            Assert.That(steps[0].Number("hero_hp"), Is.EqualTo(80.0));

            List<Line> swaps = All(lines, "open_map_swap");
            Assert.That(swaps.Count, Is.EqualTo(2), "Nothing before Begin.");
            Line swap = swaps[0];
            Assert.That(swap.Keys, Is.EqualTo(With(Envelope, "clock", "floor_clock", "by", "bell_escape", "anvils", "chests",
                "crates", "secret", "challenge", "keeper", "top_up", "rooms", "hero_hp", "hero_max_hp", "level", "floor_index")));
            Assert.That((swap.Number("clock"), swap.Number("floor_clock"), swap.Text("by"), swap.Number("bell_escape")),
                Is.EqualTo((171.5, 174.0, "bell", 11.5)));
            Assert.That((swap.Integer("anvils"), swap.Integer("chests"), swap.Integer("crates"), swap.Bool("secret")),
                Is.EqualTo((3L, 2L, 5L, true)));
            Assert.That((swap.Text("challenge"), swap.Text("keeper"), swap.Integer("top_up")), Is.EqualTo(("cleared", "withdrawn", 0L)));
            // docs/65 B6: by the key, the stair's top-up.
            Assert.That((swaps[1].Text("by"), swaps[1].Integer("top_up")), Is.EqualTo(("key", 240L)));
            // docs/65 7.6: the rooms the swap leads to - the forge, the Captain's post, the Warden.
            Assert.That(swap.Text("rooms"), Is.EqualTo("forge+elite+boss"));
        }

        // docs/57 section 5.3's three new events, each inside its room: a tap the HUD refused (cooling, with the seconds left;
        // held; a locked slot, whose skill the run does not carry: ability_id null), a drag begun on a button, and a use that
        // found nothing in its reach (with the hero's health). Nothing before Begin or after the run's end.
        [Test]
        public void RefusedTapsDragsOnAButtonAndWastedUsesAreLoggedInTheirRoom()
        {
            var telemetry = new Telemetry();
            var scene = new Scene(null);
            var recorder = new RunTelemetry(Mutated(scene, telemetry, c => c.SkillTwoId = "ability_iron_resolve"));
            recorder.RecordAbilityRefused(1, RunTelemetry.RefusedCooling, 3);
            recorder.RecordStickOnButton(1, false);
            recorder.RecordAbilityWasted(1);
            recorder.Begin();
            recorder.ObserveProgress(1, Floor1, 2, RoomKind.Combat, "enemy_grunt");
            recorder.Tick(2.25f, 2.25f);
            recorder.RecordAbilityUsed(2);
            recorder.RecordAbilityRefused(2, RunTelemetry.RefusedCooling, 17.5f);
            recorder.RecordAbilityRefused(1, RunTelemetry.RefusedHeld, 0f);
            recorder.RecordAbilityRefused(3, RunTelemetry.RefusedLocked, -1f);
            recorder.RecordAbilityRefused(0, RunTelemetry.RefusedCooling, 1f);
            recorder.RecordAbilityRefused(1, null, 1f);
            recorder.RecordStickOnButton(1, false);
            recorder.RecordStickOnButton(2, true);
            recorder.RecordStickOnButton(3, false);
            recorder.RecordStickOnButton(4, false);
            recorder.RecordAbilityUsed(1);
            scene.Hero.Current = 62.5f;
            recorder.RecordAbilityWasted(1);
            recorder.RecordAbilityWasted(3);
            scene.Die("enemy_grunt");
            recorder.RecordAbilityRefused(1, RunTelemetry.RefusedCooling, 3f);
            recorder.RecordStickOnButton(1, false);
            recorder.RecordAbilityWasted(1);

            List<Line> lines = telemetry.Lines();
            AssertLogShape(lines);
            Assert.That(Events(lines), Is.EqualTo(new[]
            {
                "session_start", "run_start", "room_start", "ability_used",
                "ability_refused", "ability_refused", "ability_refused",
                "stick_on_button", "stick_on_button", "stick_on_button",
                "ability_used", "ability_wasted", "room_complete", "run_end"
            }));

            List<Line> refused = All(lines, "ability_refused");
            Assert.That(refused[0].Keys, Is.EqualTo(With(Envelope,
                "slot", "ability_id", "reason", "cooldown_sec", "floor_index", "room_index", "room_active_sec")));
            Assert.That((refused[0].Integer("slot"), refused[0].Text("ability_id"), refused[0].Text("reason"), refused[0].Number("cooldown_sec")),
                Is.EqualTo((2L, "ability_iron_resolve", "cooling", 17.5)), "Impatience: how early the press came.");
            Assert.That((refused[0].Integer("floor_index"), refused[0].Integer("room_index"), refused[0].Number("room_active_sec")),
                Is.EqualTo((1L, 2L, 2.25)));
            Assert.That((refused[1].Integer("slot"), refused[1].Text("ability_id"), refused[1].Text("reason"), refused[1].Number("cooldown_sec")),
                Is.EqualTo((1L, "ability_forge_burst", "held", 0.0)));
            Assert.That((refused[2].Integer("slot"), refused[2].IsNull("ability_id"), refused[2].Text("reason"), refused[2].Number("cooldown_sec")),
                Is.EqualTo((3L, true, "locked", 0.0)), "A locked slot: the run carries no skill there.");

            List<Line> drags = All(lines, "stick_on_button");
            Assert.That(drags[0].Keys, Is.EqualTo(With(Envelope,
                "slot", "ability_id", "stick_held", "floor_index", "room_index", "room_active_sec")));
            Assert.That((drags[0].Integer("slot"), drags[0].Text("ability_id"), drags[0].Bool("stick_held")),
                Is.EqualTo((1L, "ability_forge_burst", false)), "One thumb, meant to steer.");
            Assert.That((drags[1].Integer("slot"), drags[1].Text("ability_id"), drags[1].Bool("stick_held")),
                Is.EqualTo((2L, "ability_iron_resolve", true)), "Two thumbs, the other on the stick.");
            Assert.That((drags[2].Integer("slot"), drags[2].IsNull("ability_id")), Is.EqualTo((3L, true)));

            Line wasted = Single(lines, "ability_wasted");
            Assert.That(wasted.Keys, Is.EqualTo(With(Envelope,
                "slot", "ability_id", "floor_index", "room_index", "room_active_sec", "hero_hp", "hero_max_hp")));
            Assert.That((wasted.Integer("slot"), wasted.Text("ability_id"), wasted.Number("hero_hp"), wasted.Number("hero_max_hp")),
                Is.EqualTo((1L, "ability_forge_burst", 62.5, 100.0)));
            Assert.That(lines.IndexOf(wasted), Is.EqualTo(lines.IndexOf(All(lines, "ability_used")[1]) + 1), "It follows its use.");

            Line end = Single(lines, "run_end");
            Assert.That((end.Integer("skill_1_uses"), end.Integer("skill_2_uses")), Is.EqualTo((1L, 1L)),
                "Refused taps, drags and waste are not uses; a wasted use is one.");
            Assert.That(end.Has("skill_3_uses"), Is.False, "The run does not carry skill 3.");
            recorder.Dispose();
        }

        [Test]
        public void TheContextIsValidatedBeforeAnythingSubscribes()
        {
            Assert.Throws<ArgumentNullException>(() => new RunTelemetry(null));

            var telemetry = new Telemetry();
            var scene = new Scene(null);
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Session = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Run = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Pause = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Choices = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Upgrades = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Forge = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.Checkpoint = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.KillerId = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.HeroHealth = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.HeroMaximumHealth = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.HeroId = "")));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.WeaponId = null)));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.AbilityId = "")));
            Assert.Throws<ArgumentException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.RelicId = "")));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.ForgeGold = -1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RunTelemetry(Mutated(scene, telemetry, c => c.DeepestFloorCleared = -1)));

            var unstarted = new TelemetrySession(new TelemetryLog(telemetry.Store, telemetry.Clock), telemetry.Clock, "s2");
            Assert.Throws<ArgumentException>(() => new RunTelemetry(scene.ContextFor(unstarted)),
                "session_start must stay the first line.");

            // The shops are optional; nothing is recorded before Begin or from a shop the recorder was not given.
            var recorder = new RunTelemetry(Mutated(scene, telemetry, c =>
            {
                c.Relics = null;
                c.RelicId = "relic_second_wind";
            }));
            scene.Kill("enemy_grunt", 10, 3);
            Assert.That(scene.PickUpgrade(0), Is.True);
            Assert.That(telemetry.Session.LastSequence, Is.EqualTo(1), "Nothing is recorded before Begin.");
            recorder.Begin();
            Assert.That(scene.Relics.TrySelect(scene.Relics.Relics[0]), Is.True);
            List<Line> lines = telemetry.Lines();
            Assert.That(Events(lines), Is.EqualTo(new[] { "session_start", "run_start" }));
            Assert.That(lines[1].Text("relic_id"), Is.EqualTo("relic_second_wind"));
        }

        // One short Descent through every recorder input, in the order the scene raises them.
        private static void PlayDescent(Scene scene)
        {
            RunTelemetry recorder = scene.Recorder;
            recorder?.Begin();
            scene.Room(1, Floor1, 1, RoomKind.Combat, "enemy_grunt");
            recorder?.Tick(0.5f, 0.5f);
            scene.Kill("enemy_grunt", 10, 4);
            recorder?.Tick(0f, 0.5f);
            Assert.That(scene.PickUpgrade(1), Is.True);
            scene.GoldChest(10);
            scene.Forge.Open(new[] { Mend(), Temper() });
            scene.Room(1, Floor1, 2, RoomKind.Forge, null);
            recorder?.ApplicationPaused(true);
            recorder?.ApplicationPaused(false);
            Assert.That(scene.Forge.TrySelect(scene.Forge.CurrentOffer, 1), Is.True);
            Assert.That(scene.PickUpgrade(0), Is.True);
            scene.Room(1, Floor1, 3, RoomKind.Boss, "enemy_warden");
            recorder?.RecordAbilityUsed();
            scene.Hero.Current = 40f;
            scene.HealChest();
            scene.Kill("enemy_warden", 12, 20);
            Assert.That(scene.PickUpgrade(0), Is.True);
            scene.ClearFloor(1, Floor1, false);
            Assert.That(scene.Choose(CheckpointKind.Descend), Is.True);
            scene.Room(2, Floor2, 1, RoomKind.Elite, "enemy_brute");
            recorder?.Tick(1f, 1f);
            scene.Kill("enemy_brute", 3, 6);
            scene.Die("enemy_brute");
        }

        // The log is data (docs/60): a Turkish phone, or one whose minus sign is not ASCII, writes it byte for byte as the
        // invariant culture does - gear_levels "9,7,-1,9", seconds with a point, the build's levels, the hero's health.
        [Test]
        public void TheLogIsByteIdenticalWhateverTheThreadsCulture()
        {
            string invariant = RecordUnder(CultureInfo.InvariantCulture);
            var odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            odd.NumberFormat.NegativeSign = "−";
            odd.NumberFormat.NumberDecimalSeparator = ",";
            odd.NumberFormat.NumberGroupSeparator = ".";

            Assert.That(RecordUnder(new CultureInfo("tr-TR")), Is.EqualTo(invariant));
            Assert.That(RecordUnder(odd), Is.EqualTo(invariant));
            Assert.That(invariant, Does.Contain("\"gear_levels\":\"9,7,-1,9\""));
            Assert.That(invariant, Does.Contain("\"weapon_levels\":\"").And.Contain("\"tome_levels\":\""));
            Assert.That(invariant, Does.Match("\"st\":1\\.250"));
        }

        // A category run with gear on a clock with fractions of a second: a swarm room, a kill, a weapon and a tome taken,
        // a heal chest, a death at half health; then a geared run's start.
        private static string RecordUnder(CultureInfo culture)
        {
            CultureInfo before = System.Threading.Thread.CurrentThread.CurrentCulture;
            CultureInfo beforeUi = System.Threading.Thread.CurrentThread.CurrentUICulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = culture;
                System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
                var telemetry = new Telemetry();
                var scene = new Scene(telemetry.Session, true);
                scene.Recorder.Begin();
                telemetry.Clock.Advance(1.25);
                scene.Room(1, Floor1, 1, RoomKind.Swarm, "enemy_mite");
                scene.Kill("enemy_mite", 10, 3);
                telemetry.Clock.Advance(0.375);
                scene.LevelUpTaking(card => card.Category == OfferCategory.NewWeapon, "the Daggers");
                scene.LevelUpTaking(card => card.Category == OfferCategory.NewTome, "a tome");
                scene.HealChest("upgrade_damage", UpgradeRarity.Epic);
                scene.Hero.Current = 37.5f;
                telemetry.Clock.Advance(2.0625);
                scene.Die("enemy_mite");
                scene.Recorder.Dispose();
                telemetry.Session.Flush();

                var gear = new GearLoadout(new[]
                {
                    new ItemInstance(0, "weapon_sword", GearSlot.Weapon, UpgradeRarity.Rare, 9, 0, null),
                    new ItemInstance(1, "item_foundry_mail", GearSlot.Armour, UpgradeRarity.Gold, 7, 0, null),
                    new ItemInstance(3, "item_cinder_ring", GearSlot.Ring, UpgradeRarity.Gold, 9, 0, null)
                });
                var geared = new Telemetry();
                var recorder = new RunTelemetry(Mutated(new Scene(null), geared, c => c.Gear = gear));
                recorder.Begin();
                recorder.Dispose();
                geared.Session.Flush();
                return string.Concat(telemetry.Store.Appends) + string.Concat(geared.Store.Appends);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = before;
                System.Threading.Thread.CurrentThread.CurrentUICulture = beforeUi;
            }
        }

        private static RunTelemetryContext Mutated(Scene scene, Telemetry telemetry, Action<RunTelemetryContext> change)
        {
            RunTelemetryContext context = scene.ContextFor(telemetry.Session);
            change(context);
            return context;
        }

        private static void AssertTimes(Line line, double active, double choice, double pause)
        {
            Assert.That((line.Number("active_sec"), line.Number("choice_sec"), line.Number("pause_sec")), Is.EqualTo((active, choice, pause)),
                line.Event + " at seq " + line.Integer("seq"));
        }

        private static void AssertEarned(Line line, string currency, string source, long amount, long floor, long room)
        {
            Assert.That((line.Text("currency"), line.Text("source"), line.Integer("amount"), line.Integer("floor_index"), line.Integer("room_index")),
                Is.EqualTo((currency, source, amount, floor, room)));
        }

        // The ordering rules every log must keep, whatever the scenario.
        private static void AssertLogShape(List<Line> lines)
        {
            Assert.That(lines.Count, Is.GreaterThan(0));
            Assert.That(lines[0].Event, Is.EqualTo("session_start"));
            Assert.That(lines[0].Has("run"), Is.False);
            string openRun = null;
            var closedRuns = new HashSet<string>();
            bool roomOpen = false;
            long roomFloor = 0;
            long roomIndex = 0;

            for (int i = 0; i < lines.Count; i++)
            {
                Line line = lines[i];
                string where = line.Event + " at line " + i;
                Assert.That(line.Integer("seq"), Is.EqualTo(i + 1), "Sequence numbers are strictly increasing without gaps: " + where);
                Assert.That(line.Text("session"), Is.EqualTo(lines[0].Text("session")), where);
                if (i > 0)
                    Assert.That(line.Event, Is.Not.EqualTo("session_start"), where);

                string run = line.Has("run") ? line.Text("run") : null;
                // docs/75 section 12: run_resume opens a run an earlier launch began, under that run's id.
                if (line.Event == "run_start" || line.Event == "run_resume")
                {
                    Assert.That(openRun, Is.Null, "A run starts only after the previous one closed: " + where);
                    Assert.That(run, Is.Not.Null, where);
                    Assert.That(closedRuns.Contains(run), Is.False, "Run ids are unique: " + where);
                    openRun = run;
                    roomOpen = false;
                    roomFloor = 0;
                    roomIndex = 0;
                    continue;
                }

                // The open run is never a closed one, so this also keeps a closed run's id off every later line.
                Assert.That(run, Is.EqualTo(openRun), "Events of a run carry its id and nothing else does: " + where);

                switch (line.Event)
                {
                    case "run_end":
                    case "run_interrupted":
                        closedRuns.Add(openRun);
                        openRun = null;
                        break;
                    case "room_start":
                        Assert.That(roomOpen, Is.False, "The previous room completes before the next starts: " + where);
                        roomOpen = true;
                        roomFloor = line.Integer("floor_index");
                        roomIndex = line.Integer("room_index");
                        break;
                    case "room_complete":
                        Assert.That(roomOpen, Is.True, where);
                        Assert.That((line.Integer("floor_index"), line.Integer("room_index")), Is.EqualTo((roomFloor, roomIndex)), where);
                        roomOpen = false;
                        break;
                    case "wave_start":
                    case "wave_clear":
                    case "horde_sample":
                        Assert.That(roomOpen, Is.True, "A wave or a horde sample belongs to the open room: " + where);
                        Assert.That((line.Integer("floor_index"), line.Integer("room_index")), Is.EqualTo((roomFloor, roomIndex)), where);
                        break;
                    case "loot_lost":
                        Assert.That(i + 1 < lines.Count && lines[i + 1].Event == "run_end", Is.True, "loot_lost directly precedes run_end: " + where);
                        break;
                    case "boss_end":
                        Assert.That(lines[i - 1].Event, Is.EqualTo("room_complete"), "boss_end follows its room_complete: " + where);
                        Assert.That((line.Integer("floor_index"), line.Integer("room_index")),
                            Is.EqualTo((lines[i - 1].Integer("floor_index"), lines[i - 1].Integer("room_index"))), where);
                        break;
                    case "currency_earned":
                        Assert.That(i + 1, Is.LessThan(lines.Count), "currency_earned is never a run's last line: " + where);
                        if (!line.Has("room_index"))
                        {
                            // The run's bank (gold, then docs/54's materials and boosters, then what a death took) closes on run_end.
                            Line after = lines[i + 1];
                            Assert.That(after.Event == "run_end" || after.Event == "loot_lost" ||
                                        (after.Event == "currency_earned" && !after.Has("room_index")), Is.True,
                                "Banked gold and loot are reported just before run_end: " + where);
                            break;
                        }
                        Line next = lines[i + 1];
                        Assert.That(next.Event == "currency_earned" || next.Event == "room_complete", Is.True,
                            "A room's earnings directly precede its room_complete: " + where);
                        Assert.That((next.Integer("floor_index"), next.Integer("room_index")),
                            Is.EqualTo((line.Integer("floor_index"), line.Integer("room_index"))), where);
                        break;
                }
            }
        }

        private static List<string> Events(List<Line> lines)
        {
            var events = new List<string>(lines.Count);
            foreach (Line line in lines)
                events.Add(line.Event);
            return events;
        }

        private static List<Line> All(List<Line> lines, string name)
        {
            var found = new List<Line>();
            foreach (Line line in lines)
            {
                if (line.Event == name)
                    found.Add(line);
            }
            return found;
        }

        private static Line Single(List<Line> lines, string name)
        {
            List<Line> found = All(lines, name);
            Assert.That(found.Count, Is.EqualTo(1), "Exactly one " + name);
            return found[0];
        }

        private static Line Last(List<string> lines) => Line.Parse(lines[lines.Count - 1]);

        private static List<Line> ParseAll(List<string> texts)
        {
            var lines = new List<Line>(texts.Count);
            foreach (string text in texts)
                lines.Add(Line.Parse(text));
            return lines;
        }

        // A started session over an in-memory store and a hand-stepped clock; with the install's counters when given (the
        // game's session holds them, TelemetryRuntime).
        private sealed class Telemetry
        {
            public readonly TelemetryLogTests.FakeClock Clock = new TelemetryLogTests.FakeClock();
            public readonly TelemetryLogTests.MemoryStore Store = new TelemetryLogTests.MemoryStore();
            public readonly TelemetrySession Session;

            public Telemetry(int maxBufferedEvents = 512, LifetimeTelemetry lifetime = null, string sessionId = "s1")
            {
                var log = new TelemetryLog(Store, Clock, maxBufferedEvents, Math.Min(64, maxBufferedEvents));
                Session = new TelemetrySession(log, Clock, sessionId, lifetime);
                Session.Start(new TelemetryFields().Add("app_version", "test").Add("platform", "editor").Add("development", true));
            }

            // Writes what is buffered, then parses every line the store holds.
            public List<Line> Lines()
            {
                Session.Flush();
                return ParseAll(Store.Lines());
            }
        }

        private sealed class FakeHero : IHealable
        {
            public float Current { get; set; }
            // Settable so a test can raise it the way a health card does.
            public float Maximum { get; set; }
            public bool IsAlive => Current > 0f;

            public FakeHero(float maximum)
            {
                Maximum = maximum;
                Current = maximum;
            }

            public void Heal(float amount)
            {
                if (IsAlive)
                    Current = Math.Min(Maximum, Current + amount);
            }
        }

        // The pure services in CombatSetup's construction order, with its reactions subscribed after the recorder.
        private sealed class Scene
        {
            public readonly RunState Run = new RunState(10);
            public readonly FakeHero Hero = new FakeHero(100f);
            public readonly PlayerProfile Profile = new PlayerProfile(100, null, null, 0);
            public readonly RelicShop Relics;
            public readonly RewardService Rewards;
            public readonly RunBank Bank;
            // docs/54: the run's loot (no items in this scene) and the Anvil, wired as CombatSetup wires them.
            public readonly RunLoot Loot;
            public readonly Anvil Anvil;
            public readonly UpgradeService Upgrades;
            public readonly ForgeService Forge;
            public readonly CheckpointService Checkpoint;
            public readonly RunChoices Choices;
            public readonly RunPause Pause;
            public readonly RunTelemetry Recorder;
            // Category mode only: the hero starts with the Sword and may pick up the Daggers.
            public readonly WeaponLoadout Loadout;
            public string Killer;

            // categories builds the foundry's engine (docs/42): the Sword in slot 0, the Sword and Daggers as weapon cards,
            // Force and Precision as tomes, and Vital Surge as the only general card left once the weapon cards leave. Six
            // choices outnumber every card such a run can be shown at once, so each offer shows them all and a test takes
            // exactly the card it names.
            // configure, when given, changes the recorder's context before the recorder is made (a seed, a tier).
            public Scene(TelemetrySession session, bool categories = false, Action<RunTelemetryContext> configure = null)
            {
                Relics = new RelicShop(Profile, new[]
                {
                    new RelicOption("relic_second_wind", "Second Wind", "{0:0}% below {1:0}%", RelicEffect.SecondWind, 0.3f, 0.25f, 60),
                    new RelicOption("relic_counterweight", "Counterweight", "{0:0}%", RelicEffect.CounterStrike, 0.5f, 0f, 500)
                });
                Rewards = new RewardService(Run);
                Loot = new RunLoot(Run, new ItemTemplate[0], false);
                Bank = new RunBank(Run, Profile, Loot);
                Anvil = new Anvil(Profile, () => 5);
                if (categories)
                {
                    WeaponCard swordCard = DescentSimulation.Sword().CreateCard();
                    WeaponCard daggersCard = DescentSimulation.Daggers().CreateCard();
                    Loadout = new WeaponLoadout(Run.Seed);
                    WeaponRuntime primary = swordCard.CreateRuntime();
                    Loadout.TryAdd(swordCard.Id, primary);
                    Upgrades = new UpgradeService(Run, primary, new[] { Damage(), Speed(), Health() }, 6, null, false,
                        Loadout, new[] { swordCard, daggersCard },
                        new[] { DescentSimulation.Force(), DescentSimulation.Precision() });
                }
                else
                {
                    Upgrades = new UpgradeService(Run, new WeaponRuntime(10f, 1f, 1f), new[] { Damage(), Speed() }, 2);
                }
                Forge = new ForgeService(Run, Hero);
                Checkpoint = new CheckpointService(Run);
                Choices = new RunChoices(Upgrades, Forge, Checkpoint);
                Pause = new RunPause(Run);
                Choices.Changed += () => Pause.SetChoiceOpen(Choices.IsOpen);
                if (session != null)
                {
                    RunTelemetryContext context = ContextFor(session);
                    configure?.Invoke(context);
                    Recorder = new RunTelemetry(context);
                }
                Checkpoint.Chosen += OnCheckpointChosen;
            }

            public RunTelemetryContext ContextFor(TelemetrySession session)
            {
                return new RunTelemetryContext
                {
                    Session = session,
                    Run = Run,
                    Pause = Pause,
                    Choices = Choices,
                    Upgrades = Upgrades,
                    Forge = Forge,
                    Checkpoint = Checkpoint,
                    Relics = Relics,
                    Loot = Loot,
                    Anvil = Anvil,
                    HeroId = "hero_vanguard",
                    WeaponId = "weapon_sword",
                    RelicId = Relics.Equipped?.Id,
                    AbilityId = "ability_forge_burst",
                    ForgeGold = Profile.Gold,
                    DeepestFloorCleared = Profile.DeepestFloorCleared,
                    KillerId = () => Killer,
                    HeroHealth = () => Hero.Current,
                    HeroMaximumHealth = () => Hero.Maximum,
                    // As CombatSetup wires it; a legacy scene here never set one.
                    Pulses = Loadout != null ? () => RunTelemetry.PulsesFired(Upgrades.Loadout, Loadout.Primary) : (Func<int>)null
                };
            }

            // Takes the first card of the open offer that match accepts; false, and nothing taken, when it shows none.
            public bool TryTake(Func<UpgradeOption, bool> match)
            {
                UpgradeOffer offer = Upgrades.CurrentOffer;
                Assert.That(offer, Is.Not.Null, "An offer is open.");
                for (int i = 0; i < offer.Choices.Count; i++)
                {
                    if (match(offer.Choices[i]))
                        return Upgrades.TrySelect(offer, i);
                }
                return false;
            }

            // One level-up, answered with the card match names.
            public void LevelUpTaking(Func<UpgradeOption, bool> match, string what)
            {
                Run.GrantBonusUpgrade();
                Assert.That(TryTake(match), Is.True, "The offer shows " + what + ".");
            }

            public void Room(int floor, string floorId, int room, RoomKind kind, string toughestEnemyId)
            {
                Recorder?.ObserveProgress(floor, floorId, room, kind, toughestEnemyId);
            }

            // The bridge hears EnemyDefeated before CombatSetup pays the reward.
            public void Kill(string enemyId, int experience, int gold)
            {
                var victim = new HealthState(1f);
                victim.ApplyDamage(new DamageContext(1f));
                Recorder?.RecordKill(enemyId, gold);
                Rewards.TryAwardKill(victim, experience, gold);
            }

            // ChestSpawner applies the reward, then raises Opened.
            public void GoldChest(int gold)
            {
                Run.AddGold(gold);
                Recorder?.RecordChestOpened(ChestRewardKind.Gold, 0f);
            }

            public void HealChest(string bookId = null, UpgradeRarity bookRarity = UpgradeRarity.Common)
            {
                Hero.Heal(Hero.Maximum * ChestRule.HealFraction);
                Recorder?.RecordChestOpened(ChestRewardKind.Heal, ChestRule.HealFraction, bookId, bookRarity);
            }

            public bool PickUpgrade(int slot) => Upgrades.TrySelect(Upgrades.CurrentOffer, slot);

            // The bridge hears FloorCleared before CombatSetup ends the Descent or opens the checkpoint.
            public void ClearFloor(int floor, string floorId, bool final)
            {
                Recorder?.RecordFloorCleared(floor, floorId);
                Profile.RecordFloorCleared(floor);
                if (final)
                {
                    Run.End(RunOutcome.Victory);
                    return;
                }

                Checkpoint.Open(new[]
                {
                    new CheckpointOption(CheckpointKind.Extract, "Extract", string.Empty),
                    new CheckpointOption(CheckpointKind.Descend, "Descend", string.Empty)
                });
            }

            public bool Choose(CheckpointKind kind) => Checkpoint.TrySelect(Checkpoint.CurrentOffer, kind == CheckpointKind.Extract ? 0 : 1);

            // Health.Damaged names the attacker before Died ends the run.
            public void Die(string killer)
            {
                Killer = killer;
                Hero.Current = 0f;
                Run.End(RunOutcome.Defeat);
            }

            private void OnCheckpointChosen(CheckpointKind kind)
            {
                if (kind == CheckpointKind.Extract)
                {
                    Run.End(RunOutcome.Extracted);
                    return;
                }
                Run.SecureGold();
                Loot.Secure();
            }
        }

        // One parsed log line: a flat JSON object read without a JSON library. Strings are unescaped; other values keep
        // their literal token (numbers, true, false, null).
        private sealed class Line
        {
            public readonly List<string> Keys = new List<string>();
            private readonly Dictionary<string, string> _values = new Dictionary<string, string>();
            private readonly HashSet<string> _strings = new HashSet<string>();

            public string Event => Text("event");

            public bool Has(string key) => _values.ContainsKey(key);

            public string Text(string key)
            {
                Assert.That(_strings.Contains(key), Is.True, "String field " + key);
                return _values[key];
            }

            public bool IsNull(string key) => Has(key) && !_strings.Contains(key) && _values[key] == "null";

            public bool Bool(string key)
            {
                string token = Token(key);
                Assert.That(token == "true" || token == "false", Is.True, "Boolean field " + key);
                return token == "true";
            }

            public long Integer(string key) => long.Parse(Token(key), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

            public double Number(string key) => double.Parse(Token(key), NumberStyles.Float, CultureInfo.InvariantCulture);

            private string Token(string key)
            {
                Assert.That(Has(key) && !_strings.Contains(key), Is.True, "Literal field " + key);
                return _values[key];
            }

            public static Line Parse(string json)
            {
                var line = new Line();
                int i = 0;
                Expect(json, ref i, '{');
                while (true)
                {
                    string key = ReadString(json, ref i);
                    Expect(json, ref i, ':');
                    string value;
                    bool isString = i < json.Length && json[i] == '"';
                    if (isString)
                    {
                        value = ReadString(json, ref i);
                    }
                    else
                    {
                        int start = i;
                        while (i < json.Length && json[i] != ',' && json[i] != '}')
                            i++;
                        value = json.Substring(start, i - start);
                        Assert.That(value.Length, Is.GreaterThan(0), "A value in " + json);
                    }

                    Assert.That(line._values.ContainsKey(key), Is.False, "Duplicate key " + key);
                    line.Keys.Add(key);
                    line._values.Add(key, value);
                    if (isString)
                        line._strings.Add(key);

                    Assert.That(i, Is.LessThan(json.Length), "Unterminated object " + json);
                    if (json[i] == ',')
                    {
                        i++;
                        continue;
                    }
                    Expect(json, ref i, '}');
                    break;
                }
                Assert.That(i, Is.EqualTo(json.Length), "Nothing follows the object in " + json);
                return line;
            }

            private static void Expect(string json, ref int i, char expected)
            {
                Assert.That(i < json.Length && json[i] == expected, Is.True, "Expected '" + expected + "' at " + i + " in " + json);
                i++;
            }

            private static string ReadString(string json, ref int i)
            {
                Expect(json, ref i, '"');
                var builder = new StringBuilder();
                while (true)
                {
                    Assert.That(i, Is.LessThan(json.Length), "Unterminated string in " + json);
                    char c = json[i++];
                    if (c == '"')
                        return builder.ToString();
                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    char escape = json[i++];
                    switch (escape)
                    {
                        case 'u':
                            builder.Append((char)int.Parse(json.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        default:
                            builder.Append(escape);
                            break;
                    }
                }
            }
        }
    }
}
