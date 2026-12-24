using System.Text.Json;
using System.Text.Json.Serialization;
using SquadronSolver;

var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
if (args.Length != 1 || args[0] is "--help" or "-h")
{
    Console.WriteLine("Usage: dotnet run -- <input.json> | --self-test");
    return args.Length == 1 ? 0 : 2;
}
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
try
{
    if (args[0] == "--self-test") { SelfTests.Run(); return 0; }
    using var inputFile = File.OpenRead(args[0]);
    var input = JsonSerializer.Deserialize<SolveInput>(inputFile, options) ?? throw new ArgumentException("Expected a JSON input object.");
    Console.WriteLine(JsonSerializer.Serialize(Solver.Solve(input, cancellation.Token), options));
    return 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Cancelled."); return 130; }
catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
{ Console.Error.WriteLine(e.Message); return 1; }
