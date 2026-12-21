using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Server/THREATS.md against the tests it names (docs/73 task 64), as PrivacyTests holds PRIVACY.md against the schema: a
// row cannot point at a test that is not there, nor stay "none yet" after its defence was built.
public sealed class ThreatModelTests
{
    // What a row without a test may say instead: why there is none, or where it is covered.
    private static readonly string[] Reasons = { "No test:", "No attack surface:", "Covered with T", "Open:" };

    private static List<(string id, string coveredBy)> Rows()
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "THREATS.md")))
            folder = Path.GetDirectoryName(folder);
        Assert.That(folder, Is.Not.Null, "Server/THREATS.md");
        var rows = new List<(string, string)>();
        foreach (string line in File.ReadLines(Path.Combine(folder!, "THREATS.md")).Where(l => Regex.IsMatch(l, @"^\| T\d+ \|")))
        {
            string[] cells = line.Trim().Trim('|').Split(" | ");
            Assert.That(cells, Has.Length.EqualTo(4), "a row is id, attack, defence, covered by: " + line[..Math.Min(80, line.Length)]);
            rows.Add((cells[0].Trim(), cells[3].Trim()));
        }
        return rows;
    }

    // The problems of a "covered by" cell: names that are no test here, or no test and no reason.
    private static List<string> Problems(string id, string cell)
    {
        var problems = new List<string>();
        Type? last = null;
        int tests = 0;
        foreach (Match name in Regex.Matches(cell, "`([^`]+)`"))
        {
            Match m = Regex.Match(name.Groups[1].Value, @"^(?<class>\w+Tests)?\.(?<method>\w+|\*)$");
            if (!m.Success)
            {
                // Code in the prose of a reason ("the order is in `FightService.Fight`") is not a test's name.
                if (name.Groups[1].Value.Contains("Tests", StringComparison.Ordinal))
                    problems.Add($"{id}: {name.Value} is not a test's name");
                continue;
            }
            if (m.Groups["class"].Success)
                last = typeof(ThreatModelTests).Assembly.GetType("Cryptforge.Server.Tests." + m.Groups["class"].Value);
            MethodInfo[] found = last?.GetMethods().Where(x => (m.Groups["method"].Value == "*" || x.Name == m.Groups["method"].Value) &&
                x.GetCustomAttributes().Any(a => a is TestAttribute or TestCaseAttribute or TestCaseSourceAttribute)).ToArray() ?? Array.Empty<MethodInfo>();
            tests += found.Length;
            if (found.Length == 0)
                problems.Add($"{id}: {name.Value} is no test here");
        }
        if (tests == 0 && problems.Count == 0 && !Reasons.Any(r => cell.StartsWith(r, StringComparison.Ordinal)))
            problems.Add($"{id}: no test and no reason: {cell}");
        return problems;
    }

    [Test]
    public void EveryRowNamesATestThatExistsOrSaysWhyThereIsNone()
    {
        List<(string id, string coveredBy)> rows = Rows();
        Assert.That(rows, Has.Count.GreaterThanOrEqualTo(45));
        Assert.That(rows.Select(r => r.id), Is.EqualTo(Enumerable.Range(1, rows.Count).Select(i => "T" + i)), "numbered in order, none missing");
        Assert.That(rows.SelectMany(r => Problems(r.id, r.coveredBy)), Is.Empty);
    }

    // The check itself catches what it is for.
    [TestCase("None yet")]
    [TestCase("the same test")]
    [TestCase("`LeagueTests.NoSuchTest`")]
    [TestCase("`NoSuchTests.Anything`")]
    [TestCase("`LeagueTests.Host` (a helper, not a test)")]
    [TestCase("`LeagueTests.ASeasonRunsEndToEnd`, `.NoSuchTest`")]
    [TestCase("`LeagueTests`")]
    public void TheCheckRefuses(string cell) => Assert.That(Problems("T0", cell), Is.Not.Empty);
}
