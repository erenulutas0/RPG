using System.Globalization;
using Cryptforge.Server.Load;

// usage: dotnet run --project Server/tools/Load -c Release -- [players] [days] [concurrent,concurrent,...] [folder]
// e.g.   dotnet run --project Server/tools/Load -c Release -- 2000 7 1,8,32
//        dotnet run --project Server/tools/Load -c Release -- endpoints [players] [concurrent] [seconds each] [folder]
//        dotnet run --project Server/tools/Load -c Release -- evening [phones=5000] [hours=2] [speed=60] [addresses=1000,30] [mobile=.6] [minutes=0] [fights=5] [folder=...]
if (args.Length > 0 && args[0] == "endpoints")
{
    double Number(int at, double fallback) => args.Length > at ? double.Parse(args[at], CultureInfo.InvariantCulture) : fallback;
    EndpointRun.Report report = await EndpointRun.Run(new EndpointRun.Options((int)Number(1, 2000), (int)Number(2, 32), Number(3, 5),
        args.Length > 4 ? args[4] : Path.Combine(Path.GetTempPath(), "cryptforge-load")), Console.Out);
    Console.WriteLine();
    Console.WriteLine(EndpointRun.Markdown(report));
    return;
}

if (args.Length > 0 && args[0] == "evening")
{
    Dictionary<string, string> said = args.Skip(1).Select(a => a.Split('=', 2)).ToDictionary(a => a[0], a => a[1]);
    double Said(string name, double fallback) => said.Remove(name, out string? v) ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;
    var evening = new EveningRun.Options((int)Said("phones", 5000), (int)Said("hours", 2), Said("speed", 60), 0,
        said.Remove("folder", out string? where) ? where : Path.Combine(Path.GetTempPath(), "cryptforge-load"), Said("mobile", .6), (int)Said("minutes", 0), (int)Said("fights", 5));
    int[] addresses = (said.Remove("addresses", out string? list) ? list : "1000,30").Split(',').Select(a => int.Parse(a, CultureInfo.InvariantCulture)).ToArray();
    if (said.Count > 0)
        throw new ArgumentException("not known: " + string.Join(", ", said.Keys));
    var evenings = new List<EveningRun.Report>();
    foreach (int n in addresses)
        evenings.Add(await EveningRun.Run(evening with { Addresses = n }, Console.Out));
    Console.WriteLine();
    Console.WriteLine(EveningRun.Markdown(evenings));
    return;
}

int players = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 2000;
int days = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 7;
int[] workers = args.Length > 2 ? args[2].Split(',').Select(w => int.Parse(w, CultureInfo.InvariantCulture)).ToArray() : new[] { 32 };
string folder = args.Length > 3 ? args[3] : Path.Combine(Path.GetTempPath(), "cryptforge-load");

(double simulate, double encode) = LoadRun.CoreCost(5000);
Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
    $"one fight inside the write lock, before SQL: simulate {simulate:0.000} ms, encode the log {encode:0.000} ms"));

var reports = new List<LoadRun.Report>();
foreach (int w in workers)
{
    Console.WriteLine($"-- {players} players, {days} days, {w} concurrent");
    reports.Add(await LoadRun.Run(new LoadRun.Options(players, days, w, Path.Combine(folder, "w" + w)), Console.Out));
}
Console.WriteLine();
Console.WriteLine(LoadRun.Markdown(reports));
