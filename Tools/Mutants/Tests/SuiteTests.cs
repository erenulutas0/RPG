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
            Assert.That(suite.Parts.Where(p => !Directory.Exists(Path.Combine(repo, p)) && !File.Exists(Path.Combine(repo, p))), Is.Empty, project);
        }
        Assert.That(Path.GetFileName(Suite.TestDll(Path.Combine(repo, Suite.Server))), Is.EqualTo("Cryptforge.Server.Tests.dll"));
        Assert.That(Path.GetFileName(Suite.TestDll(Path.Combine(repo, Suite.CombatChecks))), Is.EqualTo("CombatChecks.dll"));
        // The folder is the project's own framework: the server went to .NET 10 before the game's checks did.
        foreach (string project in new[] { Suite.Server, Suite.CombatChecks, Suite.TelemetryReport })
        {
            string file = Path.Combine(repo, project);
            Assert.That(File.ReadAllText(file), Does.Contain(
                $"<TargetFramework>{Path.GetFileName(Path.GetDirectoryName(Suite.TestDll(file)))}</TargetFramework>"), project);
        }
        Assert.Throws<ArgumentException>(() => Suite.Of("Tools/Other/Other.csproj"));
    }

    [Test]
    public void EverySuitesCopyHoldsWhatItsProjectsCompileAndEmbed()
    {
        // The telemetry report's copy once held its own folder alone, and the report now compiles the game's achievement
        // rules and embeds docs/76, docs/83 and the strings: the baseline did not build.
        string repo = Repo();
        foreach (string project in new[] { Suite.CombatChecks, Suite.Server, Suite.TelemetryReport })
        {
            string[] parts = Suite.Of(project).Parts.Select(p => Path.GetFullPath(Path.Combine(repo, p))).ToArray();
            bool Held(string file) =>
                parts.Any(p => string.Equals(file, p, StringComparison.OrdinalIgnoreCase) ||
                               file.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            var read = new List<string>(Compiled.Files(Path.Combine(repo, project)));
            read.AddRange(Embedded(Path.Combine(repo, project), new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
            Assert.That(read, Is.Not.Empty, project);
            Assert.That(read.Select(Path.GetFullPath).Where(f => !Held(f)), Is.Empty, project);
        }
    }

    // What a project and the projects it references embed (<EmbeddedResource Include>), as full paths.
    private static IEnumerable<string> Embedded(string project, HashSet<string> seen)
    {
        if (!seen.Add(Path.GetFullPath(project)))
            yield break;
        string folder = Path.GetDirectoryName(project)!;
        foreach (System.Xml.Linq.XElement item in System.Xml.Linq.XDocument.Load(project).Descendants())
        {
            string? include = (string?)item.Attribute("Include");
            if (include == null)
                continue;
            string path = Path.GetFullPath(Path.Combine(folder, include.Replace('\\', '/')));
            if (item.Name.LocalName == "EmbeddedResource")
                yield return path;
            else if (item.Name.LocalName == "ProjectReference")
            {
                foreach (string file in Embedded(path, seen))
                    yield return file;
            }
        }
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
