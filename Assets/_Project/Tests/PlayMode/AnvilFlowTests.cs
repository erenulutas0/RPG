using System.Collections;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // A profile with gear for the Anvil's scene tests and captures (docs/54 phase 4): every rarity, levels +0 to +9, the
    // three equipped slots and the Sword's own gear at +7, materials and boosters to spend, and a chosen anvil seed. On
    // request: other gold, a reroll saved waiting on a piece (its key, ProfileGear.KeyOf: "weapon:weapon_sword", "item:6")
    // with two new lines, and the hero the next run plays.
    internal static class AnvilFixtures
    {
        public const int Gold = 20000;
        // The lines a reroll saved waiting shows (pendingReroll): no slot's main stat among them.
        public static readonly string[] WaitingLines = { "luck", "area" };

        public static PlayerProfile Profile(int anvilSeed = 7, int extraItems = 0, int swordLevel = 7, int ringLevel = 9,
            int gold = Gold, string pendingReroll = null, string heroId = null)
        {
            var items = new System.Collections.Generic.List<GearRecord>
            {
                Item(1, "item_foundry_mail", GearSlot.Armour, UpgradeRarity.Common, 3, Line("damage", 2)),
                Item(2, "item_ember_locket", GearSlot.Amulet, UpgradeRarity.Epic, 7, Line("crit", 3), Line("health", 2), Line("move_speed", 1)),
                Item(3, "item_cinder_ring", GearSlot.Ring, UpgradeRarity.Gold, ringLevel, Line("damage", 4), Line("attack_speed", 3),
                    Line("health", 2), Line("luck", 5)),
                Item(4, "item_mirror_ring", GearSlot.Ring, UpgradeRarity.Rare, 0, Line("elite_damage", 2), Line("area", 1)),
                Item(5, "item_quicksilver_hauberk", GearSlot.Armour, UpgradeRarity.Rare, 2, Line("armour", 3), Line("healing", 2)),
                Item(6, "item_spore_locket", GearSlot.Amulet, UpgradeRarity.Gold, 0, Line("damage", 3), Line("crit", 2), Line("burn_damage", 4),
                    Line("ability_cooldown", 1)),
                Item(7, "item_bark_mail", GearSlot.Armour, UpgradeRarity.Epic, 5, Line("luck", 2), Line("pickup_radius", 3), Line("damage", 1)),
                Item(8, "item_gloam_signet", GearSlot.Ring, UpgradeRarity.Common, 0, Line("move_speed", 2))
            };
            for (int i = 0; i < extraItems; i++)
                items.Add(Item(9 + i, "item_cinder_ring", GearSlot.Ring, (UpgradeRarity)(i % 4), i % 10, Line("damage", 1 + i % 5)));
            var snapshot = new GearSnapshot
            {
                Items = items.ToArray(),
                Weapons = new[]
                {
                    new GearRecord { ItemId = "weapon_sword", Level = swordLevel, Pity = 2, Lines = new[] { Line("crit", 3), Line("health", 2) } }
                },
                EquippedUids = new[] { 1, 2, 3 },
                Materials = new[] { 40, 20, 40 },
                Boosters = new[] { 3, 2, 4, 2 },
                NextItemUid = 9 + extraItems,
                AnvilSeed = anvilSeed,
                PendingRerollKey = pendingReroll,
                PendingRerollLines = pendingReroll != null
                    ? new[] { Line(WaitingLines[0], 4), Line(WaitingLines[1], 3) }
                    : new GearLineRecord[0]
            };
            return new PlayerProfile(gold, null, null, 3, null, null, heroId != null ? new[] { heroId } : null, heroId,
                ProfileGear.Restore(snapshot));
        }

        // An anvil seed whose first draw holds (roll under the chance) or fails (roll at or over it).
        public static int SeedWhoseFirstRoll(bool holds, int chancePercent)
        {
            for (int seed = 1; seed < 100000; seed++)
            {
                int roll = AnvilRule.Roll(seed, 0);
                if (holds ? roll < chancePercent : roll >= chancePercent)
                    return seed;
            }
            throw new System.InvalidOperationException("No seed found.");
        }

        private static GearRecord Item(int uid, string id, GearSlot slot, UpgradeRarity rarity, int level, params GearLineRecord[] lines) =>
            new GearRecord { Uid = uid, ItemId = id, Slot = (int)slot, Rarity = (int)rarity, Level = level, Lines = lines };

        private static GearLineRecord Line(string stat, int tier) => new GearLineRecord(stat, tier);
    }

    // The Forge's Anvil, Efsun and Bag tabs in the scene (docs/54 phase 4): the tabs open and close; a held strike holds or
    // fails and never breaks or lowers the item, and a tap is not a strike; a reroll is kept old or taken new; melt asks
    // twice; inherit moves the level for its 10 %; equip; a double tap takes one Efsun or Bag action; the weapon picked
    // follows the forge's hero chooser; a reroll left waiting is picked wherever it is, after a relaunch too, and the Bag's
    // Equip, Melt and Inherit wait with it; Move waits for its gold; a Seal set for a piece that goes does not pass to the
    // weapon; a full bag shows thirty; each item shows its own painted icon.
    public sealed class AnvilFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private CombatSetup _setup;
        private RelicForgeView _forge;
        private AnvilView _anvil;

        [UnityTearDown]
        public IEnumerator UnloadGameplay()
        {
            Time.timeScale = 1f;
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Anvil Test Cleanup"));
            if (gameplay.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(gameplay);
            TestProfile.End();
        }

        [UnityTest]
        public IEnumerator TheTabsOpenFromTheForgeAndClose()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Assert.That(_anvil.AnvilEntry, Is.Not.Null);
            Assert.That(_anvil.BagEntry, Is.Not.Null);
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.IsOpen, Is.True);
            AssertFillsTheScreen();
            Assert.That(_anvil.Current, Is.EqualTo(AnvilView.Tab.Anvil));
            Assert.That(_anvil.Selected.ItemId, Is.EqualTo("weapon_sword"), "The equipped weapon first.");
            Assert.That(_anvil.PieceText(0), Is.EqualTo("+7 Sword"));
            Assert.That(_anvil.PieceText(3), Is.EqualTo("+9 Cinder Ring"));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.Current, Is.EqualTo(AnvilView.Tab.Efsun));
            Tap(_anvil.TabButton(AnvilView.Tab.Bag));
            yield return Settle();
            Assert.That(_anvil.Current, Is.EqualTo(AnvilView.Tab.Bag));
            AssertLabelsFit("Bag");
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            AssertLabelsFit("Efsun");
            Tap(_anvil.TabButton(AnvilView.Tab.Anvil));
            yield return Settle();
            AssertLabelsFit("Anvil");
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            Assert.That(_anvil.IsOpen, Is.False, "Forge closes the panel.");
            Assert.That(_forge.IsOpen, Is.True, "The Relic Forge stands under it.");
            Tap(_anvil.BagEntry);
            yield return Settle();
            Assert.That(_anvil.IsOpen && _anvil.Current == AnvilView.Tab.Bag, Is.True);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold), "Looking spends nothing.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AFailedStrikeKeepsTheItemAndItsLevel()
        {
            // The armour at +3 struck to +4 is 90 %; the ring at +8 to +9 is 20 %: a seed whose first roll misses 20.
            yield return OpenForge(AnvilFixtures.Profile(AnvilFixtures.SeedWhoseFirstRoll(false, 20), ringLevel: 8));
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Tap(_anvil.PieceButton(3));
            ItemInstance ring = _anvil.Selected;
            Assert.That(ring.Level, Is.EqualTo(8));
            Assert.That(_anvil.ChanceText, Is.EqualTo("20%"));
            Assert.That(_anvil.CostText, Does.Contain("2,400 gold").And.Contain("6 Gloam Spore"));

            // A tap is not a strike.
            Tap(_anvil.StrikeButton);
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold), "A tap spends nothing.");

            yield return Hold();
            Assert.That(ring.Level, Is.EqualTo(8), "A miss keeps the level.");
            Assert.That(_setup.Profile.Gear.Owns(ring), Is.True, "A miss never breaks the item.");
            Assert.That(ring.Pity, Is.EqualTo(1));
            Assert.That(_anvil.MomentText, Does.Contain("+8 kept"));
            string[] under = { "Anvil Chance Caption", "Anvil Chance", "Anvil Chance Breakdown" };
            foreach (string label in under)
                Assert.That(GameObject.Find(label).GetComponent<Text>().enabled, Is.False, label + " does not show round the plate.");
            Assert.That(_anvil.MemoryText, Does.Contain("1 / 10"));
            Assert.That(_anvil.ChanceText, Is.EqualTo("22%"), "The anvil remembers: +2 points.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold - 2400));
            Assert.That(TestProfile.ReadSaved().Gear.FindItem(ring.Uid).Pity, Is.EqualTo(1), "Saved as one change.");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_anvil.MomentText.Length > 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            foreach (string label in under)
                Assert.That(GameObject.Find(label).GetComponent<Text>().enabled, Is.True, label + " is back after it.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AHeldStrikeRaisesTheLevelAndASealCounts()
        {
            yield return OpenForge(AnvilFixtures.Profile(AnvilFixtures.SeedWhoseFirstRoll(true, 30), ringLevel: 8));
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Tap(_anvil.PieceButton(3));
            ItemInstance ring = _anvil.Selected;
            Assert.That(_anvil.SealToggle.gameObject.activeSelf, Is.True);
            Assert.That(_anvil.HammerToggle.gameObject.activeSelf, Is.False, "No Hammer past +6.");
            Tap(_anvil.SealToggle);
            Assert.That(_anvil.ChanceText, Is.EqualTo("30%"));
            Assert.That(_anvil.BreakdownText, Does.Contain("Seal 10%"));
            yield return Hold();
            Assert.That(ring.Level, Is.EqualTo(9));
            Assert.That(_anvil.MomentText, Does.Contain("+9"));
            Assert.That(_setup.Profile.Gear.Booster(BoosterKind.ForgeSeal), Is.EqualTo(2));
            Assert.That(_anvil.StrikeButton.interactable, Is.False, "+9 is the top.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheWeaponsGearIsMadeOnItsFirstStrike()
        {
            PlayerProfile seed = AnvilFixtures.Profile();
            yield return OpenForge(new PlayerProfile(seed.Gold, null, null, 3, null, null, null, null,
                ProfileGear.Restore(new GearSnapshot { AnvilSeed = 3 })));
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.Null, "No gear before the first touch.");
            Assert.That(_anvil.WeaponId, Is.EqualTo("weapon_sword"));
            Assert.That(_setup.Profile.Gear.WeaponGear("weapon_sword"), Is.Null, "Opening the tab makes nothing.");
            yield return Hold();
            ItemInstance sword = _setup.Profile.Gear.WeaponGear("weapon_sword");
            Assert.That(sword, Is.Not.Null);
            Assert.That(sword.Level, Is.EqualTo(1), "+1 always holds.");
            Assert.That(sword.Lines.Count, Is.EqualTo(EfsunRule.WeaponLines));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ARerollIsKeptOldOrTakenNew()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Tap(_anvil.PieceButton(2));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            ItemInstance locket = _anvil.Selected;
            string before = _anvil.CurrentLinesText;
            Assert.That(before, Does.Contain("Crit chance"));
            Tap(_anvil.RerollWithGold);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold - 160), "An Epic's reroll.");
            Assert.That(_anvil.NewLinesText, Is.Not.Empty, "The new set beside the old.");
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(before));
            yield return Settle();
            Tap(_anvil.KeepOld);
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(before), "Kept the old.");
            yield return Settle();
            Tap(_anvil.RerollWithScroll);
            Assert.That(_setup.Profile.Gear.Booster(BoosterKind.EfsunScroll), Is.EqualTo(3));
            string shown = _anvil.NewLinesText;
            yield return Settle();
            Tap(_anvil.TakeNew);
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(shown), "Took the new.");
            Assert.That(locket.Lines.Count, Is.EqualTo(3));
            yield return Settle();
            Tap(_anvil.AddLine);
            Assert.That(locket.Lines.Count, Is.EqualTo(4), "A Binding Rune's line.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheBagEquipsMeltsTwiceAndInherits()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.BagEntry);
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            Assert.That(_anvil.BagCountText, Is.EqualTo("Bag  8 / 30"));

            ItemInstance hauberk = gear.FindItem(5);
            _anvil.PickBagItem(hauberk);
            Tap(_anvil.EquipButton);
            Assert.That(gear.Equipped(GearSlot.Armour), Is.SameAs(hauberk));
            yield return Settle();

            ItemInstance signet = gear.FindItem(8);
            _anvil.PickBagItem(signet);
            int gold = _setup.Profile.Gold;
            Tap(_anvil.MeltButton);
            Assert.That(gear.Owns(signet), Is.True, "The first tap only asks.");
            Assert.That(_anvil.MeltText, Does.Contain("+20 gold"));
            yield return Settle();
            Tap(_anvil.MeltButton);
            Assert.That(gear.Owns(signet), Is.False);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold + 20));
            yield return Settle();

            ItemInstance bark = gear.FindItem(7);
            ItemInstance mail = gear.FindItem(1);
            _anvil.PickBagItem(bark);
            Tap(_anvil.InheritButton);
            yield return Settle();
            _anvil.PickBagItem(mail);
            Assert.That(_anvil.InheritText, Does.Contain("+5"));
            gold = _setup.Profile.Gold;
            Tap(_anvil.InheritButton);
            Assert.That(mail.Level, Is.EqualTo(5));
            Assert.That(gear.Owns(bark), Is.False, "The source is used up.");
            Assert.That(gold - _setup.Profile.Gold, Is.EqualTo(AnvilRule.InheritGold(5)));
            LogAssert.NoUnexpectedReceived();
        }

        // A double tap on Efsun takes one action (the run flow's review, 2026-11-26): Keep old and Take new appear where the
        // rerolls stood, and the rerolls again where those stood, so the second tap of a reroll kept or took the new lines
        // unseen, and the second tap of Keep old rerolled again; a Binding Rune's spent two runes. Each action holds the page
        // for its input delay again.
        [UnityTest]
        public IEnumerator ADoubleTapOnEfsunTakesOneAction()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Tap(_anvil.PieceButton(2));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance locket = _anvil.Selected;
            string before = _anvil.CurrentLinesText;

            Tap(_anvil.RerollWithGold);
            Assert.That(gear.PendingRerollPiece, Is.SameAs(locket));
            string shown = _anvil.NewLinesText;
            Assert.That(_anvil.KeepOld.gameObject.activeInHierarchy && _anvil.TakeNew.gameObject.activeInHierarchy, Is.True,
                "Keep old and Take new stand where the rerolls stood.");
            Tap(_anvil.TakeNew);
            Tap(_anvil.KeepOld);
            Assert.That(gear.PendingRerollPiece, Is.SameAs(locket), "The second tap neither takes nor keeps: the new lines wait.");
            Assert.That(_anvil.NewLinesText, Is.EqualTo(shown));
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(before));
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold - 160), "One reroll paid.");

            yield return Settle();
            Tap(_anvil.KeepOld);
            Assert.That(gear.PendingRerollPiece, Is.Null, "Kept the old.");
            Assert.That(_anvil.RerollWithGold.gameObject.activeInHierarchy, Is.True, "The rerolls stand there again.");
            Tap(_anvil.RerollWithGold);
            Tap(_anvil.RerollWithScroll);
            Assert.That(gear.PendingRerollPiece, Is.Null, "The second tap of Keep old rerolls nothing.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(AnvilFixtures.Gold - 160));
            Assert.That(gear.Booster(BoosterKind.EfsunScroll), Is.EqualTo(4));
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(before));

            yield return Settle();
            int runes = gear.Booster(BoosterKind.BindingRune);
            Tap(_anvil.AddLine);
            Tap(_anvil.AddLine);
            Assert.That(locket.Lines.Count, Is.EqualTo(4), "One line for one tap.");
            Assert.That(gear.Booster(BoosterKind.BindingRune), Is.EqualTo(runes - 1), "One rune spent.");
            yield return Settle();
            Tap(_anvil.AddLine);
            Assert.That(locket.Lines.Count, Is.EqualTo(5), "After the delay the rune adds again.");
            LogAssert.NoUnexpectedReceived();
        }

        // A double tap on the Bag takes one action: Melt's second tap inside the delay does not confirm (the confirmation
        // stands on Melt, and a double tap melted the item for good); Inherit's does not cancel the inheritance it began.
        [UnityTest]
        public IEnumerator ADoubleTapOnTheBagTakesOneActionAndMeltStillAsks()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.BagEntry);
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance signet = gear.FindItem(8);
            int gold = _setup.Profile.Gold;
            _anvil.PickBagItem(signet);
            Tap(_anvil.MeltButton);
            Tap(_anvil.MeltButton);
            Assert.That(gear.Owns(signet), Is.True, "The second tap of a double tap does not melt.");
            Assert.That(_anvil.MeltText, Does.Contain("+20 gold"), "The melt still asks.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold));
            yield return Settle();
            Tap(_anvil.MeltButton);
            Assert.That(gear.Owns(signet), Is.False, "Confirmed after the delay.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold + 20));
            yield return Settle();

            ItemInstance bark = gear.FindItem(7);
            _anvil.PickBagItem(bark);
            Tap(_anvil.InheritButton);
            Tap(_anvil.InheritButton);
            Assert.That(_anvil.InheritText, Is.EqualTo("Cancel"), "The inheritance begun stands: its second tap cancels nothing.");
            Assert.That(_anvil.DetailText, Does.Contain("Inherit +5 from"));
            Assert.That(gear.Owns(bark), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        // The Anvil reselects the next run's weapon when the hero changes behind it (the run flow's review, 2026-11-26): it
        // kept the Vanguard's Sword after the forge's hero chooser moved to another hero, and its strike, seals and efsun
        // spent on the Sword while the equipped row showed the new hero's weapon. A piece that is not a weapon (the ring)
        // stays picked.
        [UnityTest]
        public IEnumerator TheAnvilReselectsTheWeaponWhenTheHeroChanges()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.WeaponId, Is.EqualTo("weapon_sword"));
            Assert.That(_anvil.Selected.ItemId, Is.EqualTo("weapon_sword"));
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            Assert.That(_anvil.IsOpen, Is.False);

            Assert.That(_forge.HeroChoice, Is.Not.Null, "The forge's hero chooser.");
            _forge.HeroChoice.Cycle();
            yield return null;
            string weapon = _setup.NextWeapon.Id;
            Assert.That(weapon, Is.Not.EqualTo("weapon_sword"), "Another hero, another weapon: " + _setup.NextRunHero.Id);
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.WeaponId, Is.EqualTo(weapon), "The next run's weapon, as the equipped row shows it.");
            Assert.That(_anvil.Selected, Is.SameAs(_setup.Profile.Gear.WeaponGear(weapon)));
            Assert.That(_anvil.PieceText(0), Does.EndWith(_setup.ItemDisplayName(weapon)));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Tap(_anvil.RerollWithGold);
            Assert.That(_setup.Profile.Gear.PendingRerollPiece, Is.Not.Null);
            Assert.That(_setup.Profile.Gear.PendingRerollPiece.ItemId, Is.EqualTo(weapon), "Efsun works on the new hero's weapon.");
            Assert.That(_setup.Profile.Gear.WeaponGear("weapon_sword").Lines.Count, Is.EqualTo(2), "The Sword is not touched.");
            yield return Settle();
            Tap(_anvil.KeepOld);
            yield return Settle();

            Tap(_anvil.PieceButton(3));
            ItemInstance ring = _anvil.Selected;
            Assert.That(ring.ItemId, Is.EqualTo("item_cinder_ring"));
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            _forge.HeroChoice.Cycle();
            yield return null;
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(ring), "The ring is every hero's: it stays picked.");
            LogAssert.NoUnexpectedReceived();
        }

        // A reroll left waiting is picked wherever it is (the review of 2026-12-05): the Vanguard's Sword rerolled and left
        // without Keep old or Take new, the hero chooser moved to Ilya, and the Anvil showed her Staff - the Strike refused
        // ("Keep or discard the reroll first"), Efsun grey ("Another piece's reroll waits") and nothing picked the Sword.
        // Opening the panel, and the Efsun tab, pick the waiting piece, and the note names it; on another piece the note
        // names it and the way back. A bag item that is not equipped is picked the same way.
        [UnityTest]
        public IEnumerator AWaitingRerollIsPickedWhenThePanelOrEfsunOpens()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            ProfileGear gear = _setup.Profile.Gear;
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            ItemInstance sword = gear.WeaponGear("weapon_sword");
            Assert.That(_anvil.Selected, Is.SameAs(sword));
            Tap(_anvil.RerollWithGold);
            Assert.That(gear.PendingRerollPiece, Is.SameAs(sword));
            string shown = _anvil.NewLinesText;
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            Assert.That(_anvil.IsOpen, Is.False, "Left without Keep old or Take new.");
            _forge.HeroChoice.Cycle();
            yield return null;
            string weapon = _setup.NextWeapon.Id;
            Assert.That(weapon, Is.Not.EqualTo("weapon_sword"), "Another hero, another weapon: " + _setup.NextRunHero.Id);

            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(sword), "The waiting reroll's piece, though the row shows the new hero's weapon.");
            Assert.That(_anvil.WeaponId, Is.EqualTo("weapon_sword"));
            Assert.That(_anvil.PieceText(0), Does.EndWith(_setup.ItemDisplayName(weapon)));
            Assert.That(_anvil.StrikeText, Is.EqualTo("Keep or discard the reroll first"));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.KeepOld.gameObject.activeInHierarchy && _anvil.TakeNew.gameObject.activeInHierarchy, Is.True,
                "Keep old and Take new are right there.");
            Assert.That(_anvil.NewLinesText, Is.EqualTo(shown));
            Assert.That(_anvil.EfsunNoteText, Is.EqualTo("A reroll waits on Sword: keep the old lines or take the new."));
            AssertLabelsFit("Efsun, a waiting reroll's piece");

            // Another piece on Efsun: the note names the waiting one and the way back to it.
            Tap(_anvil.PieceButton(0));
            Assert.That(_anvil.WeaponId, Is.EqualTo(weapon));
            Assert.That(_anvil.RerollWithGold.interactable, Is.False);
            Assert.That(_anvil.EfsunNoteText, Is.EqualTo("A reroll waits on Sword: tap Efsun to keep the old lines or take the new."));
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(sword), "Efsun goes back to it.");
            Tap(_anvil.TakeNew);
            Assert.That(gear.PendingRerollPiece, Is.Null);
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(shown), "The Sword took its new lines.");
            yield return Settle();

            // A bag item not equipped, rerolled from Upgrade and left: the panel opens on it again.
            ItemInstance spore = gear.FindItem(6);
            Tap(_anvil.TabButton(AnvilView.Tab.Bag));
            yield return Settle();
            _anvil.PickBagItem(spore);
            Tap(_anvil.UpgradeButton);
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(spore));
            Tap(_anvil.RerollWithScroll);
            Assert.That(gear.PendingRerollPiece, Is.SameAs(spore));
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(spore), "The Spore Locket, in no slot of the row.");
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.KeepOld.gameObject.activeInHierarchy, Is.True);
            Assert.That(_anvil.EfsunNoteText, Is.EqualTo("A reroll waits on Spore Locket: keep the old lines or take the new."));
            Tap(_anvil.KeepOld);
            Assert.That(gear.PendingRerollPiece, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // The relaunch (the review of 2026-12-05): the save keeps a reroll waiting (PendingRerollKey), here on the Vanguard's
        // Sword while Ilya is the next run's hero, so the Anvil stayed locked on her Staff launch after launch. It opens on
        // the Sword, Keep old and Take new on its Efsun; kept, the next opening is the Staff's.
        [UnityTest]
        public IEnumerator ASavedRerollOnAnotherHerosWeaponIsPickedAfterARelaunch()
        {
            yield return OpenForge(AnvilFixtures.Profile(pendingReroll: "weapon:weapon_sword", heroId: "hero_cinder_arcanist"));
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance sword = gear.WeaponGear("weapon_sword");
            Assert.That(gear.PendingRerollPiece, Is.SameAs(sword), "The save brought the Sword's reroll back.");
            Assert.That(gear.PendingRerollLines.Count, Is.EqualTo(2));
            string weapon = _setup.NextWeapon.Id;
            Assert.That(weapon, Is.Not.EqualTo("weapon_sword"), "Ilya's own weapon: " + _setup.NextRunHero.Id);

            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(sword));
            Assert.That(_anvil.WeaponId, Is.EqualTo("weapon_sword"));
            Assert.That(_anvil.PieceText(0), Does.EndWith(_setup.ItemDisplayName(weapon)), "The row shows Ilya's weapon.");
            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.KeepOld.gameObject.activeInHierarchy && _anvil.TakeNew.gameObject.activeInHierarchy, Is.True);
            Assert.That(_anvil.EfsunNoteText, Is.EqualTo("A reroll waits on Sword: keep the old lines or take the new."));
            string old = _anvil.CurrentLinesText;
            Assert.That(old, Does.Contain("Crit chance"), "The Sword's own lines beside the new.");
            Assert.That(_anvil.NewLinesText, Is.Not.Empty);
            Tap(_anvil.KeepOld);
            Assert.That(gear.PendingRerollPiece, Is.Null);
            Assert.That(_anvil.CurrentLinesText, Is.EqualTo(old), "Kept the old.");
            Assert.That(TestProfile.ReadSaved().Gear.PendingRerollPiece, Is.Null, "Saved kept.");

            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Forge));
            Tap(_anvil.AnvilEntry);
            yield return Settle();
            Assert.That(_anvil.WeaponId, Is.EqualTo(weapon), "Nothing waits: the next run's weapon again.");
            LogAssert.NoUnexpectedReceived();
        }

        // While a reroll waits, the Bag's Equip, Melt and Inherit wait with it, greyed, and the detail says why (the review of
        // 2026-12-05: they stood lit and did nothing - the Anvil refuses every bag change until the reroll is kept or taken).
        // Upgrade still shows the Anvil tab. Kept, the Bag acts again.
        [UnityTest]
        public IEnumerator WhileARerollWaitsTheBagsEquipMeltAndInheritWaitAndSayWhy()
        {
            yield return OpenForge(AnvilFixtures.Profile(pendingReroll: "weapon:weapon_sword"));
            Tap(_anvil.BagEntry);
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance bark = gear.FindItem(7);
            _anvil.PickBagItem(bark);
            Assert.That(_anvil.EquipButton.interactable || _anvil.MeltButton.interactable || _anvil.InheritButton.interactable,
                Is.False, "Equip, Melt and Inherit wait for the reroll.");
            Assert.That(_anvil.UpgradeButton.interactable, Is.True, "Upgrade only shows the Anvil tab.");
            Assert.That(_anvil.DetailText, Does.EndWith("\nA reroll waits on Sword: tap Efsun to keep the old lines or take the new."));
            AssertLabelsFit("Bag, a reroll waiting");
            int gold = _setup.Profile.Gold;
            Tap(_anvil.EquipButton);
            Tap(_anvil.MeltButton);
            Tap(_anvil.InheritButton);
            Assert.That(gear.IsEquipped(bark) || !gear.Owns(bark), Is.False);
            Assert.That(_anvil.MeltText, Is.EqualTo("Melt"), "Melt not armed.");
            Assert.That(_anvil.InheritText, Is.EqualTo("Inherit"), "No inheritance begun.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold));

            Tap(_anvil.TabButton(AnvilView.Tab.Efsun));
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(gear.WeaponGear("weapon_sword")));
            Tap(_anvil.KeepOld);
            Assert.That(gear.PendingRerollPiece, Is.Null);
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Bag));
            yield return Settle();
            _anvil.PickBagItem(bark);
            Assert.That(_anvil.EquipButton.interactable && _anvil.MeltButton.interactable && _anvil.InheritButton.interactable,
                Is.True, "Kept: the Bag acts again.");
            Assert.That(_anvil.DetailText, Does.Not.Contain("A reroll waits"));
            Tap(_anvil.EquipButton);
            Assert.That(gear.Equipped(GearSlot.Armour), Is.SameAs(bark));
            LogAssert.NoUnexpectedReceived();
        }

        // Move pays the inheritance's gold: short of it, the button says how much more, as the strike does, and waits - its
        // tap cleared the inheritance and moved nothing (the review of 2026-12-05). With the gold, Move moves the level.
        [UnityTest]
        public IEnumerator InheritsMoveWaitsForItsGoldAndSaysHowMuchMore()
        {
            int price = AnvilRule.InheritGold(5);
            yield return OpenForge(AnvilFixtures.Profile(gold: price / 2));
            Tap(_anvil.BagEntry);
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance bark = gear.FindItem(7);
            ItemInstance mail = gear.FindItem(1);
            _anvil.PickBagItem(bark);
            Tap(_anvil.InheritButton);
            yield return Settle();
            _anvil.PickBagItem(mail);
            int gold = _setup.Profile.Gold;
            Assert.That(gold, Is.LessThan(price));
            Assert.That(_anvil.InheritText, Is.EqualTo("Need " + GearText.Gold(price - gold) + " more gold"));
            Assert.That(_anvil.InheritButton.interactable, Is.False);
            AssertLabelsFit("Bag, Move short of gold");
            Tap(_anvil.InheritButton);
            // Even a tap the greyed button would not take moves nothing and clears nothing.
            _anvil.InheritButton.onClick.Invoke();
            Assert.That(mail.Level, Is.EqualTo(3));
            Assert.That(gear.Owns(bark), Is.True);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold));
            Assert.That(_anvil.InheritText, Does.StartWith("Need "), "The inheritance stands, its target picked.");
            Assert.That(_anvil.DetailText, Does.Contain("becomes +5"));

            _setup.Profile.Deposit(price);
            yield return Settle();
            Assert.That(_anvil.InheritText, Is.EqualTo("Move +5\n" + GearText.Gold(price) + " gold"));
            Assert.That(_anvil.InheritButton.interactable, Is.True);
            Tap(_anvil.InheritButton);
            Assert.That(mail.Level, Is.EqualTo(5));
            Assert.That(gear.Owns(bark), Is.False, "The source is used up.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold));
            LogAssert.NoUnexpectedReceived();
        }

        // A Seal set for a piece that goes - melted in the Bag - goes with it: it stayed on and landed on the weapon the
        // Anvil picked in the piece's place, and the next strike spent it there (the review of 2026-12-05).
        [UnityTest]
        public IEnumerator ASealSetForAPieceThatGoesDoesNotPassToTheWeapon()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.BagEntry);
            yield return Settle();
            ProfileGear gear = _setup.Profile.Gear;
            ItemInstance bark = gear.FindItem(7);
            _anvil.PickBagItem(bark);
            Tap(_anvil.UpgradeButton);
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(bark));
            Assert.That(_anvil.SealToggle.gameObject.activeSelf, Is.True, "+5 to +6 takes a Seal.");
            Tap(_anvil.SealToggle);
            Assert.That(_anvil.BreakdownText, Does.Contain("Seal 10%"));

            Tap(_anvil.TabButton(AnvilView.Tab.Bag));
            yield return Settle();
            _anvil.PickBagItem(bark);
            Tap(_anvil.MeltButton);
            yield return Settle();
            Tap(_anvil.MeltButton);
            Assert.That(gear.Owns(bark), Is.False, "Melted.");
            yield return Settle();
            Tap(_anvil.TabButton(AnvilView.Tab.Anvil));
            yield return Settle();
            Assert.That(_anvil.Selected, Is.SameAs(gear.WeaponGear("weapon_sword")), "The weapon in the piece's place.");
            Assert.That(_anvil.SealToggle.gameObject.activeSelf, Is.True, "Its strike could take a Seal...");
            Assert.That(_anvil.BreakdownText, Does.Not.Contain("Seal"), "...and none is set for it.");
            int seals = gear.Booster(BoosterKind.ForgeSeal);
            yield return Hold();
            Assert.That(gear.Booster(BoosterKind.ForgeSeal), Is.EqualTo(seals), "The strike spent no Seal.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AFullBagShowsThirtyAndSaysSo()
        {
            yield return OpenForge(AnvilFixtures.Profile(extraItems: ProfileGear.BagCapacity - 8));
            Tap(_anvil.BagEntry);
            yield return Settle();
            Assert.That(_anvil.BagCountText, Is.EqualTo("Bag  30 / 30"));
            for (int i = 0; i < ProfileGear.BagCapacity; i++)
                Assert.That(_anvil.TileItem(i), Is.Not.Null, "place " + i);
            Assert.That(_anvil.DetailText, Does.Contain("full"));
            LogAssert.NoUnexpectedReceived();
        }

        // Each item shows its own painted icon (ItemDefinition.Icon, Art/UI/ItemIcons, 2026-11-17) in its bag place, on
        // its equipped card and on the Anvil's card - no longer the upgrade card its slot borrowed (the shield, the
        // gauntlet, the crit sword) - and the weapon its own card icon.
        [UnityTest]
        public IEnumerator EachItemShowsItsOwnPaintedIcon()
        {
            yield return OpenForge(AnvilFixtures.Profile());
            Tap(_anvil.BagEntry);
            yield return Settle();
            var shown = new System.Collections.Generic.Dictionary<string, Sprite>();
            for (int i = 0; i < ProfileGear.BagCapacity; i++)
            {
                ItemInstance item = _anvil.TileItem(i);
                if (item == null)
                {
                    Assert.That(_anvil.TileIcon(i), Is.Null, "An empty place shows no icon.");
                    continue;
                }
                Sprite icon = _anvil.TileIcon(i);
                Assert.That(icon, Is.Not.Null, item.ItemId);
                Assert.That(icon, Is.SameAs(_setup.ItemIcon(item.ItemId)), $"{item.ItemId}: its place shows the item's own icon.");
                Assert.That(icon.name, Is.EqualTo("UI_ItemIcons_" + item.ItemId), item.ItemId);
                shown[item.ItemId] = icon;
            }
            Assert.That(shown.Count, Is.EqualTo(8), "The fixture's eight items.");
            Assert.That(new System.Collections.Generic.HashSet<Sprite>(shown.Values).Count, Is.EqualTo(8), "No two share an icon.");
            for (int slot = 1; slot <= 3; slot++)
            {
                ItemInstance equipped = _setup.Profile.Gear.Equipped((GearSlot)slot);
                Assert.That(_anvil.PieceIcon(slot), Is.SameAs(shown[equipped.ItemId]), $"{(GearSlot)slot}: the equipped item's own.");
            }
            Assert.That(_anvil.PieceIcon(0).name, Is.EqualTo("UI_UpgradeIcons_weapon_sword"), "The weapon its own card icon.");
            Tap(_anvil.TabButton(AnvilView.Tab.Anvil));
            yield return Settle();
            Tap(_anvil.PieceButton(3));
            Assert.That(_anvil.Selected.ItemId, Is.EqualTo("item_cinder_ring"));
            Assert.That(_anvil.AnvilCardIcon, Is.SameAs(shown["item_cinder_ring"]), "The Anvil's card shows the ring's own icon.");
            LogAssert.NoUnexpectedReceived();
        }

        // Ends the run, opens the result's Forge, and finds the Anvil's panel beside it.
        private IEnumerator OpenForge(PlayerProfile seed)
        {
            TestProfile.Begin(seed);
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = GameObject.Find("Combat Setup").GetComponent<CombatSetup>();
            _forge = Object.FindFirstObjectByType<RelicForgeView>();
            GameObject.Find("Vanguard").GetComponent<Health>().ApplyDamage(new DamageContext(100000f));
            yield return null;
            yield return new WaitForSecondsRealtime(.6f);
            Tap(GameObject.Find("Forge Button").GetComponent<Button>());
            Assert.That(_forge.IsOpen, Is.True);
            yield return new WaitForSecondsRealtime(.4f);
            _anvil = _forge.Anvil;
            Assert.That(_anvil, Is.Not.Null);
        }

        // The panel is a root canvas over the whole screen (the first capture drew it as a 100 x 100 nested canvas inside the
        // forge), and its surface fills the screen's width or, on a screen too short for it, its height.
        private void AssertFillsTheScreen()
        {
            Canvas canvas = _anvil.Panel.GetComponent<Canvas>();
            Assert.That(canvas.isRootCanvas, Is.True, "The Anvil's canvas is a root canvas, not nested in the forge's.");
            var root = (RectTransform)_anvil.Panel.transform;
            Canvas.ForceUpdateCanvases();
            Assert.That(root.rect.width * canvas.scaleFactor, Is.GreaterThanOrEqualTo(.9f * Screen.width),
                "The panel's root covers the screen's width.");
            var surface = (RectTransform)_anvil.Panel.transform.Find("Anvil Safe Area/Anvil Surface");
            var corners = new Vector3[4];
            surface.GetWorldCorners(corners);
            float width = corners[2].x - corners[0].x, height = corners[2].y - corners[0].y;
            Assert.That(width >= .85f * Screen.width || height >= .85f * Screen.height, Is.True,
                $"The surface fills the screen: {width} x {height} of {Screen.width} x {Screen.height}.");
        }

        // Every shown label of the panel holds its text at its smallest font size, as ArtHudFlowTests asks of the forge's.
        private void AssertLabelsFit(string tab)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Text label in _anvil.Panel.GetComponentsInChildren<Text>())
            {
                if (label.text.Length == 0)
                    continue;
                TextGenerationSettings settings = label.GetGenerationSettings(new Vector2(label.rectTransform.rect.width, 0));
                settings.resizeTextForBestFit = false;
                settings.fontSize = label.resizeTextMinSize;
                float needed = label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) / label.pixelsPerUnit;
                Assert.That(needed, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1f),
                    $"{tab}: {label.name} (\"{label.text}\") truncates even at its minimum font size.");
            }
        }

        private static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(AnvilView.InputDelay + .05f);
        }

        // A finger held on the strike for its 0.4 s, then lifted.
        private IEnumerator Hold()
        {
            Assert.That(_anvil.StrikeButton.interactable, Is.True, _anvil.StrikeText);
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(_anvil.StrikeButton.gameObject, data, ExecuteEvents.pointerDownHandler);
            yield return new WaitForSecondsRealtime(HoldToStrike.Seconds + .15f);
            ExecuteEvents.Execute(_anvil.StrikeButton.gameObject, data, ExecuteEvents.pointerUpHandler);
            yield return null;
        }

        private static void Tap(Button button) =>
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
    }
}
