using System.Net;
using System.Net.Http.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 19 (docs/73 section 5, T20 and T38): X-Forwarded-For is read only from the addresses Server:TrustedProxies lists,
// and only the last hop that is not a listed proxy counts; /metricz lives on its own loopback port.
public sealed class ProxyTests
{
    private static IPAddress Ip(string text) => IPAddress.Parse(text);

    [Test]
    public void OnlyAListedProxysHeaderIsReadAndOnlyItsLastUnlistedHop()
    {
        TrustedProxies none = TrustedProxies.Parse(null);
        TrustedProxies one = TrustedProxies.Parse("127.0.0.1");
        TrustedProxies two = TrustedProxies.Parse("127.0.0.1, 10.0.0.0/8");
        Assert.Multiple(() =>
        {
            // No proxy listed: a forged header changes nothing.
            Assert.That(Limits.ClientAddress(Ip("198.51.100.9"), "1.2.3.4", none), Is.EqualTo(Ip("198.51.100.9")));
            // A header from an unlisted address is a forgery, even with proxies listed.
            Assert.That(Limits.ClientAddress(Ip("198.51.100.9"), "1.2.3.4", one), Is.EqualTo(Ip("198.51.100.9")));
            // From the listed proxy: the client it names.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "203.0.113.5", one), Is.EqualTo(Ip("203.0.113.5")));
            // A chain of two proxies (the second in a listed range): the last hop that is not a proxy.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "203.0.113.5, 10.1.2.3", two), Is.EqualTo(Ip("203.0.113.5")));
            // A forged entry on the left of the chain is never read.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "6.6.6.6, 203.0.113.5, 10.1.2.3", two), Is.EqualTo(Ip("203.0.113.5")));
            // Every hop a proxy: the leftmost one.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "10.9.9.9, 10.1.2.3", two), Is.EqualTo(Ip("10.9.9.9")));
            // IPv6, bare, in brackets with a port, and an IPv4 with a port.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "2001:db8:1:2::7", one), Is.EqualTo(Ip("2001:db8:1:2::7")));
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "[2001:db8:1:2::7]:443", one), Is.EqualTo(Ip("2001:db8:1:2::7")));
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "203.0.113.5:5100", one), Is.EqualTo(Ip("203.0.113.5")));
            // A listed IPv6 proxy and an IPv4-mapped remote.
            Assert.That(Limits.ClientAddress(Ip("::ffff:127.0.0.1"), "203.0.113.5", one), Is.EqualTo(Ip("203.0.113.5")));
            Assert.That(Limits.ClientAddress(Ip("2001:db8::1"), "203.0.113.5", TrustedProxies.Parse("2001:db8::/32")), Is.EqualTo(Ip("203.0.113.5")));
            // Garbage in the header from a listed proxy: the proxy itself, never an exception.
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "not an address", one), Is.EqualTo(Ip("127.0.0.1")));
            Assert.That(Limits.ClientAddress(Ip("127.0.0.1"), "", one), Is.EqualTo(Ip("127.0.0.1")));
        });
        Assert.That(() => TrustedProxies.Parse("10.0.0.0/99"), Throws.ArgumentException);
    }

    private static async Task<HttpStatusCode> Create(TestHost host, string? forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/accounts");
        if (forwardedFor != null)
            request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        return (await host.Client.SendAsync(request)).StatusCode;
    }

    [Test]
    public async Task AForgedHeaderFromAnUnlistedAddressBuysNothing()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:AccountsPerAddressAtOnce"] = "2";
            b.Configuration["Server:Limits:AccountsPerAddressPerHour"] = "1";
        });
        Assert.That(await Create(host, "1.1.1.1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "2.2.2.2"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "3.3.3.3"), Is.EqualTo(HttpStatusCode.TooManyRequests), "one caller, whatever the header says");
    }

    [Test]
    public async Task BehindAListedProxyEachClientIsItsOwnCaller()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:AccountsPerAddressAtOnce"] = "2";
            b.Configuration["Server:Limits:AccountsPerAddressPerHour"] = "1";
            b.Configuration["Server:TrustedProxies"] = "127.0.0.1, 10.0.0.0/8";
        });
        Assert.That(await Create(host, "198.51.100.1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "198.51.100.2, 10.0.0.5"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "198.51.100.1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "6.6.6.6, 198.51.100.1, 10.0.0.5"), Is.EqualTo(HttpStatusCode.TooManyRequests),
            "the forged left entry is not read: 198.51.100.1's third");
        // One IPv6 network is one caller.
        Assert.That(await Create(host, "2001:db8:1:2::1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "2001:db8:1:2::2"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Create(host, "[2001:db8:1:2::3]:443"), Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task MetricsAreOffWithoutTheirPortAndNeverOnThePublicOne()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:MetricsPort"] = "0");
        Assert.That((await host.Client.GetAsync("/metricz")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(host.App.Urls, Has.Count.EqualTo(1), "no second listener without Server:MetricsPort");
    }
}
