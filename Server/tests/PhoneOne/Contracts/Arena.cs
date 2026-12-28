// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // A ranked build as the phone proposes it (docs/55 section 3.6): ids only, never a resolved stat, never a handicap.
    // policy is "careful" or "bold"; lineTypes are the efsun line types picked, by the arena's stat names ("Damage",
    // "CritChance", ...), in the player's order.
    [Serializable]
    public sealed class BuildData
    {
        public string heroId = "";
        public string weaponId = "";
        public string[] skillIds = new string[0];
        public string policy = "";
        public string[] lineTypes = new string[0];
    }

    // PUT /v1/arena/defence: the build other players fight. It is checked strictly and stored as ids; it is re-resolved
    // under the rules of each fight.
    [Serializable]
    public sealed class DefenceRequest
    {
        public BuildData build = new BuildData();
    }

    [Serializable]
    public sealed class DefenceReply
    {
        public BuildData build = new BuildData();
        // The build's content hash, 16 hex digits.
        public string buildHash = "";
        public int rulesVersion;
        public string updatedAt = "";
    }

    // GET /v1/arena/tickets.
    [Serializable]
    public sealed class TicketsReply
    {
        public int ticketsLeft;
        public int ticketsPerDay;
        // The next 00:00 UTC.
        public string resetsAt = "";
    }

    // GET /v1/arena/opponents: three cards near the player. Only an opponent of the current offer can be fought.
    [Serializable]
    public sealed class OpponentsReply
    {
        public string offerId = "";
        public string offeredAt = "";
        public OpponentCard[] opponents = new OpponentCard[0];
    }

    [Serializable]
    public sealed class OpponentCard
    {
        public string opponentId = "";
        public string displayName = "";
        // A generated rival (ArenaRivals), marked as such; never a real player's rating.
        public bool isRival;
        public BuildData build = new BuildData();
    }

    // POST /v1/arena/fights, with an "Idempotency-Key" header: the attacker's build and its choice of opponent. Never a
    // result, a rating, a seed or a handicap. rulesVersion and rulesHash must be the server's (else 426).
    [Serializable]
    public sealed class FightRequest
    {
        public string offerId = "";
        public string opponentId = "";
        public BuildData build = new BuildData();
        public int rulesVersion;
        public string rulesHash = "";
    }

    // The answer of POST /v1/arena/fights and GET /v1/arena/fights/{id}.
    [Serializable]
    public sealed class FightReply
    {
        public string fightId = "";
        public string foughtAt = "";
        public int rulesVersion;
        public string rulesHash = "";
        // The seed the server drew after the ticket was spent (the core's seed is a 32-bit integer).
        public int seed;
        // The match's fingerprint, 16 hex digits: a replay of the log must give it.
        public string fingerprint = "";
        // "attacker", "defender", or "draw" (still level after five rounds).
        public string winner = "";
        public int attackerRounds;
        public int defenderRounds;
        public FighterView attacker = new FighterView();
        public FighterView defender = new FighterView();
        // The two or three effects that decided it (DuelSummary), as stable ids the phone translates.
        public string[] why = new string[0];
        // The event log (task 08): a versioned binary form, compressed, in base64.
        public int eventLogVersion;
        public string eventLog = "";
        public int ticketsLeft;
    }

    [Serializable]
    public sealed class FighterView
    {
        // Empty for a generated rival.
        public string playerId = "";
        public string displayName = "";
        public bool isRival;
        public BuildData build = new BuildData();
    }

    // One fight in a list (history, export): no log.
    [Serializable]
    public sealed class FightSummary
    {
        public string fightId = "";
        public string foughtAt = "";
        // "attacker" or "defender": the player's side in it.
        public string side = "";
        // "win", "loss" or "draw", the player's.
        public string result = "";
        public string opponentName = "";
        public bool opponentIsRival;
    }

    // GET /v1/arena/fights: the player's fights of the last 90 days, newest first.
    [Serializable]
    public sealed class FightHistoryReply
    {
        public FightSummary[] fights = new FightSummary[0];
        // The next page's cursor (GET /v1/arena/fights?cursor=...), or "" after the last page (task 17).
        public string nextCursor = "";
    }

    // GET /v1/arena/league: the season, the week, the player's league ("league_0".."league_4") and, once it has fought
    // this week, its group's table (rivals marked). The top moveCount entries go up at the week's end and the bottom
    // moveCount down.
    [Serializable]
    public sealed class LeagueReply
    {
        public int seasonId;
        public int weekOfSeason;
        public string weekEndsAt = "";
        public string league = "";
        public string groupId = "";
        public int moveCount;
        public StandingRow[] standings = new StandingRow[0];
    }

    [Serializable]
    public sealed class StandingRow
    {
        public string displayName = "";
        public bool isRival;
        public bool isMe;
        public int points;
        public int wins;
        public int losses;
    }

    // A reward the phone collects once (task 10): items by stable id ("forge_seal", "efsun_scroll", a frame) and count.
    // The phone grants a claim's items once per claimId and keeps the ids it granted; collecting again returns the same
    // claim, so a lost answer is safe to retry.
    [Serializable]
    public sealed class ClaimView
    {
        public string claimId = "";
        // "week" or "season".
        public string kind = "";
        public string period = "";
        public ClaimItem[] items = new ClaimItem[0];
        public string createdAt = "";
        public bool collected;
    }

    [Serializable]
    public sealed class ClaimItem
    {
        public string id = "";
        public int count;
    }

    // GET /v1/arena/claims: the claims not collected yet.
    [Serializable]
    public sealed class ClaimsReply
    {
        public ClaimView[] claims = new ClaimView[0];
    }
}
