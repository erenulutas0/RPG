using Cryptforge.Server.Console;

// The arena console (docs/73 task 24): the whole arena through ArenaClient, as text.
//   dotnet run --project Server/tools/Console -c Release                         # a server of its own
//   dotnet run --project Server/tools/Console -c Release -- --url http://127.0.0.1:5000
Uri? url = null;
int at = Array.IndexOf(args, "--url");
if (at >= 0 && at + 1 < args.Length)
    url = new Uri(args[at + 1]);
return await ConsoleTour.Run(url, Console.Out);
