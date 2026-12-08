using Ww.Blaze.Server;

// dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 [--dev] [--reaction-timeout 30] [--save-file blaze.db | --in-memory]
var options = new ServerOptions { Development = args.Contains("--dev") };
int at = Array.IndexOf(args, "--reaction-timeout");
if (at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], out var seconds)) options.ReactionTimeout = TimeSpan.FromSeconds(seconds);

int save = Array.IndexOf(args, "--save-file");
if (save >= 0 && save + 1 < args.Length) options.SaveFile = args[save + 1];
else if (!args.Contains("--in-memory")) options.SaveFile = ServerOptions.DefaultSaveFile;   // worlds survive a restart unless memory is asked for

await ServerHost.Build(options, args).RunAsync();
