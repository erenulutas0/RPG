using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

public sealed class HandshakeTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static HandshakeRequest Good() => new()
    {
        appVersion = "0.9.3",
        wireVersion = WireVersion.Current,
        rulesVersion = CoreIdentity.PinnedRulesVersion,
        rulesHash = CoreIdentity.Hex(CoreIdentity.PinnedRulesHash),
    };

    [Test]
    public void TheGateAcceptsTheServersRules()
    {
        Assert.That(VersionGate.Check(Good(), "0.1"), Is.Null);
        HandshakeRequest lower = Good();
        lower.rulesHash = lower.rulesHash.ToLowerInvariant();
        Assert.That(VersionGate.Check(lower, "0.1"), Is.Null, "hex is read in either case");
    }

    [Test]
    public void TheGateAsksForAnUpdateOnAnyMismatch()
    {
        HandshakeRequest wire = Good();
        wire.wireVersion = WireVersion.Current + 1;
        HandshakeRequest version = Good();
        version.rulesVersion = CoreIdentity.PinnedRulesVersion - 1;
        HandshakeRequest hash = Good();
        hash.rulesHash = "0000000000000000";
        HandshakeRequest old = Good();
        old.appVersion = "0.0.9";
        foreach (HandshakeRequest request in new[] { wire, version, hash, old })
            Assert.That(VersionGate.Check(request, "0.1"), Is.EqualTo(ErrorCodes.UpdateRequired));
    }

    [TestCase("")]
    [TestCase("1")]
    [TestCase("1.")]
    [TestCase("1.2.3.4.5")]
    [TestCase("1.-2")]
    [TestCase("v1.2")]
    [TestCase("1.2 ")]
    [TestCase("9999999999.0")]
    public void AnAppVersionThatIsNotOneIsABadRequest(string text)
    {
        HandshakeRequest request = Good();
        request.appVersion = text;
        Assert.That(VersionGate.Check(request, "0.1"), Is.EqualTo(ErrorCodes.BadRequest));
    }

    [Test]
    public void AppVersionsCompareByNumberNotText()
    {
        Assert.That(VersionGate.TryParseAppVersion("1.10", out Version ten), Is.True);
        Assert.That(VersionGate.TryParseAppVersion("1.9.9", out Version nine), Is.True);
        Assert.That(ten, Is.GreaterThan(nine));
        Assert.That(VersionGate.TryParseAppVersion("1.4", out Version a) && VersionGate.TryParseAppVersion("1.4.0.0", out Version b) && a == b,
            Is.True);
    }

    [Test]
    public async Task TheEndpointAnswersTheReplyOr426()
    {
        await using TestHost host = await TestHost.Start();
        HttpResponseMessage ok = await host.Client.PostAsJsonAsync("/v1/handshake", Good(), Json);
        Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        HandshakeReply? reply = await ok.Content.ReadFromJsonAsync<HandshakeReply>(Json);
        Assert.That(reply!.rulesHash, Is.EqualTo(CoreIdentity.Hex(CoreIdentity.PinnedRulesHash)));
        Assert.That(reply.wireVersion, Is.EqualTo(WireVersion.Current));
        Assert.That(reply.serverTime, Is.EqualTo(WireTime.Format(host.Clock.GetUtcNow())));

        HandshakeRequest stale = Good();
        stale.rulesHash = "0000000000000000";
        HttpResponseMessage refused = await host.Client.PostAsJsonAsync("/v1/handshake", stale, Json);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.UpgradeRequired));
        ErrorReply? error = await refused.Content.ReadFromJsonAsync<ErrorReply>(Json);
        Assert.That(error!.code, Is.EqualTo(ErrorCodes.UpdateRequired));
    }

    [Test]
    public async Task MalformedBodiesAreErrorRepliesNotExceptions()
    {
        await using TestHost host = await TestHost.Start();
        foreach (string body in new[] { "{", "[]", "null", "{\"rulesVersion\":\"two\"}" })
        {
            HttpResponseMessage response = await host.Client.PostAsync("/v1/handshake",
                new StringContent(body, Encoding.UTF8, "application/json"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), body);
            ErrorReply? error = await response.Content.ReadFromJsonAsync<ErrorReply>(Json);
            Assert.That(error!.code, Is.EqualTo(ErrorCodes.BadRequest), body);
        }
        HttpResponseMessage text = await host.Client.PostAsync("/v1/handshake", new StringContent("hello", Encoding.UTF8, "text/plain"));
        Assert.That(text.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        HttpResponseMessage big = await host.Client.PostAsync("/v1/handshake",
            new StringContent(new string(' ', JsonBody.DefaultLimit + 1), Encoding.UTF8, "application/json"));
        Assert.That(big.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }

    [Test]
    public async Task AnUnknownPathIsANotFoundErrorReply()
    {
        await using TestHost host = await TestHost.Start();
        HttpResponseMessage response = await host.Client.GetAsync("/v1/nothing-here");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        ErrorReply? error = await response.Content.ReadFromJsonAsync<ErrorReply>(Json);
        Assert.That(error!.code, Is.EqualTo(ErrorCodes.NotFound));
    }
}
