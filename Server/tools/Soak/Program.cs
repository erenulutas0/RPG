using System.Globalization;
using Cryptforge.Server.Soak;

// The server for hours (docs/73 task 35):
//   dotnet run --project Server/tools/Soak -c Release -- [players] [minutes] [folder] [speed: the server clock against the wall, 60]
// e.g. dotnet run --project Server/tools/Soak -c Release -- 2000 180 E:/server-tmp/soak
int players = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 2000;
double minutes = args.Length > 1 ? double.Parse(args[1], CultureInfo.InvariantCulture) : 180;
string folder = args.Length > 2 ? args[2] : Path.Combine(Path.GetTempPath(), "cryptforge-soak");
double speed = args.Length > 3 ? double.Parse(args[3], CultureInfo.InvariantCulture) : 60;
var options = new SoakRun.Options(players, minutes, folder, RestartAt: Math.Max(1, Math.Round(minutes / 3)), BackupAt: Math.Max(1, Math.Round(minutes / 2)), speed);
SoakRun.Report report = await SoakRun.Run(options, Console.Out);
string markdown = SoakRun.Markdown(report);
File.WriteAllText(Path.Combine(folder, "soak.md"), markdown);
Console.WriteLine();
Console.WriteLine(markdown);
return report.Missing == 0 && report.Doubled == 0 && report.Unanswered == 0 && report.BackupOk && report.SeasonTurned ? 0 : 1;
