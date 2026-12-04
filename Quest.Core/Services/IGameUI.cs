using Quest.Core.Models;

namespace Quest.Core.Services;

/// <summary>
/// Sound cue categories matching Dragon 32 QUEST's SOUND effects.
/// </summary>
public enum SoundCue
{
    Footstep,
    Encounter,
    LuckTick,
    BattleVictory,
    GameVictory,
}

/// <summary>
/// A single row displayed on the Inventory or Use Item screen.
/// </summary>
public sealed record InventoryRow(
    ItemDefinition Item,
    double Quantity,
    double TotalWeight);

/// <summary>
/// A single stocked item displayed on the City Market screen.
/// </summary>
public sealed record MarketRow(
    ItemDefinition Item,
    int Price,
    int Stock);

/// <summary>
/// Combat status values displayed at the start of each combat round (line 7470).
/// </summary>
public sealed record CombatSnapshot(
    int PlayerMen,
    int EnemyMen,
    int PlayerWeapons,
    int EnemyWeapons,
    int PlayerExperience,
    int EnemyExperience);

/// <summary>
/// Computed party encumbrance, combat power, and movement speed.
/// </summary>
public sealed record InventoryMetrics(
    double TotalWeight,
    double CarryCapacity,
    int WeaponValue,
    int Speed)
{
    public bool IsOverencumbered => TotalWeight > CarryCapacity;
}

/// <summary>
/// Abstraction over console rendering, prompts, keyboard input, and audio cues.
/// Keeps Quest.Core 100% headless and deterministic for testing.
/// </summary>
public interface IGameUI
{
    void ShowTitleScreen();
    void RenderMap(GameState state);
    void ShowInventory(PlayerState player, IReadOnlyList<InventoryRow> rows, InventoryMetrics metrics, bool showFooter);
    void ShowMarket(PlayerState player, IReadOnlyList<MarketRow> rows, InventoryMetrics metrics);
    void ShowCombatStatus(CombatSnapshot snapshot);
    (int PlayerLuck, int EnemyLuck) SpinCombatLuck(IRandom rng);
    void ShowCombatSurvivors(int playerMen, int enemyMen);
    void ShowLootSummary(string header, IReadOnlyList<string> lines);
    void WaitForAnyKey(string prompt);
    void ShowMessage(string message, bool pause = true);
    char ReadChoice(string prompt, string allowedChars);
    bool ReadYesNo(string prompt);
    int? ReadInt(string prompt);
    void PlaySound(SoundCue cue);
}
