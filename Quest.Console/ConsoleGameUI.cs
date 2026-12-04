using System.Text;
using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;

namespace Quest.Console;

/// <summary>
/// Retro Dragon 32 32x16 console frontend implementing <see cref="IGameUI"/>.
/// Supports interactive terminals (with arrow keys, colors, and live luck spinner)
/// as well as redirected stdin/stdout for scripted runs.
/// </summary>
public sealed class ConsoleGameUI : IGameUI, IDisposable
{
    private const int MapWidth = WorldMap.Cols;
    private const int MapHeight = WorldMap.Rows;
    private const int PageSize = 7;

    private readonly GameOptions _options;
    private readonly SoundPlayer _sound;
    private readonly InventoryService _inventory = new();
    private bool _inMapView;
    private int _promptRow;

    public ConsoleGameUI(GameOptions options)
    {
        _options = options;
        _sound = new SoundPlayer(options.Mute);
        if (!System.Console.IsOutputRedirected)
        {
            System.Console.OutputEncoding = Encoding.UTF8;
            try
            {
                System.Console.CursorVisible = false;
            }
            catch
            {
                // Ignore unsupported cursor visibility changes.
            }
        }
    }

    public void Dispose()
    {
        _sound.Dispose();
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
    }

    public void ShowTitleScreen()
    {
        _inMapView = false;
        ClearScreen();

        string[] lines =
        [
            "********************************",
            "*            QUEST             *",
            "*           *******            *",
            "*     A DIFFERENT KIND OF      *",
            "*          ADVENTURE           *",
            "*                              *",
            "********************************",
            "*                              *",
            "* COPYRIGHT 1981 R.J.RETELLE/  *",
            "* AARDVARK TECHNICAL SERVICES  *",
            "* LICENSED TO DRAGON DATA      *",
            "*                              *",
            "*         -PRESS ENTER-        *",
            "*                              *",
            "********************************",
        ];

        System.Console.BackgroundColor = ConsoleColor.DarkGreen;
        System.Console.ForegroundColor = ConsoleColor.Black;
        System.Console.WriteLine();
        foreach (string line in lines)
        {
            System.Console.Write("  ");
            System.Console.WriteLine(line);
        }

        System.Console.ResetColor();
        System.Console.WriteLine();

        WaitForKeyInternal();
        ClearScreen();
        System.Console.WriteLine("\n         PLEASE WAIT");
        PauseShort();
    }

    public void RenderMap(GameState state)
    {
        ClearScreen();
        var map = state.Map;
        var player = state.Player;

        System.Console.ResetColor();
        System.Console.WriteLine("┌" + new string('─', MapWidth) + "┐");

        for (int row = 1; row <= MapHeight; row++)
        {
            System.Console.ResetColor();
            System.Console.Write('│');

            for (int col = 1; col <= MapWidth; col++)
            {
                bool isPlayerHere = player.Row == row && player.Col == col;
                var entity = map.FindEntityAt(row, col);

                if (entity is not null && entity.IsVisible)
                {
                    WriteEntityCell(entity.Type, highlighted: isPlayerHere);
                    continue;
                }

                if (isPlayerHere)
                {
                    if (map.GetTerrain(row, col) == TerrainType.CitadelCenter)
                    {
                        WriteCell('M', ConsoleColor.DarkRed, ConsoleColor.White);
                    }
                    else
                    {
                        WriteCell('@', ConsoleColor.Black, ConsoleColor.White);
                    }
                    continue;
                }

                WriteTerrainCell(map.GetTerrain(row, col));
            }

            System.Console.ResetColor();
            System.Console.WriteLine('│');
        }

        System.Console.ResetColor();
        System.Console.WriteLine("├" + new string('─', MapWidth) + "┤");

        // Row 15: Dragon 32 single-line prompt/message bar
        _promptRow = MapHeight + 2;
        System.Console.Write("│" + new string(' ', MapWidth) + "│");
        System.Console.WriteLine();
        System.Console.WriteLine("└" + new string('─', MapWidth) + "┘");

        if (_options.ShowHud)
        {
            var metrics = _inventory.CalculateMetrics(player);
            System.Console.ForegroundColor = ConsoleColor.Gray;
            System.Console.WriteLine($" MEN:{player.Men,-3} GOLD:{player.Gold,-5} FOOD:{player.Rations,-5:0.#} WT:{metrics.TotalWeight,5:0.#}/{metrics.CarryCapacity:0}");
            System.Console.WriteLine($" SP:{metrics.Speed}  WV:{metrics.WeaponValue,-4} EX:{player.Experience,-3} POS:({player.Row},{player.Col})");
            System.Console.ForegroundColor = ConsoleColor.DarkGray;
            System.Console.WriteLine(" [N/S/E/W or Arrows] Move  [I] Inv  [U] Use  [Q] Quit");
            System.Console.WriteLine(" + City  C Castle  R Ruin  # Cave  ^ Tower  [M] Citadel");
            System.Console.ResetColor();
        }

        _inMapView = true;
    }

    public void ShowInventory(PlayerState player, IReadOnlyList<InventoryRow> rows, InventoryMetrics metrics, bool showFooter)
    {
        _inMapView = false;
        ClearScreen();

        System.Console.ForegroundColor = ConsoleColor.Green;
        System.Console.WriteLine("           INVENTORY");
        System.Console.WriteLine();
        System.Console.WriteLine("ID ITEM             QTY   WT.  TOTAL");
        System.Console.WriteLine("------------------------------------");
        System.Console.ResetColor();

        int shown = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            System.Console.WriteLine($"{(int)r.Item.Id,2} {r.Item.Name,-15} {r.Quantity,4:0.#} {r.Item.WeightLbs,5:0.##} {r.TotalWeight,6:0.##}");
            shown++;
            if (shown == PageSize && i + 1 < rows.Count)
            {
                shown = 0;
                System.Console.ForegroundColor = ConsoleColor.Yellow;
                System.Console.WriteLine("PRESS ENTER TO CONTINUE");
                System.Console.ResetColor();
                WaitForKeyInternal();
            }
        }

        if (rows.Count == 0)
        {
            System.Console.WriteLine("  (empty)");
        }

        if (showFooter)
        {
            System.Console.WriteLine();
            System.Console.WriteLine($"TOTAL WEIGHT {metrics.TotalWeight:0.##} LBS.");
            System.Console.WriteLine($"YOUR {player.Men} MEN CAN CARRY {metrics.CarryCapacity:0}");
        }
    }

    public void ShowMarket(PlayerState player, IReadOnlyList<MarketRow> rows, InventoryMetrics metrics)
    {
        _inMapView = false;
        ClearScreen();

        System.Console.ForegroundColor = ConsoleColor.Green;
        System.Console.WriteLine("            CITY MARKET");
        System.Console.WriteLine();
        System.Console.WriteLine("ID ITEM             PRICE  WT.  QTY");
        System.Console.WriteLine("------------------------------------");
        System.Console.ResetColor();

        int shown = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            System.Console.WriteLine($"{(int)r.Item.Id,2} {r.Item.Name,-15} {r.Price,5} {r.Item.WeightLbs,5:0.##} {r.Stock,4}");
            shown++;
            if (shown == PageSize && i + 1 < rows.Count)
            {
                shown = 0;
                System.Console.ForegroundColor = ConsoleColor.Yellow;
                System.Console.WriteLine("PRESS ENTER TO CONTINUE, OR SPACE BAR TO BUY");
                System.Console.ResetColor();
                if (ReadRawKeyChar() == ' ')
                {
                    break;
                }
            }
        }

        System.Console.WriteLine();
        System.Console.WriteLine($"YOU HAVE {player.Gold} GOLD COINS");
        System.Console.WriteLine($"YOUR {player.Men} MEN ARE CARRYING {metrics.TotalWeight:0.##} LBS");
    }

    public void ShowCombatStatus(CombatSnapshot snapshot)
    {
        _inMapView = false;
        ClearScreen();

        System.Console.ForegroundColor = ConsoleColor.Red;
        System.Console.WriteLine("             BATTLE");
        System.Console.ResetColor();
        System.Console.WriteLine();
        System.Console.WriteLine($"            {"YOU",-10}{"THEM",-10}");
        System.Console.WriteLine($"MEN         {snapshot.PlayerMen,-10}{snapshot.EnemyMen,-10}");
        System.Console.WriteLine($"WEAPONS     {snapshot.PlayerWeapons,-10}{snapshot.EnemyWeapons,-10}");
        System.Console.WriteLine($"EXPERIENCE  {snapshot.PlayerExperience,-10}{snapshot.EnemyExperience,-10}");
    }

    public (int PlayerLuck, int EnemyLuck) SpinCombatLuck(IRandom rng)
    {
        if (System.Console.IsInputRedirected || System.Console.IsOutputRedirected)
        {
            int p = rng.Roll(100);
            int e = rng.Roll(100);
            System.Console.WriteLine($"LUCK        {p,-10}{e,-10}");
            return (p, e);
        }

        int luckYou = rng.Roll(100);
        int luckThem = rng.Roll(100);
        int row = System.Console.CursorTop;

        System.Console.ForegroundColor = ConsoleColor.Yellow;
        System.Console.Write("LUCK        ");
        int stepMs = _options.FastMode ? 60 : 115;
        while (!System.Console.KeyAvailable)
        {
            luckYou = rng.Roll(100);
            luckThem = rng.Roll(100);
            System.Console.SetCursorPosition(12, row);
            System.Console.Write($"{luckYou,-10}{luckThem,-10} (press any key)");
            _sound.Play(SoundCue.LuckTick);

            long deadline = Environment.TickCount64 + stepMs;
            while (!System.Console.KeyAvailable && Environment.TickCount64 < deadline)
            {
                Thread.Sleep(15);
            }
        }

        _ = System.Console.ReadKey(intercept: true);
        System.Console.SetCursorPosition(12, row);
        System.Console.WriteLine($"{luckYou,-10}{luckThem,-10}                 ");
        System.Console.ResetColor();
        return (luckYou, luckThem);
    }

    public void ShowCombatSurvivors(int playerMen, int enemyMen)
    {
        System.Console.WriteLine();
        System.Console.ForegroundColor = ConsoleColor.Cyan;
        System.Console.WriteLine($"SURVIVORS   {playerMen,-10}{enemyMen,-10}");
        System.Console.ResetColor();
    }

    public void ShowLootSummary(string header, IReadOnlyList<string> lines)
    {
        System.Console.WriteLine();
        System.Console.ForegroundColor = ConsoleColor.Yellow;
        System.Console.WriteLine(header);
        System.Console.ResetColor();
        foreach (string line in lines)
        {
            System.Console.WriteLine($"  {line}");
        }
    }

    public void WaitForAnyKey(string prompt)
    {
        ShowPromptLine(prompt);
        WaitForKeyInternal();
    }

    public void ShowMessage(string message, bool pause = true)
    {
        ShowPromptLine(message);
        if (pause)
        {
            PauseMessage();
        }
    }

    public char ReadChoice(string prompt, string allowedChars)
    {
        string upperAllowed = allowedChars.ToUpperInvariant();
        ShowPromptLine(prompt);

        while (true)
        {
            char c = ReadCommandChar(upperAllowed);
            if (upperAllowed.Contains(c))
            {
                return c;
            }
        }
    }

    public bool ReadYesNo(string prompt)
    {
        ShowPromptLine(prompt + " (Y/N)");
        char c = char.ToUpperInvariant(ReadRawKeyChar());
        return c == 'Y';
    }

    public int? ReadInt(string prompt)
    {
        ShowPromptLine(prompt + " ");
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

        try
        {
            string? line = System.Console.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                return null;
            }

            return int.TryParse(line.Trim(), out int val) ? val : 0;
        }
        finally
        {
            if (!System.Console.IsOutputRedirected)
            {
                try
                {
                    System.Console.CursorVisible = false;
                }
                catch
                {
                    // Ignore.
                }
            }
        }
    }

    public void PlaySound(SoundCue cue) => _sound.Play(cue);

    private void ShowPromptLine(string text)
    {
        if (_inMapView && !System.Console.IsOutputRedirected)
        {
            string clipped = text.Length > MapWidth ? text[..MapWidth] : text.PadRight(MapWidth);
            System.Console.SetCursorPosition(1, _promptRow);
            System.Console.BackgroundColor = ConsoleColor.DarkGreen;
            System.Console.ForegroundColor = ConsoleColor.Black;
            System.Console.Write(clipped);
            System.Console.ResetColor();
            System.Console.SetCursorPosition(Math.Min(1 + text.Length, MapWidth), _promptRow);
            return;
        }

        System.Console.WriteLine(text);
    }

    private char ReadCommandChar(string allowed)
    {
        if (System.Console.IsInputRedirected)
        {
            int ch;
            while ((ch = System.Console.Read()) != -1)
            {
                char c = char.ToUpperInvariant((char)ch);
                if (!char.IsWhiteSpace(c))
                {
                    return c;
                }
            }

            return allowed.Contains('Q') ? 'Q' : allowed[0];
        }

        var key = System.Console.ReadKey(intercept: true);
        if (allowed.Contains('N') && key.Key == ConsoleKey.UpArrow) return 'N';
        if (allowed.Contains('S') && key.Key == ConsoleKey.DownArrow) return 'S';
        if (allowed.Contains('E') && key.Key == ConsoleKey.RightArrow) return 'E';
        if (allowed.Contains('W') && key.Key == ConsoleKey.LeftArrow) return 'W';
        return char.ToUpperInvariant(key.KeyChar);
    }

    private char ReadRawKeyChar()
    {
        if (System.Console.IsInputRedirected)
        {
            int ch;
            while ((ch = System.Console.Read()) != -1)
            {
                if (ch is '\r' or '\n')
                {
                    continue;
                }

                return (char)ch;
            }

            return '\r';
        }

        return System.Console.ReadKey(intercept: true).KeyChar;
    }

    private void WaitForKeyInternal()
    {
        if (System.Console.IsInputRedirected)
        {
            _ = System.Console.ReadLine();
            return;
        }

        _ = System.Console.ReadKey(intercept: true);
    }

    private void PauseMessage()
    {
        if (System.Console.IsOutputRedirected)
        {
            return;
        }

        int ms = _options.MessageDelayMs ?? (_options.FastMode ? 450 : 1500);
        if (ms > 0)
        {
            Thread.Sleep(ms);
        }
    }

    private void PauseShort()
    {
        if (System.Console.IsOutputRedirected)
        {
            return;
        }

        Thread.Sleep(_options.FastMode ? 200 : 600);
    }

    private static void ClearScreen()
    {
        if (!System.Console.IsOutputRedirected)
        {
            System.Console.ResetColor();
            System.Console.Clear();
        }
    }

    private static void WriteTerrainCell(TerrainType terrain)
    {
        switch (terrain)
        {
            case TerrainType.River:
                WriteCell('~', ConsoleColor.Cyan, ConsoleColor.Blue);
                break;
            case TerrainType.MountainLeft:
                WriteCell('/', ConsoleColor.Black, ConsoleColor.DarkCyan);
                break;
            case TerrainType.MountainRight:
                WriteCell('\\', ConsoleColor.Black, ConsoleColor.DarkCyan);
                break;
            case TerrainType.Swamp:
                WriteCell('=', ConsoleColor.DarkGreen, ConsoleColor.DarkCyan);
                break;
            case TerrainType.CitadelLeft:
                WriteCell('[', ConsoleColor.Yellow, ConsoleColor.DarkRed);
                break;
            case TerrainType.CitadelCenter:
                WriteCell('M', ConsoleColor.Yellow, ConsoleColor.DarkRed);
                break;
            case TerrainType.CitadelRight:
                WriteCell(']', ConsoleColor.Yellow, ConsoleColor.DarkRed);
                break;
            default:
                WriteCell(' ', ConsoleColor.Black, ConsoleColor.DarkCyan);
                break;
        }
    }

    private static void WriteEntityCell(EntityType type, bool highlighted)
    {
        ConsoleColor bg = highlighted ? ConsoleColor.White : ConsoleColor.DarkCyan;
        switch (type)
        {
            case EntityType.City:
                WriteCell('+', highlighted ? ConsoleColor.DarkGreen : ConsoleColor.Green, bg);
                break;
            case EntityType.Castle:
                WriteCell('C', highlighted ? ConsoleColor.Black : ConsoleColor.Yellow, bg);
                break;
            case EntityType.Ruin:
                WriteCell('R', highlighted ? ConsoleColor.Black : ConsoleColor.Gray, bg);
                break;
            case EntityType.Cave:
                WriteCell('#', highlighted ? ConsoleColor.Black : ConsoleColor.DarkYellow, bg);
                break;
            case EntityType.Tower:
                WriteCell('^', highlighted ? ConsoleColor.DarkMagenta : ConsoleColor.Magenta, bg);
                break;
            case EntityType.Pilgrims:
                WriteCell('P', highlighted ? ConsoleColor.Black : ConsoleColor.White, bg);
                break;
            case EntityType.Wizards:
                WriteCell('W', highlighted ? ConsoleColor.DarkMagenta : ConsoleColor.Magenta, bg);
                break;
            case EntityType.Ogres:
                WriteCell('O', highlighted ? ConsoleColor.DarkRed : ConsoleColor.Red, bg);
                break;
            case EntityType.Soldiers:
                WriteCell('S', ConsoleColor.DarkRed, bg);
                break;
        }
    }

    private static void WriteCell(char glyph, ConsoleColor fg, ConsoleColor bg)
    {
        System.Console.ForegroundColor = fg;
        System.Console.BackgroundColor = bg;
        System.Console.Write(glyph);
    }
}
