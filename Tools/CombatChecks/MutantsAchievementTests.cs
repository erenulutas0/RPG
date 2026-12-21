using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Progression.Achievements;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 70, Progression/Achievements: the catalogue's numbers against docs/76 section 2's table, and the engine's
    // edges, each stated as a rule.
    public sealed class MutantsAchievementTests
    {
        private const string Vanguard = AchievementCatalogue.Vanguard;
        private const string Ilya = AchievementCatalogue.Ilya;
        private const string Nix = AchievementCatalogue.Nix;
        private const string Orr = AchievementCatalogue.Orr;
        private const string Tess = AchievementCatalogue.Tess;

        // One run's events for one hero, numbered as they are made.
        private sealed class Run
        {
            public readonly AchievementEngine Engine;
            private readonly string _hero;
            private readonly string _id;
            private long _sequence;

            public Run(string hero, AchievementEngine engine = null, string id = "r1")
            {
                Engine = engine ?? new AchievementEngine(AchievementCatalogue.All());
                _hero = hero;
                _id = id;
            }

            public Run Do(string kind, string subject = null, long ms = 0, string target = null, string group = null, long value = 0,
                string floor = AchievementCatalogue.Foundry, params string[] tags)
            {
                Engine.Feed(new AchievementEvent(kind, _id, ++_sequence, ms, _hero, floor, subject, target, group, value, tags));
                return this;
            }

            public bool Has(string id) => Engine.IsGranted(id);
        }

        // docs/76 section 2: how the number of a condition is reached.
        private enum By
        {
            // One event of that value.
            Value,
            // That many events in the run, and in one cast.
            Events,
            InOneCast,
            // That many different foes in the run, and in one cast; the same foe again counts for nothing.
            Foes,
            FoesInOneCast,
            // Values that sum to it in the run, and in one cast.
            Total,
            TotalInOneCast
        }

        private static IEnumerable<TestCaseData> Numbers()
        {
            TestCaseData Row(string id, string hero, long n, By by, string kind, string subject = null, params string[] tags) =>
                new TestCaseData(id, hero, n, by, kind, subject, tags).SetName("DocsSeventySixsNumberIsTheLeastThatEarns(" + id + ")");

            yield return Row("ach_vanguard_first_shift", Vanguard, 60, By.Value, AchievementEvents.Survived);
            yield return Row("ach_vanguard_proper_form", Vanguard, 20, By.Events, AchievementEvents.EnemyKilled, null, "by_sword");
            yield return Row("ach_vanguard_hammer_time", Vanguard, 5, By.FoesInOneCast, AchievementEvents.EnemyHit, "ability_forge_burst");
            yield return Row("ach_vanguard_hard_as_iron", Vanguard, 5, By.Value, AchievementCatalogue.UpgradeSelected, "upgrade_armor");
            yield return Row("ach_vanguard_hold_the_door", Vanguard, 12, By.Value, AchievementCatalogue.Crowded, null, "eight");
            yield return Row("ach_vanguard_iron_resolve", Vanguard, 40, By.TotalInOneCast, AchievementEvents.DamageMitigated, "ability_iron_resolve");
            yield return Row("ach_ilya_a_spark_of_trouble", Ilya, 10, By.Foes, AchievementEvents.StatusApplied, "burn");
            yield return Row("ach_ilya_ash_to_ash", Ilya, 3, By.Events, AchievementEvents.EnemyKilled, null, "by_burn");
            yield return Row("ach_ilya_a_little_venting", Ilya, 5, By.FoesInOneCast, AchievementEvents.EnemyHit, "ability_crucible_vent", "burning");
            yield return Row("ach_ilya_kindling_chain", Ilya, 4, By.FoesInOneCast, AchievementEvents.StatusApplied, "burn", "spread");
            yield return Row("ach_ilya_controlled_combustion", Ilya, 10, By.InOneCast, AchievementEvents.EnemyKilled, null, "by_vent");
            yield return Row("ach_nix_keep_moving", Nix, 150, By.Value, AchievementCatalogue.Unharmed);
            yield return Row("ach_nix_bleeding_edge", Nix, 5, By.Events, AchievementEvents.EnemyKilled, null, "bleeding");
            yield return Row("ach_nix_pinpoint", Nix, 10, By.InOneCast, AchievementEvents.EnemyHit, null, "crit", "elite");
            yield return Row("ach_orr_built_to_stay", Orr, 90, By.Value, AchievementEvents.Survived);
            yield return Row("ach_orr_a_proper_shield", Orr, 100, By.Total, AchievementEvents.DamageMitigated);
            yield return Row("ach_orr_not_a_doorstop", Orr, 5, By.Events, AchievementEvents.EnemyKilled, null, "by_retort");
            yield return Row("ach_orr_a_wall_with_feelings", Orr, 8, By.Value, AchievementCatalogue.Crowded, null, "ten", "light_loss");
            yield return Row("ach_orr_someone_to_protect", Orr, 150, By.TotalInOneCast, AchievementEvents.DamageMitigated, "ability_molten_guard");
            yield return Row("ach_tess_jump_start", Tess, 5, By.Foes, AchievementEvents.EnemyHit, null, "arc");
            yield return Row("ach_tess_a_closed_circuit", Tess, 4, By.FoesInOneCast, AchievementEvents.EnemyHit, null, "arc");
            yield return Row("ach_tess_over_my_head", Tess, 20, By.InOneCast, AchievementEvents.EnemyHit, null, "during_overclock");
            yield return Row("ach_tess_anchor_point", Tess, 3, By.FoesInOneCast, AchievementEvents.EnemyHit, "ability_coil_anchor");
            yield return Row("ach_tess_no_loose_ends", Tess, 6, By.Events, AchievementEvents.EnemyKilled, null, "by_arc");
            yield return Row("ach_tess_not_in_the_manual", Tess, 8, By.FoesInOneCast, AchievementEvents.EnemyHit, null, "shell");
            yield return Row("ach_hot_potato", Vanguard, 5, By.Value, AchievementEvents.HazardResolved, "pit");
            yield return Row("ach_what_could_go_wrong", Vanguard, 2, By.Events, AchievementEvents.AltarTaken);
            yield return Row("ach_another_tomorrow", Vanguard, 45, By.Value, AchievementEvents.ExtractCompleted, "swarm");
        }

        // docs/76 section 2's number earns, and one less does not.
        [TestCaseSource(nameof(Numbers))]
        public void DocsSeventySixsNumberIsTheLeastThatEarns(string id, string hero, long n, object how, string kind, string subject, string[] tags)
        {
            var by = (By)how;
            bool Earned(long count)
            {
                var run = new Run(hero);
                if (by == By.Value)
                    return run.Do(kind, subject, group: "g", value: count, tags: tags).Has(id);
                if (by == By.Total || by == By.TotalInOneCast)
                    return run.Do(kind, subject, group: "g1", value: count - 1, tags: tags)
                        .Do(kind, subject, group: by == By.Total ? "g2" : "g1", value: 1, tags: tags).Has(id);
                bool oneCast = by == By.InOneCast || by == By.FoesInOneCast, foes = by == By.Foes || by == By.FoesInOneCast;
                for (int i = 0; i < count; i++)
                    run.Do(kind, subject, target: "foe" + i, group: oneCast ? "g" : "g" + i, tags: tags);
                // More of what does not count: the same foe again, another cast's one.
                for (int i = 0; i < 3 && count < n; i++)
                {
                    if (foes)
                        run.Do(kind, subject, target: "foe0", group: "g", tags: tags);
                    if (oneCast)
                        run.Do(kind, subject, target: "other" + i, group: "h" + i, tags: tags);
                }
                return run.Has(id);
            }

            Assert.That(Earned(n - 1), Is.False, $"{n - 1} of {n}");
            Assert.That(Earned(n), Is.True, $"{n}");
        }

        // docs/76 section 2's times: the last event may come as long after the first as the document says, not a millisecond more.
        [Test]
        public void TheWindowsAreTheDocumentsToTheMillisecond()
        {
            bool Burns(string id, string hero, string tag, int kills, long over) =>
                Enumerable.Range(0, kills).Aggregate(new Run(hero), (run, i) =>
                    run.Do(AchievementEvents.EnemyKilled, ms: 1000 + (i == kills - 1 ? over : 0), tags: tag)).Has(id);
            Assert.That(Burns("ach_ilya_ash_to_ash", Ilya, "by_burn", 3, 4000), Is.True);
            Assert.That(Burns("ach_ilya_ash_to_ash", Ilya, "by_burn", 3, 4001), Is.False);
            Assert.That(Burns("ach_nix_bleeding_edge", Nix, "bleeding", 5, 6000), Is.True);
            Assert.That(Burns("ach_nix_bleeding_edge", Nix, "bleeding", 5, 6001), Is.False);

            bool Lightning(long after) => new Run(Tess).Do(AchievementEvents.AbilityCast, "ability_coil_anchor", 1000)
                .Do(AchievementEvents.EnemyKilled, ms: 1000 + after, tags: "elite").Has("ach_tess_lightning_rod");
            Assert.That(Lightning(5000), Is.True);
            Assert.That(Lightning(5001), Is.False);

            // Out of the pit's band, then three burn kills in two seconds: both within the last kill's two seconds.
            bool Footwork(long dodge, long first, int kills = 3)
            {
                Run run = new Run(Ilya).Do(AchievementCatalogue.PitDodged, ms: dodge);
                for (int i = 0; i < kills; i++)
                    run.Do(AchievementEvents.EnemyKilled, ms: i == kills - 1 ? 5000 : first, tags: "by_burn");
                return run.Has("ach_ilya_hot_footwork");
            }

            Assert.That(Footwork(3000, 3000), Is.True);
            Assert.That(Footwork(2999, 3000), Is.False, "the dodge too long ago");
            Assert.That(Footwork(2900, 2999), Is.False, "the first kills too long ago");
            Assert.That(Footwork(3000, 3000, 2), Is.False, "two kills");
        }

        // The conditions of more than one part: each part alone does not earn.
        [Test]
        public void EveryPartOfACompoundConditionIsNeeded()
        {
            Run Swords(int before, int after)
            {
                var run = new Run(Vanguard);
                for (int i = 0; i < before; i++)
                    run.Do(AchievementEvents.EnemyKilled, tags: "by_sword");
                run.Do(AchievementEvents.AbilityCast, "ability_forge_burst");
                for (int i = 0; i < after; i++)
                    run.Do(AchievementEvents.EnemyKilled, tags: "by_sword");
                return run;
            }

            Assert.That(Swords(20, 0).Has("ach_vanguard_proper_form"), Is.True);
            Assert.That(Swords(19, 5).Has("ach_vanguard_proper_form"), Is.False, "a skill cast before the twentieth");

            Run Pit(int felled, bool burnt)
            {
                Run run = new Run(Ilya).Do(AchievementEvents.HazardResolved, "pit", group: "a", value: felled - 2)
                    .Do(AchievementEvents.HazardResolved, "pit", group: "b", value: 2);
                if (burnt)
                    run.Do(AchievementEvents.PlayerDamaged, "pit", tags: "hazard");
                return run.Do(AchievementEvents.FloorCompleted, AchievementCatalogue.Foundry);
            }

            Assert.That(Pit(5, false).Has("ach_ilya_no_fuel_wasted"), Is.True, "two eruptions' five");
            Assert.That(Pit(4, false).Has("ach_ilya_no_fuel_wasted"), Is.False);
            Assert.That(Pit(5, true).Has("ach_ilya_no_fuel_wasted"), Is.False);

            Run Slams(int held)
            {
                var run = new Run(Orr);
                for (int i = 0; i < held; i++)
                    run.Do(AchievementCatalogue.SlamHit, AchievementCatalogue.Warden, tags: "during_molten_guard");
                run.Do(AchievementCatalogue.SlamHit, AchievementCatalogue.Warden);
                return run.Do(AchievementEvents.BossKilled, AchievementCatalogue.Warden);
            }

            Assert.That(Slams(3).Has("ach_orr_the_whole_weight"), Is.True);
            Assert.That(Slams(2).Has("ach_orr_the_whole_weight"), Is.False, "the third not under the Guard");

            Run Altars(int altars, int floors)
            {
                var run = new Run(Vanguard);
                for (int i = 0; i < Math.Max(altars, floors); i++)
                {
                    if (i > 0)
                        run.Do(AchievementEvents.FloorEntered, floor: "floor" + i);
                    if (i < altars)
                        run.Do(AchievementEvents.AltarTaken, floor: "floor" + i);
                    if (i < floors)
                        run.Do(AchievementEvents.FloorCompleted, floor: "floor" + i);
                }
                return run.Do(AchievementEvents.ExtractCompleted, "gate");
            }

            Assert.That(Altars(3, 3).Has("ach_double_or_nothing"), Is.True);
            Assert.That(Altars(2, 3).Has("ach_double_or_nothing"), Is.False);
            Assert.That(Altars(0, 2).Has("ach_the_unpaid_debt"), Is.True);
            Assert.That(Altars(0, 1).Has("ach_the_unpaid_debt"), Is.False, "one floor cleared");
            Assert.That(Altars(1, 2).Has("ach_the_unpaid_debt"), Is.False, "an altar taken");

            Run Escapes(bool escaped, bool hurt)
            {
                var run = new Run(Tess);
                if (escaped)
                    run.Do(AchievementCatalogue.HazardEscaped, "bell");
                if (hurt)
                    run.Do(AchievementEvents.PlayerDamaged, tags: "hazard");
                return run.Do(AchievementEvents.FloorCompleted);
            }

            Assert.That(Escapes(true, false).Has("ach_tess_grounded"), Is.True);
            Assert.That(Escapes(false, false).Has("ach_tess_grounded"), Is.False);
            Assert.That(Escapes(true, true).Has("ach_tess_grounded"), Is.False);

            // Nothing taken, nothing struck, nothing opened: one is too many.
            Run Before(string hero, string kind, string subject, string tag, string ending, string endingSubject, string endingTag)
            {
                var run = new Run(hero);
                if (kind != null)
                    run.Do(kind, subject, tags: tag == null ? new string[0] : new[] { tag });
                return run.Do(ending, endingSubject, tags: endingTag == null ? new string[0] : new[] { endingTag });
            }

            void NoneMay(string id, string hero, string kind, string subject, string tag, string ending, string endingSubject, string endingTag = null)
            {
                Assert.That(Before(hero, null, null, null, ending, endingSubject, endingTag).Has(id), Is.True, id);
                Assert.That(Before(hero, kind, subject, tag, ending, endingSubject, endingTag).Has(id), Is.False, id);
            }

            string cleared = AchievementEvents.FloorCompleted, felled = AchievementEvents.BossKilled;
            NoneMay("ach_vanguard_no_easy_debt", Vanguard, AchievementEvents.AltarTaken, null, null, cleared, AchievementCatalogue.Foundry);
            NoneMay("ach_a_quiet_bell", Vanguard, AchievementEvents.AltarTaken, null, null, cleared, null);
            NoneMay("ach_orr_patient_stone", Orr, AchievementEvents.AbilityCast, "ability_molten_guard", null, cleared, AchievementCatalogue.Foundry);
            NoneMay("ach_found_not_bought", Vanguard, AchievementEvents.ChestOpened, null, null, felled, null);
            NoneMay("ach_vanguard_the_unbroken_watch", Vanguard, AchievementEvents.PlayerDamaged, null, "boss", felled, AchievementCatalogue.Warden,
                AchievementCatalogue.HarmRead);
            NoneMay("ach_nix_never_there", Nix, AchievementCatalogue.SlamHit, AchievementCatalogue.Warden, null, felled, AchievementCatalogue.Warden,
                AchievementCatalogue.HarmRead);
        }

        private static AchievementEngine One(AchievementDefinition d, AchievementSave save = null) => new AchievementEngine(new[] { d }, save);

        private static AchievementDefinition Counting(CounterScope scope, Aggregation aggregation, Comparison comparison, long threshold,
            string[] noTags = null) => new AchievementDefinition
        {
            Id = "ach_test", Trigger = new EventFilter { Kind = "end" },
            Counters = new[]
            {
                new CounterSpec
                {
                    Name = "c", Scope = scope, Aggregation = aggregation, Filter = new EventFilter { Kind = "it", NoTags = noTags ?? new string[0] }
                }
            },
            Checks = new[] { new Check { Counter = "c", Comparison = comparison, Threshold = threshold } }
        };

        [Test]
        public void TheThreeComparisonsMeetAtTheThreshold()
        {
            var expected = new Dictionary<Comparison, bool[]>
            {
                [Comparison.AtLeast] = new[] { false, true, true },
                [Comparison.AtMost] = new[] { true, true, false },
                [Comparison.Exactly] = new[] { false, true, false }
            };
            foreach (KeyValuePair<Comparison, bool[]> kv in expected)
                Assert.That(new long[] { 4, 5, 6 }.Select(v => new Check { Comparison = kv.Key, Threshold = 5 }.Holds(v)), Is.EqualTo(kv.Value), kv.Key.ToString());
        }

        [Test]
        public void AnExcludedTagKeepsAnEventOut()
        {
            Run run = new Run(null, One(Counting(CounterScope.Run, Aggregation.Count, Comparison.AtLeast, 1, new[] { "bad" })));
            Assert.That(run.Do("it", tags: new[] { "good", "bad" }).Do("end").Has("ach_test"), Is.False);
            Assert.That(run.Do("it", tags: "good").Do("end").Has("ach_test"), Is.True);
        }

        // An event with no foe named is no foe, and the largest value of a run is not its last.
        [Test]
        public void DistinctNeedsATargetAndMaxKeepsTheLargest()
        {
            Assert.That(new Run(null, One(Counting(CounterScope.Run, Aggregation.Distinct, Comparison.Exactly, 1))).Do("it").Do("it", target: "a").Do("end").Has("ach_test"));
            Assert.That(new Run(null, One(Counting(CounterScope.Run, Aggregation.Max, Comparison.Exactly, 7))).Do("it", value: 7).Do("it", value: 2).Do("end").Has("ach_test"));
        }

        // The section's lifetime numbers go on where they were; a damaged one (negative, nameless) is left out.
        [Test]
        public void ALifetimeCountGoesOnAcrossRunsAndSaves()
        {
            AchievementDefinition thrice = Counting(CounterScope.Lifetime, Aggregation.Count, Comparison.AtLeast, 3);
            Run first = new Run(null, One(thrice)).Do("it").Do("it").Do("end");
            Assert.That(first.Has("ach_test"), Is.False);
            AchievementSave save = first.Engine.Save();
            Assert.That(save.lifetime.Single().value, Is.EqualTo(2));
            Assert.That(new Run(null, One(thrice, save), "r2").Do("it").Do("end").Has("ach_test"), Is.True);

            save.lifetime[0].value = 0;
            Assert.That(One(thrice, save).Save().lifetime.Single().value, Is.EqualTo(0), "none yet is a number too");
            save.lifetime = new[] { new AchievementSave.LifetimeEntry { key = save.lifetime[0].key, value = -4 }, null, new AchievementSave.LifetimeEntry { value = 9 } };
            AchievementEngine damaged = One(thrice, save);
            Assert.That(damaged.Save().lifetime, Is.Empty);
            Assert.That(One(thrice, new AchievementSave { granted = null, lifetime = null, seen = null }).Granted, Is.Empty);
            Assert.That(new AchievementSave { version = 0 }.IsReadable, Is.False);
        }

        [Test]
        public void ADefinitionThatCannotWorkIsRefused()
        {
            AchievementDefinition good = Counting(CounterScope.Run, Aggregation.Count, Comparison.AtLeast, 1);
            Assert.That(() => new AchievementEngine(new[] { good, Counting(CounterScope.Run, Aggregation.Sum, Comparison.AtLeast, 1) }), Throws.ArgumentException, "one id twice");
            Assert.That(() => One(new AchievementDefinition { Id = "", Trigger = good.Trigger }), Throws.ArgumentException);
            Assert.That(() => One(new AchievementDefinition { Id = "a" }), Throws.ArgumentException, "no trigger");
            Assert.That(() => One(new AchievementDefinition { Id = "a", Trigger = good.Trigger, Checks = good.Checks }), Throws.ArgumentException, "a check of no counter");
        }

        [Test]
        public void APrerequisiteComesFirst()
        {
            var first = new AchievementDefinition { Id = "first", Trigger = new EventFilter { Kind = "a" } };
            var second = new AchievementDefinition { Id = "second", Trigger = new EventFilter { Kind = "b" }, Prerequisites = new[] { "first" } };
            Run run = new Run(null, new AchievementEngine(new[] { second, first })).Do("b");
            Assert.That(run.Has("second"), Is.False);
            Assert.That(run.Do("a").Do("b").Has("second"), Is.True);
        }

        // The feed (docs/73 task 50): what a run did, as the events the engine reads.
        [Test]
        public void TheFeedWritesTheRunInOrder()
        {
            var events = new List<AchievementEvent>();
            var feed = new AchievementRunFeed("r", Vanguard, true, e => events.Add(e));
            feed.Started(5);
            feed.EnteredFloor(2, AchievementCatalogue.Vaults, 100);
            feed.Erupted(4, true, 90);
            feed.Erupted(-1, false, 200);
            feed.Survived(66.9999, 300);
            feed.Survived(66.99, 300);
            feed.Survived(-1, 300);
            feed.Survived(double.NaN, 300);
            feed.Extracted(true, 400);
            feed.Extracted(false, 400);
            feed.Ended(true, 500);
            feed.Ended(false, 500);
            Assert.That(events.Select(e => e.Sequence), Is.EqualTo(Enumerable.Range(1, events.Count).Select(i => (long)i)), "numbered from 1");
            Assert.That(feed.Sequence, Is.EqualTo(events.Count));
            Assert.That((feed.Floor, feed.FloorId), Is.EqualTo((2, AchievementCatalogue.Vaults)));
            Assert.That(events.Take(5).Select(e => e.GameMs), Is.EqualTo(new long[] { 5, 100, 100, 100, 200 }), "the clock never runs back");
            AchievementEvent[] spills = events.Where(e => e.Kind == AchievementEvents.HazardResolved).ToArray();
            Assert.That(spills.Select(e => (e.Group, e.Value)), Is.EqualTo(new[] { ("pit1", 4L), ("pit2", 0L) }));
            Assert.That(events.Count(e => e.Kind == AchievementEvents.PlayerDamaged && e.Subject == "pit" && e.HasTag("hazard")), Is.EqualTo(1));
            Assert.That(events.Where(e => e.Kind == AchievementEvents.Survived).Select(e => e.Value), Is.EqualTo(new long[] { 67, 66, 0, 0 }));
            Assert.That(events.Where(e => e.Kind == AchievementEvents.ExtractCompleted).Select(e => string.Join("+", e.Tags)),
                Is.EqualTo(new[] { "relic+under_quarter", "relic" }));
            Assert.That(events.Where(e => e.Kind == AchievementEvents.RunEnded).Select(e => e.Subject), Is.EqualTo(new[] { "death", "end" }));

            var bare = new List<AchievementEvent>();
            var without = new AchievementRunFeed("r", Nix, false, e => bare.Add(e));
            without.Extracted(true, 1);
            without.Extracted(false, 2);
            Assert.That(bare.Select(e => string.Join("+", e.Tags)), Is.EqualTo(new[] { "under_quarter", "" }));
        }
    }
}
