using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Progression.Achievements;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/76 (task 28): the achievements' engine. docs/44 section 7.4's design tests, and the property that order and
    // repetition of events never grant twice - over random event streams.
    public sealed class AchievementTests
    {
        private static AchievementEvent E(string kind, long seq, long ms = 0, string run = "r1", string hero = AchievementCatalogue.Vanguard,
            string floor = AchievementCatalogue.Foundry, string subject = null, string target = null, string group = null, long value = 0,
            params string[] tags) =>
            new AchievementEvent(kind, run, seq, ms, hero, floor, subject, target, group, value, tags);

        [Test]
        public void TheCatalogueHoldsTheSixtyThatCanWork()
        {
            List<AchievementDefinition> all = AchievementCatalogue.All();
            Assert.That(all, Has.Count.EqualTo(60));
            Assert.That(all.Select(a => a.Id).Distinct().Count(), Is.EqualTo(60));
            Assert.That(() => new AchievementEngine(all), Throws.Nothing);
            Assert.That(all.Where(a => a.HeroId == "hero_sanguine"), Is.Empty, "Serel is not in the game");
        }

        // docs/44 7.4 (1): hitting the same enemy five times is not "hit five enemies"; five in one cast is.
        [Test]
        public void FiveHitsOnOneEnemyAreNotFiveEnemies()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            long seq = 0;
            for (int i = 0; i < 5; i++)
                engine.Feed(E(AchievementEvents.EnemyHit, ++seq, subject: "ability_forge_burst", target: "grunt#1", group: "cast1"));
            Assert.That(engine.IsGranted("ach_vanguard_hammer_time"), Is.False);
            for (int i = 0; i < 4; i++)
                engine.Feed(E(AchievementEvents.EnemyHit, ++seq, subject: "ability_forge_burst", target: "grunt#" + (10 + i), group: "cast2"));
            Assert.That(engine.IsGranted("ach_vanguard_hammer_time"), Is.False, "four in one cast");
            List<string> granted = engine.Feed(E(AchievementEvents.EnemyHit, ++seq, subject: "ability_forge_burst", target: "grunt#20", group: "cast2"));
            Assert.That(granted, Does.Contain("ach_vanguard_hammer_time"));
        }

        // Task 38: hits with no cast named never add up to "in one cast" - five Forge Burst hits on five foes spread over
        // three casts, as the scene sends them today (no cast id on a hit), grant nothing.
        [Test]
        public void HitsWithNoCastNamedAreNeverOneCast()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            long seq = 0;
            for (int i = 0; i < 5; i++)
            {
                if (i % 2 == 0)
                    engine.Feed(E(AchievementEvents.AbilityCast, ++seq, subject: "ability_forge_burst"));
                engine.Feed(E(AchievementEvents.EnemyHit, ++seq, subject: "ability_forge_burst", target: "grunt#" + i));
            }
            Assert.That(engine.IsGranted("ach_vanguard_hammer_time"), Is.False);
        }

        // docs/44 7.4 (2): one eruption felling six grants; three and two in two eruptions do not.
        [Test]
        public void OneEruptionNotTwo()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            engine.Feed(E(AchievementEvents.HazardResolved, 1, subject: "pit", group: "eruption1", value: 3));
            engine.Feed(E(AchievementEvents.HazardResolved, 2, subject: "pit", group: "eruption2", value: 2));
            Assert.That(engine.IsGranted("ach_hot_potato"), Is.False);
            engine.Feed(E(AchievementEvents.HazardResolved, 3, subject: "pit", group: "eruption3", value: 6));
            Assert.That(engine.IsGranted("ach_hot_potato"), Is.True);
        }

        // A sliding window reads game time: three burn kills within 4 s grants, spread over 5 s does not.
        [Test]
        public void AWindowIsGameTime()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            string ilya = AchievementCatalogue.Ilya;
            engine.Feed(E(AchievementEvents.EnemyKilled, 1, 0, hero: ilya, tags: "by_burn"));
            engine.Feed(E(AchievementEvents.EnemyKilled, 2, 2500, hero: ilya, tags: "by_burn"));
            engine.Feed(E(AchievementEvents.EnemyKilled, 3, 5000, hero: ilya, tags: "by_burn"));
            Assert.That(engine.IsGranted("ach_ilya_ash_to_ash"), Is.False);
            engine.Feed(E(AchievementEvents.EnemyKilled, 4, 6000, hero: ilya, tags: "by_burn"));
            Assert.That(engine.IsGranted("ach_ilya_ash_to_ash"), Is.True);
        }

        // A run's counters are the run's; the lifetime's stay; a floor's go with the floor.
        [Test]
        public void ScopesEndWhereTheyShould()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            engine.Feed(E(AchievementEvents.FloorEntered, 2, floor: AchievementCatalogue.Vaults, subject: AchievementCatalogue.Vaults));
            engine.Feed(E(AchievementEvents.AltarTaken, 3, floor: AchievementCatalogue.Vaults));
            Assert.That(engine.IsGranted("ach_what_could_go_wrong"), Is.False, "one altar on each floor is not two on one");
            engine.Feed(E(AchievementEvents.RunEnded, 4, subject: "death"));
            engine.Feed(E(AchievementCatalogue.AnvilOpened, 1, run: "r2"));
            Assert.That(engine.IsGranted("ach_the_furnace_remembers"), Is.True, "the death counted across runs");
        }

        // The property: over random streams, nothing is granted twice; repeating events (a retry, a replay, a duplicated
        // delivery) never changes what is granted; reordered events grant what the ones kept grant in order; and an engine restored from its save, fed the same events again, grants
        // nothing new.
        [Test]
        public void OrderAndRepetitionNeverGrantTwice()
        {
            List<AchievementDefinition> catalogue = AchievementCatalogue.All();
            // Every (kind, subject, tags) the catalogue reads, so random streams reach its conditions.
            var shapes = catalogue.SelectMany(d => new[] { d.Trigger }.Concat(d.Counters.Select(c => c.Filter)))
                .Select(f => (f.Kind, f.Subject, f.AllTags)).Distinct().ToArray();
            string[] heroes = { AchievementCatalogue.Vanguard, AchievementCatalogue.Ilya, AchievementCatalogue.Nix, AchievementCatalogue.Orr, AchievementCatalogue.Tess };
            string[] floors = { AchievementCatalogue.Foundry, AchievementCatalogue.Vaults };
            int grantedSomewhere = 0, dropped = 0, droppedLeft = 0;
            for (int trial = 0; trial < 200; trial++)
            {
                var random = new Random(trial);
                var stream = new List<AchievementEvent>();
                for (int run = 0; run < 3; run++)
                {
                    string runId = $"t{trial}-r{run}";
                    string hero = heroes[random.Next(heroes.Length)];
                    long seq = 0, ms = 0;
                    for (int i = 0; i < 400; i++)
                    {
                        var shape = shapes[random.Next(shapes.Length)];
                        string floor = floors[random.Next(floors.Length)];
                        ms += random.Next(0, 1500);
                        stream.Add(new AchievementEvent(shape.Kind, runId, ++seq, ms, hero, floor, shape.Subject ?? floor,
                            "foe" + random.Next(12), "g" + random.Next(4), random.Next(0, 200), shape.AllTags));
                    }
                }
                var once = new AchievementEngine(catalogue);
                var seen = new List<string>();
                var bests = new Dictionary<string, long>();
                foreach (AchievementEvent e in stream)
                {
                    foreach (string id in once.Feed(e))
                    {
                        seen.Add(id);
                        Assert.That(once.GrantedInRun(id), Is.EqualTo(once.RunNumber), $"trial {trial}: {id}");
                        // A grant means its first at-least check held, so the best has reached the threshold.
                        if (once.TryProgress(id, out long reached, out long needed))
                            Assert.That(reached, Is.GreaterThanOrEqualTo(needed), $"trial {trial}: {id} granted below its threshold");
                    }
                    foreach (AchievementDefinition d in catalogue)
                    {
                        if (!once.TryProgress(d.Id, out long best, out _))
                            continue;
                        bests.TryGetValue(d.Id, out long before);
                        if (best < before)
                            Assert.Fail($"trial {trial}: {d.Id}'s best fell from {before} to {best}");
                        bests[d.Id] = best;
                    }
                }
                Assert.That(once.RunNumber, Is.EqualTo(3), "three runs");
                Assert.That(seen.Count, Is.EqualTo(seen.Distinct().Count()), $"trial {trial}: granted twice");

                // The same stream with repeats: every event again, some delivered late (after later ones of its run).
                var noisy = new List<AchievementEvent>();
                foreach (AchievementEvent e in stream)
                {
                    noisy.Add(e);
                    if (random.Next(3) == 0)
                        noisy.Add(e);
                    if (random.Next(10) == 0 && noisy.Count > 5)
                        noisy.Add(noisy[noisy.Count - 5]);
                }
                var twice = new AchievementEngine(catalogue);
                var seenTwice = new List<string>();
                foreach (AchievementEvent e in noisy)
                    seenTwice.AddRange(twice.Feed(e));
                Assert.That(seenTwice.Count, Is.EqualTo(seenTwice.Distinct().Count()), $"trial {trial}: granted twice with repeats");
                Assert.That(seenTwice.OrderBy(x => x), Is.EqualTo(seen.OrderBy(x => x)), $"trial {trial}: repeats changed what was granted");

                // A true reorder (task 43): neighbours of a run swapped, and a run's last event swapped with the next run's
                // first. An event that comes after a later one of its run, or after its run was left, is dropped: the engine
                // grants exactly what the events it keeps grant in order, and nothing twice.
                var arrived = new List<AchievementEvent>(stream);
                for (int i = 0; i + 1 < arrived.Count; i++)
                {
                    bool boundary = arrived[i].RunId != arrived[i + 1].RunId;
                    if (boundary ? random.Next(2) == 0 : random.Next(8) == 0)
                    {
                        (arrived[i], arrived[i + 1]) = (arrived[i + 1], arrived[i]);
                        i++;
                    }
                }
                var kept = new List<AchievementEvent>();
                var lastOfRun = new Dictionary<string, long>();
                string current = null;
                foreach (AchievementEvent e in arrived)
                {
                    bool left = lastOfRun.ContainsKey(e.RunId) && e.RunId != current;
                    if (left || (lastOfRun.TryGetValue(e.RunId, out long last) && e.Sequence <= last))
                    {
                        dropped += left ? 0 : 1;
                        droppedLeft += left ? 1 : 0;
                        continue;
                    }
                    lastOfRun[e.RunId] = e.Sequence;
                    current = e.RunId;
                    kept.Add(e);
                }
                var reordered = new AchievementEngine(catalogue);
                var seenReordered = new List<string>();
                foreach (AchievementEvent e in arrived)
                    seenReordered.AddRange(reordered.Feed(e));
                var inOrder = new AchievementEngine(catalogue);
                var seenKept = new List<string>();
                foreach (AchievementEvent e in kept)
                    seenKept.AddRange(inOrder.Feed(e));
                Assert.That(seenReordered.Count, Is.EqualTo(seenReordered.Distinct().Count()), $"trial {trial}: granted twice reordered");
                Assert.That(seenReordered, Is.EqualTo(seenKept), $"trial {trial}: a dropped event changed what was granted");

                // Saved and restored, then fed it all again: nothing new.
                var restored = new AchievementEngine(catalogue, once.Save());
                foreach (AchievementDefinition d in catalogue)
                {
                    bool has = once.TryProgress(d.Id, out long best, out long threshold);
                    Assert.That(restored.TryProgress(d.Id, out long back, out long backThreshold), Is.EqualTo(has));
                    Assert.That((back, backThreshold), Is.EqualTo((best, threshold)), $"trial {trial}: {d.Id}'s best after a reload");
                    Assert.That(restored.GrantedInRun(d.Id), Is.EqualTo(once.GrantedInRun(d.Id)));
                }
                foreach (AchievementEvent e in stream)
                    Assert.That(restored.Feed(e).Where(id => once.IsGranted(id)), Is.Empty, $"trial {trial}: granted again after a reload");
                grantedSomewhere += seen.Count;
            }
            Assert.That(grantedSomewhere, Is.GreaterThan(200), "the random streams reach the conditions");
            Assert.That(dropped, Is.GreaterThan(1000), "late events within a run");
            Assert.That(droppedLeft, Is.GreaterThan(100), "late events of a run already left");
        }

        private static AchievementDefinition WithCounter(CounterScope scope, Aggregation aggregation, long windowMs = 0) =>
            new AchievementDefinition
            {
                Id = "ach_test", Trigger = new EventFilter { Kind = AchievementEvents.EnemyKilled },
                Counters = new[]
                {
                    new CounterSpec
                    {
                        Name = "c", Filter = new EventFilter { Kind = AchievementEvents.EnemyKilled }, Scope = scope, Aggregation = aggregation,
                        WindowMs = windowMs
                    }
                },
                Checks = new[] { new Check { Counter = "c", Comparison = Comparison.AtLeast, Threshold = 1 } }
            };

        // Task 43: a window holds (time, amount) pairs and sums them, so only a Count reads right through one (a windowed
        // Distinct would count hits, a windowed Max would add values up). The constructor refuses the rest.
        [Test]
        public void AWindowIsOnlyOnACount()
        {
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Run, Aggregation.Count, 4000) }), Throws.Nothing);
            foreach (Aggregation aggregation in new[] { Aggregation.Sum, Aggregation.Distinct, Aggregation.Max })
                Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Run, aggregation, 4000) }), Throws.ArgumentException,
                    aggregation + " in a window");
        }

        // Task 43: the save keeps a lifetime counter as one number, so a lifetime counter that is more than a number (a set of
        // distinct targets, a window's queue) would be dropped at the first reload without a word. The constructor refuses it
        // (docs/76 section 1 says why refused, not saved).
        [Test]
        public void ALifetimeCounterIsOneNumber()
        {
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Lifetime, Aggregation.Count) }), Throws.Nothing);
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Lifetime, Aggregation.Sum) }), Throws.Nothing);
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Lifetime, Aggregation.Max) }), Throws.Nothing);
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Lifetime, Aggregation.Distinct) }), Throws.ArgumentException);
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Lifetime, Aggregation.Count, 4000) }), Throws.ArgumentException);
            Assert.That(() => new AchievementEngine(new[] { WithCounter(CounterScope.Run, Aggregation.Distinct) }), Throws.Nothing);
        }

        // Task 43, the rule: an event that comes after a later one of its run is dropped, never applied late.
        [Test]
        public void ALateEventIsDropped()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            engine.Feed(E(AchievementEvents.AltarTaken, 2));
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            Assert.That(engine.IsGranted("ach_what_could_go_wrong"), Is.False, "the late altar was dropped");
            engine.Feed(E(AchievementEvents.AltarTaken, 3));
            Assert.That(engine.IsGranted("ach_what_could_go_wrong"), Is.True);
        }

        // Task 43: so is an event of a run the engine has left; it must not reopen that run and wipe the current one's counters.
        [Test]
        public void AnEventOfARunAlreadyLeftIsDropped()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            engine.Feed(E(AchievementEvents.AltarTaken, 1, run: "r1"));
            engine.Feed(E(AchievementEvents.AltarTaken, 1, run: "r2"));
            Assert.That(engine.Feed(E(AchievementEvents.ChestOpened, 2, run: "r1")), Is.Empty);
            engine.Feed(E(AchievementEvents.AltarTaken, 2, run: "r2"));
            Assert.That(engine.IsGranted("ach_what_could_go_wrong"), Is.True, "r2's two altars on one floor");
        }

        // Task 43: a section the engine could not read is never written over: Save gives nothing, and the profile keeps the
        // section's text as it was (docs/76 section 5).
        [Test]
        public void AnUnreadableSectionIsNeverWrittenOver()
        {
            var newer = new AchievementSave { version = AchievementSave.CurrentVersion + 1, granted = new[] { "ach_first_footstep" } };
            var engine = new AchievementEngine(AchievementCatalogue.All(), newer);
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            Assert.That(engine.Save(), Is.Null);
            Assert.That(new AchievementEngine(AchievementCatalogue.All(), new AchievementSave()).Save(), Is.Not.Null);
            Assert.That(new AchievementEngine(AchievementCatalogue.All()).Save(), Is.Not.Null);
        }

        [Test]
        public void ASectionFromANewerBuildIsNotRead()
        {
            var save = new AchievementSave { version = AchievementSave.CurrentVersion + 1, granted = new[] { "ach_first_footstep" } };
            var engine = new AchievementEngine(AchievementCatalogue.All(), save);
            Assert.That(engine.Granted, Is.Empty);
            var old = new AchievementSave { granted = new[] { "ach_first_footstep", "", null } };
            Assert.That(new AchievementEngine(AchievementCatalogue.All(), old).Granted, Is.EquivalentTo(new[] { "ach_first_footstep" }));
        }
        // The achievements page's tier (ArtDirection 2026-12-17 achievements-ui): docs/44's letter on every achievement;
        // 60 = E 22, M 26, H 11, S 1, and the release's 34 (Vanguard, Ilya and any hero) = E 13, M 14, H 6, S 1.
        [Test]
        public void EveryAchievementHasDocs44sTier()
        {
            List<AchievementDefinition> all = AchievementCatalogue.All();
            Assert.That(all.Where(a => a.Tier == AchievementTier.Unset).Select(a => a.Id), Is.Empty);
            Assert.That(all.Count(a => a.Tier == AchievementTier.Easy), Is.EqualTo(22));
            Assert.That(all.Count(a => a.Tier == AchievementTier.Medium), Is.EqualTo(26));
            Assert.That(all.Count(a => a.Tier == AchievementTier.Hard), Is.EqualTo(11));
            Assert.That(all.Count(a => a.Tier == AchievementTier.Secret), Is.EqualTo(1));
            List<AchievementDefinition> release = all.Where(a => a.HeroId == null || a.HeroId == AchievementCatalogue.Vanguard || a.HeroId == AchievementCatalogue.Ilya).ToList();
            Assert.That(release, Has.Count.EqualTo(34));
            Assert.That(release.Count(a => a.Tier == AchievementTier.Easy), Is.EqualTo(13));
            Assert.That(release.Count(a => a.Tier == AchievementTier.Medium), Is.EqualTo(14));
            Assert.That(release.Count(a => a.Tier == AchievementTier.Hard), Is.EqualTo(6));
            Assert.That(release.Count(a => a.Tier == AchievementTier.Secret), Is.EqualTo(1));
            Assert.That(AchievementCatalogue.TierOf("ach_the_unpaid_debt"), Is.EqualTo(AchievementTier.Secret));
            Assert.That(AchievementCatalogue.TierOf("ach_tess_all_circuits_live"), Is.EqualTo(AchievementTier.Medium));
            Assert.That(AchievementCatalogue.TierOf("ach_not_in_the_catalogue"), Is.EqualTo(AchievementTier.Unset));
            Assert.That(AchievementCatalogue.TierOf(null), Is.EqualTo(AchievementTier.Unset));
        }

        // Seen ids: a grant is new until the page marks it seen; an id not granted is never new, and marking it does nothing.
        [Test]
        public void AGrantIsNewUntilMarkedSeen()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            Assert.That(engine.IsNew("ach_a_better_bargain"), Is.False, "not granted");
            engine.MarkSeen("ach_a_better_bargain");
            engine.MarkSeen(null);
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            Assert.That(engine.IsGranted("ach_a_better_bargain"), Is.True);
            Assert.That(engine.IsNew("ach_a_better_bargain"), Is.True, "marking before the grant did not count");
            engine.MarkSeen("ach_a_better_bargain");
            Assert.That(engine.IsNew("ach_a_better_bargain"), Is.False);
            Assert.That(engine.IsNew(null), Is.False);
        }

        // Seen ids round-trip through the save: seen stays seen, unseen stays new.
        [Test]
        public void SeenIdsRoundTripThroughTheSave()
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            engine.Feed(E(AchievementEvents.ForgeUsed, 2));
            engine.MarkSeen("ach_a_better_bargain");
            AchievementSave save = engine.Save();
            Assert.That(save.version, Is.EqualTo(AchievementSave.CurrentVersion));
            Assert.That(save.seen, Is.EqualTo(new[] { "ach_a_better_bargain" }));
            var back = new AchievementEngine(AchievementCatalogue.All(), save);
            Assert.That(back.Granted, Is.EquivalentTo(new[] { "ach_a_better_bargain", "ach_open_for_business" }));
            Assert.That(back.IsNew("ach_a_better_bargain"), Is.False);
            Assert.That(back.IsNew("ach_open_for_business"), Is.True);
            Assert.That(back.Save().seen, Is.EqualTo(save.seen));
            // A seen id that is not granted (a hand-edited or damaged section) is dropped.
            var odd = new AchievementSave { granted = new[] { "ach_open_for_business" }, seen = new[] { "ach_a_better_bargain", "", null } };
            var oddEngine = new AchievementEngine(AchievementCatalogue.All(), odd);
            Assert.That(oddEngine.IsNew("ach_open_for_business"), Is.True);
            Assert.That(oddEngine.Save().seen, Is.Empty);
        }

        // A version 1 section has no seen list: everything it granted reads as seen, so nothing earned before shows as new.
        // What is granted after the load is new.
        [Test]
        public void AVersionOneSectionReadsAsAllSeen()
        {
            var v1 = new AchievementSave { version = 1, granted = new[] { "ach_first_footstep", "ach_a_better_bargain" }, seen = null };
            Assert.That(v1.IsReadable, Is.True);
            var engine = new AchievementEngine(AchievementCatalogue.All(), v1);
            Assert.That(engine.Granted, Is.EquivalentTo(new[] { "ach_first_footstep", "ach_a_better_bargain" }));
            Assert.That(engine.IsNew("ach_first_footstep"), Is.False);
            Assert.That(engine.IsNew("ach_a_better_bargain"), Is.False);
            engine.Feed(E(AchievementEvents.ForgeUsed, 1));
            Assert.That(engine.IsNew("ach_open_for_business"), Is.True);
            AchievementSave saved = engine.Save();
            Assert.That(saved.version, Is.EqualTo(AchievementSave.CurrentVersion));
            Assert.That(saved.seen, Is.EqualTo(new[] { "ach_a_better_bargain", "ach_first_footstep" }));
        }
    }
}
