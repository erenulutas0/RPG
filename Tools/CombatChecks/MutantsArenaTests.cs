using System.Collections.Generic;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Arena/: the rules a mutant survived, each stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsArenaTests
    {
        private static DuelLog Round(int maxA, int healthA, int maxB, int healthB)
        {
            var log = new DuelLog();
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 0, ArenaEffect.Weapon, maxA, 0, 0));
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 1, ArenaEffect.Weapon, maxB, 10_000, 0));
            log.Add(new DuelEvent(0, 5, DuelEventKind.Hit, 1, ArenaEffect.Weapon, maxA - healthA, 0, 0));
            log.Add(new DuelEvent(0, 6, DuelEventKind.Hit, 0, ArenaEffect.Weapon, maxB - healthB, 0, 0));
            log.Add(new DuelEvent(0, DuelRules.LimitTicks, DuelEventKind.RoundEnd, 0, ArenaEffect.Weapon, 0, 0, DuelRules.LimitTicks));
            return log;
        }

        // DuelLog.cs:178-179: a round that reaches the time limit goes to the side with the larger share of its own health,
        // not the larger health - in the replay as in the core.
        [Test]
        public void AtTheLimitTheLargerShareOfItsOwnHealthWins()
        {
            // A keeps 40 % of 100, B 25 % of 400: B holds more health, A the larger share.
            Assert.That(DuelReplay.Play(Round(100, 40, 400, 100))[0].Winner, Is.EqualTo(0));
            // A keeps 50 % of 400, B 40 % of 100.
            Assert.That(DuelReplay.Play(Round(400, 200, 100, 40))[0].Winner, Is.EqualTo(0));
            // Equal shares are a drawn round.
            Assert.That(DuelReplay.Play(Round(100, 50, 200, 100))[0].Winner, Is.EqualTo(-1));
        }

        // DuelLog.cs:160: each side's place at the round's end is where it last moved plus its step every tick since.
        [Test]
        public void TheReplayWalksBothSidesToTheirPlaces()
        {
            var log = new DuelLog();
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 0, ArenaEffect.Weapon, 100, 0, 0));
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 1, ArenaEffect.Weapon, 100, 10_000, 0));
            log.Add(new DuelEvent(0, 10, DuelEventKind.Move, 0, ArenaEffect.Weapon, 1_000, 40, 0));
            log.Add(new DuelEvent(0, 10, DuelEventKind.Move, 1, ArenaEffect.Weapon, 5_000, 50, 0));
            log.Add(new DuelEvent(0, 31, DuelEventKind.RoundEnd, 0, ArenaEffect.Weapon, 0, 0, 31));
            DuelReplayRound round = DuelReplay.Play(log)[0];
            Assert.That((round.PositionA, round.PositionB), Is.EqualTo((1_000 + 40 * 20, 5_000 + 50 * 20)));
        }

        // ArenaSaveJson.cs:636: a text with a control character goes out as a \u escape and comes back whole.
        [Test]
        public void AControlCharacterComesBackWhole()
        {
            var save = new ArenaSaveData();
            save.pastSnapshots.Add(new ArenaSnapshotData { heroId = ArenaRules.Vanguard, weaponId = ArenaRules.Sword, hash = "Ash\u0001Bell" });
            string json = ArenaSaveJson.Write(save);
            Assert.That(json, Does.Contain("\\u0001"), "written as an escape");
            ArenaSaveData back = ArenaSaveJson.Read(json);
            Assert.That(back.pastSnapshots, Has.Count.EqualTo(1));
            Assert.That(back.pastSnapshots[0].hash, Is.EqualTo("Ash\u0001Bell"));
        }

        // ArenaSaveJson.cs:221: a ladder's counts are never negative, whatever the file says.
        [Test]
        public void ANegativeCountReadsAsZero()
        {
            string json = ArenaSaveJson.Write(new ArenaSaveData());
            json = json.Replace("\"draws\": 0", "\"draws\": -3").Replace("\"draws\":0", "\"draws\":-3");
            Assert.That(json, Does.Contain("-3"), "the file carries a negative count");
            Assert.That(ArenaSaveJson.Read(json).ranked.draws, Is.EqualTo(0));
        }
    }
}
