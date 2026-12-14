using System.Globalization;
using Cryptforge.Server.Load;

// usage: dotnet run --project Server/tools/Load -c Release -- [players] [days] [concurrent,concurrent,...] [folder]
// e.g.   dotnet run --project Server/tools/Load -c Release -- 2000 7 1,8,32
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
