using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/67's progression and time pressure: the floor's danger on its clock (FloorDanger), the horde's director under it,
    // the overlevel (UpgradeService, WeaponLoadout, Overlevel), the sweep's share (GroundDrops) and the lever in the
    // simulation (FoundryLevers.Progression, ProgressionPilot). Each a property the scene and the simulation both rely on;
    // without the lever every one of them is today's game.
    public sealed class ProgressionRuleTests
    {
        private const float Frame = 1f / 60f;

        // Inside the knee the curve is HordeClock's own: a floor played at today's pace meets today's horde.
        [Test]
        public void InsideTheKneeTheCurveIsTheClocksOwn()
        {
            var danger = new FloorDanger();
            foreach (float s in new[] { 0f, 1f, 59.5f, 150f, 210f, 299.9f })
            {
                Assert.That(danger.HealthMultiplier(s), Is.EqualTo(HordeClock.HealthMultiplier(s)).Within(1e-5f), $"health at {s}");
                Assert.That(danger.DamageMultiplier(s), Is.EqualTo(HordeClock.DamageMultiplier(s)).Within(1e-5f), $"damage at {s}");
                Assert.That(danger.SpawnRate(s), Is.EqualTo(HordeClock.SpawnRate(s)).Within(1e-5f), $"rate at {s}");
                Assert.That(danger.SpawnGap(s), Is.EqualTo(HordeClock.SpawnGap(s)).Within(1e-6f), $"gap at {s}");
                for (HordeState state = HordeState.Ramp; state <= HordeState.Boss; state++)
                    Assert.That(danger.EffectiveTarget(state, 7, 9, HordeRule.SceneCap, s),
                        Is.EqualTo(HordeRule.EffectiveTarget(state, 7, 9, HordeRule.SceneCap, s)), $"{state} at {s}");
                Assert.That(danger.ChampionPermille(s), Is.Zero, "No champion inside the knee.");
                Assert.That(danger.Pays(s), Is.True);
            }
            Assert.That(danger.IsPastKnee(299.9f), Is.False);
            Assert.That(danger.IsPastKnee(300f), Is.True);
        }

        // Past the knee there is no seam: a whole step is the step's power, and the second before it is a hair below it -
        // the hidden jump every OvertimeStepSeconds is gone - and the curve only ever climbs.
        [Test]
        public void PastTheKneeTheCurveClimbsWithoutASeam()
        {
            var danger = new FloorDanger();
            float knee = danger.KneeSeconds;
            Assert.That(danger.HealthMultiplier(knee), Is.EqualTo(1f + danger.HealthGrowth).Within(1e-5f));
            float stepped = 1f + danger.HealthGrowth;
            for (int k = 1; k <= 8; k++)
            {
                stepped *= danger.HealthStep + danger.HealthStepRise * (k - 1);
                float at = knee + k * danger.StepSeconds;
                Assert.That(danger.HealthMultiplier(at), Is.EqualTo(stepped).Within(stepped * 1e-4f), $"step {k}");
                float before = danger.HealthMultiplier(at - .05f);
                Assert.That(stepped - before, Is.LessThan(stepped * .002f), $"no jump into step {k}");
            }
            float last = 0f;
            for (float s = 0f; s < 900f; s += .5f)
            {
                float h = danger.HealthMultiplier(s);
                float d = danger.DamageMultiplier(s);
                Assert.That(h, Is.GreaterThanOrEqualTo(last), $"health never falls ({s})");
                Assert.That(d, Is.GreaterThanOrEqualTo(1f));
                last = h;
            }
            // Today's overtime jumps a whole step at its boundary; the curve does not.
            float jump = HordeClock.HealthMultiplier(knee + HordeClock.OvertimeStepSeconds) /
                         HordeClock.HealthMultiplier(knee + HordeClock.OvertimeStepSeconds - .05f);
            Assert.That(jump, Is.EqualTo(HordeClock.OvertimeHealthStep).Within(1e-4f), "today's hidden step");
            // Each step's factor is steeper than the one before: gentle first minutes, a steep end.
            float firstMinute = danger.HealthMultiplier(knee + 60f) / danger.HealthMultiplier(knee);
            float fifthMinute = danger.HealthMultiplier(knee + 300f) / danger.HealthMultiplier(knee + 240f);
            Assert.That(fifthMinute, Is.GreaterThan(firstMinute * 1.2f));
            // With no rise and HordeClock's step the curve meets today's overtime at every whole step.
            var steps = new FloorDanger { HealthStep = HordeClock.OvertimeHealthStep, HealthStepRise = 0f,
                DamageStep = HordeClock.OvertimeDamageStep, DamageStepRise = 0f, StepSeconds = HordeClock.OvertimeStepSeconds };
            for (int k = 0; k <= 12; k++)
            {
                float at = knee + k * HordeClock.OvertimeStepSeconds;
                Assert.That(steps.HealthMultiplier(at), Is.EqualTo(HordeClock.HealthMultiplier(at)).Within(HordeClock.HealthMultiplier(at) * 1e-5f));
                Assert.That(steps.DamageMultiplier(at), Is.EqualTo(HordeClock.DamageMultiplier(at)).Within(HordeClock.DamageMultiplier(at) * 1e-5f));
            }
        }

        // The crowd climbs to the scene's cap and the fill rate to FillRate over CrowdSeconds past the knee; the boss room
        // keeps its plain target so the boss can still be read.
        [Test]
        public void PastTheKneeTheCrowdAndTheRateRampToTheCap()
        {
            var danger = new FloorDanger();
            float knee = danger.KneeSeconds;
            int atKnee = danger.EffectiveTarget(HordeState.Pressure, 0, 10, HordeRule.SceneCap, knee);
            int half = danger.EffectiveTarget(HordeState.Pressure, 0, 10, HordeRule.SceneCap, knee + danger.CrowdSeconds / 2f);
            int full = danger.EffectiveTarget(HordeState.Pressure, 0, 10, HordeRule.SceneCap, knee + danger.CrowdSeconds);
            Assert.That(atKnee, Is.EqualTo(24), "16 x 1.5 at the knee, no kills.");
            Assert.That(half, Is.EqualTo(32), "Half way to the cap.");
            Assert.That(full, Is.EqualTo(HordeRule.SceneCap));
            Assert.That(HordeRule.EffectiveTarget(HordeState.Pressure, 0, 10, HordeRule.SceneCap, knee), Is.EqualTo(HordeRule.SceneCap),
                "Today's overrun jumps to the cap at once.");
            Assert.That(danger.EffectiveTarget(HordeState.Boss, 3, 3, HordeRule.SceneCap, knee + 600f),
                Is.EqualTo(HordeRule.EffectiveTarget(HordeState.Boss, 3, 3, HordeRule.SceneCap)), "The boss room stays readable.");
            Assert.That(danger.SpawnRate(knee), Is.EqualTo(HordeRule.MaxSpawnsPerSecond * 2f).Within(1e-5f));
            Assert.That(danger.SpawnRate(knee + danger.CrowdSeconds / 2f), Is.EqualTo(6f).Within(1e-4f));
            Assert.That(danger.SpawnRate(knee + danger.CrowdSeconds * 3f), Is.EqualTo(danger.FillRate).Within(1e-5f));
        }

        // Champions: none inside the knee, then a share rising each minute to its cap, picked by the spawn's ordinal alone -
        // no draw of the director's own stream - so the horde's roles are the ones it draws without them.
        [Test]
        public void ChampionsRiseWithTheMinutesAndAreChosenByOrdinal()
        {
            var danger = new FloorDanger();
            float knee = danger.KneeSeconds;
            Assert.That(danger.ChampionPermille(knee), Is.Zero);
            Assert.That(danger.ChampionPermille(knee + 60f), Is.EqualTo(danger.ChampionPermillePerMinute));
            Assert.That(danger.ChampionPermille(knee + 120f), Is.EqualTo(2 * danger.ChampionPermillePerMinute));
            Assert.That(danger.ChampionPermille(knee + 6000f), Is.EqualTo(danger.ChampionPermilleCap));
            int champions = 0;
            for (int ordinal = 0; ordinal < 20000; ordinal++)
            {
                int place = FloorDanger.Place(ordinal);
                Assert.That(place, Is.InRange(0, 999));
                Assert.That(FloorDanger.Place(ordinal), Is.EqualTo(place), "The same ordinal, the same place.");
                if (danger.IsChampion(ordinal, knee + 120f))
                    champions++;
            }
            Assert.That(champions / 20000.0, Is.EqualTo(danger.ChampionPermille(knee + 120f) / 1000.0).Within(.01),
                "The share is what the permille says.");
            Assert.That(danger.Experience(2, true), Is.EqualTo(2 * danger.ChampionExperience));
            Assert.That(danger.Experience(2, false), Is.EqualTo(2));
            Assert.That(danger.ChampionHealthOf(false), Is.EqualTo(1f));
            Assert.That(danger.ChampionDamageOf(false), Is.EqualTo(1f));
        }

        // The HUD's ranks: 0 at the first second, InTimeLevels at the knee, one more each minute past it.
        [Test]
        public void TheDangersRankCountsTheKneesQuartersThenTheMinutes()
        {
            var danger = new FloorDanger();
            Assert.That(danger.Level(0f), Is.Zero);
            Assert.That(danger.Level(74.9f), Is.Zero);
            Assert.That(danger.Level(75f), Is.EqualTo(1));
            Assert.That(danger.Level(299f), Is.EqualTo(3));
            Assert.That(danger.Level(300f), Is.EqualTo(4));
            Assert.That(danger.Level(359f), Is.EqualTo(4));
            Assert.That(danger.Level(360f), Is.EqualTo(5));
            Assert.That(danger.Level(600f), Is.EqualTo(9));
            Assert.That(() => danger.Level(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // A horde without the curve is today's to the spawn; with it, the director reads the curve for its multipliers, its
        // crowd and its rate; and the curve needs the floor's clock.
        [Test]
        public void TheDirectorReadsTheCurveOnlyWhenGivenOne()
        {
            var today = new HordeDirector(40, 3, 11, true);
            var none = new HordeDirector(40, 3, 11, true, null);
            var curved = new HordeDirector(40, 3, 11, true, new FloorDanger());
            var a = new List<HordeDirector.Spawn>();
            var b = new List<HordeDirector.Spawn>();
            var c = new List<HordeDirector.Spawn>();
            int aliveA = 0, aliveB = 0, aliveC = 0;
            for (int frame = 0; frame < 60 * 420; frame++)
            {
                if (frame == 60 * 30)
                {
                    today.SetState(HordeState.Pressure);
                    none.SetState(HordeState.Pressure);
                    curved.SetState(HordeState.Pressure);
                }
                today.Tick(Frame, aliveA, 0, a);
                none.Tick(Frame, aliveB, 0, b);
                curved.Tick(Frame, aliveC, 0, c);
                Assert.That(b.Count, Is.EqualTo(a.Count));
                for (int i = 0; i < a.Count; i++)
                    Assert.That(b[i].Role, Is.EqualTo(a[i].Role));
                aliveA = Math.Max(0, aliveA + a.Count - (frame % 20 == 0 ? 1 : 0));
                aliveB = Math.Max(0, aliveB + b.Count - (frame % 20 == 0 ? 1 : 0));
                aliveC = Math.Max(0, aliveC + c.Count - (frame % 20 == 0 ? 1 : 0));
                if (frame % 20 == 0)
                {
                    today.Fell();
                    none.Fell();
                    curved.Fell();
                }
            }
            Assert.That(none.Spawned, Is.EqualTo(today.Spawned));
            Assert.That(none.HealthMultiplier, Is.EqualTo(today.HealthMultiplier));
            Assert.That(curved.Danger, Is.Not.Null);
            Assert.That(curved.HealthMultiplier, Is.EqualTo(curved.Danger.HealthMultiplier(curved.Seconds)));
            Assert.That(curved.DamageMultiplier, Is.EqualTo(curved.Danger.DamageMultiplier(curved.Seconds)));
            Assert.That(curved.HealthMultiplier, Is.LessThan(today.HealthMultiplier).And.GreaterThan(1f + HordeClock.HealthGrowth),
                "Two minutes past the knee the curve has climbed, more gently than today's steps.");
            Assert.That(() => new HordeDirector(40, 3, 11, false, new FloorDanger()), Throws.InstanceOf<ArgumentException>());
        }

        // The gate's opening holds the danger at the later of its moment and the knee: a gate opened inside the knee climbs on
        // to the knee as today's clock does, one opened past it holds where it opened, and an enraged boss turning the crowd
        // back to Horde does not let it climb again.
        [Test]
        public void TheGateHoldsTheDangerAtTheLaterOfItsOpeningAndTheKnee()
        {
            var spawns = new List<HordeDirector.Spawn>();
            var early = new HordeDirector(40, 3, 5, true, new FloorDanger());
            early.Tick(210f, 0, 0, spawns);
            early.SetState(HordeState.Boss);
            Assert.That(early.DangerSeconds, Is.EqualTo(210f).Within(1e-3f), "Inside the knee the clock climbs on.");
            early.Tick(60f, 0, 0, spawns);
            Assert.That(early.DangerSeconds, Is.EqualTo(270f).Within(1e-3f));
            Assert.That(early.IsDangerHeld, Is.False);
            early.Tick(90f, 0, 0, spawns);
            Assert.That(early.DangerSeconds, Is.EqualTo(300f).Within(1e-3f), "...to the knee, and no further.");
            Assert.That(early.IsDangerHeld, Is.True);
            Assert.That(early.HealthMultiplier, Is.EqualTo(early.Danger.HealthMultiplier(300f)));

            var late = new HordeDirector(40, 3, 5, true, new FloorDanger());
            late.Tick(420f, 0, 0, spawns);
            late.SetState(HordeState.Boss);
            late.Tick(80f, 0, 0, spawns);
            late.SetState(HordeState.Horde);
            late.Tick(30f, 0, 0, spawns);
            Assert.That(late.Seconds, Is.EqualTo(530f).Within(1e-3f));
            Assert.That(late.DangerSeconds, Is.EqualTo(420f).Within(1e-3f), "Past the knee it holds where the gate opened.");
            Assert.That(late.DamageMultiplier, Is.EqualTo(late.Danger.DamageMultiplier(420f)));

            var free = new HordeDirector(40, 3, 5, true, new FloorDanger { HoldsAtGate = false });
            free.Tick(420f, 0, 0, spawns);
            free.SetState(HordeState.Boss);
            free.Tick(80f, 0, 0, spawns);
            Assert.That(free.DangerSeconds, Is.EqualTo(free.Seconds), "Without the hold it climbs through the boss fight.");
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The overlevel
        // ---------------------------------------------------------------------------------------------------------------

        private static UpgradeService Service(int seed, float overlevel, out WeaponLoadout loadout, out RunState run)
        {
            run = new RunState(10, 0.5f, 2, seed);
            loadout = new WeaponLoadout(seed);
            var cards = new List<WeaponCard>();
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.WeaponCatalogue())
                cards.Add(weapon.CreateCard());
            WeaponRuntime primary = cards[0].CreateRuntime();
            loadout.TryAdd(cards[0].Id, primary);
            return new UpgradeService(run, primary, DescentSimulation.Pool(), 3,
                new HeroStats(100f, 2.5f, HeroStamina.DefaultBar), false, loadout, cards.ToArray(), DescentSimulation.Tomes(),
                false, overlevel);
        }

        // Takes a weapon or tome card whenever one is shown, else the first card: the hero fills and maxes its build.
        private static int Builder(UpgradeOffer offer)
        {
            for (int i = 0; i < offer.Choices.Count; i++)
                if (offer.Choices[i].Category != OfferCategory.General)
                    return i;
            return 0;
        }

        // Levels until the run has answered `levels` picks or no offer opens; the offers' card counts.
        private static int[] Play(UpgradeService upgrades, RunState run, int levels, Func<UpgradeOffer, int> pick)
        {
            var cards = new int[4];
            for (int i = 0; i < levels; i++)
            {
                run.AddExperience(run.ExperienceToReach(run.Level + 1) - run.Experience);
                while (upgrades.CurrentOffer != null)
                {
                    UpgradeOffer offer = upgrades.CurrentOffer;
                    cards[Math.Min(3, offer.Choices.Count)]++;
                    Assert.That(upgrades.TrySelect(offer, pick(offer)), Is.True);
                }
            }
            return cards;
        }

        // Without the overlevel, a build that has maxed everything is left with the general cards and then nothing - the
        // owner's session from level 55 on; with it, every level-up keeps offering three cards, the weapons and tomes past
        // their last level among them, and the three slots and the three tomes stay three.
        [Test]
        public void WithTheOverlevelEveryLevelUpKeepsOfferingThreeCards()
        {
            UpgradeService capped = Service(5, 0f, out WeaponLoadout cappedLoadout, out RunState cappedRun);
            int[] cappedCards = Play(capped, cappedRun, 120, Builder);
            Assert.That(cappedRun.PendingUpgrades, Is.GreaterThan(0), "Today's build runs out of cards and levels go unanswered.");
            Assert.That(cappedCards[1] + cappedCards[2], Is.GreaterThan(0), "...after offers of one or two cards.");
            for (int i = 0; i < cappedLoadout.Count; i++)
                Assert.That(cappedLoadout.At(i).Level, Is.LessThanOrEqualTo(WeaponLoadout.MaxLevel));

            UpgradeService over = Service(5, Overlevel.Share, out WeaponLoadout loadout, out RunState run);
            Assert.That(over.Overlevels, Is.True);
            int[] cards = Play(over, run, 120, Builder);
            Assert.That(run.PendingUpgrades, Is.Zero, "Every level answered.");
            Assert.That(cards[0] + cards[1] + cards[2], Is.Zero, "Every offer shows three cards.");
            Assert.That(loadout.Count, Is.EqualTo(WeaponLoadout.MaxSlots), "Three slots, no fourth.");
            Assert.That(over.TomesHeld, Is.EqualTo(UpgradeService.MaxTomes));
            Assert.That(over.OverlevelsTaken, Is.GreaterThan(20));
            bool past = false;
            for (int i = 0; i < loadout.Count; i++)
                past |= loadout.At(i).Level > WeaponLoadout.MaxLevel;
            foreach (UpgradeOption tome in over.Tomes)
                past |= over.TomeLevel(tome.Id) > UpgradeService.MaxTomeLevel;
            Assert.That(past, Is.True, "Something levelled past its last.");
        }

        // An overlevel card is its line or tome at the share of each tier, shown as the next level of its weapon or tome, and
        // it is told from the authored card; below the last level the authored line is offered as ever.
        [Test]
        public void AnOverlevelCardIsItsLineAtTheShareAndLevelsPastTheLast()
        {
            UpgradeService over = Service(9, Overlevel.Share, out WeaponLoadout loadout, out RunState run);
            UpgradeOption seen = null;
            for (int guard = 0; guard < 400 && seen == null; guard++)
            {
                run.AddExperience(run.ExperienceToReach(run.Level + 1) - run.Experience);
                while (over.CurrentOffer != null && seen == null)
                {
                    UpgradeOffer offer = over.CurrentOffer;
                    for (int i = 0; i < offer.Choices.Count; i++)
                        if (over.IsOverlevel(offer.Choices[i]))
                        {
                            seen = offer.Choices[i];
                            int before = over.StacksOf(seen);
                            Assert.That(before, Is.GreaterThanOrEqualTo(WeaponLoadout.MaxLevel));
                            UpgradeOption authored = Authored(over, seen);
                            Assert.That(authored, Is.Not.Null);
                            Assert.That(over.IsOverlevel(authored), Is.False);
                            Assert.That(seen.Id, Is.EqualTo(authored.Id), "Its icon, words and id are the line's.");
                            foreach (UpgradeRarity tier in new[] { UpgradeRarity.Common, UpgradeRarity.Rare, UpgradeRarity.Epic, UpgradeRarity.Gold })
                                Assert.That(seen.ModifierFor(tier).Amount,
                                    Is.EqualTo(authored.ModifierFor(tier).Amount * Overlevel.Share).Within(1e-6f), tier.ToString());
                            int taken = over.OverlevelsTaken;
                            Assert.That(over.TrySelect(offer, i), Is.True);
                            Assert.That(over.StacksOf(seen), Is.EqualTo(before + 1), "The next level past the last.");
                            Assert.That(over.OverlevelsTaken, Is.EqualTo(taken + 1));
                            break;
                        }
                    if (seen == null)
                        Assert.That(over.TrySelect(offer, Builder(offer)), Is.True);
                }
            }
            Assert.That(seen, Is.Not.Null, "An overlevel card was offered.");
        }

        private static UpgradeOption Authored(UpgradeService upgrades, UpgradeOption overlevel)
        {
            foreach (WeaponCard card in upgrades.WeaponCards)
                foreach (UpgradeOption line in card.Lines)
                    if (line.Id == overlevel.Id)
                        return line;
            foreach (UpgradeOption tome in upgrades.Tomes)
                if (tome.Id == overlevel.Id)
                    return tome;
            return null;
        }

        // Without the overlevel the service draws exactly what it always drew: the same offers, card for card and tier for
        // tier, as one built before the overlevel existed.
        [Test]
        public void WithoutTheOverlevelTheOffersAreTodays()
        {
            UpgradeService a = Service(21, 0f, out _, out RunState runA);
            var cards = new List<WeaponCard>();
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.WeaponCatalogue())
                cards.Add(weapon.CreateCard());
            var runB = new RunState(10, 0.5f, 2, 21);
            var loadoutB = new WeaponLoadout(21);
            WeaponRuntime primary = cards[0].CreateRuntime();
            loadoutB.TryAdd(cards[0].Id, primary);
            var b = new UpgradeService(runB, primary, DescentSimulation.Pool(), 3,
                new HeroStats(100f, 2.5f, HeroStamina.DefaultBar), false, loadoutB, cards.ToArray(), DescentSimulation.Tomes());
            for (int level = 0; level < 90; level++)
            {
                runA.AddExperience(runA.ExperienceToReach(runA.Level + 1) - runA.Experience);
                runB.AddExperience(runB.ExperienceToReach(runB.Level + 1) - runB.Experience);
                while (a.CurrentOffer != null || b.CurrentOffer != null)
                {
                    Assert.That(a.CurrentOffer, Is.Not.Null);
                    Assert.That(b.CurrentOffer, Is.Not.Null);
                    Assert.That(a.CurrentOffer.Choices.Count, Is.EqualTo(b.CurrentOffer.Choices.Count));
                    for (int i = 0; i < a.CurrentOffer.Choices.Count; i++)
                    {
                        Assert.That(a.CurrentOffer.Choices[i].Id, Is.EqualTo(b.CurrentOffer.Choices[i].Id));
                        Assert.That(a.CurrentOffer.RarityAt(i), Is.EqualTo(b.CurrentOffer.RarityAt(i)));
                    }
                    int pick = Builder(a.CurrentOffer);
                    Assert.That(a.TrySelect(a.CurrentOffer, pick), Is.True);
                    Assert.That(b.TrySelect(b.CurrentOffer, pick), Is.True);
                }
            }
            Assert.That(a.OverlevelsTaken, Is.Zero);
            Assert.That(() => new UpgradeService(new RunState(10), new WeaponRuntime(1f, 1f, 1f), DescentSimulation.Pool(), 3,
                overlevelShare: .5f), Throws.InstanceOf<ArgumentException>(), "An overlevel needs a loadout.");
        }

        // The overlevel only fills: with it, an offer that had three cards is the offer it always was, card for card and tier
        // for tier; one that had fewer keeps its cards and fills the rest with overlevels; and where today's run had no offer
        // at all, it has one. Both runs take the same authored card at every offer, so they stay in step.
        [Test]
        public void TheOverlevelOnlyFillsTheOffersTodaysCouldNot()
        {
            UpgradeService today = Service(33, 0f, out _, out RunState runA);
            UpgradeService over = Service(33, Overlevel.Share, out _, out RunState runB);
            int same = 0, filled = 0, opened = 0;
            for (int level = 0; level < 140 && opened == 0; level++)
            {
                runA.AddExperience(runA.ExperienceToReach(runA.Level + 1) - runA.Experience);
                runB.AddExperience(runB.ExperienceToReach(runB.Level + 1) - runB.Experience);
                while (over.CurrentOffer != null)
                {
                    UpgradeOffer b = over.CurrentOffer;
                    UpgradeOffer a = today.CurrentOffer;
                    if (a == null)
                    {
                        // Today's run has nothing left to offer: the overlevel's offer is all overlevels.
                        for (int i = 0; i < b.Choices.Count; i++)
                            Assert.That(over.IsOverlevel(b.Choices[i]), Is.True);
                        Assert.That(b.Choices.Count, Is.EqualTo(3));
                        opened++;
                        break;
                    }
                    for (int i = 0; i < a.Choices.Count; i++)
                    {
                        Assert.That(b.Choices[i].Id, Is.EqualTo(a.Choices[i].Id), "Today's cards first, as drawn.");
                        Assert.That(b.RarityAt(i), Is.EqualTo(a.RarityAt(i)), "...at today's tiers.");
                        Assert.That(over.IsOverlevel(b.Choices[i]), Is.False);
                    }
                    if (a.Choices.Count == 3)
                    {
                        Assert.That(b.Choices.Count, Is.EqualTo(3));
                        same++;
                    }
                    else
                    {
                        Assert.That(b.Choices.Count, Is.EqualTo(3), "The rest filled.");
                        for (int i = a.Choices.Count; i < 3; i++)
                            Assert.That(over.IsOverlevel(b.Choices[i]), Is.True);
                        filled++;
                    }
                    int pick = Builder(a);
                    Assert.That(today.TrySelect(a, pick), Is.True);
                    Assert.That(over.TrySelect(b, pick), Is.True);
                }
            }
            Assert.That(same, Is.GreaterThan(20), "Most offers were three cards today, and are the same.");
            Assert.That(opened, Is.EqualTo(1), "Where today's run ran dry, the overlevel offered on.");
            Assert.That(over.OverlevelsTaken, Is.Zero, "Neither run took an overlevel: they stayed in step.");
            TestContext.Progress.WriteLine($"offers alike {same}, filled {filled}");
        }

        [Test]
        public void TheLoadoutLevelsPastItsLastOnlyAsAnOverlevel()
        {
            var loadout = new WeaponLoadout(1);
            loadout.TryAdd("weapon_sword", new WeaponRuntime(10f, .8f, 2f));
            Assert.That(loadout.TryLevelUp("weapon_sword", true), Is.False, "Below the last level a pick is a level.");
            for (int i = 1; i < WeaponLoadout.MaxLevel; i++)
                Assert.That(loadout.TryLevelUp("weapon_sword", false), Is.True);
            Assert.That(loadout.TryLevelUp("weapon_sword"), Is.False, "Today's cap.");
            Assert.That(loadout.TryLevelUp("weapon_sword", true), Is.True);
            Assert.That(loadout.At(0).Level, Is.EqualTo(WeaponLoadout.MaxLevel + 1));
            Assert.That(loadout.TryLevelUp("weapon_daggers", true), Is.False, "Not held.");
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The sweep's share
        // ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheSweepPaysTheGoldWholeAndTheExperienceAtItsShare()
        {
            var run = new RunState(1000, 0.5f, 0, 1);
            var drops = new GroundDrops(run);
            drops.Add(0f, 0f, 1, 3);
            drops.Add(5f, 5f, 2, 0);
            drops.Add(9f, 9f, 2, 4);
            Assert.That(drops.CollectAll(.5f), Is.EqualTo(3));
            Assert.That(run.Gold, Is.EqualTo(7), "Gold whole.");
            Assert.That(run.Experience, Is.EqualTo(3), "5 x 0.5 = 2.5, rounded once to 3.");
            Assert.That(drops.Count, Is.Zero);
            Assert.That(DropRule.SweptExperience(5, .5f), Is.EqualTo(3));
            Assert.That(DropRule.SweptExperience(7, 0f), Is.Zero);

            var whole = new RunState(1000, 0.5f, 0, 1);
            var all = new GroundDrops(whole);
            all.Add(0f, 0f, 4, 1);
            Assert.That(all.CollectAll(1f), Is.EqualTo(1));
            Assert.That(whole.Experience, Is.EqualTo(4), "A share of 1 is CollectAll.");
            Assert.That(() => all.CollectAll(1.5f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The gate's magnet (docs/67 section 14)
        // ---------------------------------------------------------------------------------------------------------------

        // While the magnet is on, the drops that fall from then on are picked up from its radius - oldest first, the edge
        // included - and those past it lie; a drop already lying as it came on keeps the hero's own reach. Taken away, every
        // drop has the hero's own reach again, and coming on again it pulls only what falls after. A wider gear reach stands.
        [Test]
        public void TheMagnetPullsTheDropsThatFallWhileItIsOn()
        {
            var run = new RunState(1000, 0.5f, 0, 1);
            var drops = new GroundDrops(run);
            Assert.That(drops.MagnetRadius, Is.Zero, "No magnet: every run without the lever.");
            drops.Add(2f, 0f, 1, 0);
            Assert.That(drops.IsPulled(drops.At(0)), Is.False);
            Assert.That(drops.ReachOf(drops.At(0)), Is.EqualTo(DropRule.PickupRadius));
            drops.SetMagnet(DropRule.MagnetRadius);
            drops.Add(-2f, 0f, 2, 1);
            drops.Add(0f, DropRule.MagnetRadius, 4, 0);
            drops.Add(-(DropRule.MagnetRadius + .05f), 0f, 8, 0);
            drops.Add(.9f, 0f, 16, 0);
            Assert.That(drops.IsPulled(drops.At(0)), Is.False, "Lying as the magnet came on.");
            Assert.That(drops.ReachOf(drops.At(0)), Is.EqualTo(DropRule.PickupRadius));
            Assert.That(drops.IsPulled(drops.At(1)), Is.True, "Fallen since.");
            Assert.That(drops.ReachOf(drops.At(1)), Is.EqualTo(DropRule.MagnetRadius));

            var order = new List<int>();
            drops.Collecting += drop => order.Add(drop.Experience);
            Assert.That(drops.CollectNear(0f, 0f), Is.EqualTo(3), "The drops fallen since, within its radius.");
            Assert.That(order, Is.EqualTo(new[] { 2, 4, 16 }), "Oldest first.");
            Assert.That(run.Experience, Is.EqualTo(22));
            Assert.That(run.Gold, Is.EqualTo(1));
            Assert.That(drops.Count, Is.EqualTo(2), "The old drop two units off and the new one past the radius lie.");

            drops.SetMagnet(DropRule.MagnetRadius);
            Assert.That(drops.IsPulled(drops.At(1)), Is.True, "Set again while on, the magnet pulls what it pulled.");
            drops.SetMagnet(0f);
            Assert.That(drops.IsPulled(drops.At(1)), Is.False);
            Assert.That(drops.CollectNear(-(DropRule.MagnetRadius + .05f) + 2f, 0f), Is.Zero, "Taken away: two units off lies again.");
            drops.SetMagnet(DropRule.MagnetRadius);
            Assert.That(drops.IsPulled(drops.At(1)), Is.False, "On again, it pulls only what falls after.");
            drops.Add(5f, 5f, 32, 0);
            Assert.That(drops.IsPulled(drops.At(2)), Is.True);

            drops.SetPickupRadius(DropRule.MagnetRadius + 1f);
            Assert.That(drops.ReachOf(drops.At(2)), Is.EqualTo(DropRule.MagnetRadius + 1f), "A wider gear reach stands.");
            Assert.That(DropRule.MagnetReach(1.12f, 0f), Is.EqualTo(1.12f));
            Assert.That(DropRule.MagnetReach(1f, DropRule.MagnetRadius), Is.EqualTo(DropRule.MagnetRadius));
            Assert.That(() => drops.SetMagnet(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => drops.SetMagnet(float.NaN), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // The proposal carries the magnet; the lever's copy keeps it.
        [Test]
        public void TheProposalCarriesTheGatesMagnet()
        {
            ProgressionLever lever = ProgressionLever.Proposed();
            Assert.That(lever.MagnetRadius, Is.EqualTo(DropRule.MagnetRadius));
            Assert.That(DropRule.MagnetRadius, Is.GreaterThan(DropRule.PickupRadius));
            lever.MagnetRadius = 2f;
            Assert.That(lever.Copy().MagnetRadius, Is.EqualTo(2f));
        }

        // In the simulation the magnet is on while the gate boss stands and nowhere else: on the same seeds the floors play as
        // without it until the gate boss walks out (the level and the drops gathered as it does), and from then on the boss
        // room's kills are gathered through the fight rather than swept at the gate - fewer drops lie for the sweep.
        [Test]
        public void TheGatesMagnetGathersTheBossRoomsDropsAndNothingBefore()
        {
            DescentSimulation.FoundryLevers plain = FoundryCohorts.Levers(AutopilotCohort.Careful, 1, PilotRealism.Typical()).Copy("no magnet");
            plain.Progression = ProgressionLever.Proposed();
            plain.Progression.MagnetRadius = 0f;
            DescentSimulation.FoundryLevers magnet = plain.Copy("magnet");
            magnet.Progression = ProgressionLever.Proposed();
            int sweptPlain = 0, sweptMagnet = 0, gates = 0;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, plain);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, magnet);
                Assert.That(b.LevelAtGate, Is.EqualTo(a.LevelAtGate), $"seed {seed}: the floor is today's up to the gate boss");
                Assert.That(b.ClockAtGate, Is.EqualTo(a.ClockAtGate), $"seed {seed}");
                if (a.Outcome != DescentSimulation.FoundryOutcome.Cleared || b.Outcome != DescentSimulation.FoundryOutcome.Cleared)
                    continue;
                gates++;
                sweptPlain += a.DropsSwept;
                sweptMagnet += b.DropsSwept;
            }
            Assert.That(gates, Is.GreaterThan(0), "A floor 1 cleared.");
            Assert.That(sweptMagnet, Is.LessThan(sweptPlain), "The boss room's drops drift to the hero through the fight.");
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The lever in the simulation
        // ---------------------------------------------------------------------------------------------------------------

        // The accounting alone changes nothing played: the same floors, to the frame.
        [Test]
        public void CountingTheLevelsChangesNothingPlayed()
        {
            DescentSimulation.FoundryLevers plain = FoundryCohorts.Levers(AutopilotCohort.Careful, 2, PilotRealism.Typical());
            DescentSimulation.FoundryLevers counted = plain.Copy("counted");
            counted.CountsProgression = true;
            DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 3, plain);
            DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 3, counted);
            for (; a != null; a = a.NextFloor, b = b.NextFloor)
            {
                Assert.That(b, Is.Not.Null);
                Assert.That(b.Outcome, Is.EqualTo(a.Outcome));
                Assert.That(b.FloorSeconds, Is.EqualTo(a.FloorSeconds));
                Assert.That(b.Level, Is.EqualTo(a.Level));
                Assert.That(b.HordeKills, Is.EqualTo(a.HordeKills));
                Assert.That(b.HeroHealth, Is.EqualTo(a.HeroHealth));
                Assert.That(b.LevelUps, Is.GreaterThan(0), "...and the counted run counted.");
                Assert.That(a.LevelUps, Is.Zero, "The plain run counted nothing.");
            }
            Assert.That(b, Is.Null);
        }

        // The farmer at the last hall before the gate: under today's game the overrun pays nothing, under the lever it pays,
        // so the farmer's minutes past the clock turn into levels.
        [Test]
        public void UnderTheLeverTheFarmersMinutesPastTheClockPay()
        {
            var farmer = new DescentSimulation.ProgressionPilot { Name = "farm-1", FarmHealth = .25f, FarmUntilClock = 390f };
            DescentSimulation.FoundryLevers today = FoundryCohorts.Levers(AutopilotCohort.Careful, 1, PilotRealism.Typical()).Copy("today farmer");
            today.ProgressionPilot = farmer;
            DescentSimulation.FoundryLevers lever = today.Copy("lever farmer");
            lever.Progression = ProgressionLever.Proposed();
            int gainedToday = 0, gainedLever = 0, farmed = 0;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, today);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, lever);
                if (a.FarmToClock < 380f || b.FarmToClock < 380f)
                    continue;
                farmed++;
                gainedToday += a.FarmToLevel - a.FarmFromLevel;
                gainedLever += b.FarmToLevel - b.FarmFromLevel;
                Assert.That(b.FarmFromClock, Is.LessThan(300f), "The farm began before the overrun.");
            }
            Assert.That(farmed, Is.GreaterThan(0), "A farmer stayed past the clock.");
            Assert.That(gainedLever, Is.GreaterThan(gainedToday + farmed), "The lever's overrun pays levels; today's does not.");
        }

        // The no-pickup pilot walks to no drop: it gathers fewer than the cohort it is made of on the same seed.
        [Test]
        public void TheNoPickupPilotGathersLess()
        {
            DescentSimulation.FoundryLevers first = FoundryCohorts.Levers(AutopilotCohort.FirstCard, 1, PilotRealism.Typical());
            DescentSimulation.FoundryLevers none = first.Copy("no-pickup");
            none.ProgressionPilot = new DescentSimulation.ProgressionPilot { Name = "no-pickup", NoPickup = true };
            int a = 0, b = 0;
            foreach (int seed in new[] { 4, 5 })
            {
                a += DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, first).DropsCollected;
                b += DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, none).DropsCollected;
            }
            Assert.That(b, Is.LessThan(a));
        }
    }
}
