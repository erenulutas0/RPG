using Cryptforge.TelemetryReport;

// The closed test's report (docs/73 tasks 32 and 65):
//   dotnet run --project Tools/TelemetryReport -c Release -- <folder of phones> [page.md] [page.html]
// Each subfolder of <folder> is one phone: a pull (Tools/Device/Pull-DeviceEvidence.ps1's device-* folders) or a copy of a
// phone's telemetry folder. Every *.jsonl under it is read; logcat*.txt beside it gives its frame times. A file named .html
// takes the owner's dashboard (Turkish, one file, no player named), any other the Markdown page.
if (args.Length < 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("usage: TelemetryReport <folder of phones> [page.md] [page.html]");
    return 2;
}
List<Phone> phones = TelemetryReader.ReadAll(args[0]);
string page = ClosedTestReport.Build(phones);
foreach (string file in args.Skip(1))
    File.WriteAllText(file, file.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ? Dashboard.Build(phones) : page);
Console.WriteLine(page);
return 0;
