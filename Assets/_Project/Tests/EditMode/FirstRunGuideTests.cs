using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The new player's guidance without Unity (development/first-run.txt): FirstRunGuide over scripted runs - one hint at a
    // time, none over a choice, the pause, the boss's reveal or a forged skill's toast, none after it was learned, none for a
    // returning player - its record beside the profile, the first result's pointer and the stop's risk words against the
    // rules they state.
    public sealed class FirstRunGuideTests
    {
        private const string Burst = "ability_forge_burst";
        private const string BurstKey = "skill:ability_forge_burst";
        private const float Frame = 1f / 60f;
        private string _root;

        [SetUp]
        public void MakeFolder() => _root = Path.Combine(Path.GetTempPath(), "cryptforge-first-run-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void RemoveFolder()
        {
            Loc.Override = null;
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        // A run played frame by frame: the script changes the moment by the run's second, and every hint's coming and going is
        // written down with its second.
        private sealed class Played
        {
            public readonly List<string> Log = new List<string>();
            public readonly FirstRunRecord Record;
            public readonly FirstRunGuide Guide;
            private float _second;
            private string _on;

            public Played(FirstRunRecord record, string ability = Burst)
            {
                Record = record;
                Guide = new FirstRunGuide(record, ability);
            }

            public delegate void Script(float second, ref FirstRunMoment now);

            public Played For(float seconds, Script script)
            {
                float until = _second + seconds;
                while (_second < until - Frame / 2)
                {
                    var now = new FirstRunMoment { Delta = Frame, StaminaFraction = 1f, SkillReady = true };
                    script(_second, ref now);
                    int shownBefore = Record.Shown.Count;
                    Guide.Step(now);
                    if (now.Blocked || now.Ended)
                        Assert.That(Guide.IsVisible, Is.False, "nothing at " + _second);
                    Assert.That(Record.Shown.Count - shownBefore, Is.LessThanOrEqualTo(1), "one hint at a time");
                    Assert.That(!Guide.IsVisible || Guide.Current != null, Is.True);
                    string on = Guide.IsVisible ? Guide.Current : null;
                    if (on != _on)
                        Log.Add((on != null ? "+" + on : "-" + _on) + "@" + Math.Round(_second, 1).ToString("0.0", CultureInfo.InvariantCulture));
                    _on = on;
                    _second += Frame;
                }
                return this;
            }
        }

        private static float Walk(float second, float from) => Math.Max(0f, second - from) * 3.5f;

        [Test]
        public void ANewPlayersFirstRunTeachesTheStickThenTheSkill()
        {
            var play = new Played(new FirstRunRecord(true));
            play.For(30f, (float s, ref FirstRunMoment now) =>
            {
                now.Walked = Walk(s, 3f);
                now.EnemyInReach = s > 12f;
                now.SkillUses = s > 14f ? 1 : 0;
            });
            Assert.That(play.Log, Is.EqualTo(new[] { "+move@0.8", "-move@3.6", "+" + BurstKey + "@12.0", "-" + BurstKey + "@14.0" }));
            Assert.That(play.Record.Shown, Is.EqualTo(new[] { FirstRunRecord.Move, BurstKey }));
            Assert.That(play.Record.Learned, Is.EqualTo(new[] { FirstRunRecord.Move, BurstKey }));

            // The next run, the same player: nothing is said again.
            var again = new Played(play.Record);
            again.For(60f, (float s, ref FirstRunMoment now) => now.EnemyInReach = true);
            Assert.That(again.Log, Is.Empty);
        }

        [Test]
        public void NoHintForAPlayerWhoAlreadyDoesIt()
        {
            var play = new Played(new FirstRunRecord(true));
            var marks = new List<FirstRunMark>();
            play.Record.Marked += marks.Add;
            play.For(40f, (float s, ref FirstRunMoment now) =>
            {
                now.Walked = Walk(s, 0f);
                now.EnemyInReach = true;
                now.SkillUses = s > 2f ? 1 : 0;
            });
            Assert.That(play.Log, Is.Empty, "Off at a walk before the line's second: the stick was understood.");
            Assert.That(play.Record.IsShown(BurstKey), Is.False, "The button pressed first: no line for it.");
            Assert.That(marks.Single(m => m.Key == BurstKey).WasShown, Is.False, "Learned alone, and the mark says so.");

            // Walking as the line comes: it still stands long enough to be read as a line, not a flash.
            var slow = new Played(new FirstRunRecord(true), null);
            slow.For(20f, (float s, ref FirstRunMoment now) => now.Walked = Walk(s, .5f));
            Assert.That(slow.Log, Is.EqualTo(new[] { "+move@0.8", "-move@2.0" }));
        }

        [Test]
        public void AReturningPlayerIsToldNothing()
        {
            var play = new Played(new FirstRunRecord(false));
            play.For(60f, (float s, ref FirstRunMoment now) =>
            {
                now.EnemyInReach = true;
                now.StaminaOn = true;
                now.StaminaFraction = 0f;
            });
            Assert.That(play.Log, Is.Empty);
            Assert.That(play.Record.Shown.Count + play.Record.Learned.Count, Is.Zero, "And nothing is written of them.");
            Assert.That(play.Record.SkipsMapChoice, Is.False);
            Assert.That(play.Record.IsOwed(FirstRunRecord.AfterRun), Is.False);
        }

        [Test]
        public void AHintYieldsToEverythingElseOnTheScreenAndKeepsItsTime()
        {
            var play = new Played(new FirstRunRecord(true));
            // The map choice or the arrival before the run: its clock has not begun.
            play.For(5f, (float s, ref FirstRunMoment now) => now.Blocked = true);
            Assert.That(play.Log, Is.Empty);
            // Two seconds on the screen, a level-up of twenty, then the rest of its ten.
            play.For(40f, (float s, ref FirstRunMoment now) => now.Blocked = s >= 7.8f && s < 27.8f);
            Assert.That(play.Log, Is.EqualTo(new[] { "+move@5.8", "-move@7.8", "+move@27.8", "-move@35.8" }));
            Assert.That(play.Record.Shown, Is.EqualTo(new[] { FirstRunRecord.Move }), "Shown once, whatever interrupted it.");
            Assert.That(play.Record.IsLearned(FirstRunRecord.Move), Is.False);
        }

        [Test]
        public void TheRunsEndTakesAHintAwayForGood()
        {
            var play = new Played(new FirstRunRecord(true));
            play.For(20f, (float s, ref FirstRunMoment now) => now.Ended = s >= 3f);
            Assert.That(play.Log, Is.EqualTo(new[] { "+move@0.8", "-move@3.0" }));
            Assert.That(play.Guide.Current, Is.Null);
        }

        // Off in today's game (HeroStamina.CurrentRulesEnabled): the line waits for a build whose bar is on the screen.
        [Test]
        public void TheStaminaLineComesTheFirstTimeTheBarRunsLowAndOnlyWhereThereIsABar()
        {
            Played.Script run = (float s, ref FirstRunMoment now) =>
            {
                now.Walked = Walk(s, 1f);
                now.StaminaFraction = s < 6f ? 1f : s < 10f ? .2f : 1f;
                now.EnemyInReach = true;
            };
            var off = new Played(new FirstRunRecord(true));
            off.For(25f, run);
            Assert.That(off.Log.Any(l => l.Contains("stamina")), Is.False);

            var on = new Played(new FirstRunRecord(true), null);
            on.For(25f, (float s, ref FirstRunMoment now) => { run(s, ref now); now.StaminaOn = true; });
            Assert.That(on.Log.Skip(2), Is.EqualTo(new[] { "+stamina@6.0", "-stamina@10.0" }), "Until the hero has rested.");
            Assert.That(on.Record.IsLearned(FirstRunRecord.Stamina), Is.True);
        }

        // Ten thousand frames of noise: never two lines, never one over a block, each at most once.
        [Test]
        public void NoScriptBreaksTheRules()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var random = new Random(seed);
                var play = new Played(new FirstRunRecord(true));
                bool blocked = false;
                float walked = 0f, stamina = 1f;
                int uses = 0;
                play.For(160f, (float s, ref FirstRunMoment now) =>
                {
                    if (random.Next(90) == 0)
                        blocked = !blocked;
                    walked += random.Next(200) == 0 ? .5f : 0f;
                    stamina = Math.Max(0f, Math.Min(1f, stamina + (float)(random.NextDouble() - .5) * .1f));
                    uses += random.Next(6000) == 0 ? 1 : 0;
                    now.Blocked = blocked;
                    now.Walked = walked;
                    now.StaminaOn = seed % 2 == 0;
                    now.StaminaFraction = stamina;
                    now.EnemyInReach = random.Next(3) == 0;
                    now.SkillReady = random.Next(3) == 0;
                    now.SkillUses = uses;
                });
                Assert.That(play.Record.Shown, Is.Unique, "seed " + seed);
                Assert.That(play.Record.Learned, Is.Unique, "seed " + seed);
            }
        }

        [Test]
        public void AnotherHerosSkillIsIntroducedOnItsOwn()
        {
            FirstRunRecord record = FirstRunRecord.Restore(true, null, 4, 3, new[] { "move", BurstKey }, new[] { "move" });
            var play = new Played(record, "ability_crucible_vent");
            play.For(12f, (float s, ref FirstRunMoment now) => now.EnemyInReach = true);
            Assert.That(play.Log[0], Is.EqualTo("+skill:ability_crucible_vent@5.0"));
            Assert.That(FirstRunRecord.AbilityOf("skill:ability_crucible_vent"), Is.EqualTo("ability_crucible_vent"));
            Assert.That(FirstRunRecord.AbilityOf("move"), Is.Null);
        }

        // ---- The record beside the profile ----

        [Test]
        public void ANewProfilesRecordIsKeptAcrossLaunches()
        {
            var first = new FirstRunStore(_root, true);
            Assert.That(first.Record.SkipsMapChoice, Is.True, "The very first launch starts at once.");
            Assert.That(first.BeginRun(), Is.True);
            first.Record.MarkShown(FirstRunRecord.Move);
            first.Record.MarkLearned(FirstRunRecord.Move);
            first.Record.MarkShown(FirstRunRecord.Move);

            // The profile now exists; and even before it has been saved once, the record goes on.
            foreach (bool profileIsNew in new[] { false, true })
            {
                var second = new FirstRunStore(_root, profileIsNew);
                Assert.That(second.Problems, Is.Empty);
                Assert.That((second.Record.NewPlayer, second.Record.RunsBegun, second.Record.SkipsMapChoice), Is.EqualTo((true, 1, false)),
                    "The map choice from the second run on.");
                Assert.That(second.Record.Shown, Is.EqualTo(new[] { "move" }));
                Assert.That(second.Record.Learned, Is.EqualTo(new[] { "move" }));
            }
        }

        [Test]
        public void AProfileOlderThanTheGuidanceIsAReturningPlayersAndWritesNothing()
        {
            var store = new FirstRunStore(_root, false);
            Assert.That(store.Record.NewPlayer, Is.False);
            store.BeginRun();
            store.Record.MarkShown(FirstRunRecord.Move);
            Assert.That(store.Record.Shown, Is.Empty);
            Assert.That(Directory.Exists(_root), Is.False);
        }

        [Test]
        public void ADamagedRecordSaysNothingRatherThanEverythingAgain()
        {
            var store = new FirstRunStore(_root, true);
            store.BeginRun();
            string path = Path.Combine(_root, FirstRunStore.FileName);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"runsBegun\": 1", "\"runsBegun\": 0"));
            var changed = new FirstRunStore(_root, true);
            Assert.That(changed.Problems.Count, Is.EqualTo(1), "The seal does not hold.");
            Assert.That((changed.Record.NewPlayer, changed.Record.SkipsMapChoice), Is.EqualTo((false, false)));

            // The backup answers for a damaged file.
            var next = new FirstRunStore(_root, false, "new 1");
            next.BeginRun();
            next.Record.MarkShown(FirstRunRecord.Move);
            File.WriteAllText(path, "{");
            Assert.That(new FirstRunStore(_root, false, "new 1").Record.RunsBegun, Is.EqualTo(1));

            // A newer build's record is neither read nor replaced.
            const string newer = "{\"saveVersion\": 2, \"newPlayer\": true}";
            File.WriteAllText(path, newer);
            var older = new FirstRunStore(_root, true, "new 2");
            older.BeginRun();
            older.Record.MarkShown(FirstRunRecord.Move);
            Assert.That(older.Record.NewPlayer, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(newer));
        }

        [Test]
        public void TheReplayTextMakesAnOldProfileANewPlayersOncePerText()
        {
            var one = new FirstRunStore(_root, false, "new 1");
            Assert.That(one.Record.SkipsMapChoice, Is.True);
            one.BeginRun();
            one.Record.MarkShown(FirstRunRecord.Move);
            Assert.That(new FirstRunStore(_root, false, "new 1").Record.IsOwed(FirstRunRecord.Move), Is.False);
            Assert.That(new FirstRunStore(_root, false).Record.IsOwed(FirstRunRecord.Move), Is.False, "\"on\" goes on with the record.");
            var two = new FirstRunStore(_root, false, "new 2");
            Assert.That((two.Record.IsOwed(FirstRunRecord.Move), two.Record.SkipsMapChoice), Is.EqualTo((true, true)));
            two.BeginRun();
            Assert.That(new FirstRunStore(_root, false, "new 2").Record.RunsBegun, Is.EqualTo(1), "The newer revision is read.");
        }

        // ---- The first result's pointer ----

        private static readonly RelicOption Wind = new RelicOption("relic_second_wind", "Second Wind", "{0}", RelicEffect.SecondWind, .3f, .4f, 80);
        private static readonly RelicOption Counter = new RelicOption("relic_counterweight", "Counterweight", "{0}", RelicEffect.CounterStrike, .6f, 0f, 150);

        private static FirstRunAdvice Advice(PlayerProfile profile, string weapon = "weapon_sword") =>
            FirstRunPointer.For(profile, new RelicShop(profile, new[] { Counter, Wind }), new Anvil(profile, () => 7), "hero_vanguard",
                slot => true, weapon);

        [Test]
        public void ThePointerNamesTheForgeOnlyWhenItCanDoSomething()
        {
            Assert.That(Advice(new PlayerProfile()).Step, Is.EqualTo(FirstRunStep.Retry));
            Assert.That(Advice(new PlayerProfile(AnvilTable.GoldCost(1) - 1, null, null, 0)).PointsAtForge, Is.False);

            FirstRunAdvice strike = Advice(new PlayerProfile(AnvilTable.GoldCost(1), null, null, 0));
            Assert.That((strike.Step, strike.Id), Is.EqualTo((FirstRunStep.Strike, "weapon_sword")));
            var untouched = new PlayerProfile(AnvilTable.GoldCost(1), null, null, 0);
            Advice(untouched);
            Assert.That((untouched.Gear.AnvilSeed, untouched.Gear.Weapons.Count), Is.EqualTo((0, 0)), "Looking draws no weapon piece.");

            FirstRunAdvice relic = Advice(new PlayerProfile(80, null, null, 0));
            Assert.That((relic.Step, relic.Id), Is.EqualTo((FirstRunStep.Relic, "relic_second_wind")), "The cheapest it can buy.");

            var profile = new PlayerProfile(0, null, null, 0);
            ItemInstance mail = profile.Gear.AddItem("item_foundry_mail", GearSlot.Armour, UpgradeRarity.Common, null);
            FirstRunAdvice equip = Advice(profile);
            Assert.That((equip.Step, equip.Id), Is.EqualTo((FirstRunStep.Equip, "item_foundry_mail")), "Free, so it needs no gold.");
            profile.Gear.Equip(mail);
            profile.Gear.AddItem("item_foundry_mail", GearSlot.Armour, UpgradeRarity.Common, null);
            Assert.That(Advice(profile).Step, Is.EqualTo(FirstRunStep.Retry), "A second mail with one worn is no news.");

            var skilled = new PlayerProfile(300, new[] { Wind.Id, Counter.Id }, null, 2);
            FirstRunAdvice skill = Advice(skilled);
            Assert.That((skill.Step, skill.Slot), Is.EqualTo((FirstRunStep.Skill, 2)));
        }

        // A weapon already struck: whatever the pointer says, the Anvil takes the gold it promised, and the strike holds.
        [Test]
        public void AStrikeIsPointedAtOnlyWhileItIsCertain()
        {
            var profile = new PlayerProfile(100000, new[] { Wind.Id, Counter.Id }, null, 0);
            var anvil = new Anvil(profile, () => 7);
            ItemInstance sword = anvil.GearForWeapon("weapon_sword");
            bool uncertain = false;
            for (int level = 0; level <= AnvilTable.MaxLevel; level++)
            {
                sword.Level = level;
                AnvilQuote quote = anvil.Quote(sword);
                bool certain = quote.CanStrike && quote.ChancePercent == 100;
                uncertain |= !certain;
                Assert.That(Advice(profile).PointsAtForge, Is.EqualTo(certain), "+" + level);
            }
            Assert.That(uncertain, Is.True, "Some strikes may fail, and the pointer never sends a new player to one.");
        }

        // ---- The stop's words against the rule ----

        [Test]
        public void TheStopsRiskLineIsWhatADeathReallyTakes()
        {
            Loc.Override = Language.English;
            Assert.That(CheckpointRiskText.Line(CheckpointKind.Descend), Does.Contain("what you earn from here").And.Contain("half"));
            Assert.That(CheckpointRiskText.Line(CheckpointKind.Extract), Does.EndWith("nothing"));

            string economy = File.ReadAllText(Path.Combine(LocalisationChecks.Root(), "Assets/_Project/Data/Economy/PrototypeEconomy.asset"));
            float share = float.Parse(Regex.Match(economy, @"_atRiskGoldLoss: ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.That(share, Is.EqualTo(.5f), "\"half\" is written in the words: change them with the economy.");

            // Climb: everything carried is kept, and half of what comes after is lost. Extract: everything is kept.
            var climbed = new RunState(10, share);
            climbed.AddGold(120);
            climbed.SecureGold();
            Assert.That(climbed.UnsecuredGold, Is.Zero, "Nothing carried to the stop stays at risk.");
            climbed.AddGold(40);
            climbed.End(RunOutcome.Defeat);
            Assert.That((climbed.GoldBanked, climbed.GoldLost), Is.EqualTo((140, 20)));
            var left = new RunState(10, share);
            left.AddGold(120);
            left.End(RunOutcome.Extracted);
            Assert.That((left.GoldBanked, left.GoldLost), Is.EqualTo((120, 0)));
        }

        [Test]
        public void TheRiskLineStandsUnderTheCardsOwnWords()
        {
            Loc.Override = Language.English;
            Assert.That(CheckpointRiskText.Under("Bank all 120 gold and end the run", CheckpointKind.Extract, "9EDB9E"),
                Is.EqualTo("Bank all 120 gold and end the run\n<size=26><color=#9EDB9E>At risk: nothing</color></size>"));
        }
    }
}
