using Cryptforge.Server.Load;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The load generator (docs/73 task 14) kept from rotting: a tiny run through the whole path. The measured runs are in
// Server/README.md, made with `dotnet run --project Server/tools/Load -c Release`.
public sealed class LoadSmokeTests
{
    [Test]
    public async Task ATinySeasonRunsWithoutAFailedFight()
    {
        string folder = Path.Combine(Path.GetTempPath(), "cryptforge-load-smoke", Guid.NewGuid().ToString("N"));
        LoadRun.Report report = await LoadRun.Run(new LoadRun.Options(Players: 30, Days: 8, Workers: 4, folder), TextWriter.Null);
        Assert.That(report.Failed, Is.EqualTo(0));
        Assert.That(report.Fights, Is.EqualTo(30 * 8 * 5));
        Assert.That(report.DatabaseBytes + report.WalBytes, Is.GreaterThan(0));
        Assert.That(LoadRun.Markdown(new[] { report }), Does.Contain("| 30 | 8 | 4 | 1,200 |"));
    }

    // The per-endpoint run: every endpoint answers every call. More players than one network may create in an hour (150), which
    // the tools must lift for themselves.
    [Test]
    public async Task EveryEndpointIsMeasuredWithoutAFailure()
    {
        string folder = Path.Combine(Path.GetTempPath(), "cryptforge-load-smoke", Guid.NewGuid().ToString("N"));
        EndpointRun.Report report = await EndpointRun.Run(new EndpointRun.Options(Players: 160, Workers: 4, Seconds: 0.2, folder), TextWriter.Null);
        Assert.That(report.Rows.Where(r => r.Failed > 0 || r.Requests == 0), Is.Empty);
        Assert.That(report.Rows, Has.Count.GreaterThanOrEqualTo(20));
        Assert.That(EndpointRun.Markdown(report), Does.Contain("GET /readyz"));
    }
}
