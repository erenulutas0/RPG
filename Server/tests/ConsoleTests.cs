using Cryptforge.Server.Console;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 24: the arena console plays every screen of INTEGRATION.md through ArenaClient, each step as the page says.
public sealed class ConsoleTests
{
    [Test]
    public async Task TheConsolePlaysEveryScreen()
    {
        string folder = Path.Combine(Path.GetTempPath(), "cryptforge-server-tests", "console-" + Guid.NewGuid().ToString("N"));
        var output = new StringWriter();
        try
        {
            int failures = await ConsoleTour.Run(null, output, folder);
            TestContext.Out.WriteLine(output.ToString());
            Assert.That(failures, Is.Zero, output.ToString());
            foreach (string screen in new[] { "first visit", "defence", "offers", "fight", "replay", "league", "claims", "save backup", "delete my account" })
                Assert.That(output.ToString(), Does.Contain("[" + screen + "]"));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    // It sent this build's newest table to every server, so against one that fights under the release's it stopped at the first screen
    // and lost its fight (page 145's day of the test runs it against the real server).
    [Test]
    public async Task TheConsoleSpeaksTheServersRules()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Rules"] = "release";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Services.AddSingleton(TimeProvider.System);
        });
        var output = new StringWriter();
        Assert.That(await ConsoleTour.Run(host.Client.BaseAddress, output), Is.Zero, output.ToString());
        Assert.That(output.ToString(), Does.Contain("[fight] Fight: ").And.Not.Contain("update the app"));
    }
}
