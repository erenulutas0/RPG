using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-9 task 170 (docs/311): a name may be drawn again three times a UTC day. With the general limit alone, 120 calls a minute,
// any two words of the list were had by will in some thirteen minutes.
public sealed class NameDrawTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static Task<TestHost> Start() =>
        TestHost.Start("Production", b => b.Configuration["Server:Limits:NamesPerDay"] = DisplayNames.DrawsPerDay.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static Task<HttpResponseMessage> Redraw(TestHost host, string token) =>
        host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/name", token));

    private static async Task<string> NameOf(HttpResponseMessage response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return (await response.Content.ReadFromJsonAsync<AccountReply>(Json))!.displayName;
    }

    [Test]
    public async Task ThreeNamesADayAndTheNextTomorrow()
    {
        await using TestHost host = await Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        string name = account.displayName;
        for (int i = 0; i < DisplayNames.DrawsPerDay; i++)
            name = await NameOf(await Redraw(host, token));

        HttpResponseMessage over = await Redraw(host, token);
        Assert.That(over.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await over.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.RateLimited), "a code every phone knows");
        TimeSpan left = Tickets.ResetsAt(host.Clock.GetUtcNow()) - host.Clock.GetUtcNow();
        Assert.That(over.Headers.RetryAfter?.Delta, Is.EqualTo(TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds))), "it says when");
        Assert.That(await NameOf(await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", token))), Is.EqualTo(name), "the last drawn stays");

        // One second before midnight still today's count; at midnight three more.
        host.Clock.Advance(left - TimeSpan.FromSeconds(1));
        Assert.That((await Redraw(host, token)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        for (int i = 0; i < DisplayNames.DrawsPerDay; i++)
            await NameOf(await Redraw(host, token));
        Assert.That((await Redraw(host, token)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    // The count is the player's: a second sign-in begins no second one, and nobody else's is touched.
    [Test]
    public async Task ASecondPhoneOfTheSamePlayerShares()
    {
        await using TestHost host = await Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string one = (await AccountTests.SignIn(host.Client, account)).token, two = (await AccountTests.SignIn(host.Client, account)).token;
        for (int i = 0; i < DisplayNames.DrawsPerDay; i++)
            await NameOf(await Redraw(host, i % 2 == 0 ? one : two));
        Assert.That((await Redraw(host, one)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await Redraw(host, two)).StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));

        string other = (await AccountTests.SignIn(host.Client, await AccountTests.CreateAccount(host.Client))).token;
        await NameOf(await Redraw(host, other));
    }

    // Many at once: asked and counted in one write, so not one more than three.
    [Test]
    public async Task ManyAtOnceAreCountedToo()
    {
        await using TestHost host = await Start();
        string token = (await AccountTests.SignIn(host.Client, await AccountTests.CreateAccount(host.Client))).token;
        HttpResponseMessage[] answers = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Redraw(host, token)));
        Assert.That(answers.Count(a => a.StatusCode == HttpStatusCode.OK), Is.EqualTo(DisplayNames.DrawsPerDay));
        Assert.That(answers.Count(a => a.StatusCode == HttpStatusCode.TooManyRequests), Is.EqualTo(40 - DisplayNames.DrawsPerDay));
    }

    [Test]
    public void TheDefaultIsThree()
    {
        Assert.That(DisplayNames.DrawsPerDay, Is.EqualTo(3));
        Assert.That(Limits.Settings.From(new ConfigurationBuilder().Build()).NamesPerDay, Is.EqualTo(DisplayNames.DrawsPerDay));
    }
}
