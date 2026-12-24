using Cryptforge.Mutants;
using NUnit.Framework;

namespace Cryptforge.Mutants.Tests;

// docs/73 task 45: the flags, the work copy and the project's compiled files.
public sealed class WorkspaceTests
{
    private string _root = "";

    [SetUp]
    public void Make() => Directory.CreateDirectory(_root = Path.Combine(Path.GetTempPath(), "mutants-" + Guid.NewGuid().ToString("N")));

    [TearDown]
    public void Remove() => Directory.Delete(_root, true);

    private string Write(string relative, string text)
    {
        string path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return Path.GetFullPath(path);
    }

    [Test]
    public void FreshIsASwitchAnywhere()
    {
        foreach (string[] args in new[]
        {
            new[] { "--fresh", "--folder", "Assets/X", "--max", "5" },
            new[] { "--folder", "Assets/X", "--fresh", "--max", "5" },
            new[] { "--folder", "Assets/X", "--max", "5", "--fresh" },
            new[] { "--folder=Assets/X", "--fresh", "--max=5" },
        })
        {
            Dictionary<string, string> o = Options.Parse(args);
            Assert.That(o, Is.EquivalentTo(new Dictionary<string, string> { ["fresh"] = "1", ["folder"] = "Assets/X", ["max"] = "5" }),
                string.Join(' ', args));
        }
        Assert.That(Options.Parse(new[] { "--max", "5" }).ContainsKey("fresh"), Is.False);
    }

    [Test]
    public void AMissingValueAnUnknownNameAndAStrayWordAreRefused()
    {
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "--folder" }), "the last option without its value");
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "--folder", "--fresh" }), "an option is not a value");
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "--folders", "x" }));
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "x" }));
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "--fresh=1" }));
        Assert.Throws<ArgumentException>(() => Options.Parse(new[] { "--max", "1", "--max", "2" }));
    }

    [Test]
    public void TheCopyIsCheckedByHashEveryRun()
    {
        string source = Path.Combine(_root, "source"), work = Path.Combine(_root, "work");
        string[] parts = { "Scripts" };
        Write("source/Scripts/A.cs", "a < b;");
        Write("source/Scripts/Deep/B.cs", "c;");
        Write("source/Scripts/A.cs.meta", "meta");
        Write("source/Scripts/bin/Out.dll", "built");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(2, 2, 0)));
        Assert.That(File.Exists(Path.Combine(work, "Scripts", "A.cs.meta")), Is.False);
        Assert.That(File.Exists(Path.Combine(work, "Scripts", "bin", "Out.dll")), Is.False);
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(2, 0, 0)), "nothing moved: nothing copied");

        // A mutant left behind by a killed run (same length), a file the source dropped, a change in the source.
        Write("work/Scripts/A.cs", "a > b;");
        Write("work/Scripts/Gone.cs", "old");
        Write("work/Scripts/bin/Keep.dll", "a build's own");
        Write("source/Scripts/Deep/B.cs", "c + d;");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(2, 2, 1)));
        Assert.That(File.ReadAllText(Path.Combine(work, "Scripts", "A.cs")), Is.EqualTo("a < b;"));
        Assert.That(File.ReadAllText(Path.Combine(work, "Scripts", "Deep", "B.cs")), Is.EqualTo("c + d;"));
        Assert.That(File.Exists(Path.Combine(work, "Scripts", "Gone.cs")), Is.False);
        Assert.That(File.Exists(Path.Combine(work, "Scripts", "bin", "Keep.dll")), Is.True, "the build's folders are left alone");

        Assert.That(Copy.Prepare(source, work, true, parts), Is.EqualTo(new Copy.Sync(2, 2, 0)), "--fresh makes it again");
        Assert.That(File.Exists(Path.Combine(work, "Scripts", "bin", "Keep.dll")), Is.False);
    }

    [Test]
    public void APartMayBeOneFile()
    {
        // The telemetry report embeds two pages of docs/, not the folder.
        string source = Path.Combine(_root, "source"), work = Path.Combine(_root, "work");
        string[] parts = { "docs/76.md" };
        Write("source/docs/76.md", "table");
        Write("source/docs/77.md", "not asked for");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(1, 1, 0)));
        Assert.That(File.ReadAllText(Path.Combine(work, "docs", "76.md")), Is.EqualTo("table"));
        Assert.That(File.Exists(Path.Combine(work, "docs", "77.md")), Is.False);
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(1, 0, 0)), "nothing moved: nothing copied");

        Write("work/docs/76.md", "tablx");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(1, 1, 0)), "a changed copy is put back");
        Assert.That(File.ReadAllText(Path.Combine(work, "docs", "76.md")), Is.EqualTo("table"));

        File.Delete(Path.Combine(source, "docs", "76.md"));
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(0, 0, 1)), "gone from the source, gone from the copy");
        Assert.That(File.Exists(Path.Combine(work, "docs", "76.md")), Is.False);
    }

    [Test]
    public void APartThatChangedItsKindIsMended()
    {
        // The source holds a folder where the copy holds a file of its name, then a file where the copy holds the folder.
        string source = Path.Combine(_root, "source"), work = Path.Combine(_root, "work");
        string[] parts = { "docs/76.md" };
        Write("source/docs/76.md/A.md", "a");
        Write("work/docs/76.md", "an old file");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(1, 1, 1)));
        Assert.That(File.ReadAllText(Path.Combine(work, "docs", "76.md", "A.md")), Is.EqualTo("a"));

        Directory.Delete(Path.Combine(source, "docs", "76.md"), true);
        Write("source/docs/76.md", "a file again");
        Assert.That(Copy.Prepare(source, work, false, parts), Is.EqualTo(new Copy.Sync(1, 1, 1)));
        Assert.That(File.ReadAllText(Path.Combine(work, "docs", "76.md")), Is.EqualTo("a file again"));
    }

    [Test]
    public void TheGuardPutsTheFileBackOnce()
    {
        string file = Write("A.cs", "mutated");
        byte[] original = { 0xEF, 0xBB, 0xBF, (byte)'a' };
        Assert.That(Guard.Restore(), Is.False, "nothing held");
        Guard.Hold(file, original);
        Assert.That(Guard.Restore(), Is.True);
        Assert.That(File.ReadAllBytes(file), Is.EqualTo(original), "byte for byte, its mark included");
        File.WriteAllText(file, "again");
        Assert.That(Guard.Restore(), Is.False, "released");
        Assert.That(File.ReadAllText(file), Is.EqualTo("again"));
    }

    [Test]
    public void TheCompiledFilesReadRecursivePatternsExcludesAndRemoves()
    {
        string a = Write("Assets/Arena/A.cs", "");
        string b = Write("Assets/Arena/Deep/B.cs", "");
        string c = Write("Assets/Arena/Deep/Unity/C.cs", "");
        string d = Write("Assets/Rules/D.cs", "");
        string e = Write("Assets/Rules/E.Resume.cs", "");
        string f = Write("Assets/Rules/F.cs", "");
        string g = Write("Assets/Single/G.cs", "");
        Write("Assets/Rules/Notes.txt", "");
        Write("Assets/Rules/Sub/H.cs", "");
        string project = Write("Tools/Checks/Checks.csproj", """
            <Project>
              <ItemGroup>
                <Compile Include="../../Assets/Arena/**/*.cs" />
                <Compile Remove="../../Assets/Arena/Deep/Unity/**" />
                <Compile Include="../../Assets/Rules/*.cs" Exclude="../../Assets/Rules/*.Resume.cs" />
                <Compile Include="..\..\Assets\Single\G.cs;../../Assets/Missing/M.cs" />
                <Compile Remove="../../Assets/Rules/F.cs" />
              </ItemGroup>
            </Project>
            """);
        Assert.That(Compiled.Files(project), Is.EquivalentTo(new[] { a, b, d, g }));
        Assert.That(new[] { c, e, f }, Has.None.AnyOf(Compiled.Files(project)));
    }

    [Test]
    public void TheCombatChecksProjectReadsItsArenaAndDropsItsRemovedTest()
    {
        string repo = TestContext.CurrentContext.TestDirectory;
        while (repo != null && !Directory.Exists(Path.Combine(repo, "Tools", "CombatChecks")))
            repo = Path.GetDirectoryName(repo)!;
        Assume.That(repo, Is.Not.Null);
        HashSet<string> files = Compiled.Files(Path.Combine(repo!, "Tools", "CombatChecks", "CombatChecks.csproj"));
        string arena = Path.GetFullPath(Path.Combine(repo!, "Assets", "_Project", "Scripts", "Arena", "DuelCore.cs"));
        string removed = Path.GetFullPath(Path.Combine(repo!, "Assets", "_Project", "Tests", "EditMode", "EnemyThemeArtTests.cs"));
        Assert.That(files, Does.Contain(arena), "Arena/**/*.cs is read");
        Assert.That(files, Does.Not.Contain(removed), "a <Compile Remove> is read");
    }

    // docs/73 task 55: a copy at E:/lead-tmp/m55/Localisation ran 218 tests for a Localisation filter of 18.
    [Test]
    public void AFilterWordInTheTestDllsPathIsFound()
    {
        const string dll = @"E:\lead-tmp\m55\Localisation\Tools\CombatChecks\bin\Release\net9.0\CombatChecks.dll";
        Assert.That(Filter.WordsInPath("FullyQualifiedName~Localisation|FullyQualifiedName~WordsReview", dll),
            Is.EqualTo(new[] { "Localisation" }));
        Assert.That(Filter.WordsInPath("FullyQualifiedName!~Slow&FullyQualifiedName!~Combat", dll), Is.EqualTo(new[] { "Combat" }),
            "a !~ drops every test");
        Assert.That(Filter.WordsInPath("~lead-tmp", dll), Is.EqualTo(new[] { "lead-tmp" }), "a bare ~ is FullyQualifiedName");
        Assert.That(Filter.WordsInPath("(FullyQualifiedName~m55/Localisation)", dll), Is.EqualTo(new[] { "m55/Localisation" }));
        Assert.That(Filter.WordsInPath("Name~Localisation|ClassName~Combat", dll), Is.Empty, "other properties hold no path");
        Assert.That(Filter.WordsInPath("FullyQualifiedName~LocalisationTests|FullyQualifiedName~localisation", dll), Is.Empty,
            "case counts, as NUnit matches");
    }

    [Test]
    public void SkipNamesFilesByPattern()
    {
        Assert.That(Skip.Matches(@"E:\w\Assets\Core\FootworkRule.cs", "FootworkRule.cs;*Pilot.cs"), Is.True);
        Assert.That(Skip.Matches(@"E:\w\Assets\Core\OpenMapPilot.cs", "FootworkRule.cs;*Pilot.cs"), Is.True);
        Assert.That(Skip.Matches(@"E:\w\Assets\Core\PlayerProfile.cs", "FootworkRule.cs;*Pilot.cs"), Is.False);
        Assert.That(Skip.Matches(@"E:\w\Assets\Core\Pilot.cs.txt", "*Pilot.cs"), Is.False, "the whole name");
        Assert.That(Skip.Matches(@"E:\w\Assets\Core\PlayerProfile.cs", null), Is.False);
    }
}
