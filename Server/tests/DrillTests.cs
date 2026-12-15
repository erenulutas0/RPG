using Cryptforge.Server.Drill;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 21: the update drill, small. A server stopped gracefully under load and started again under the six heroes'
// table in the minute a season turns; afterwards no fight is missing, doubled or unanswered.
public sealed class DrillTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnUpdateUnderLoadLosesNothing(bool hard)
    {
        string folder = Path.Combine(Path.GetTempPath(), "cryptforge-server-tests", "drill-" + Guid.NewGuid().ToString("N"));
        try
        {
            DrillRun.Report report = await DrillRun.Run(new DrillRun.Options(40, 4, folder, DownSeconds: 8, Hard: hard), TextWriter.Null);
            TestContext.Out.WriteLine(DrillRun.Markdown(report));
            Assert.That(report.Missing, Is.Zero);
            Assert.That(report.Doubled, Is.Zero);
            Assert.That(report.Unanswered, Is.Zero);
            Assert.That(report.StillPending, Is.Zero);
            Assert.That(report.ServerErrors, Is.Zero);
            Assert.That(report.WalFolded || hard, Is.True);
            Assert.That(report.Answered, Is.EqualTo(160));
            Assert.That(report.MatchesToday, Is.GreaterThan(0), "fights before the update");
            Assert.That(report.MatchesSix, Is.GreaterThan(0), "fights after it, under the new table");
            Assert.That((report.ReplayToday, report.ReplaySix), Is.EqualTo(("same", "same")));
            Assert.That(report.WeekClosed, Is.True);
            Assert.That(report.OfflineResends, Is.GreaterThan(0), "fights sent into the outage were resent with their keys");
            Assert.That(report.Clean, Is.True);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }
}
