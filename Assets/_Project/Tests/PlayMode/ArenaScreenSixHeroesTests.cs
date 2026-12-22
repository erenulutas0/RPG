using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Cryptforge.Arena;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // The arena every player has, in the scene (docs/74 section 15): the arena over the map choice fights under
    // ArenaRules.FirstRelease, version 6. The player's arena save from before it is restamped as it loads, its generated rivals
    // drawn again from all six; the build page shows six hero cards in a grid that fits, in English and Turkish, with every
    // hero's hint whole when all six are loaded and locked, the Vanguard's five weapons in one row, and a word to whoever has the
    // Ember Mines; a new hero is the player's where its own switch is on (Nix, nix.txt) and a rival only where it is off (the
    // other three); the build with Nix fights ranked fights under v6, the summary's lines word for word DuelSummary's, and a
    // bleed's payment shown over the wounded in the wound's red. With arena-six.txt saying "off" it is ArenaRules.Current's
    // arena: two of the same cards, a v2 save untouched, a v2 fight.
    public sealed class ArenaScreenSixHeroesTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        // The arena save a player had before the switch: version 2's ladders from this seed.
        private const int Seed = 51;
        // Fights enough to meet a decided one and a bleed, the first fight almost always both.
        private const int MaxFights = 8;
        private static readonly Regex Key = new Regex(@"^[a-z][a-z0-9_]*(\.[a-z0-9_]+)+$", RegexOptions.CultureInvariant);
        private static readonly string[] SixHeroes =
        {
            ArenaRules.Vanguard, ArenaRules.Ilya, ArenaRules.Riftblade, ArenaRules.Bastion, ArenaRules.Voltwright,
            ArenaRules.Beaconkeeper
        };
        private static readonly string[] NewHeroes =
            { ArenaRules.Riftblade, ArenaRules.Bastion, ArenaRules.Voltwright, ArenaRules.Beaconkeeper };

        private CombatSetup _setup;
        private Language? _language;

        // The scene over the map choice, as ArenaScreenTests loads it, with arena-six.txt saying arenaSix (null: no file), Nix's own switch
        // on (his definition loads: the player may take him) and the other three new heroes' off (on with everyHero), and a
        // v2 arena save.
        private IEnumerator Load(string arenaSix, bool everyHero = false, PlayerProfile seed = null)
        {
            _language = Loc.Override;
            Loc.Override = Language.English;
            TestProfile.Begin(seed);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.Delete(DevelopmentStart.MapChoicePath);
            // Null: no file, as a player has it.
            if (arenaSix != null)
                File.WriteAllText(DevelopmentStart.ArenaSixHeroesPath, arenaSix);
            else
                File.Delete(DevelopmentStart.ArenaSixHeroesPath);
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            if (everyHero)
            {
                File.WriteAllText(DevelopmentStart.BastionPath, "on");
                File.WriteAllText(DevelopmentStart.VoltwrightPath, "on");
                File.WriteAllText(DevelopmentStart.BeaconkeeperPath, "on");
            }
            new ArenaSaveStore(ProfileLocation.Resolve()).Save(ArenaLadder.NewSave(Seed, ArenaRules.Current));
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            Assert.That(_setup.IsChoosingMap, Is.True);
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Loc.Override = _language;
            if (ArenaScreen.Current != null)
                ArenaScreen.Current.Close();
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Arena Six Heroes Cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private static IEnumerator Settle()
        {
            yield return new WaitForSecondsRealtime(ArenaScreen.InputDelay + .1f);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SixHeroCardsShowAndNixFightsARankedFightUnderV6()
        {
            yield return Load(null);
            ArenaScreen screen = ArenaScreen.Open(_setup);
            yield return null;
            Assert.That(screen.Rules, Is.SameAs(ArenaRules.FirstRelease), "No file: the first release's table");
            Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Build), "No build kept yet: the build page.");

            // The save from before the switch, restamped as it loaded: the player's own, its generated rivals from all six.
            ArenaSaveData save = screen.SaveData;
            Assert.That(save.seed, Is.EqualTo(Seed), "The player's own save, not a new one.");
            Assert.That(save.rulesVersion, Is.EqualTo(ArenaRules.FirstRelease.Version));
            var drawn = new HashSet<string>();
            foreach (ArenaRivalData rival in save.ranked.rivals)
            {
                if (!rival.pastSelf && rival.build != null)
                    drawn.Add(rival.build.heroId);
            }
            Assert.That(drawn, Is.SubsetOf(SixHeroes));
            Assert.That(drawn.Overlaps(NewHeroes), Is.True, "The training ladder's rivals are drawn from all six.");

            // Six hero cards, the table's heroes in order: Nix playable through his own switch, the other three rivals only.
            Assert.That(screen.Heroes, Is.EqualTo(SixHeroes));
            Assert.That(screen.HeroCardCount, Is.EqualTo(6));
            string[] names = { "Vanguard", "Cinder Arcanist", "Riftblade", "Bastion", "Voltwright", "Beaconkeeper" };
            bool[] playable = { true, true, true, false, false, false };
            for (int i = 0; i < SixHeroes.Length; i++)
            {
                Button card = screen.HeroButton(i);
                Assert.That(card.gameObject.activeInHierarchy, Is.True, SixHeroes[i]);
                Assert.That(card.interactable, Is.EqualTo(playable[i]), SixHeroes[i]);
                Assert.That(screen.HeroCardText(i), Does.StartWith(names[i]), SixHeroes[i]);
                if (!playable[i])
                    Assert.That(screen.HeroCardText(i), Does.Contain(ArenaText.Locked), SixHeroes[i]);
            }
            Assert.That(screen.HeroCardText(2), Does.Contain("Nix Vane"), "Nix's card is his definition's.");

            // What each does, and near or far, on every card: a rival only too, with its own name and no hint.
            string[] tags = { "Front line\nMelee", "Burner\nRanged", "Bloodletter\nMelee", "Bulwark\nMelee", "Artillery\nRanged", "Hunter\nRanged" };
            for (int i = 0; i < SixHeroes.Length; i++)
                Assert.That(screen.HeroCardText(i), Does.Contain(tags[i]), SixHeroes[i]);
            Assert.That(screen.HeroCardText(3), Is.EqualTo("Bastion\nOrr Bramm\nBulwark\nMelee\nLocked"));
            for (int i = 0; i < SixHeroes.Length; i++)
            {
                Image portrait = CardPart<Image>(screen, i, " Portrait");
                Assert.That(portrait.enabled && portrait.sprite != null, Is.True, SixHeroes[i] + " shows its figure");
                Assert.That(CardPart<Image>(screen, i, " Padlock").enabled, Is.EqualTo(!playable[i]), SixHeroes[i]);
            }

            // The grid: two across in the line chips' columns, three rows, and every row below moved down by 222.
            for (int i = 0; i < SixHeroes.Length; i++)
                AssertPlaced((RectTransform)screen.HeroButton(i).transform, 20f + i % 2 * 490f, 230f + i / 2 * 154f, 470f, 144f, SixHeroes[i]);
            AssertPlaced(PageText(screen, "Arena Weapon Heading").rectTransform, 24f, 484f + 222f, 952f, 50f, "the weapon heading");
            // The Vanguard's three weapons and the two shared ones in one row, each open though this profile owns none of them.
            Assert.That(screen.Weapons, Is.EqualTo(new[] { ArenaRules.Sword, ArenaRules.Staff, ArenaRules.Daggers, ArenaRules.GravityAnvil, ArenaRules.SearingLance }));
            for (int i = 0; i < screen.Weapons.Count; i++)
            {
                AssertPlaced((RectTransform)screen.WeaponButton(i).transform, 20f + i * 195f, 538f + 222f, 180f, 116f, screen.Weapons[i]);
                Assert.That(screen.WeaponButton(i).gameObject.activeInHierarchy, Is.True, screen.Weapons[i]);
                Assert.That(screen.WeaponButton(i).interactable, Is.True, screen.Weapons[i]);
                Assert.That(PageText(screen, "Arena Weapon " + i + " Label").text, Is.EqualTo(ArenaText.WeaponName(screen.Weapons[i])), "its name and nothing under it");
            }
            Assert.That(screen.WeaponNote, Is.Empty, "No word on the Mines to a player who never had them.");
            AssertPlaced(PageButton(screen, "Arena Line 0"), 20f, 806f + 222f, 470f, 106f, "the first line");
            AssertPlaced(PageButton(screen, "Arena Policy Careful"), 20f, 1234f + 222f, 470f, 150f, "the careful policy");
            AssertPlaced(PageButton(screen, "Arena Continue Button"), 180f, 1650f, 640f, 128f, "Continue stays");
            AssertBuildPageClear(screen);

            // Every label fits, in English and in Turkish, and none shows a key.
            var problems = new List<string>();
            Check(screen.Panel.transform, "Build (six)", problems);
            Loc.Override = Language.Turkish;
            Check(screen.Panel.transform, "Build (six, Turkish)", problems);
            AssertNoKeyShows(screen.Panel.transform);
            Loc.Override = Language.English;
            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            // A rival only cannot be picked; Nix can, with his Daggers, the default lines kept.
            Assert.That(screen.HeroId, Is.EqualTo(ArenaRules.Vanguard));
            yield return Settle();
            screen.HeroButton(3).onClick.Invoke();
            Assert.That(screen.HeroId, Is.EqualTo(ArenaRules.Vanguard), "The Bastion, his own switch off, is a rival only.");
            screen.HeroButton(2).onClick.Invoke();
            Assert.That(screen.HeroId, Is.EqualTo(ArenaRules.Riftblade));
            Assert.That(screen.WeaponId, Is.EqualTo(ArenaRules.Daggers));
            Assert.That(screen.Weapons, Is.EqualTo(new[] { ArenaRules.Daggers, ArenaRules.GravityAnvil, ArenaRules.SearingLance }));
            for (int i = 0; i < 3; i++)
                AssertPlaced((RectTransform)screen.WeaponButton(i).transform, 20f + i * 325f, 538f + 222f, 310f, 116f, "Nix's " + screen.Weapons[i]);
            Assert.That(screen.WeaponButton(3).gameObject.activeSelf, Is.False);
            screen.WeaponButton(1).onClick.Invoke();
            Assert.That(screen.WeaponId, Is.EqualTo(ArenaRules.GravityAnvil), "A shared weapon is any player's to pick.");
            Assert.That((screen.RankedBuild().WeaponId, screen.CanContinue), Is.EqualTo((ArenaRules.GravityAnvil, true)));
            screen.WeaponButton(0).onClick.Invoke();
            Assert.That(screen.WeaponId, Is.EqualTo(ArenaRules.Daggers));
            Assert.That(screen.Lines.Count, Is.EqualTo(ArenaRules.FirstRelease.RankedLines));
            Assert.That(screen.CanContinue, Is.True);

            screen.ContinueButton.onClick.Invoke();
            Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Ladder));
            Assert.That(screen.SaveData.rankedBuild.heroId, Is.EqualTo(ArenaRules.Riftblade));
            Assert.That(screen.SaveData.rankedBuild.rulesVersion, Is.EqualTo(ArenaRules.FirstRelease.Version));
            Assert.That(screen.Opponents.Count, Is.EqualTo(ArenaLadder.Offered));

            // Ranked fights until one is decided and one has bled: the first, almost always.
            bool sawWhy = false;
            bool sawBleed = false;
            int fights = 0;
            for (int fight = 0; fight < MaxFights && !(sawWhy && sawBleed); fight++)
            {
                if (fight > 0)
                {
                    yield return Settle();
                    screen.NextButton.onClick.Invoke();
                    Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Ladder));
                }
                yield return Settle();
                screen.FightButton.onClick.Invoke();
                fights++;
                Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Playback));
                ArenaFightOutcome outcome = screen.LastOutcome;
                DuelMatch match = outcome.Match;
                Assert.That(outcome.Player.Hero.Id, Is.EqualTo(ArenaRules.Riftblade));
                Assert.That(outcome.Player.Weapon.Id, Is.EqualTo(ArenaRules.Daggers));
                Assert.That(SixHeroes, Does.Contain(outcome.Foe.Hero.Id));
                Assert.That(outcome.Record.rulesVersion, Is.EqualTo(ArenaRules.FirstRelease.Version), "Fought under v6.");
                Assert.That(outcome.Record.rulesHash, Is.EqualTo(ArenaHash.Hex(ArenaRules.FirstRelease.Hash)));
                Assert.That(screen.LastLog.Fingerprint(), Is.EqualTo(match.Fingerprint), "The log played is the fight's own.");

                DuelEvent? bleed = FirstBleed(screen.LastLog);
                if (!sawBleed && bleed.HasValue)
                {
                    // The test moves the duel itself, as the arena's capture does: the screen's own clock stops.
                    screen.enabled = false;
                    AssertBleedShown(screen.Playback, bleed.Value);
                    screen.enabled = true;
                    sawBleed = true;
                }

                screen.SkipPlayback();
                Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Result));
                Assert.That(screen.ResultTitle, Is.EqualTo(ArenaText.Outcome(match.Winner)));
                Assert.That(screen.RatingText, Does.StartWith("Training rating"));
                if (match.Winner < 0)
                    continue;
                ArenaFighter winner = match.Winner == 0 ? outcome.Player : outcome.Foe;
                string[] lines = screen.WhyText.Split('\n');
                Assert.That(lines.Length, Is.EqualTo(match.Why.Length), "The summary's lines.");
                for (int i = 0; i < lines.Length; i++)
                {
                    Assert.That(lines[i], Is.EqualTo(DuelSummary.Line(match.Why[i], winner)), $"fight {fights}: {match.Why[i].Effect}");
                    Assert.That(lines[i], Does.Not.Contain("{"), "No placeholder left.");
                }
                sawWhy = true;
            }
            Assert.That(sawWhy, Is.True, "A decided fight shows its summary's lines.");
            Assert.That(sawBleed, Is.True, "Nix's Daggers opened a wound, and its payment showed.");

            ArenaSaveData saved = new ArenaSaveStore(ProfileLocation.Resolve()).Load(1, ArenaRules.FirstRelease);
            Assert.That(saved.seed, Is.EqualTo(Seed));
            Assert.That(saved.fights, Is.EqualTo(fights));
            Assert.That(saved.ranked.history.Count, Is.EqualTo(fights));
            foreach (ArenaMatchData record in saved.ranked.history)
                Assert.That((record.rulesVersion, record.rulesHash), Is.EqualTo((ArenaRules.FirstRelease.Version, ArenaHash.Hex(ArenaRules.FirstRelease.Hash))));
            LogAssert.NoUnexpectedReceived();
        }

        // Every hero's own switch on and every hero locked, as a release build would hold them: each card that has an unlock
        // hint shows the whole of it at its own size in at most three lines, in both languages, and every label fits. The
        // six-card test above never saw it: three definitions were not loaded there, so those cards said only "Locked".
        [UnityTest, Timeout(180000)]
        public IEnumerator WithAllSixLoadedAndLockedEveryLabelFitsInBothLanguages()
        {
            yield return Load("on", true);
            ArenaScreen screen = ArenaScreen.Open(_setup);
            yield return null;
            Assert.That(_setup.Heroes.Count, Is.EqualTo(6), "every definition is loaded");
            foreach (bool all in new[] { true, false })
            {
                // All six; then as a new profile has them, the Vanguard and Ilya open and the four new heroes locked.
                screen.TreatHeroesAs(hero => !all && (hero.Id == ArenaRules.Vanguard || hero.Id == ArenaRules.Ilya));
                foreach (Language language in new[] { Language.English, Language.Turkish })
                {
                    Loc.Override = language;
                    string where = (all ? "all locked, " : "four locked, ") + language;
                    var problems = new List<string>();
                    Check(screen.Panel.transform, where, problems);
                    Assert.That(problems, Is.Empty, string.Join("\n", problems));
                    AssertNoKeyShows(screen.Panel.transform);
                    AssertBuildPageClear(screen);
                    for (int i = 0; i < SixHeroes.Length; i++)
                    {
                        HeroDefinition hero = null;
                        foreach (HeroDefinition held in _setup.Heroes)
                        {
                            if (held.Id == SixHeroes[i])
                                hero = held;
                        }
                        bool locked = all || i >= 2;
                        string at = where + ", " + SixHeroes[i];
                        Assert.That(screen.HeroButton(i).interactable, Is.EqualTo(!locked), at);
                        AssertCardClear(screen, i, at);
                        Text hint = CardPart<Text>(screen, i, " Hint");
                        if (!locked || i == 0)
                        {
                            // The Vanguard is open from the first run: no hint is written for it.
                            Assert.That(hint.text, Is.Empty, at);
                            Assert.That(screen.HeroCardText(i), Does.Contain(ArenaText.Role(SixHeroes[i])), at);
                            continue;
                        }
                        Assert.That(hint.text, Is.EqualTo(_setup.UnlockHint(hero)).And.Not.Empty, at);
                        Assert.That(screen.HeroCardText(i), Does.Contain(ArenaText.Locked), at);
                        Rect rect = hint.rectTransform.rect;
                        TextGenerationSettings settings = hint.GetGenerationSettings(rect.size);
                        settings.resizeTextForBestFit = false;
                        settings.fontSize = hint.fontSize;
                        // In the card's own units, whatever the test window's size.
                        settings.scaleFactor = 1f;
                        var drawn = new TextGenerator();
                        drawn.Populate(hint.text, settings);
                        Assert.That(drawn.lineCount, Is.InRange(1, 3), at + ": \"" + hint.text + "\"");
                        Assert.That(drawn.characterCountVisible, Is.EqualTo(hint.text.Length), at + ": cut at its own size");
                    }
                }
            }
            LogAssert.NoUnexpectedReceived();
        }

        // docs/95 decision 21: a player whose only bought and equipped weapon is the Ember Mines, and whose kept build holds them,
        // opens on the build page with the Vanguard's Sword in hand, the Mines nowhere among the weapons and a word that says so
        // in both languages; every other part of the page fits as before, and they fight with the Sword.
        [UnityTest, Timeout(120000)]
        public IEnumerator APlayerWithOnlyTheMinesIsToldAndFightsWithTheHerosOwnWeapon()
        {
            yield return Load(null, false, new PlayerProfile(0, null, null, 0, new[] { ArenaRules.EmberMines }, ArenaRules.EmberMines));
            ArenaHero vanguard = ArenaRules.FirstRelease.Hero(ArenaRules.Vanguard);
            ArenaSaveData kept = ArenaLadder.NewSave(Seed, ArenaRules.Current);
            kept.rankedBuild = ArenaSnapshots.ToData(ArenaBuild.Ranked(vanguard.Id, ArenaRules.EmberMines, vanguard.SkillIds, ArenaPolicy.Bold,
                new[] { ArenaStat.Damage, ArenaStat.MaxHealth, ArenaStat.AttackSpeed }, ArenaRules.SharedWeaponsVersion), 1000, 0);
            new ArenaSaveStore(ProfileLocation.Resolve()).Save(kept);
            ArenaScreen screen = ArenaScreen.Open(_setup);
            yield return null;
            Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Build), "The kept build cannot be fielded: the player sees what changed.");
            Assert.That((screen.HeroId, screen.WeaponId, screen.Policy), Is.EqualTo((ArenaRules.Vanguard, ArenaRules.Sword, ArenaPolicy.Bold)));
            Assert.That(screen.Lines, Is.EqualTo(new[] { ArenaStat.Damage, ArenaStat.MaxHealth, ArenaStat.AttackSpeed }), "only the weapon is lost");
            Assert.That(screen.Weapons, Has.No.Member(ArenaRules.EmberMines));
            Assert.That(screen.CanContinue, Is.True);
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                Loc.Override = language;
                Assert.That(screen.WeaponNote, Is.EqualTo(ArenaText.NoMines(ArenaRules.Sword)).And.Not.Empty, language.ToString());
                var problems = new List<string>();
                Check(screen.Panel.transform, "Build (the Mines), " + language, problems);
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
                AssertNoKeyShows(screen.Panel.transform);
                AssertBuildPageClear(screen);
            }
            Loc.Override = Language.English;
            yield return Settle();
            screen.ContinueButton.onClick.Invoke();
            yield return Settle();
            screen.FightButton.onClick.Invoke();
            Assert.That(screen.LastOutcome.Player.Weapon.Id, Is.EqualTo(ArenaRules.Sword));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/73 task 68: with the arena's switch alone, a rival whose own switch is off is drawn from its own rendered set,
        // as itself, and still cannot be picked; a hero with no definition anywhere keeps the painted Vanguard.
        [UnityTest, Timeout(180000)]
        public IEnumerator ARivalWhoseOwnSwitchIsOffIsDrawnAsItself()
        {
            yield return Load("on");
            ArenaScreen screen = ArenaScreen.Open(_setup);
            yield return null;
            var switchedOff = new[]
            {
                (ArenaRules.Bastion, DevelopmentStart.BastionResourcePath),
                (ArenaRules.Voltwright, DevelopmentStart.VoltwrightResourcePath),
                (ArenaRules.Beaconkeeper, DevelopmentStart.BeaconkeeperResourcePath)
            };
            foreach ((string id, string path) in switchedOff)
            {
                foreach (HeroDefinition held in _setup.Heroes)
                    Assert.That(held.Id, Is.Not.EqualTo(id), id + " is not the run's");
                var hero = Resources.Load<HeroDefinition>(path);
                DuelSideArt art = screen.ArtOf(id);
                Assert.That(hero.RenderedArt, Is.Not.Null, id);
                Assert.That(art.Rendered, Is.SameAs(hero.RenderedArt), id + " in its own set");
                Assert.That(art.Painted, Is.Null, id);
                screen.PickHero(id);
                Assert.That(screen.HeroId, Is.EqualTo(ArenaRules.Vanguard), id + " is still a rival only");
            }
            DuelSideArt unknown = screen.ArtOf("hero_none");
            Assert.That(unknown.Rendered, Is.Null, "no definition: today's fallback");
            Assert.That(unknown.Painted, Is.SameAs(Object.FindFirstObjectByType<HeroLookView>(FindObjectsInactive.Include).PaintedArt));

            // In a fight against one of them - the player's rating set to its, so the ladder offers it - the figure in the lane
            // wears its set.
            yield return Settle();
            screen.ContinueButton.onClick.Invoke();
            ArenaLadderData ladder = screen.SaveData.ranked;
            int rival = ladder.rivals.FindIndex(r => r.build != null && System.Array.Exists(switchedOff, h => h.Item1 == r.build.heroId));
            Assert.That(rival, Is.GreaterThanOrEqualTo(0), "seed 51's ladder holds such a rival");
            string foe = ladder.rivals[rival].build.heroId;
            ladder.rating = ladder.rivals[rival].rating;
            screen.ShowMode(ArenaMode.Ranked);
            int card = -1;
            for (int i = 0; i < screen.Opponents.Count; i++)
            {
                if (screen.Opponents[i] == rival)
                    card = i;
            }
            Assert.That(card, Is.GreaterThanOrEqualTo(0), "the nearest rival is offered");
            screen.Select(card);
            yield return Settle();
            screen.FightButton.onClick.Invoke();
            Assert.That(screen.LastOutcome.Foe.Hero.Id, Is.EqualTo(foe));
            Assert.That(screen.Playback.Figure(1).RenderedArt, Is.SameAs(screen.ArtOf(foe).Rendered), foe + " in the lane");
            LogAssert.NoUnexpectedReceived();
        }

        // The file saying "off", Nix's own switch on all the same: ArenaRules.Current itself, its two heroes on two of the same
        // cards with the rows below where they always stood, the v2 save's rivals as they were drawn, and a fight under v2.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithTheSwitchOffTheArenaIsTheTwoHeroesOwn()
        {
            yield return Load("off");
            ArenaSaveData before = ArenaLadder.NewSave(Seed, ArenaRules.Current);
            ArenaScreen screen = ArenaScreen.Open(_setup);
            yield return null;
            Assert.That(screen.Rules, Is.SameAs(ArenaRules.Current));
            Assert.That(screen.SaveData.rulesVersion, Is.EqualTo(ArenaRules.Current.Version));
            Assert.That(screen.SaveData.ranked.rivals.Count, Is.EqualTo(before.ranked.rivals.Count));
            for (int i = 0; i < before.ranked.rivals.Count; i++)
                Assert.That(screen.SaveData.ranked.rivals[i].build.hash, Is.EqualTo(before.ranked.rivals[i].build.hash), $"rival {i}");

            Assert.That(screen.Heroes, Is.EqualTo(new[] { ArenaRules.Vanguard, ArenaRules.Ilya }), "Nix's switch alone adds nothing here.");
            Assert.That(screen.HeroCardCount, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
                AssertPlaced((RectTransform)screen.HeroButton(i).transform, 20f + i * 490f, 230f, 470f, 144f, "hero card " + i);
            AssertPlaced(PageText(screen, "Arena Weapon Heading").rectTransform, 24f, 484f, 952f, 50f, "the weapon heading");
            AssertPlaced(PageButton(screen, "Arena Weapon 0"), 20f, 538f, 310f, 116f, "the first weapon");
            AssertPlaced(PageButton(screen, "Arena Line 0"), 20f, 806f, 470f, 106f, "the first line");
            AssertPlaced(PageButton(screen, "Arena Policy Careful"), 20f, 1234f, 470f, 150f, "the careful policy");
            AssertPlaced(PageButton(screen, "Arena Continue Button"), 180f, 1650f, 640f, 128f, "Continue");
            AssertBuildPageClear(screen);

            yield return Settle();
            screen.ContinueButton.onClick.Invoke();
            yield return Settle();
            screen.FightButton.onClick.Invoke();
            ArenaFightOutcome outcome = screen.LastOutcome;
            Assert.That(outcome.Record.rulesVersion, Is.EqualTo(ArenaRules.Current.Version));
            Assert.That(outcome.Record.rulesHash, Is.EqualTo(ArenaHash.Hex(ArenaRules.Current.Hash)));
            Assert.That(outcome.Player.Hero.Id, Is.EqualTo(ArenaRules.Vanguard));
            Assert.That(new[] { ArenaRules.Vanguard, ArenaRules.Ilya }, Does.Contain(outcome.Foe.Hero.Id));
            screen.SkipPlayback();
            Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Result));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Helpers ----

        // A part of a hero's card by its name's end ("Arena Hero 3 Hint").
        private static T CardPart<T>(ArenaScreen screen, int index, string part) where T : Component
        {
            Transform found = screen.HeroButton(index).transform.Find("Arena Hero " + index + part);
            Assert.That(found, Is.Not.Null, "Arena Hero " + index + part);
            return found.GetComponent<T>();
        }

        // On one card as shown: every word inside the card and right of the niche (the locked tag inside the niche), and no
        // two words over each other.
        private static void AssertCardClear(ArenaScreen screen, int index, string where)
        {
            Canvas.ForceUpdateCanvases();
            var card = (RectTransform)screen.HeroButton(index).transform;
            Rect area = WorldRect(card);
            Rect niche = WorldRect(CardPart<RectTransform>(screen, index, " Niche"));
            var words = new List<(string Name, Rect Area)>();
            foreach (Text text in card.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(text.text))
                    continue;
                Rect rect = WorldRect(text.rectTransform);
                Assert.That(rect.xMin >= area.xMin && rect.xMax <= area.xMax && rect.yMin >= area.yMin && rect.yMax <= area.yMax,
                    Is.True, where + ": " + text.name + " inside the card");
                bool inNiche = rect.xMin >= niche.xMin && rect.xMax <= niche.xMax && rect.yMin >= niche.yMin && rect.yMax <= niche.yMax;
                Assert.That(text.name.EndsWith("Locked Label") ? inNiche : !rect.Overlaps(niche), Is.True, where + ": " + text.name);
                foreach ((string other, Rect taken) in words)
                    Assert.That(rect.Overlaps(taken), Is.False, where + ": " + text.name + " clear of " + other);
                words.Add((text.name, rect));
            }
        }

        private static Text PageText(ArenaScreen screen, string name)
        {
            foreach (Text text in screen.Panel.GetComponentsInChildren<Text>(true))
            {
                if (text.name == name)
                    return text;
            }
            Assert.Fail("No " + name);
            return null;
        }

        private static RectTransform PageButton(ArenaScreen screen, string name)
        {
            foreach (Button button in screen.Panel.GetComponentsInChildren<Button>(true))
            {
                if (button.name == name)
                    return (RectTransform)button.transform;
            }
            Assert.Fail("No " + name);
            return null;
        }

        // A rect as ArenaUi.Place leaves it: at (x, y) from its parent's top-left, this wide and tall.
        private static void AssertPlaced(RectTransform rect, float x, float y, float width, float height, string what)
        {
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(x).Within(.01f), what + ": x");
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(-y).Within(.01f), what + ": y");
            Assert.That(rect.sizeDelta.x, Is.EqualTo(width).Within(.01f), what + ": width");
            Assert.That(rect.sizeDelta.y, Is.EqualTo(height).Within(.01f), what + ": height");
        }

        // On the build page as shown: every button inside the surface, no two overlapping, and no heading or note over one.
        private static void AssertBuildPageClear(ArenaScreen screen)
        {
            Assert.That(screen.Shown, Is.EqualTo(ArenaScreen.Page.Build));
            Canvas.ForceUpdateCanvases();
            Rect surface = WorldRect((RectTransform)screen.Panel.transform);
            float slack = surface.width / 1000f;
            var buttons = new List<(string Name, Rect Area)>();
            foreach (Button button in screen.Panel.GetComponentsInChildren<Button>())
                buttons.Add((button.name, WorldRect((RectTransform)button.transform)));
            Assert.That(buttons.Count, Is.GreaterThan(screen.HeroCardCount));
            for (int i = 0; i < buttons.Count; i++)
            {
                Rect a = buttons[i].Area;
                Assert.That(a.xMin >= surface.xMin - slack && a.xMax <= surface.xMax + slack &&
                            a.yMin >= surface.yMin - slack && a.yMax <= surface.yMax + slack, Is.True, buttons[i].Name + " inside the surface");
                for (int j = i + 1; j < buttons.Count; j++)
                    Assert.That(a.Overlaps(buttons[j].Area), Is.False, buttons[i].Name + " clear of " + buttons[j].Name);
            }
            foreach (Text text in screen.Panel.GetComponentsInChildren<Text>())
            {
                if (!text.name.EndsWith("Heading") && !text.name.EndsWith("Note"))
                    continue;
                Rect area = WorldRect(text.rectTransform);
                foreach ((string name, Rect button) in buttons)
                    Assert.That(area.Overlaps(button), Is.False, text.name + " clear of " + name);
            }
        }

        private static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, Mathf.Min(corners[0].y, corners[1].y), corners[2].x, Mathf.Max(corners[0].y, corners[1].y));
        }

        // The first bleed payment of the log that takes health, if any.
        private static DuelEvent? FirstBleed(DuelLog log)
        {
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i].Kind == DuelEventKind.Bleed && log[i].Value > 0)
                    return log[i];
            }
            return null;
        }

        // Played to just past the payment, frame by frame: its number stands over the wounded, a burn tick's size in the
        // wound's red (docs/74 section 12's proposal, made).
        private static void AssertBleedShown(DuelPlaybackView playback, DuelEvent bleed)
        {
            DuelTimeline timeline = playback.State.Timeline;
            playback.Seek(timeline.RoundStart(bleed.Round) + DuelTimeline.IntroTicks + bleed.Tick + 2);
            string points = DuelNumbers.Points(bleed.Value).ToString();
            Color red = DuelPlaybackView.BleedColour;
            bool shown = false;
            var seen = new List<string>();
            foreach ((string text, Color colour) in playback.ShownNumbers())
            {
                seen.Add(text);
                shown |= text == points && Mathf.Approximately(colour.r, red.r) && Mathf.Approximately(colour.g, red.g) &&
                         Mathf.Approximately(colour.b, red.b);
            }
            Assert.That(shown, Is.True, $"A bleed of {points} in round {bleed.Round + 1} at tick {bleed.Tick}; shown: " + string.Join(", ", seen));
        }

        // Every active label under root fits its rect at its smallest size (ArenaScreenTests' check).
        private static void Check(Transform root, string where, List<string> problems)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Text label in root.GetComponentsInChildren<Text>())
            {
                if (string.IsNullOrEmpty(label.text) || label.horizontalOverflow == HorizontalWrapMode.Overflow)
                    continue;
                Rect rect = label.rectTransform.rect;
                TextGenerationSettings settings = label.GetGenerationSettings(new Vector2(rect.width, 0f));
                settings.resizeTextForBestFit = false;
                settings.fontSize = label.resizeTextForBestFit ? label.resizeTextMinSize : label.fontSize;
                float height = label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) / label.pixelsPerUnit;
                if (height > rect.height + 1f)
                    problems.Add($"{where}/{label.name} needs {height:0} of {rect.height:0} units at size {settings.fontSize}: \"{label.text}\"");
            }
        }

        private static void AssertNoKeyShows(Transform root)
        {
            var shown = new List<string>();
            foreach (Text label in root.GetComponentsInChildren<Text>())
            {
                if (Key.IsMatch(label.text ?? string.Empty))
                    shown.Add(label.name + ": " + label.text);
            }
            Assert.That(shown, Is.Empty, "A label shows a key: its row is missing from the table.");
        }
    }
}
