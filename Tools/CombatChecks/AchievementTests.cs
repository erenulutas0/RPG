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
        // delivery) never changes what is granted; and an engine restored from its save, fed the same events again, grants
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
            int grantedSomewhere = 0;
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
                foreach (AchievementEvent e in stream)
                    seen.AddRange(once.Feed(e));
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

                // Saved and restored, then fed it all again: nothing new.
                var restored = new AchievementEngine(catalogue, once.Save());
                foreach (AchievementEvent e in stream)
                    Assert.That(restored.Feed(e).Where(id => once.IsGranted(id)), Is.Empty, $"trial {trial}: granted again after a reload");
                grantedSomewhere += seen.Count;
            }
            Assert.That(grantedSomewhere, Is.GreaterThan(200), "the random streams reach the conditions");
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
    }
}
