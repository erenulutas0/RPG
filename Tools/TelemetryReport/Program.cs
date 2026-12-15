using Cryptforge.TelemetryReport;

// The closed test's report (docs/73 task 32):
//   dotnet run --project Tools/TelemetryReport -c Release -- <folder of phones> [page.md]
// Each subfolder of <folder> is one phone: a pull (Tools/Device/Pull-DeviceEvidence.ps1's device-* folders) or a copy of a
// phone's telemetry folder. Every *.jsonl under it is read; logcat*.txt beside it gives its frame times.
if (args.Length < 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("usage: TelemetryReport <folder of phones> [page.md]");
    return 2;
}
string page = ClosedTestReport.Build(TelemetryReader.ReadAll(args[0]));
if (args.Length > 1)
    File.WriteAllText(args[1], page);
Console.WriteLine(page);
return 0;
