using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-8 task 144 (docs/273): the contract is closed once a phone is out there. Golden/messages.txt holds one conversation of the first phone with
// the server, every message of it, both ways. Here its requests are sent again as they stand and today's answers are held to those of that day.
// What broke is named, and for whom. WireHistoryTests holds the fields' names and types in the code; this holds what really goes over the wire: doors,
// statuses, codes, the form of a time, of an id, of a hash, the words.
public sealed class GoldenMessagesTests
{
    private sealed class Message
    {
        public string Name = "", For = "", Phone = "", Key = "", Same = "", Take = "", Gift = "", Method = "", Path = "";
        public int Days, Status;
        public string? Body, Answer;
        public override string ToString() => $"\"{Name}\" ({Method} {Path})";
    }

    private sealed class Book
    {
        public readonly List<Message> Messages = new();
        public readonly Dictionary<string, string[]> Words = new();
        public readonly Dictionary<string, (int Status, string Means)> Codes = new();
    }

    private static string File_()
    {
        string dir = TestContext.CurrentContext.TestDirectory;
        while (!File.Exists(Path.Combine(dir, "Server", "tests", "Golden", "messages.txt")))
            dir = Path.GetDirectoryName(dir) ?? throw new FileNotFoundException("Server/tests/Golden/messages.txt");
        return Path.Combine(dir, "Server", "tests", "Golden", "messages.txt");
    }

    private static Book Read()
    {
        var book = new Book();
        Message? m = null;
        foreach (string line in File.ReadAllLines(File_()))
        {
            if (line.Length == 0 || line[0] == '#' && !line.StartsWith("## ", StringComparison.Ordinal))
                continue;
            string rest = line.Length > 2 ? line[2..] : "";
            if (line.StartsWith("## ", StringComparison.Ordinal))
                book.Messages.Add(m = new Message { Name = line[3..] });
            else if (line.StartsWith("words ", StringComparison.Ordinal))
                book.Words[line[6..line.IndexOf(':')]] = line[(line.IndexOf(':') + 2)..].Split(' ');
            else if (line.StartsWith("code ", StringComparison.Ordinal))
                book.Codes[line[5..line.IndexOf(':')]] = (int.Parse(line.AsSpan(line.IndexOf(':') + 2, 3), CultureInfo.InvariantCulture), line[(line.IndexOf(':') + 6)..]);
            else if (line[0] == '>' && m!.Method.Length == 0)
                (m.Method, m.Path) = (rest.Split(' ')[0], rest.Split(' ')[1]);
            else if (line[0] == '>')
                m!.Body = rest;
            else if (line[0] == '<' && m!.Status == 0)
                m.Status = int.Parse(rest, CultureInfo.InvariantCulture);
            else if (line[0] == '<')
                m!.Answer = rest;
            else
            {
                string value = line[(line.IndexOf(':') + 2)..];
                switch (line[..line.IndexOf(':')])
                {
                    case "for": m!.For = value; break;
                    case "phone": m!.Phone = value; break;
                    case "key": m!.Key = value; break;
                    case "same": m!.Same = value; break;
                    case "take": m!.Take = value; break;
                    case "gift": m!.Gift = value; break;
                    case "clock": m!.Days = int.Parse(value, CultureInfo.InvariantCulture); break;
                    default: throw new FormatException(line);
                }
            }
        }
        return book;
    }

    private static readonly Lazy<Task<List<(Message Said, int Status, string Body)>>> Today = new(Talk);

    // The whole conversation, once: each message's answer of today.
    private static async Task<List<(Message, int, string)>> Talk()
    {
        await using TestHost host = await TestHost.Start(configure: b => b.Services.AddSingleton<IPlayGamesVerifier>(new FakePlayGamesVerifier()));
        BuildData build = DefenceTicketTests.Vanguard();
        byte[] save = Encoding.UTF8.GetBytes("{\"a\":\"" + new string('a', 200) + "\"}");
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(save);
        string List(IEnumerable<string> ids) => string.Join(",", ids.Select(i => "\"" + i + "\""));
        // The table's own ids, which the gate guards; the messages guard their places.
        var known = new Dictionary<string, string>
        {
            ["hero"] = build.heroId, ["weapon"] = build.weaponId, ["skills"] = List(build.skillIds), ["lines"] = List(build.lineTypes),
            ["rulesVersion"] = CoreIdentity.PinnedRulesVersion.ToString(CultureInfo.InvariantCulture), ["rulesHash"] = CoreIdentity.Hex(CoreIdentity.PinnedRulesHash),
            ["packed"] = Convert.ToBase64String(packed.ToArray()), ["packedSize"] = save.Length.ToString(CultureInfo.InvariantCulture),
        };
        string Fill(string text) => Regex.Replace(text, @"\$\{(\w+)\}", x => known.TryGetValue(x.Groups[1].Value, out string? v) ? v : "missing-" + x.Groups[1].Value);
        var answers = new List<(Message, int, string)>();
        foreach (Message m in Read().Messages)
        {
            if (m.Days > 0)
                host.Clock.Advance(TimeSpan.FromDays(m.Days));
            // A reward laid ready, since the week's own hangs on the luck of the fights: "gift: forge_seal:1,efsun_scroll:2".
            if (m.Gift.Length > 0)
                host.App.Services.GetRequiredService<IStore>().Write(s =>
                {
                    s.InsertClaim(new ClaimRecord("golden-week", known["playerId"], "week", "2020-01-06", m.Gift, host.Clock.GetUtcNow(), null));
                    return 0;
                });
            using var request = new HttpRequestMessage(new HttpMethod(m.Method), Fill(m.Path));
            if (m.Body is not null)
                request.Content = new StringContent(Fill(m.Body), Encoding.UTF8, "application/json");
            if (m.Phone.Length > 0)
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + known.GetValueOrDefault(m.Phone == "A" ? "token" : "token2", "none"));
            if (m.Key.Length > 0)
                request.Headers.TryAddWithoutValidation("Idempotency-Key", m.Key);
            using HttpResponseMessage response = await host.Client.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            answers.Add((m, (int)response.StatusCode, body));
            if (m.Take.Length > 0 && body.Length > 0)
            {
                using JsonDocument json = JsonDocument.Parse(body);
                foreach (string pair in m.Take.Split(' '))
                    if (At(json.RootElement, pair.Split('=')[1]) is { } value)
                        known[pair.Split('=')[0]] = value;
            }
        }
        return answers;
    }

    private static string? At(JsonElement e, string path)
    {
        foreach (string step in path.Split('.'))
        {
            if (e.ValueKind == JsonValueKind.Array && int.TryParse(step, out int i) && i < e.GetArrayLength())
                e = e[i];
            else if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(step, out e))
                return null;
        }
        return e.ToString();
    }

    // What kind of text a field holds: the form a phone was written to read.
    internal static string Kind(string text) =>
        text.Length == 0 ? "empty"
        : Regex.IsMatch(text, @"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$") ? "a time (2026-12-14T09:30:00Z)"
        : Regex.IsMatch(text, "^([0-9A-F]+|[0-9a-f]+)$") && text.Length >= 16 && text.Length % 16 == 0 ? $"{text.Length} hex digits"
        : "text";

    private static readonly string[] Base64 = { "data", "eventLog" };

    // What today's answer no longer has of the golden one, as sentences.
    internal static List<string> Broken(JsonElement was, JsonElement now, string at = "")
    {
        string name = at.Length == 0 ? "the answer" : $"`{at}`";
        string Of(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False => "true or false", JsonValueKind.Array => "a list", JsonValueKind.Object => "an object", JsonValueKind.Null => "null",
            JsonValueKind.Number => e.GetRawText().Contains('.') ? "a number with a fraction" : "a whole number", _ => "text",
        };
        if (Of(was) != Of(now))
            return new List<string> { $"{name} was {Of(was)} and is now {Of(now)}" };
        var broken = new List<string>();
        switch (was.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty p in was.EnumerateObject())
                {
                    string here = at.Length == 0 ? p.Name : at + "." + p.Name;
                    if (now.TryGetProperty(p.Name, out JsonElement value))
                        broken.AddRange(Broken(p.Value, value, here));
                    else
                        broken.Add($"`{here}` is gone");
                }
                break;
            case JsonValueKind.Array when was.GetArrayLength() > 0:
                if (now.GetArrayLength() == 0)
                    broken.Add($"{name} was a list with something in it and is now empty");
                foreach (JsonElement e in now.EnumerateArray())
                    broken.AddRange(Broken(was[0], e, at + "[]"));
                break;
            case JsonValueKind.String when was.GetString()!.Length > 0:
                string before = Kind(was.GetString()!), after = Kind(now.GetString()!);
                if (before != after)
                    broken.Add($"{name} was {before} and is now {(after == "text" ? $"\"{now.GetString()}\"" : after)}");
                else if (before.EndsWith("hex digits", StringComparison.Ordinal) && Regex.IsMatch(was.GetString()!, "[A-F]") != Regex.IsMatch(now.GetString()!, "[A-F]") &&
                         Regex.IsMatch(was.GetString()!, "[a-f]") != Regex.IsMatch(now.GetString()!, "[a-f]"))
                    broken.Add($"{name} was written in {(Regex.IsMatch(was.GetString()!, "[A-F]") ? "capital" : "small")} hex letters and is now \"{now.GetString()}\"");
                else if (Base64.Contains(at) && !Convert.TryFromBase64String(now.GetString()!, new byte[now.GetString()!.Length], out _))
                    broken.Add($"{name} is no longer base64");
                break;
        }
        return broken.Distinct().ToList();
    }

    public static IEnumerable<TestCaseData> Names() => Read().Messages.Select(m => new TestCaseData(m.Name).SetName("TheAnswerTo " + m.Name));

    [TestCaseSource(nameof(Names))]
    public async Task TheAnswerIsTheOneTheFirstPhoneReads(string name)
    {
        List<(Message Said, int Status, string Body)> today = await Today.Value;
        (Message m, int status, string body) = today.Single(a => a.Said.Name == name);
        string whom = $"{m}. This breaks: {m.For}.";
        Assert.That(status, Is.EqualTo(m.Status), $"{whom} The answer was {m.Status}: {m.Answer} It is now {status}: {body}");
        if (m.Answer is null)
        {
            Assert.That(body, Is.Empty, $"{whom} The answer had no body (or messages.txt has none for it yet: WriteTheAnswers).");
            return;
        }
        using JsonDocument was = JsonDocument.Parse(m.Answer), now = JsonDocument.Parse(body);
        List<string> broken = Broken(was.RootElement, now.RootElement);
        Assert.That(broken, Is.Empty, $"{whom} {string.Join("; ", broken)}.");
        if (now.RootElement.TryGetProperty("code", out JsonElement code))
            Assert.That(code.GetString(), Is.EqualTo(was.RootElement.GetProperty("code").GetString()), $"{whom} It knows what to do by the code.");
        if (m.Same.Length > 0)
            Assert.That(Without(body, "ticketsLeft"), Is.EqualTo(Without(today.Single(a => a.Said.Name == m.Same).Body, "ticketsLeft")), $"{whom} It must be the very answer of \"{m.Same}\".");
    }

    private static string Without(string json, string field) => Regex.Replace(json, "\"" + field + "\":\\d+", "");

    // Every word the server can say is one the first phone knows.
    [Test]
    public async Task TheServerSaysNoWordTheFirstPhoneDoesNotKnow()
    {
        Book book = Read();
        var said = new List<(string Field, string Word)>();
        said.AddRange(Enumerable.Range(0, Leagues.Count).Select(l => ("league", Leagues.LeagueId(l))));
        for (int league = 0; league < Leagues.Count; league++)
            for (int rank = 0; rank < Leagues.GroupSize; rank++)
                foreach (int points in Enumerable.Range(1, 120).Append(1000))
                    said.AddRange(Leagues.WeekReward(league, rank, points).Select(i => ("item", i.Id)));
        said.AddRange(Enum.GetValues<ArenaEffect>().Select(e => ("why", DuelSummary.Id(e))));
        var frame = new Regex("^frame_s[1-9][0-9]*_league_[0-4]$");
        foreach (int season in new[] { 1, 2, 12 })
            for (int league = 0; league < Leagues.Count; league++)
                Assert.That(frame.IsMatch(Leagues.SeasonReward(season, league).Single().Id), Is.True, "a season's frame is read by its form, since a new one comes with every season");
        foreach ((_, _, string body) in (await Today.Value).Where(a => a.Body.Length > 0))
        {
            using JsonDocument json = JsonDocument.Parse(body);
            Collect(json.RootElement, "", said);
        }
        var strange = said.Distinct().Where(s => book.Words.TryGetValue(s.Field, out string[]? known) && !known.Contains(s.Word) && !frame.IsMatch(s.Word)).ToList();
        Assert.That(strange.Select(s => $"{s.Field}: {s.Word}"), Is.Empty,
            "the phones already out do not know these words and show nothing for them: they go into a new app first, then into Golden/messages.txt");
    }

    private static void Collect(JsonElement e, string field, List<(string, string)> said)
    {
        if (e.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty p in e.EnumerateObject())
                Collect(p.Value, field == "items" && p.Name == "id" ? "item" : p.Name, said);
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (JsonElement x in e.EnumerateArray())
                Collect(x, field, said);
        else if (e.ValueKind == JsonValueKind.String && e.GetString()!.Length > 0)
            // "attacker:weapon": whose, and the effect.
            said.Add((field, field == "why" ? e.GetString()!.Split(':')[^1] : e.GetString()!));
    }

    [Test]
    public void EveryCodeKeepsItsStatusAndItsMeaning()
    {
        Dictionary<string, (int Status, string Means)> codes = Read().Codes;
        foreach ((string code, (int status, string means)) in codes)
        {
            Assert.That(ErrorCodes.All, Does.Contain(code), $"a phone out there answers \"{code}\" with: {means}");
            Assert.That(ApiErrors.StatusOf(code), Is.EqualTo(status), $"a phone out there reads {code} at {status}: {means}");
        }
        Assert.That(ErrorCodes.All.Except(codes.Keys), Is.Empty,
            "a new code: the phones already out show their general sentence for it. Never where an older code would do; and then into Golden/messages.txt with the day");
    }

    // A door the golden conversation never went through is a door nobody guards.
    [Test]
    public async Task EveryDoorOfThePhoneIsInTheConversation()
    {
        await using TestHost host = await TestHost.Start();
        var doors = host.App.Services.GetServices<EndpointDataSource>().Concat(((IEndpointRouteBuilder)host.App).DataSources).SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/v1/", StringComparison.Ordinal) && !e.RoutePattern.RawText.StartsWith("/v1/dev/", StringComparison.Ordinal))
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(method => (method, e.RoutePattern.RawText!))).Distinct().ToList();
        Assert.That(doors, Has.Count.GreaterThanOrEqualTo(27));
        List<Message> ok = Read().Messages.Where(m => m.Status < 300).ToList();
        var unguarded = doors.Where(d => !ok.Any(m => m.Method == d.method &&
            Regex.IsMatch(m.Path, "^" + Regex.Replace(d.Item2, @"\{[^}]+\}", "[^/]+") + "$"))).Select(d => d.method + " " + d.Item2);
        Assert.That(unguarded, Is.Empty, "a new door: add its message to Golden/messages.txt before a phone uses it");
    }

    // The check sees what it should.
    [TestCase("{\"a\":1}", "{\"b\":1}", "`a` is gone")]
    [TestCase("{\"a\":1}", "{\"a\":\"1\"}", "`a` was a whole number and is now text")]
    [TestCase("{\"a\":1}", "{\"a\":1.5}", "`a` was a whole number and is now a number with a fraction")]
    [TestCase("{\"a\":\"2026-12-14T09:30:00Z\"}", "{\"a\":\"14.12.2026\"}", "`a` was a time (2026-12-14T09:30:00Z) and is now \"14.12.2026\"")]
    [TestCase("{\"a\":\"2026-12-14T09:30:00Z\"}", "{\"a\":\"2026-12-14T09:30:00.123Z\"}", "`a` was a time (2026-12-14T09:30:00Z) and is now \"2026-12-14T09:30:00.123Z\"")]
    [TestCase("{\"a\":\"0E7077FD7DB78B0E\"}", "{\"a\":\"0E7077FD\"}", "`a` was 16 hex digits and is now \"0E7077FD\"")]
    [TestCase("{\"a\":\"0E7077FD7DB78B0E\"}", "{\"a\":\"0e7077fd7db78b0e\"}", "`a` was written in capital hex letters and is now \"0e7077fd7db78b0e\"")]
    [TestCase("{\"a\":[{\"b\":true}]}", "{\"a\":[{\"b\":true},{}]}", "`a[].b` is gone")]
    [TestCase("{\"a\":[{\"b\":true}]}", "{\"a\":[]}", "`a` was a list with something in it and is now empty")]
    [TestCase("{\"a\":{\"b\":\"x\"}}", "{\"a\":null}", "`a` was an object and is now null")]
    [TestCase("{\"a\":\"x\"}", "{\"a\":\"\"}", "`a` was text and is now empty")]
    public void ABrokenAnswerIsNamed(string was, string now, string sentence)
    {
        using JsonDocument a = JsonDocument.Parse(was), b = JsonDocument.Parse(now);
        Assert.That(Broken(a.RootElement, b.RootElement), Is.EqualTo(new[] { sentence }));
    }

    [TestCase("{\"a\":1}", "{\"a\":2,\"new\":[1]}")]
    [TestCase("{\"a\":\"\"}", "{\"a\":\"something\"}")]
    [TestCase("{\"a\":[]}", "{\"a\":[1]}")]
    [TestCase("{\"a\":\"0E7077FD7DB78B0E\"}", "{\"a\":\"1234567812345678\"}")]
    public void WhatANewerServerAddsBreaksNobody(string was, string now)
    {
        using JsonDocument a = JsonDocument.Parse(was), b = JsonDocument.Parse(now);
        Assert.That(Broken(a.RootElement, b.RootElement), Is.Empty);
    }

    [Test, Explicit("docs/273: writes today's answers into Golden/messages.txt where a message has none yet; run it by name.")]
    public async Task WriteTheAnswers()
    {
        List<(Message Said, int Status, string Body)> today = await Today.Value;
        var lines = new List<string>();
        string? name = null;
        string[] old = File.ReadAllLines(File_());
        for (int i = 0; i < old.Length; i++)
        {
            lines.Add(old[i]);
            if (old[i].StartsWith("## ", StringComparison.Ordinal))
                name = old[i][3..];
            bool status = Regex.IsMatch(old[i], @"^< \d{3}$");
            if (!status || i + 1 < old.Length && old[i + 1].StartsWith("< ", StringComparison.Ordinal))
                continue;
            (Message m, int now, string body) = today.Single(a => a.Said.Name == name);
            Assert.That(now, Is.EqualTo(m.Status), $"{m}: {body}");
            if (body.Length > 0)
                lines.Add("< " + Regex.Replace(body, "\"(secret|token)\":\"[0-9a-f]{64}\"", k => $"\"{k.Groups[1].Value}\":\"{new string('a', 64)}\""));
        }
        File.WriteAllText(File_(), string.Join("\n", lines) + "\n");
    }
}
