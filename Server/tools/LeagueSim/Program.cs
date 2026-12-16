using System.Globalization;
using Cryptforge.Server.LeagueSim;

// usage: dotnet run --project Server/tools/LeagueSim -c Release -- [weeks] [seed] [size,size,...]
int weeks = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 12;
int seed = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 18;
int[] sizes = args.Length > 2 ? args[2].Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray() : new[] { 30, 300, 5000 };
foreach (int size in sizes)
    Console.WriteLine(LeagueSimulation.Markdown(LeagueSimulation.Run(size, weeks, seed + size)));
