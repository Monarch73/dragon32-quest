using Quest.Console;
using Quest.Core;
using Quest.Core.Services;

int? seed = null;
int? delayMs = null;
bool classicBugs = false;
bool fastMode = false;
bool mute = false;
bool showHud = true;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i].ToLowerInvariant())
    {
        case "-h":
        case "--help":
            PrintUsage();
            return 0;
        case "--seed":
            if (i + 1 >= args.Length || !int.TryParse(args[++i], out int parsed))
            {
                System.Console.Error.WriteLine("error: --seed requires an integer value.");
                return 1;
            }
            seed = parsed;
            break;
        case "--classic-bugs":
            classicBugs = true;
            break;
        case "--fast":
            fastMode = true;
            break;
        case "--delay":
            if (i + 1 >= args.Length || !int.TryParse(args[++i], out int parsedDelay) || parsedDelay < 0)
            {
                System.Console.Error.WriteLine("error: --delay requires a non-negative integer (milliseconds).");
                return 1;
            }
            delayMs = parsedDelay;
            break;
        case "--mute":
            mute = true;
            break;
        case "--hud":
            showHud = true;
            break;
        case "--no-hud":
        case "--classic-screen":
            showHud = false;
            break;
        default:
            System.Console.Error.WriteLine($"error: unknown option '{args[i]}'. Use --help for usage.");
            return 1;
    }
}

var options = new GameOptions
{
    Seed = seed,
    ClassicBugs = classicBugs,
    FastMode = fastMode,
    MessageDelayMs = delayMs,
    Mute = mute,
    ShowHud = showHud,
};

System.Console.CancelKeyPress += (_, _) =>
{
    System.Console.ResetColor();
    if (!System.Console.IsOutputRedirected)
    {
        try
        {
            System.Console.CursorVisible = true;
        }
        catch
        {
            // Ignore.
        }
    }
};

using var ui = new ConsoleGameUI(options);
var engine = new GameEngine();
var result = engine.Run(new SystemRandom(options.Seed), ui, options);

System.Console.ResetColor();
if (result == GameResult.Quit)
{
    System.Console.WriteLine("\nFarewell, Sire.");
}

return 0;

static void PrintUsage()
{
    System.Console.WriteLine("QUEST — A Different Kind of Adventure (.NET 11 Console Recreation of the 1981 Dragon 32 classic)");
    System.Console.WriteLine();
    System.Console.WriteLine("Usage: Quest.Console [options]");
    System.Console.WriteLine("  --seed <int>        Use a fixed RNG seed for reproducible worlds");
    System.Console.WriteLine("  --classic-bugs      Enable original 1981 Dragon 32 BASIC bugs/quirks");
    System.Console.WriteLine("  --fast              Shorter pauses between status messages (450ms)");
    System.Console.WriteLine("  --delay <ms>        Custom message pause in milliseconds (default: 1500)");
    System.Console.WriteLine("  --mute              Disable console sound effects");
    System.Console.WriteLine("  --no-hud            Hide status HUD & legend (pure 32x16 Dragon 32 screen)");
    System.Console.WriteLine("  -h, --help          Show this help message");
}
