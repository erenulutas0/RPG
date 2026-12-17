using System.Globalization;
using Cryptforge.Server.Drill;

// The update drill, one command (docs/73 task 21):
//   dotnet run --project Server/tools/Drill -c Release -- [players] [fights each] [seconds down] [folder] [hard]
// A server runs under today's arena table with players fighting; it is stopped gracefully mid-load and started again,
// as the update, under the six heroes' table, in the minute a season turns. Exit code 0 only when no fight is missing,
// doubled or unanswered. "hard" cancels the stop's wait: connections are cut inside this process, which lives on - not
// a process kill (StoreTests.AKilledProcessLeavesNoHalfWrittenFight kills one).
int players = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 200;
int fights = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 4;
double down = args.Length > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 8;
string folder = args.Length > 3 ? args[3] : Path.Combine(Path.GetTempPath(), "cryptforge-drill");
bool hard = args.Length > 4 && args[4] == "hard";
DrillRun.Report report = await DrillRun.Run(new DrillRun.Options(players, fights, folder, down, hard), Console.Out);
Console.WriteLine();
Console.WriteLine(DrillRun.Markdown(report));
return report.Clean ? 0 : 1;
