using Ww.Blaze.Server;

// dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 [--dev] [--reaction-timeout 30]
var options = new ServerOptions { Development = args.Contains("--dev") };
int at = Array.IndexOf(args, "--reaction-timeout");
if (at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], out var seconds)) options.ReactionTimeout = TimeSpan.FromSeconds(seconds);

await ServerHost.Build(options, args).RunAsync();
