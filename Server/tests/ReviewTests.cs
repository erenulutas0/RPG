using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 17 (docs/73 section 5): what the lead's review of the first list found, each with a test that failed before.
public sealed class ReviewTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    internal sealed class Capture : ILoggerProvider
    {
        public readonly List<string> Lines = new();
        public ILogger CreateLogger(string category) => new Logger(this, category);
        public void Dispose() { }

        public string All()
        {
            lock (Lines)
                return string.Join("\n", Lines);
        }

        private sealed class Logger : ILogger
        {
            private readonly Capture _owner;
            private readonly string _category;
            public Logger(Capture owner, string category) { _owner = owner; _category = category; }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format)
            {
                // What a console provider would print: the message and, when one is passed, the exception whole.
                lock (_owner.Lines)
                    _owner.Lines.Add($"{_category}: {format(state, e)}{(e is null ? "" : " | " + e)}");
            }
        }
    }

    private static async Task<Dictionary<string, double>> Metrics(TestHost host) =>
        (await host.Client.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;

    // (a) The request log and the counters sat inside the error middleware: a 503 "busy" or a 500 was neither logged
    // nor counted, so /metricz's "busy" was always 0.
    [Test]
    public async Task ABusyAnswerIsLoggedAndCounted()
    {
        var capture = new Capture();
        await using TestHost host = await TestHost.Start("Development", b => b.Logging.AddProvider(capture));
        double busyBefore = (await Metrics(host))["busy"];
        using (var holder = new SqliteConnection($"Data Source={host.Database.Path};Pooling=False"))
        {
            holder.Open();
            using SqliteCommand begin = holder.CreateCommand();
            begin.CommandText = "BEGIN IMMEDIATE;";
            begin.ExecuteNonQuery();
            HttpResponseMessage busy = await host.Client.PostAsync("/v1/dev/store-probe", null);
            Assert.That(busy.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        }
        Assert.That(capture.All(), Does.Contain("POST /v1/dev/store-probe 503"));
        Assert.That((await Metrics(host))["busy"], Is.GreaterThan(busyBefore));
    }

    // (a) An unhandled exception leaves a line with its type and stack - never its message, which may hold data.
    [Test]
    public async Task AFailureIsLoggedByTypeAndStackNeverItsData()
    {
        var capture = new Capture();
        await using TestHost host = await TestHost.Start("Development", b => b.Logging.AddProvider(capture));
        HttpResponseMessage failed = await host.Client.PostAsync("/v1/dev/fail", null);
        Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        string all = capture.All();
        Assert.That(all, Does.Contain("POST /v1/dev/fail 500"));
        Assert.That(all, Does.Contain("InvalidOperationException"));
        Assert.That(all, Does.Contain(" at "), "the stack");
        Assert.That(all, Does.Not.Contain(ServerApp.DevFailureData));
    }
}
