using RustPlus.Camera.ConsoleApp.Features;
using RustPlus.ConsoleApp.Utils;

// Fill credentials.json (copy credentials.sample.json) with the values printed by the
// RustPlus.Register.ConsoleApp sample when you "Pair with Server" in game. With serverId and
// authToken set it connects through Facepunch's companion socket; leave them null to connect
// directly to ip:port.
// Put it next to this project (gitignored), or pass its path as the first argument.
//
// Interactive mode (default): prompts for a camera identifier and opens a managed session
// (CameraController) with ASCII preview, PNG save (plus a copy with what is in view marked), an
// in-view listing, movement/look, PTZ zoom and turret actions. It asks for the entity view, which
// the server grants to Rust+ premium accounts only.
//
// Headless capture mode (render-fixture generation, player names redacted):
//   RustPlus.Camera.ConsoleApp [credentialsPath] capture <cameraId> <durationSeconds> [outputDir]
var captureIndex = Array.FindIndex(args, a => a.Equals("capture", StringComparison.OrdinalIgnoreCase));
var configFilePath = args.Length > 0 && captureIndex != 0
    ? args[0]
    : Path.Combine(AppContext.BaseDirectory, "credentials.json");

CredentialsReaderUtility.Credentials credentials;
try
{
    credentials = configFilePath.GetConfig();
}
catch (FileNotFoundException)
{
    Console.WriteLine($"Config file not found at: {configFilePath}");
    Console.WriteLine("Copy credentials.sample.json to credentials.json and fill in your server details.");
    return;
}
catch (Exception ex)
{
    Console.WriteLine($"Failed to load config: {ex.Message}");
    return;
}

using var rustPlus = new RustPlusApi.RustPlus(credentials.ToConnection());

try
{
    await rustPlus.ConnectAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"Failed to connect to {credentials.Target} — {ex.Message}");
    Console.WriteLine("Check that the server is up and the credentials are current.");
    return;
}

if (captureIndex >= 0)
{
    if (args.Length <= captureIndex + 2 || !int.TryParse(args[captureIndex + 2], out var seconds) || seconds <= 0)
    {
        Console.WriteLine(
            "Usage: RustPlus.Camera.ConsoleApp [credentialsPath] capture <cameraId> <durationSeconds> [outputDir]");
        await rustPlus.DisconnectAsync();
        return;
    }

    var outDir = args.Length > captureIndex + 3 ? args[captureIndex + 3] : Environment.CurrentDirectory;
    var exitCode =
        await new CameraCapture(rustPlus).RunAsync(args[captureIndex + 1], TimeSpan.FromSeconds(seconds), outDir);
    await rustPlus.DisconnectAsync();
    Environment.Exit(exitCode);
}

var ids = new EntityIdStore();
var again = true;
while (again)
{
    await new CameraSession(rustPlus, ids).RunAsync();

    Console.Write("\nOpen another camera? (y/N): ");
    again = string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase);
}

await rustPlus.DisconnectAsync();
