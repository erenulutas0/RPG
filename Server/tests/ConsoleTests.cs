using Cryptforge.Server.Console;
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
}
