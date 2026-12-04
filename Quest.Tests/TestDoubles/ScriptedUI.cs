using Quest.Core.Models;
using Quest.Core.Services;

namespace Quest.Tests.TestDoubles;

/// <summary>
/// Headless scripted UI test double that feeds predetermined inputs and records all messages/calls.
/// </summary>
public sealed class ScriptedUI : IGameUI
{
    private readonly Queue<char> _choices = new();
    private readonly Queue<bool> _yesNos = new();
    private readonly Queue<int?> _ints = new();

    public List<string> Messages { get; } = [];
    public List<string> LootLines { get; } = [];
    public List<SoundCue> Sounds { get; } = [];
    public int InventoryRenderCount { get; private set; }
    public int MarketRenderCount { get; private set; }
    public int CombatRenderCount { get; private set; }
    public int MapRenderCount { get; private set; }
    public int TitleRenderCount { get; private set; }

    public ScriptedUI QueueChoices(params char[] chars)
    {
        foreach (char c in chars)
        {
            _choices.Enqueue(c);
        }

        return this;
    }

    public ScriptedUI QueueYesNo(params bool[] answers)
    {
        foreach (bool a in answers)
        {
            _yesNos.Enqueue(a);
        }

        return this;
    }

    public ScriptedUI QueueInts(params int?[] values)
    {
        foreach (int? v in values)
        {
            _ints.Enqueue(v);
        }

        return this;
    }

    public void ShowTitleScreen() => TitleRenderCount++;
    public void RenderMap(GameState state) => MapRenderCount++;

    public void ShowInventory(PlayerState player, IReadOnlyList<InventoryRow> rows, InventoryMetrics metrics, bool showFooter) =>
        InventoryRenderCount++;

    public void ShowMarket(PlayerState player, IReadOnlyList<MarketRow> rows, InventoryMetrics metrics) =>
        MarketRenderCount++;

    public void ShowCombatStatus(CombatSnapshot snapshot) =>
        CombatRenderCount++;

    public (int PlayerLuck, int EnemyLuck) SpinCombatLuck(IRandom rng) =>
        (rng.Roll(100), rng.Roll(100));

    public void ShowCombatSurvivors(int playerMen, int enemyMen) =>
        Messages.Add($"SURVIVORS {playerMen} {enemyMen}");

    public void ShowLootSummary(string header, IReadOnlyList<string> lines)
    {
        Messages.Add(header);
        LootLines.AddRange(lines);
    }

    public void WaitForAnyKey(string prompt) =>
        Messages.Add(prompt);

    public void ShowMessage(string message, bool pause = true) => Messages.Add(message);

    public char ReadChoice(string prompt, string allowedChars) =>
        _choices.Count > 0 ? char.ToUpperInvariant(_choices.Dequeue()) : char.ToUpperInvariant(allowedChars[0]);

    public bool ReadYesNo(string prompt) =>
        _yesNos.Count > 0 && _yesNos.Dequeue();

    public int? ReadInt(string prompt) =>
        _ints.Count > 0 ? _ints.Dequeue() : null;

    public void PlaySound(SoundCue cue) => Sounds.Add(cue);
}
