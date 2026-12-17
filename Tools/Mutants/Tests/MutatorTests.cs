using Cryptforge.Mutants;
using NUnit.Framework;

namespace Cryptforge.Mutants.Tests;

public sealed class MutatorTests
{
    private string _file = "";

    [SetUp]
    public void Write() => _file = Path.Combine(Path.GetTempPath(), "mutants-" + Guid.NewGuid().ToString("N") + ".cs");

    [TearDown]
    public void Remove() => File.Delete(_file);

    private List<Mutant> Of(string text)
    {
        File.WriteAllText(_file, text);
        return Mutator.Of(_file);
    }

    [Test]
    public void ComparisonsSumsConstantsAndBooleansAreFound()
    {
        List<Mutant> m = Of("        if (a < b && c >= 10) return x + y == true;\n");
        Assert.That(m.Select(x => x.Kind + " " + x.From + ">" + x.To), Is.SupersetOf(new[]
        {
            "boundary <><=", "logic &&>||", "boundary >=>>", "constant 10>11", "arithmetic +>-", "negation ==>!=", "boolean true>false"
        }));
    }

    [Test]
    public void GenericsCommentsAndStringsAreLeftAlone()
    {
        List<Mutant> m = Of("        var list = new List<int>(); // a < b and 5\n        string s = \"x + 1 < 2\";\n        using System;\n");
        Assert.That(m.Where(x => x.Kind == "boundary"), Is.Empty, "a generic's brackets and a comment's < are not comparisons");
        Assert.That(m.Where(x => x.Kind == "arithmetic"), Is.Empty);
        Assert.That(m.Where(x => x.Kind == "constant"), Is.Empty);
    }

    [Test]
    public void ApplyChangesOnePlaceOnly()
    {
        string text = "a < b;\nc < d;\n";
        List<Mutant> m = Of(text);
        Mutant second = m.First(x => x.Line == 2 && x.From == "<");
        Assert.That(Mutator.Apply(text, second), Is.EqualTo("a < b;\nc <= d;\n"));
        Assert.That(second.ToString(), Does.EndWith(":2:3: boundary `<` -> `<=`"), "the line and the column, from 1");
    }
}
