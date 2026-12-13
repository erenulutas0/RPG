using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cryptforge.Server.Contracts;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Every wire object must be one Unity's JsonUtility reads exactly as System.Text.Json writes it (docs/73 task 02):
// a sealed [Serializable] class with a parameterless constructor, public camelCase fields only (JsonUtility ignores
// properties), field types JsonUtility supports - int, long, float, double, bool, string, another contract, or a
// one-dimensional array of those - and nothing it cannot: no dictionary, no object, no interface, no enum, no nullable
// value type, no DateTime, no unsigned type, no nested array, no polymorphism.
public sealed class ContractShapeTests
{
    private static readonly Assembly Contracts = typeof(HealthReply).Assembly;
    private static readonly Regex CamelCase = new("^[a-z][A-Za-z0-9]*$");

    private static readonly HashSet<Type> Scalars = new()
    {
        typeof(int), typeof(long), typeof(float), typeof(double), typeof(bool), typeof(string),
    };

    // The wire objects: every public non-static class of the contracts assembly.
    public static IEnumerable<Type> WireTypes() =>
        Contracts.GetExportedTypes().Where(t => t.IsClass && !(t.IsAbstract && t.IsSealed)).OrderBy(t => t.Name);

    [Test]
    public void ThereAreWireObjects()
    {
        Assert.That(WireTypes().Count(), Is.GreaterThanOrEqualTo(25), "every wire object of tasks 01-09 is in Contracts");
    }

    [TestCaseSource(nameof(WireTypes))]
    public void EveryWireObjectIsOneJsonUtilityReads(Type type)
    {
        List<string> problems = Problems(type, Contracts);
        Assert.That(problems, Is.Empty, $"{type.Name}: {string.Join("; ", problems)}");
    }

    // The check catches what it should: a class with each forbidden shape.
    [Test]
    public void TheCheckRefusesEveryForbiddenShape()
    {
        List<string> problems = Problems(typeof(BadShape), typeof(BadShape).Assembly);
        string all = string.Join("; ", problems);
        foreach (string expected in new[]
                 {
                     "not sealed", "not [Serializable]", "public properties", "Count: not camelCase", "frozen: readonly",
                     "map: a generic type", "when: a date", "hash: an unsigned type", "kind: an enum", "maybe: a nullable",
                     "grid: a multi-dimensional", "jagged: an array of arrays", "any: not a concrete type",
                 })
        {
            Assert.That(all, Does.Contain(expected));
        }
    }

    public static List<string> Problems(Type type, Assembly contracts)
    {
        var problems = new List<string>();
        if (!type.IsSealed)
            problems.Add("not sealed (no polymorphism on the wire)");
        if (type.GetCustomAttribute<SerializableAttribute>() is null)
            problems.Add("not [Serializable]");
        if (type.GetConstructor(Type.EmptyTypes) is null)
            problems.Add("no parameterless constructor");
        if (type.BaseType != typeof(object))
            problems.Add($"derives from {type.BaseType}");
        if (type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Length > 0)
            problems.Add("has public properties (JsonUtility drops them)");
        FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
        if (fields.Length == 0)
            problems.Add("has no fields");
        foreach (FieldInfo field in fields)
        {
            if (!CamelCase.IsMatch(field.Name))
                problems.Add($"{field.Name}: not camelCase");
            if (field.IsInitOnly)
                problems.Add($"{field.Name}: readonly (JsonUtility cannot set it)");
            string? why = WhyNot(field.FieldType, contracts);
            if (why is not null)
                problems.Add($"{field.Name}: {why}");
        }
        return problems;
    }

    private static string? WhyNot(Type type, Assembly contracts)
    {
        if (Scalars.Contains(type))
            return null;
        if (type.IsArray)
        {
            if (type.GetArrayRank() != 1)
                return "a multi-dimensional array";
            Type element = type.GetElementType()!;
            if (element.IsArray)
                return "an array of arrays";
            return WhyNot(element, contracts) is { } inner ? "an array of " + inner : null;
        }
        if (Nullable.GetUnderlyingType(type) is not null)
            return "a nullable value type";
        if (type.IsEnum)
            return "an enum (send a string)";
        if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
            return "a date (send ISO 8601 text)";
        if (type == typeof(ulong) || type == typeof(uint) || type == typeof(ushort))
            return "an unsigned type (send 16 hex digits)";
        if (type == typeof(object) || type.IsInterface || type.IsAbstract)
            return "not a concrete type";
        if (type.IsGenericType)
            return $"a generic type ({type.Name})";
        if (type.Assembly == contracts && type.IsClass && type.IsSealed)
            return null;
        return $"an unsupported type ({type.Name})";
    }

    // Every default object survives a round trip through the host's serializer settings unchanged, and its fields are
    // never null on the wire (no nulls that carry meaning).
    [TestCaseSource(nameof(WireTypes))]
    public void EveryWireObjectRoundTripsWithoutNulls(Type type)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        object instance = Activator.CreateInstance(type)!;
        string json = JsonSerializer.Serialize(instance, type, options);
        Assert.That(json, Does.Not.Contain("null"), $"{type.Name}: a default field is null: {json}");
        object back = JsonSerializer.Deserialize(json, type, options)!;
        Assert.That(JsonSerializer.Serialize(back, type, options), Is.EqualTo(json));
    }

    [Test]
    public void ErrorCodesAreStableSnakeCaseAndUnique()
    {
        string[] declared = typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!).ToArray();
        Assert.That(declared, Is.Unique);
        Assert.That(ErrorCodes.All, Is.EquivalentTo(declared), "ErrorCodes.All lists every code");
        Assert.That(declared, Has.All.Match("^[a-z]+(_[a-z]+)*$"));
    }
}

// Every forbidden shape at once, for TheCheckRefusesEveryForbiddenShape.
#pragma warning disable CS0649, CA1051
public class BadShape
{
    public int Count;
    public readonly int frozen = 1;
    public Dictionary<string, int> map = new();
    public DateTime when;
    public ulong hash;
    public DayOfWeek kind;
    public int? maybe;
    public int[,] grid = new int[0, 0];
    public int[][] jagged = new int[0][];
    public object any = new();
    public int Property { get; set; }
}
#pragma warning restore CS0649, CA1051
