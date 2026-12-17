using System.Text.RegularExpressions;

namespace Cryptforge.Mutants;

// One change to one place of a source file: an operator swapped, a constant moved by one, a boolean flipped. Written with
// its column, counted from 1 (docs/73 task 55: a line holds `0` three times, and the line alone did not say which).
public sealed record Mutant(string File, int Line, int Column, string From, string To, string Kind)
{
    public override string ToString() => $"{Path.GetFileName(File)}:{Line}:{Column + 1}: {Kind} `{From}` -> `{To}`";
}

public static class Mutator
{
    // Operators and their swaps, each matched as a whole token (a lone `<` never inside `<=`, `<<` or a generic's `<T>` by
    // the surrounding check below).
    private static readonly (string From, string To, string Kind)[] Swaps =
    {
        ("<=", "<", "boundary"), (">=", ">", "boundary"), ("<", "<=", "boundary"), (">", ">=", "boundary"),
        ("==", "!=", "negation"), ("!=", "==", "negation"), ("&&", "||", "logic"), ("||", "&&", "logic"),
        ("+", "-", "arithmetic"), ("-", "+", "arithmetic"), ("*", "/", "arithmetic"), ("/", "*", "arithmetic"),
    };

    private static readonly Regex Number = new(@"(?<![\w.])(\d+)(?![\w.])", RegexOptions.CultureInvariant);

    // The code of a line without its comment and its string and char literals (blanked, so columns stay).
    public static string Code(string line)
    {
        var chars = line.ToCharArray();
        bool inString = false, inChar = false;
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!inString && !inChar && c == '/' && i + 1 < chars.Length && chars[i + 1] == '/')
            {
                for (int j = i; j < chars.Length; j++)
                    chars[j] = ' ';
                break;
            }
            if (!inChar && c == '"' && (i == 0 || chars[i - 1] != '\\'))
            {
                inString = !inString;
                chars[i] = ' ';
                continue;
            }
            if (!inString && c == '\'' && (i == 0 || chars[i - 1] != '\\'))
            {
                inChar = !inChar;
                chars[i] = ' ';
                continue;
            }
            if (inString || inChar)
                chars[i] = ' ';
        }
        return new string(chars);
    }

    private static bool OperatorChar(char c) => "<>=!&|+-*/%^?:".IndexOf(c) >= 0;

    // Every mutant of a file, in line order. Lines that declare (using, namespace, attributes) or hold generics' angle
    // brackets are left alone where a swap would only break the build.
    public static List<Mutant> Of(string file)
    {
        var mutants = new List<Mutant>();
        string[] lines = File.ReadAllLines(file);
        bool inBlockComment = false;
        for (int n = 0; n < lines.Length; n++)
        {
            string raw = lines[n];
            string trimmed = raw.TrimStart();
            if (inBlockComment)
            {
                if (raw.Contains("*/"))
                    inBlockComment = false;
                continue;
            }
            if (trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                inBlockComment = !raw.Contains("*/");
                continue;
            }
            if (trimmed.StartsWith("using ", StringComparison.Ordinal) || trimmed.StartsWith("namespace ", StringComparison.Ordinal) ||
                trimmed.StartsWith("[", StringComparison.Ordinal) || trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;
            string code = Code(raw);
            foreach ((string from, string to, string kind) in Swaps)
            {
                for (int at = code.IndexOf(from, StringComparison.Ordinal); at >= 0; at = code.IndexOf(from, at + 1, StringComparison.Ordinal))
                {
                    char before = at > 0 ? code[at - 1] : ' ';
                    char after = at + from.Length < code.Length ? code[at + from.Length] : ' ';
                    if (OperatorChar(before) || OperatorChar(after))
                        continue;
                    // A generic's brackets, a lambda's arrow and a unary sign are not comparisons or sums.
                    if ((from == "<" || from == ">") && !(before == ' ' && after == ' '))
                        continue;
                    if ((from == "+" || from == "-" || from == "*" || from == "/") && !(before == ' ' && after == ' '))
                        continue;
                    mutants.Add(new Mutant(file, n + 1, at, from, to, kind));
                }
            }
            foreach (Match m in Number.Matches(code))
            {
                if (!long.TryParse(m.Value, out long v) || v > 1_000_000_000)
                    continue;
                mutants.Add(new Mutant(file, n + 1, m.Index, m.Value, (v + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "constant"));
            }
            foreach (Match m in Regex.Matches(code, @"\b(true|false)\b"))
                mutants.Add(new Mutant(file, n + 1, m.Index, m.Value, m.Value == "true" ? "false" : "true", "boolean"));
        }
        return mutants;
    }

    // The file's text with the mutant applied.
    public static string Apply(string text, Mutant m)
    {
        string[] lines = text.Split('\n');
        string line = lines[m.Line - 1];
        if (line.Length < m.Column + m.From.Length || string.CompareOrdinal(line, m.Column, m.From, 0, m.From.Length) != 0)
            throw new InvalidOperationException("The mutant's place does not hold its text: " + m);
        lines[m.Line - 1] = line.Substring(0, m.Column) + m.To + line.Substring(m.Column + m.From.Length);
        return string.Join('\n', lines);
    }
}
