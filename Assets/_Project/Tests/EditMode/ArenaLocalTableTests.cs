using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Arena;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 51 and docs/74 section 15: the phone's local arena behind one switch (ArenaTables), as the server's
    // Server:Rules. Off, the arena is the two heroes' - ArenaRules.Current itself, its pins held, and a whole season of the
    // local ladder byte-identical to the one played before the switch existed. On, as every player has it, the first
    // release's table (version 6): a season plays through with all six,
    // as the player's hero, as rivals and as winners, every fight re-running from its record, its "why" in words in both
    // languages and its playback's health the replay's. A save carried across the switch keeps its places: the generated
    // rivals are drawn again under the table, the player's past heroes stand, and one the table does not know is never
    // offered. Also in Tools/CombatChecks.
    public sealed class ArenaLocalTableTests
    {
        // A season of the local ladder: docs/55 section 3.5's four weeks at its five tickets a day - three ranked fights
        // against the offered training rivals and two open offers a day.
        private const int Days = 28;
        private const int TicketsADay = 5;
        private const int SeasonSeed = 20261217;

        // The switch-off season (PlaySeason under ArenaRules.Current) as task 51's base commit 17c3f28e played it, before
        // any change: the save's JSON at the season's end (FNV-1a, ArenaHash, over its text), its length, and the XOR of
        // its 140 fights' fingerprints.
        private const ulong SwitchOffSeasonText = 0xBFC527C800523FB2UL;
        private const int SwitchOffSeasonLength = 105_447;
        private const ulong SwitchOffSeasonFights = 0x672EDD06C2ACAC73UL;

        private Language? _override;
        private LocTable _table;

        [SetUp]
        public void Remember()
        {
            _override = Loc.Override;
            _table = Loc.Table;
            Loc.Override = Language.English;
        }

        [TearDown]
        public void Restore()
        {
            Loc.UseTable(_table);
            Loc.Override = _override;
        }

        internal sealed class Season
        {
            public ArenaSaveData Save;
            public string Text;
            public ulong Fingerprints;
            public int Fights;
        }

        internal static Season PlaySeason(ArenaRules table, bool passRules, Action<ArenaFightOutcome, DuelLog> each = null) =>
            PlayDays(ArenaLadder.NewSave(SeasonSeed, passRules ? table : null), table, passRules, 0, Days, each);

        // Days of the local ladder as the screen plays them, from a save: each day starts from the save's JSON (as the store
        // reads it), the player takes the table's heroes in turn (each weapon it carries in turn, the policy every other
        // day, three line types of its pool) through ArenaProfileBuild, each week's last build is kept as a past hero, and
        // the day's tickets are fought. passRules false makes today's calls, with no table named (ArenaRules.Current).
        internal static Season PlayDays(ArenaSaveData save, ArenaRules table, bool passRules, int firstDay, int days,
            Action<ArenaFightOutcome, DuelLog> each = null)
        {
            ArenaRules arg = passRules ? table : null;
            PlayerProfile profile = Profile(table);
            var season = new Season();
            for (int day = firstDay; day < firstDay + days; day++)
            {
                string text = ArenaSaveJson.Write(save);
                save = ArenaSaveJson.Read(text);
                Assert.That(ArenaSaveJson.Write(save), Is.EqualTo(text), $"day {day}: the save round-trips");
                ArenaHero hero = table.Heroes[day % table.Heroes.Count];
                string weapon = hero.WeaponIds[day / table.Heroes.Count % hero.WeaponIds.Count];
                var policy = (ArenaPolicy)(day / 2 % 2);
                List<ArenaStat> pool = table.RankedPool(hero);
                ArenaStat[] lines = { pool[day % pool.Count], pool[(day + 1) % pool.Count], pool[(day + 2) % pool.Count] };
                ArenaBuild ranked = passRules
                    ? ArenaProfileBuild.Ranked(profile, hero.Id, lines, policy, weapon, table)
                    : ArenaProfileBuild.Ranked(profile, hero.Id, lines, policy, weapon);
                ArenaBuild open = passRules
                    ? ArenaProfileBuild.Open(profile, hero.Id, policy, weapon, table)
                    : ArenaProfileBuild.Open(profile, hero.Id, policy, weapon);
                if (day % 7 == 6)
                {
                    ArenaLadder.KeepSnapshot(save, ranked);
                    ArenaLadder.KeepSnapshot(save, open);
                }
                for (int ticket = 0; ticket < TicketsADay; ticket++)
                {
                    var log = new DuelLog();
                    ArenaFightOutcome outcome;
                    if (ticket < 3)
                    {
                        List<int> offered = passRules
                            ? ArenaLadder.Opponents(save.ranked, ArenaLadder.Offered, table)
                            : ArenaLadder.Opponents(save.ranked);
                        outcome = ArenaLadder.Fight(save, ArenaMode.Ranked, offered[ticket % offered.Count], ranked, arg, log);
                    }
                    else
                    {
                        List<ArenaOpenOffer> offers = ArenaLadder.OpenOffers(save, open, arg);
                        outcome = ArenaLadder.FightOffer(save, offers[(day + ticket) % offers.Count], open, arg, log);
                    }
                    season.Fingerprints ^= outcome.Match.Fingerprint;
                    season.Fights++;
                    each?.Invoke(outcome, log);
                }
            }
            season.Save = save;
            season.Text = ArenaSaveJson.Write(save);
            return season;
        }

        // A player who owns every weapon of the table and wears a ring and a mail, so the open builds carry gear.
        internal static PlayerProfile Profile(ArenaRules table) =>
            new PlayerProfile(0, null, null, 0, table.Weapons.Select(w => w.Id), null, null, null, ProfileGear.Restore(Gear()));

        private static GearSnapshot Gear() => new GearSnapshot
        {
            Items = new[]
            {
                new GearRecord
                {
                    Uid = 1, ItemId = "item_cinder_ring", Slot = (int)GearSlot.Ring, Rarity = 3, Level = 6,
                    Lines = new[] { new GearLineRecord("damage", 3), new GearLineRecord("health", 2), new GearLineRecord("attack_speed", 2) }
                },
                new GearRecord { Uid = 2, ItemId = "item_bark_mail", Slot = (int)GearSlot.Armour, Rarity = 1, Level = 4,
                    Lines = new[] { new GearLineRecord("armour", 3), new GearLineRecord("crit", 2) } }
            },
            EquippedUids = new[] { 2, 0, 1 },
            NextItemUid = 3
        };

        private static ulong TextHash(string text) => ArenaHash.Mix(ArenaHash.Seed, text);

        // ---- The switch ----

        [Test]
        public void TheSwitchOffIsTodaysTableItselfWithItsPins()
        {
            ArenaRules off = ArenaTables.Local(false);
            Assert.That(ReferenceEquals(off, ArenaRules.Current), Is.True, "the very object every default reads");
            Assert.That(off.Version, Is.EqualTo(2));
            Assert.That(ArenaHash.Hex(off.Hash), Is.EqualTo("1AF9F58A1ED37422"), "Current's table hash");
            Assert.That(ArenaHash.Hex(DuelCoreTests.PinnedBatchFingerprint()), Is.EqualTo("0E7077FD7DB78B0E"), "Current's 50-match pin");

            ArenaRules on = ArenaTables.Local(true);
            Assert.That(ReferenceEquals(on, ArenaRules.FirstRelease), Is.True);
            Assert.That((on.Version, ArenaHash.Hex(on.Hash)), Is.EqualTo((6, "29E94166E03FADB2")), "table v6 and its pin");
            Assert.That(on.Heroes.Select(h => h.Id), Is.EqualTo(new[]
            {
                ArenaRules.Vanguard, ArenaRules.Ilya, ArenaRules.Riftblade, ArenaRules.Bastion, ArenaRules.Voltwright, ArenaRules.Beaconkeeper
            }));

            // The server's names (Server:Rules) for the phone's tables.
            foreach (string name in new[] { null, "", "current", " Current ", "CURRENT" })
                Assert.That(ReferenceEquals(ArenaTables.Named(name), ArenaRules.Current), Is.True, $"'{name}'");
            Assert.That(ReferenceEquals(ArenaTables.Named("six"), ArenaRules.SixHeroes), Is.True);
            Assert.That(ReferenceEquals(ArenaTables.Named(" Six "), ArenaRules.SixHeroes), Is.True);
            Assert.That(ReferenceEquals(ArenaTables.Named("release"), ArenaRules.FirstRelease), Is.True);
            Assert.That(ArenaTables.Named("shared"), Is.Null, "table v4 is research: not on the phone");
            Assert.That(ArenaTables.Named("seven"), Is.Null);
        }

        // With the switch off a whole season - 140 fights, past heroes kept, the save read back every day - plays as it did
        // before the switch existed: the same save, byte for byte, and the same fights, whether the table is named or not.
        [Test]
        public void WithTheSwitchOffASeasonIsByteIdenticalToTheOnePlayedBeforeIt()
        {
            Season today = PlaySeason(ArenaRules.Current, false);
            Season off = PlaySeason(ArenaTables.Local(false), true);
            Assert.That(today.Fights, Is.EqualTo(Days * TicketsADay));
            Assert.That(off.Text, Is.EqualTo(today.Text), "the table named or not");
            Assert.That(off.Fingerprints, Is.EqualTo(today.Fingerprints));
            Assert.That((ArenaHash.Hex(TextHash(today.Text)), today.Text.Length, ArenaHash.Hex(today.Fingerprints)),
                Is.EqualTo((ArenaHash.Hex(SwitchOffSeasonText), SwitchOffSeasonLength, ArenaHash.Hex(SwitchOffSeasonFights))),
                "the season as the base commit played it");
            Assert.That(today.Save.ranked.rivals.Count(r => r.pastSelf), Is.GreaterThan(0), "the season kept past heroes");
            Assert.That(today.Save.rulesVersion, Is.EqualTo(2));

            // The store and the restamp with the switch off: today's.
            string directory = Path.Combine(Path.GetTempPath(), "cryptforge-arena-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.That(ArenaSaveJson.Write(new ArenaSaveStore(directory).Load(77, ArenaTables.Local(false))),
                    Is.EqualTo(ArenaSaveJson.Write(new ArenaSaveStore(directory).Load(77))), "a new save");
                new ArenaSaveStore(directory).Save(today.Save);
                string saved = ArenaSaveJson.Write(new ArenaSaveStore(directory).Load(78));
                Assert.That(ArenaSaveJson.Write(new ArenaSaveStore(directory).Load(78, ArenaTables.Local(false))), Is.EqualTo(saved),
                    "a save of today's");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
            // A save last fought under version 1 is restamped as before: nothing drawn again between versions 1 and 2.
            ArenaSaveData older = ArenaSaveJson.Read(today.Text);
            older.rulesVersion = 1;
            ArenaLadder.Restamp(older, ArenaTables.Local(false));
            Assert.That(ArenaSaveJson.Write(older), Is.EqualTo(today.Text));
            // Opponents given today's table offers what it offered without one.
            for (int rating = 600; rating <= 1600; rating += 25)
            {
                today.Save.ranked.rating = rating;
                Assert.That(ArenaLadder.Opponents(today.Save.ranked, ArenaLadder.Offered, ArenaTables.Local(false)),
                    Is.EqualTo(ArenaLadder.Opponents(today.Save.ranked)), $"rating {rating}");
            }
        }

        // With the switch on a season of the local ladder plays through with all six heroes: each is the player's hero, each
        // stands in the ladder and is met, each wins; every fight is version 6's, re-runs from its record, says why in
        // words (the core's English word for word, and Turkish with no placeholder left) and plays back to the replay's
        // health; every skill used has its name.
        [Test]
        public void WithTheSwitchOnASeasonOfTheLocalLadderPlaysThroughWithAllSixHeroes()
        {
            ArenaRules six = ArenaTables.Local(true);
            string[] heroes = six.Heroes.Select(h => h.Id).ToArray();
            var played = new HashSet<string>();
            var met = new HashSet<string>();
            var won = new HashSet<string>();
            var skills = new HashSet<ArenaEffect>();
            var whys = new List<(DuelWhy why, string weapon, bool open)>();
            int sixHeroWhys = 0;
            int bleeds = 0;
            Season season = PlaySeason(six, true, (outcome, log) =>
            {
                DuelMatch match = outcome.Match;
                ArenaMatchData record = outcome.Record;
                Assert.That((record.rulesVersion, record.rulesHash), Is.EqualTo((6, ArenaHash.Hex(six.Hash))), $"fight {record.fight}");
                Assert.That(ReferenceEquals(outcome.Player.Rules, six) && ReferenceEquals(outcome.Foe.Rules, six), Is.True);
                Assert.That(outcome.RatingAfter - outcome.RatingBefore, Is.EqualTo(record.ratingDelta));
                if (outcome.Mode == ArenaMode.Ranked)
                    Assert.That(outcome.Rival.rating, Is.EqualTo(outcome.RivalRatingBefore - record.ratingDelta), "zero-sum");

                // The record re-runs the fight.
                ArenaBuild foe = ArenaSnapshots.ToBuild(outcome.Mode == ArenaMode.Ranked ? outcome.Rival.build : record.rivalBuild);
                DuelMatch again = DuelCore.BestOfThree(ArenaResolver.Resolve(outcome.Player.Build, six), ArenaResolver.Resolve(foe, six), record.seed);
                Assert.That(ArenaHash.Hex(again.Fingerprint), Is.EqualTo(record.fingerprint), $"fight {record.fight} re-runs from its record");

                // The playback's health at each round's end is the replay's (a bleed's payment included).
                List<DuelReplayRound> replay = DuelReplay.Play(log);
                var state = new DuelPlaybackState(log);
                for (int r = 0; r < replay.Count; r++)
                {
                    state.AdvanceTo(r, state.Timeline.RoundTicks(r));
                    Assert.That((Math.Max(0, state.Side(0).Health), Math.Max(0, state.Side(1).Health)),
                        Is.EqualTo((replay[r].HealthA, replay[r].HealthB)), $"fight {record.fight} round {r}");
                    Assert.That(replay[r].Winner, Is.EqualTo(match.Rounds[r].Winner));
                }
                foreach (DuelEvent e in log.Events)
                {
                    if (e.Kind == DuelEventKind.Skill)
                    {
                        skills.Add(e.Effect);
                        Assert.That(ArenaText.SkillName(e.Effect), Is.Not.Empty, e.Effect + " is called out by name");
                    }
                    if (e.Kind == DuelEventKind.Bleed)
                        bleeds++;
                }

                played.Add(outcome.Player.Hero.Id);
                met.Add(outcome.Foe.Hero.Id);
                if (match.Winner >= 0)
                {
                    ArenaFighter winner = match.Winner == 0 ? outcome.Player : outcome.Foe;
                    won.Add(winner.Hero.Id);
                    foreach (DuelWhy why in DuelSummary.Explain(match))
                    {
                        string line = ArenaText.Why(why, winner.Weapon.Id, winner.Mode == ArenaMode.Open);
                        Assert.That(line, Is.EqualTo(DuelSummary.Line(why, winner)), $"fight {record.fight}: {why.Effect}");
                        whys.Add((why, winner.Weapon.Id, winner.Mode == ArenaMode.Open));
                        if ((int)why.Effect >= DuelCredits.FirstSixHeroEffect)
                            sixHeroWhys++;
                    }
                }
            });

            Assert.That(season.Fights, Is.EqualTo(Days * TicketsADay));
            Assert.That(season.Save.rulesVersion, Is.EqualTo(6));
            Assert.That(played, Is.EquivalentTo(heroes), "each of the six is the player's hero");
            Assert.That(met, Is.EquivalentTo(heroes), "each of the six is met as a rival");
            Assert.That(won, Is.EquivalentTo(heroes), "each of the six wins");
            string[] generated = season.Save.ranked.rivals.Where(r => !r.pastSelf).Select(r => r.build.heroId).Distinct().ToArray();
            Assert.That(generated, Is.EquivalentTo(heroes), "the training ladder's rivals are drawn from all six");
            Assert.That(season.Save.ranked.rivals.Where(r => r.pastSelf).Select(r => r.build.heroId),
                Is.SupersetOf(new[] { ArenaRules.Riftblade, ArenaRules.Bastion }), "past heroes of the new heroes stand in the ladder");
            Assert.That(skills, Is.EquivalentTo(six.Skills.Select(s => s.Effect)), "every one of the six heroes' eighteen skills is used");
            Assert.That(sixHeroWhys, Is.GreaterThan(0), "the result screen names docs/74's effects");
            Assert.That(bleeds, Is.GreaterThan(0), "Nix's wounds bleed in the season");

            // The same lines in Turkish: the table's words, no placeholder left (ArenaViewTextTests reads every effect's).
            Loc.UseTable(LocalisationChecks.LoadTable(LocalisationChecks.Root()));
            Loc.Override = Language.Turkish;
            foreach ((DuelWhy why, string weapon, bool open) in whys)
            {
                string line = ArenaText.Why(why, weapon, open);
                Assert.That(line, Is.Not.Empty, why.Effect.ToString());
                Assert.That(line, Does.Not.Contain("{"), why.Effect.ToString());
            }
            foreach (ArenaEffect skill in skills)
                Assert.That(ArenaText.SkillName(skill), Is.Not.Empty, skill.ToString());
        }

        // A player's ranked build of each of the six heroes, as the profile makes it under the six heroes' table: its own
        // weapon, its three skills in their slots and the line types picked, all taken by the rules as they are - the
        // build a server's strict check (RankedBuilds) would take. With the switch off a new hero's id is the Vanguard's
        // build, as an unknown hero always was.
        [Test]
        public void EachHerosRankedBuildIsTakenAsItIsWithItsSkillLines()
        {
            ArenaRules six = ArenaTables.Local(true);
            var bare = new PlayerProfile(0, null, null, 0);
            foreach (ArenaHero hero in six.Heroes)
            {
                List<ArenaStat> pool = six.RankedPool(hero);
                ArenaStat[] lines = pool.Take(six.RankedLines).Reverse().ToArray();
                ArenaBuild build = ArenaProfileBuild.Ranked(bare, hero.Id, lines, ArenaPolicy.Bold, null, six);
                Assert.That(build.RulesVersion, Is.EqualTo(6));
                Assert.That(build.WeaponId, Is.EqualTo(hero.StartingWeaponId), hero.Id + ": a bare profile fights with the hero's own weapon");
                ArenaFighter f = ArenaResolver.Resolve(build, six);
                Assert.That(f.Weapon.Id, Is.EqualTo(build.WeaponId), hero.Id);
                Assert.That(f.Skills.Select(s => s.Id), Is.EqualTo(hero.SkillIds), hero.Id + "'s three skills in their slots");
                Assert.That(f.LineTypes, Is.EqualTo(lines), hero.Id + "'s lines as picked");
                foreach (ArenaSkill skill in f.Skills)
                    Assert.That(ArenaText.SkillName(skill.Effect), Is.EqualTo(skill.Name), hero.Id + "'s " + skill.Id);
                ArenaFighter open = ArenaResolver.Resolve(ArenaProfileBuild.Open(bare, hero.Id, ArenaPolicy.Careful, null, six), six);
                Assert.That(open.Weapon.Id, Is.EqualTo(hero.StartingWeaponId));
            }
            ArenaBuild off = ArenaProfileBuild.Ranked(bare, ArenaRules.Bastion, null, ArenaPolicy.Careful, null, ArenaTables.Local(false));
            Assert.That((off.HeroId, off.WeaponId), Is.EqualTo((ArenaRules.Vanguard, ArenaRules.Sword)));
        }

        // ---- A save carried across the switch ----

        // On: a save fought under today's table takes the six heroes' rivals in its generated rivals' places - each keeps
        // its id, name, rung, rating and record and takes the six heroes' draw at its rung - and the player's past heroes
        // stand. Off again: the rivals are today's draw again; a past hero of a new hero stands in its place but is never
        // offered (it could not be fought), and a week of fights goes by without it. On again: it is offered again.
        [Test]
        public void ASaveCarriedAcrossTheSwitchKeepsItsPlacesAndNeverOffersAHeroTheTableDoesNotKnow()
        {
            ArenaRules off = ArenaTables.Local(false);
            ArenaRules on = ArenaTables.Local(true);
            string directory = Path.Combine(Path.GetTempPath(), "cryptforge-arena-" + Guid.NewGuid().ToString("N"));
            try
            {
                ArenaSaveData today = PlayDays(ArenaLadder.NewSave(SeasonSeed, off), off, true, 0, 7).Save;
                new ArenaSaveStore(directory).Save(today);
                today = ArenaSaveJson.Read(ArenaSaveJson.Write(today));

                ArenaSaveData sixes = new ArenaSaveStore(directory).Load(1, on);
                Assert.That(sixes.rulesVersion, Is.EqualTo(6));
                KeptInPlace(today, sixes, on);
                Assert.That(sixes.ranked.rivals.Where(r => !r.pastSelf).Select(r => r.build.heroId).Distinct().Count(), Is.EqualTo(6));
                Assert.That(sixes.ranked.history.Count, Is.EqualTo(today.ranked.history.Count));
                string drawn = ArenaSaveJson.Write(sixes);
                ArenaLadder.Restamp(sixes, on);
                Assert.That(ArenaSaveJson.Write(sixes), Is.EqualTo(drawn), "restamping under the same table draws nothing again");

                // A week under the six heroes' table; its last day keeps Nix as a past hero.
                sixes = PlayDays(sixes, on, true, 14, 7).Save;
                int nix = sixes.ranked.rivals.FindIndex(r => r.pastSelf && r.build.heroId == ArenaRules.Riftblade);
                Assert.That(nix, Is.GreaterThanOrEqualTo(0), "Nix stands as a past hero");
                new ArenaSaveStore(directory).Save(sixes);
                sixes = ArenaSaveJson.Read(ArenaSaveJson.Write(sixes));

                ArenaSaveData back = new ArenaSaveStore(directory).Load(1, off);
                Assert.That(back.rulesVersion, Is.EqualTo(2));
                KeptInPlace(sixes, back, off);
                Assert.That(back.ranked.rivals[nix].build.hash, Is.EqualTo(sixes.ranked.rivals[nix].build.hash), "the past hero is kept");
                Assert.That(ArenaLadder.Opponents(back.ranked, ArenaLadder.Size, off), Has.No.Member(nix), "never offered under today's table");
                Assert.That(ArenaLadder.Opponents(back.ranked, ArenaLadder.Size, on), Has.Member(nix));
                Assert.That(ArenaLadder.Opponents(back.ranked, ArenaLadder.Size), Has.Member(nix), "without a table, every rival, as before");
                Assert.That(() => ArenaLadder.Fight(back, ArenaMode.Ranked, nix,
                    ArenaProfileBuild.Ranked(Profile(off), ArenaRules.Vanguard, null, ArenaPolicy.Careful, null, off), off), Throws.ArgumentException,
                    "why it is never offered: today's table cannot fight it");
                for (int rating = 600; rating <= 1600; rating += 25)
                {
                    back.ranked.rating = rating;
                    Assert.That(ArenaLadder.Opponents(back.ranked, ArenaLadder.Offered, off), Has.No.Member(nix), $"rating {rating}");
                }
                back.ranked.rating = sixes.ranked.rating;
                back = PlayDays(back, off, true, 21, 7).Save;
                Assert.That(back.ranked.rivals.Where(r => !r.pastSelf).All(r => off.Hero(r.build.heroId) != null), Is.True);

                new ArenaSaveStore(directory).Save(back);
                ArenaSaveData again = new ArenaSaveStore(directory).Load(1, on);
                Assert.That(again.rulesVersion, Is.EqualTo(6));
                int nixAgain = again.ranked.rivals.FindIndex(r => r.pastSelf && r.build.heroId == ArenaRules.Riftblade);
                Assert.That(nixAgain, Is.GreaterThanOrEqualTo(0));
                Assert.That(ArenaLadder.Opponents(again.ranked, ArenaLadder.Size, on), Has.Member(nixAgain), "offered again with the switch on");
                Assert.That(again.ranked.rivals.Where(r => !r.pastSelf).Select(r => r.build.heroId).Distinct().Count(), Is.EqualTo(6));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        // The save of someone who tried the six heroes' table of docs/74 section 12 (version 3) takes the first release's draw
        // in its generated rivals' places, as today's does. And a build kept with the Ember Mines - no table a player has had
        // offers them - loses that line alone: the snapshot stands as it was kept, and what it fields is the hero's weapon.
        [Test]
        public void AnOlderTablesSaveIsRestampedAndABuildWithTheMinesLosesThemAlone()
        {
            ArenaRules on = ArenaTables.Local(true);
            string directory = Path.Combine(Path.GetTempPath(), "cryptforge-arena-" + Guid.NewGuid().ToString("N"));
            try
            {
                ArenaSaveData older = PlayDays(ArenaLadder.NewSave(SeasonSeed, ArenaRules.SixHeroes), ArenaRules.SixHeroes, true, 0, 7).Save;
                ArenaHero ilya = on.Hero(ArenaRules.Ilya);
                ArenaStat[] lines = on.RankedPool(ilya).Take(on.RankedLines).ToArray();
                older.rankedBuild = ArenaSnapshots.ToData(ArenaBuild.Ranked(ilya.Id, ArenaRules.EmberMines, ilya.SkillIds, ArenaPolicy.Bold, lines,
                    ArenaRules.SharedWeaponsVersion), older.ranked.rating, older.fights);
                new ArenaSaveStore(directory).Save(older);
                older = ArenaSaveJson.Read(ArenaSaveJson.Write(older));

                ArenaSaveData now = new ArenaSaveStore(directory).Load(1, on);
                Assert.That(now.rulesVersion, Is.EqualTo(6));
                KeptInPlace(older, now, on);
                Assert.That((now.rankedBuild.weaponId, now.rankedBuild.hash), Is.EqualTo((ArenaRules.EmberMines, older.rankedBuild.hash)));
                var bare = new PlayerProfile(0, null, null, 0);
                Assert.That(ArenaProfileBuild.MissesTheMines(bare, now.rankedBuild.weaponId, on), Is.True, "the build page says why");
                ArenaBuild fielded = ArenaProfileBuild.Ranked(bare, now.rankedBuild.heroId, lines, ArenaPolicy.Bold, now.rankedBuild.weaponId, on);
                ArenaFighter fighter = ArenaResolver.Resolve(fielded, on);
                Assert.That((fielded.HeroId, fielded.WeaponId, fielded.Policy), Is.EqualTo((ilya.Id, ArenaRules.Staff, ArenaPolicy.Bold)));
                Assert.That(fighter.LineTypes, Is.EqualTo(lines));
                Assert.That(ArenaLadder.Fight(now, ArenaMode.Ranked, ArenaLadder.Opponents(now.ranked, 1, on)[0], fielded, on).Record.rulesVersion, Is.EqualTo(6));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        // Every rival in its place: id, name, rung, rating and record as before; a past hero as it stood; a generated rival
        // with the table's draw at its rung (a new save's under the table); the ladders' ratings and records untouched.
        private static void KeptInPlace(ArenaSaveData before, ArenaSaveData after, ArenaRules table)
        {
            ArenaSaveData fresh = ArenaLadder.NewSave(before.seed, table);
            foreach (ArenaMode mode in new[] { ArenaMode.Ranked, ArenaMode.Open })
            {
                ArenaLadderData was = before.Ladder(mode);
                ArenaLadderData now = after.Ladder(mode);
                Assert.That((now.rating, now.wins, now.losses, now.draws, now.history.Count),
                    Is.EqualTo((was.rating, was.wins, was.losses, was.draws, was.history.Count)), mode.ToString());
                Assert.That(now.rivals.Count, Is.EqualTo(was.rivals.Count));
                for (int i = 0; i < now.rivals.Count; i++)
                {
                    ArenaRivalData a = was.rivals[i];
                    ArenaRivalData b = now.rivals[i];
                    string where = $"{mode} rival {i} ({a.id})";
                    Assert.That((b.id, b.name, b.rung, b.rating, b.wins, b.losses, b.pastSelf),
                        Is.EqualTo((a.id, a.name, a.rung, a.rating, a.wins, a.losses, a.pastSelf)), where);
                    if (b.pastSelf)
                    {
                        Assert.That((b.build.heroId, b.build.hash), Is.EqualTo((a.build.heroId, a.build.hash)), where);
                        continue;
                    }
                    ArenaSnapshotData drawn = fresh.Ladder(mode).rivals[b.rung].build;
                    Assert.That((b.build.heroId, b.build.weaponId, b.build.hash, b.build.handicap, b.build.rulesVersion),
                        Is.EqualTo((drawn.heroId, drawn.weaponId, drawn.hash, drawn.handicap, table.Version)), where);
                }
            }
        }
    }
}
