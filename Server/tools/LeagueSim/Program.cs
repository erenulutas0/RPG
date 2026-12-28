using System.Globalization;
using Cryptforge.Server.LeagueSim;

// usage: dotnet run --project Server/tools/LeagueSim -c Release -- [weeks] [seed] [size,size,...]
//        dotnet run --project Server/tools/LeagueSim -c Release -- season [first seed] [seeds]       a season of a thousand, docs/274
if (args.Length > 0 && args[0] == "season")
{
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    SeasonStudy.Write(args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 1, args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 10,
        args.Length > 3 ? args[3] : "");
    return;
}
int weeks = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 12;
int seed = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 18;
int[] sizes = args.Length > 2 ? args[2].Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray() : new[] { 30, 300, 5000 };
foreach (int size in sizes)
    Console.WriteLine(LeagueSimulation.Markdown(LeagueSimulation.Run(size, weeks, seed + size)));
