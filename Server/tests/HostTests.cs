using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The host on a free local port, talked to over real HTTP (no test-host package is on docs/73's list).
public sealed class HostTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static async Task<(TestHost host, HttpClient client)> Start(string environment)
    {
        TestHost host = await TestHost.Start(environment);
        return (host, host.Client);
    }

    [Test]
    public async Task HealthzAnswersWithTheRules()
    {
        (TestHost app, HttpClient client) = await Start("Production");
        await using (app)
        {
            HttpResponseMessage response = await client.GetAsync("/healthz");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            HealthReply? reply = await response.Content.ReadFromJsonAsync<HealthReply>(Json);
            Assert.That(reply, Is.Not.Null);
            Assert.That(reply!.status, Is.EqualTo("ok"));
            Assert.That(reply.rulesVersion, Is.EqualTo(CoreIdentity.PinnedRulesVersion));
            Assert.That(reply.rulesHash, Is.EqualTo(CoreIdentity.Hex(CoreIdentity.PinnedRulesHash)));
        }
    }

    [Test]
    public async Task TheWireUsesTheContractsFieldNames()
    {
        (TestHost app, HttpClient client) = await Start("Production");
        await using (app)
        {
            string body = await client.GetStringAsync("/healthz");
            using JsonDocument document = JsonDocument.Parse(body);
            string[] names = document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
            Assert.That(names, Is.EqualTo(new[] { "rulesHash", "rulesVersion", "status" }), body);
        }
    }

    [Test]
    public async Task TheDevDuelPlaysTheCoresFixedDuel()
    {
        (TestHost app, HttpClient client) = await Start("Development");
        await using (app)
        {
            DevDuelReply? reply = await client.GetFromJsonAsync<DevDuelReply>("/v1/dev/duel", Json);
            Cryptforge.Arena.DuelMatch expected = CoreIdentity.DevDuel();
            Assert.That(reply, Is.Not.Null);
            Assert.That(reply!.seed, Is.EqualTo(CoreIdentity.DevDuelSeed));
            Assert.That(reply.winner, Is.EqualTo(expected.Winner));
            Assert.That(reply.fingerprint, Is.EqualTo(CoreIdentity.Hex(expected.Fingerprint)));
            Assert.That(reply.rulesVersion, Is.EqualTo(CoreIdentity.PinnedRulesVersion));
        }
    }

    [Test]
    public async Task TheDevDuelDoesNotExistOutsideDevelopment()
    {
        (TestHost app, HttpClient client) = await Start("Production");
        await using (app)
        {
            HttpResponseMessage response = await client.GetAsync("/v1/dev/duel");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}
