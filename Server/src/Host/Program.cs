using Cryptforge.Server.Host;

// "admin <command> ... [--db <path>]" runs an operator's command against the database (Server/README.md, the runbook);
// anything else starts the server.
if (args.Length > 0 && args[0] == "admin")
{
    var rest = new List<string>(args[1..]);
    int at = rest.IndexOf("--db");
    string database = Environment.GetEnvironmentVariable("Server__Database") ?? Path.Combine(".data", "arena.db");
    if (at >= 0 && at + 1 < rest.Count)
    {
        database = rest[at + 1];
        rest.RemoveRange(at, 2);
    }
    return Admin.Run(rest.ToArray(), Console.Out, database);
}

try
{
    ServerApp.Build(args).Run();
    return 0;
}
catch (Exception e) when (ServerApp.StartTrouble(e) is not null)
{
    Console.Error.WriteLine("error: " + ServerApp.StartTrouble(e));
    return 1;
}
