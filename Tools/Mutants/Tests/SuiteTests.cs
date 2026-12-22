using Cryptforge.Mutants;
using NUnit.Framework;

namespace Cryptforge.Mutants.Tests;

// docs/73 task 67: the server's tests as a second project, and a run dealt out over several copies.
public sealed class SuiteTests
{
    private static string Repo()
    {
        string? repo = TestContext.CurrentContext.TestDirectory;
        while (repo != null && !Directory.Exists(Path.Combine(repo, "Tools", "CombatChecks")))
            repo = Path.GetDirectoryName(repo);
        Assume.That(repo, Is.Not.Null);
        return repo!;
    }

    [Test]
    public void TheServersTestsCompileTheRulesAndTheArenasCore()
    {
        string repo = Repo();
        HashSet<string> files = Compiled.Files(Path.Combine(repo, Suite.Server));
        string At(string relative) => Path.GetFullPath(Path.Combine(repo, relative));
        Assert.That(files, Does.Contain(At("Server/src/Rules/Glicko2.cs")), "a referenced project's own files");
        Assert.That(files, Does.Contain(At("Assets/_Project/Scripts/Arena/DuelCore.cs")), "a reference's reference");
        Assert.That(files, Does.Contain(At("Server/tests/RatingTests.cs")));
        Assert.That(files.Where(f => f.Contains("CrashWriter")), Is.Empty, "built beside the tests, not loaded by them");
        Assert.That(files.Where(f => f.Replace('\\', '/').Contains("/obj/")), Is.Empty);
    }

    [Test]
    public void EveryPartOfASuiteIsInTheRepository()
    {
        string repo = Repo();
        foreach (string project in new[] { Suite.CombatChecks, Suite.Server, Suite.TelemetryReport })
        {
            Suite suite = Suite.Of(project);
            Assert.That(File.Exists(Path.Combine(repo, suite.Project)), project);
            // A sparse checkout (the CI workflow's) may leave the server out; the project's own part is there.
            Assert.That(suite.Parts.Where(p => !Directory.Exists(Path.Combine(repo, p))), Is.Empty, project);
        }
        Assert.That(Path.GetFileName(Suite.TestDll(Path.Combine(repo, Suite.Server))), Is.EqualTo("Cryptforge.Server.Tests.dll"));
        Assert.That(Path.GetFileName(Suite.TestDll(Path.Combine(repo, Suite.CombatChecks))), Is.EqualTo("CombatChecks.dll"));
        Assert.Throws<ArgumentException>(() => Suite.Of("Tools/Other/Other.csproj"));
    }

    [Test]
    public void TheShardsTogetherTryEveryMutantOnce()
    {
        int[] all = Enumerable.Range(0, 10).ToArray();
        IEnumerable<int> dealt = Enumerable.Range(1, 4).SelectMany(i => Shard.Parse(i + "/4").Of(all));
        Assert.That(dealt, Is.EquivalentTo(all));
        Assert.That(Shard.Parse(null).Of(all), Is.EqualTo(all), "no shard is the whole run");
        foreach (string bad in new[] { "0/4", "5/4", "1", "a/b", "1/0" })
            Assert.Throws<ArgumentException>(() => Shard.Parse(bad), bad);
    }

    [Test]
    public void AnEarlierReportsSurvivorsAreTriedAgain()
    {
        string work = Path.GetFullPath("work");
        var lives = new Mutant(Path.Combine(work, "Rules", "A.cs"), 3, 4, "<", "<=", "boundary");
        var dies = new Mutant(Path.Combine(work, "Rules", "A.cs"), 3, 9, "1", "2", "constant");
        string report = "| Verdict | Place | Change |\r\n" + Again.Line(lives, "SURVIVED", work) + "\r\n" + Again.Line(dies, "killed", work) + "\r\n";
        Assert.That(report, Does.Contain("| SURVIVED | `Rules/A.cs:3:5` | boundary: `<` -> `<=` |"));
        HashSet<string> again = Again.Survivors(report);
        Assert.That(again, Is.EquivalentTo(new[] { Again.Line(lives, "SURVIVED", work) }));
    }

    [Test]
    public void AFilterIsWrittenAsNUnitsOwn()
    {
        Assert.That(Filter.ToXml("FullyQualifiedName~ArenaTests"), Is.EqualTo("<filter><test re=\"1\">ArenaTests</test></filter>"));
        Assert.That(Filter.ToXml("FullyQualifiedName~A.B|Name!~C&(FullyQualifiedName~D|Name~E)"),
            Is.EqualTo("<filter><or><test re=\"1\">A\\.B</test><and><not><name re=\"1\">C</name></not>" +
                       "<or><test re=\"1\">D</test><name re=\"1\">E</name></or></and></or></filter>"), "`&` binds closer than `|`");
        foreach (string bad in new[] { "", "Category=Slow", "FullyQualifiedName~A)", "(FullyQualifiedName~A", "FullyQualifiedName~A||Name~B" })
            Assert.Throws<ArgumentException>(() => Filter.ToXml(bad), bad);
    }
}
