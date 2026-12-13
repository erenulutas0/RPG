using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;

namespace Cryptforge.Server.Rules;

// A ranked build as the phone proposes it, checked strictly (docs/73 task 07). The game's resolver repairs what it is
// given - an unknown weapon becomes the hero's first, missing skills are filled - which is right for a local save and
// wrong for a server: here an unknown id, a weapon the hero cannot carry, a skill it does not have, a duplicate, a wrong
// count of skills or lines, a line outside the hero's ranked pool or an unknown policy is refused, never repaired.
// A handicap cannot be sent at all (BuildData has no field for one).
public static class RankedBuilds
{
    public const string Careful = "careful";
    public const string Bold = "bold";

    // The build, or the reason it is refused (an English sentence for the error's message).
    public static (ArenaBuild? build, string? refused) Check(BuildData? data, ArenaRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (data is null)
            return (null, "A build is required.");
        ArenaHero? hero = data.heroId is null ? null : rules.Hero(data.heroId);
        if (hero is null)
            return (null, "Unknown hero.");
        if (data.weaponId is null || rules.Weapon(data.weaponId) is null || !hero.Carries(data.weaponId))
            return (null, "This hero cannot carry that weapon.");

        string[] skills = data.skillIds ?? Array.Empty<string>();
        if (skills.Length != DuelRules.SkillSlots)
            return (null, $"A build has exactly {DuelRules.SkillSlots} skills.");
        if (skills.Distinct(StringComparer.Ordinal).Count() != skills.Length)
            return (null, "A skill appears twice.");
        if (skills.Any(id => id is null || !hero.SkillIds.Contains(id) || rules.Skill(id) is null))
            return (null, "A skill is not this hero's.");

        ArenaPolicy policy;
        if (data.policy == Careful)
            policy = ArenaPolicy.Careful;
        else if (data.policy == Bold)
            policy = ArenaPolicy.Bold;
        else
            return (null, "policy is \"careful\" or \"bold\".");

        string[] lineNames = data.lineTypes ?? Array.Empty<string>();
        if (lineNames.Length != rules.RankedLines)
            return (null, $"A ranked build has exactly {rules.RankedLines} line types.");
        var lines = new List<ArenaStat>(lineNames.Length);
        foreach (string name in lineNames)
        {
            // By name only: Enum.TryParse would also take "0" or "Damage, Armour".
            if (name is null || !Enum.GetNames<ArenaStat>().Contains(name, StringComparer.Ordinal))
                return (null, "Unknown line type.");
            ArenaStat stat = Enum.Parse<ArenaStat>(name);
            if (!rules.InRankedPool(stat, hero))
                return (null, "A line type is outside this hero's ranked pool.");
            if (lines.Contains(stat))
                return (null, "A line type appears twice.");
            lines.Add(stat);
        }

        ArenaBuild build = ArenaBuild.Ranked(hero.Id, data.weaponId, skills, policy, lines, rules.Version);
        // The resolver must take it as it is: no repair happened.
        ArenaFighter fighter = ArenaResolver.Resolve(build, rules);
        if (fighter.Weapon.Id != data.weaponId || !fighter.Skills.Select(s => s.Id).SequenceEqual(skills) ||
            !fighter.LineTypes.SequenceEqual(lines))
            return (null, "The build is not one the rules take as it is.");
        return (build, null);
    }

    // The wire form of a ranked build (ids only).
    public static BuildData Data(ArenaBuild build) => new()
    {
        heroId = build.HeroId,
        weaponId = build.WeaponId,
        skillIds = build.SkillIds.ToArray(),
        policy = build.Policy == ArenaPolicy.Bold ? Bold : Careful,
        lineTypes = build.LineTypes.Select(stat => stat.ToString()).ToArray(),
    };

    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    // How a build is stored: the BuildData as JSON.
    public static string ToJson(BuildData data) => JsonSerializer.Serialize(data, Json);

    public static BuildData FromJson(string json) =>
        JsonSerializer.Deserialize<BuildData>(json, Json) ?? throw new InvalidDataException("A stored build is empty.");

    // The build's content hash, 16 hex digits (the core's own hash of ids and levels).
    public static string HashOf(ArenaBuild build) => CoreIdentity.Hex(build.Hash);
}
