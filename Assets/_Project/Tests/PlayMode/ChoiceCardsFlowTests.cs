using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // The foundry's category offers show three cards (docs/40 9.2, docs/42): the choice panel clones the scene's last
    // card for the third and stacks the three inside the Choice Surface. The hall's offers keep the scene's two cards
    // exactly where it put them.
    public sealed class ChoiceCardsFlowTests
    {
        private Language? _language;

        [UnitySetUp] public IEnumerator Begin(){_language=Loc.Override;TestProfile.Begin();Time.timeScale=1;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Loc.Override=_language;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Choice cards cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
        }

        private static IEnumerator Load(string region)
        {
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,region);
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            Object.FindFirstObjectByType<HeroMovementInput>().enabled=false;
        }

        // The Choice Panel's canvas is screen-space overlay, so world corners are screen pixels.
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners=new Vector3[4];rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }

        private static bool Inside(Rect inner,Rect outer)=>
            inner.xMin>=outer.xMin-.5f&&inner.xMax<=outer.xMax+.5f&&inner.yMin>=outer.yMin-.5f&&inner.yMax<=outer.yMax+.5f;

        // Every label on the card still fits its rect at its minimum font size, as the result and forge panels are held to.
        private static void AssertTextFits(Button card)
        {
            foreach(Text label in card.GetComponentsInChildren<Text>())
            {
                var settings=label.GetGenerationSettings(new Vector2(label.rectTransform.rect.width,0));
                settings.resizeTextForBestFit=false;settings.fontSize=label.resizeTextMinSize;
                float needed=label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text,settings)/label.pixelsPerUnit;
                Assert.That(needed,Is.LessThanOrEqualTo(label.rectTransform.rect.height+1f),
                    card.name+"/"+label.name+" ('"+label.text+"') truncates even at its minimum font size.");
            }
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheFoundryShowsThreeCardsInsideTheSurface()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var upgrades=setup.Upgrades;
            var choices=Object.FindFirstObjectByType<RunChoiceView>();
            Assert.That(upgrades.IsCategoryMode,Is.True,"The foundry offers by category.");
            // The scene authors two cards; the panel clones the third at load (RunChoiceView.Prewarm), hidden until an offer.
            Assert.That(upgrades.ChoiceCount,Is.EqualTo(3));
            Assert.That(choices.CardSlots,Is.EqualTo(3),"The panel readies a card for each an offer can draw.");
            Assert.That(choices.IsOpen,Is.False);

            // Bonus offers until one shows three cards; any smaller one takes its first card. The offer opens and the panel
            // shows it on the grant itself, so the input delay is checked before a frame passes.
            UpgradeOffer offer=null;
            for(int i=0;i<40&&offer==null;i++)
            {
                if(upgrades.CurrentOffer==null)setup.Run.GrantBonusUpgrade();
                UpgradeOffer drawn=upgrades.CurrentOffer;
                if(drawn!=null&&drawn.Choices.Count==3){offer=drawn;break;}
                if(drawn!=null)Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True);
                yield return null;
            }
            Assert.That(offer,Is.Not.Null,"A three-card offer came within forty.");
            Assert.That(choices.IsOpen,Is.True);
            Assert.That(choices.CardSlots,Is.EqualTo(3),"The panel cloned a third card.");
            for(int c=0;c<3;c++)
            {
                Assert.That(choices.CardButton(c).gameObject.activeInHierarchy,Is.True,"Card "+c+" is shown.");
                Assert.That(choices.CardButton(c).interactable,Is.False,"Card "+c+" waits out the input delay.");
            }
            yield return new WaitForSecondsRealtime(.3f);
            // A loaded machine can be a frame late to lift the delay: wait for it, up to 2 s, before asserting.
            float lifted=Time.realtimeSinceStartup+2f;
            while(!choices.CardButton(0).interactable&&Time.realtimeSinceStartup<lifted)
                yield return null;

            Canvas.ForceUpdateCanvases();
            var surface=(RectTransform)choices.CardButton(0).transform.parent;
            Assert.That(surface.name,Is.EqualTo("Choice Surface"));
            Assert.That(choices.CardButton(2).transform.parent,Is.SameAs(surface),"The clone sits on the same surface.");
            Rect bounds=ScreenRect(surface);
            Rect title=ScreenRect((RectTransform)surface.Find("Choice Title"));
            var cards=new Rect[3];ChoicePrompt prompt=setup.Choices.Current;
            for(int c=0;c<3;c++)
            {
                Button card=choices.CardButton(c);
                Assert.That(card.interactable,Is.True,"Card "+c+" takes a tap once the delay is over.");
                cards[c]=ScreenRect((RectTransform)card.transform);
                Assert.That(Inside(cards[c],bounds),Is.True,"Card "+c+" "+cards[c]+" lies inside the surface "+bounds+".");
                Assert.That(cards[c].Overlaps(title),Is.False,"Card "+c+" keeps clear of the title.");
                Assert.That(card.GetComponentInChildren<Text>().text,Is.EqualTo(prompt.Cards[c].Name),"Card "+c+" names its pick.");
                AssertTextFits(card);
            }
            for(int a=0;a<3;a++)
                for(int b=a+1;b<3;b++)
                    Assert.That(cards[a].Overlaps(cards[b]),Is.False,"Cards "+a+" and "+b+" do not overlap.");
            Assert.That(cards[0].yMin,Is.GreaterThan(cards[1].yMax),"The cards stack top to bottom.");
            Assert.That(cards[1].yMin,Is.GreaterThan(cards[2].yMax));
            Assert.That(cards[0].yMin-cards[1].yMax,Is.EqualTo(cards[1].yMin-cards[2].yMax).Within(1f),"The gaps are even.");

            // The third card selects slot 2: the offer's third card is the one applied.
            int pickedSlot=-1;UpgradeOption picked=null;
            upgrades.Selected+=(option,slot)=>{picked=option;pickedSlot=slot;};
            UpgradeOption third=offer.Choices[2];
            choices.CardButton(2).onClick.Invoke();
            Assert.That(pickedSlot,Is.EqualTo(2));
            Assert.That(picked,Is.SameAs(third),"The offer's third card is the one applied.");
            Assert.That(upgrades.LastSelected,Is.SameAs(offer));
            for(int i=0;i<4&&setup.Choices.IsOpen;i++)setup.Choices.TrySelect(setup.Choices.Current,0);
            LogAssert.NoUnexpectedReceived();
        }

        // Every card an offer can draw in the game as players get it, at every tier, shows all its words among three cards. The
        // Ember Mines' lost their last line in Turkish, the damage itself (2026-12-23): the label went no smaller than 26, where
        // the words take three lines, and a stacked card holds two. At 22, the forge cards' smallest, they take two.
        [UnityTest, Timeout(180000)] public IEnumerator EveryCardShowsAllItsWordsAmongThree(
            [Values(Language.English, Language.Turkish)] Language language,
            [Values("hero_vanguard", "hero_cinder_arcanist", "hero_beaconkeeper")] string hero)
        {
            Loc.Override = language;
            TestProfile.AsShipped();
            File.WriteAllText(DevelopmentStart.MapChoicePath, "off");
            File.WriteAllText(DevelopmentStart.FirstRunPath, "off");
            File.WriteAllText(DevelopmentStart.HeroPath, hero);
            yield return Load("foundry");
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            var choices = Object.FindFirstObjectByType<RunChoiceView>();
            UpgradeService upgrades = setup.Upgrades;
            for (int i = 0; i < 40 && (upgrades.CurrentOffer == null || upgrades.CurrentOffer.Choices.Count < 3); i++)
            {
                if (upgrades.CurrentOffer == null)
                    setup.Run.GrantBonusUpgrade();
                else
                    setup.Choices.TrySelect(setup.Choices.Current, 0);
                yield return null;
            }
            Assert.That(upgrades.CurrentOffer?.Choices.Count, Is.EqualTo(3), "A three-card offer came within forty.");

            var cards = new List<UpgradeOption>(upgrades.Pool);
            foreach (WeaponCard weapon in upgrades.WeaponCards)
            {
                cards.Add(weapon.Acquire);
                cards.AddRange(weapon.Lines);
                cards.Add(weapon.Evolution);
            }
            cards.AddRange(upgrades.Tomes);
            cards.RemoveAll(card => card == null);
            Assert.That(cards.Exists(card => card.Id == "acquire_ember_mines" || card.DisplayName == Loc.Text("weapon_ember_mines.name", "Ember Mines")),
                Is.True, "The shared weapons are among them.");

            var problems = new List<string>();
            Transform slot = choices.CardButton(1).transform;
            Text name = slot.Find("Name Label").GetComponent<Text>(), words = slot.Find("Description Label").GetComponent<Text>();
            foreach (UpgradeOption card in cards)
                foreach (UpgradeRarity tier in new[] { UpgradeRarity.Common, UpgradeRarity.Rare, UpgradeRarity.Epic, UpgradeRarity.Gold })
                {
                    Cut(name, card.DisplayName, card.Id, problems);
                    Cut(words, string.Format(Loc.Numbers, card.DescriptionFormat, card.DescriptionValueFor(tier)), card.Id, problems);
                }
            Assert.That(problems, Is.Empty, cards.Count + " cards read:\n" + string.Join("\n", problems));
        }

        // Writes the words into the label and notes it when it does not draw them all in its own rect and sizes.
        private static void Cut(Text label, string words, string of, List<string> problems)
        {
            label.text = words;
            TextGenerator drawn = label.cachedTextGenerator;
            drawn.PopulateWithErrors(words, label.GetGenerationSettings(label.rectTransform.rect.size), label.gameObject);
            string problem = $"{of} {label.name} shows {drawn.characterCountVisible} of {words.Length} characters: {words}";
            if (drawn.characterCountVisible < words.Length && !problems.Contains(problem))
                problems.Add(problem);
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheHallKeepsItsTwoCards()
        {
            yield return Load("hall");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var upgrades=setup.Upgrades;
            var choices=Object.FindFirstObjectByType<RunChoiceView>();
            Assert.That(upgrades.IsCategoryMode,Is.False);
            setup.Run.GrantBonusUpgrade();
            yield return null;
            UpgradeOffer offer=upgrades.CurrentOffer;
            Assert.That(offer,Is.Not.Null);
            Assert.That(offer.Choices.Count,Is.EqualTo(2));
            Assert.That(choices.IsOpen,Is.True);
            Assert.That(choices.CardSlots,Is.EqualTo(2),"No card is cloned for two.");
            Assert.That(GameObject.Find("Choice Button 3"),Is.Null);
            yield return new WaitForSecondsRealtime(.3f);
            // Exactly the scene's layout: 896x252 cards centred at y 101 and -191 on the surface.
            float[] centres={101f,-191f};
            for(int c=0;c<2;c++)
            {
                var card=(RectTransform)choices.CardButton(c).transform;
                Assert.That(choices.CardButton(c).gameObject.activeInHierarchy,Is.True);
                Assert.That(choices.CardButton(c).interactable,Is.True);
                Assert.That(card.anchoredPosition,Is.EqualTo(new Vector2(0f,centres[c])),"Card "+c+" sits where the scene put it.");
                Assert.That(card.sizeDelta,Is.EqualTo(new Vector2(896f,252f)),"Card "+c+" keeps the scene's size.");
            }
            int pickedSlot=-1;upgrades.Selected+=(option,slot)=>pickedSlot=slot;
            choices.CardButton(1).onClick.Invoke();
            Assert.That(pickedSlot,Is.EqualTo(1));
            for(int i=0;i<4&&setup.Choices.IsOpen;i++)setup.Choices.TrySelect(setup.Choices.Current,0);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
