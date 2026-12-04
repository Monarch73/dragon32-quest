using Quest.Core.Models;

namespace Quest.Core.Services;

public enum StructureOutcome
{
    Done,
    Left,
    Looted,
    EmptyChest,
    Trapped,
    AllMenDead,
}

/// <summary>
/// Handles structure arrival clues, USE item matching, Rope rescue after terrain hazards,
/// and structure searching for chests, traps, Large Keys, gold, and guard ambushes
/// (QUEST.bas lines 5000..5610 and 7000..7090).
/// </summary>
public sealed class StructureService
{
    private readonly InventoryService _inventory;
    private readonly ExplorationService _exploration;

    public StructureService(InventoryService inventory, ExplorationService exploration)
    {
        _inventory = inventory;
        _exploration = exploration;
    }

    /// <summary>
    /// Displays the arrival clue for a structure (QUEST.bas lines 7020..7090).
    /// </summary>
    public void AnnounceStructureArrival(EntityType structureType, IGameUI ui)
    {
        var def = EntityCatalog.Get(structureType);
        ui.ShowMessage($"YOU'VE COME TO A {def.Name}");

        switch (structureType)
        {
            case EntityType.Castle:
                ui.ShowMessage("THE WAY IS BARRED BY A STOUT,");
                ui.ShowMessage("DOOR WITH AN IRON LOCK!");
                break;
            case EntityType.Ruin:
                ui.ShowMessage("THE ENTRANCE IS FILLED WITH");
                ui.ShowMessage("DRIFTED SAND!");
                break;
            case EntityType.Cave:
                ui.ShowMessage("IT'S TOO DARK TO SEE!");
                break;
            case EntityType.Tower:
                ui.ShowMessage("THERE'S NO VISIBLE ENTRANCE!");
                break;
        }
    }

    /// <summary>
    /// Checks whether <paramref name="item"/> unlocks/enters <paramref name="location"/> (line 5020).
    /// </summary>
    public static bool IsMatchingTool(ItemId item, EntityType? location) =>
        (item == ItemId.LargeKey && location == EntityType.Castle) ||
        (item == ItemId.Shovels && location == EntityType.Ruin) ||
        (item == ItemId.OilLamps && location == EntityType.Cave) ||
        (item == ItemId.GrapplingHooks && location == EntityType.Tower);

    /// <summary>
    /// Runs the interactive USE item screen (QUEST.bas lines 5000..5060).
    /// <paramref name="onGuardAmbush"/> is invoked when searching triggers a 10% soldier guard ambush
    /// and should return true if the party survived and returned to the structure.
    /// </summary>
    public StructureOutcome RunUseItemScreen(
        GameState state,
        IRandom rng,
        IGameUI ui,
        Func<bool>? onGuardAmbush = null)
    {
        var player = state.Player;

        while (true)
        {
            var metrics = _inventory.RecalculateStats(player);
            var rows = _inventory.GetOwnedItems(player);
            ui.ShowInventory(player, rows, metrics, showFooter: false);

            int? itemId = ReadValidItemId(ui);
            if (!itemId.HasValue)
            {
                ui.RenderMap(state);
                return StructureOutcome.Done;
            }

            var id = (ItemId)itemId.Value;
            if (!player.HasItem(id))
            {
                ui.ShowMessage("DON'T HAVE ANY!");
            }
            else if (IsMatchingTool(id, player.CurrentLocationType))
            {
                return RunStructureSearch(state, rng, ui, onGuardAmbush);
            }
            else if (id == ItemId.Rope && player.DisasterFlag)
            {
                TryRopeRescue(player, rng, ui);
                ui.RenderMap(state);
                return StructureOutcome.Done;
            }
            else
            {
                ui.ShowMessage($"{ItemCatalog.Get(id).Name} - NO EFFECT");
            }

            if (!ui.ReadYesNo("SOMETHING ELSE?"))
            {
                ui.RenderMap(state);
                return StructureOutcome.Done;
            }
        }
    }

    /// <summary>
    /// Uses Rope immediately after a quicksand or ravine loss (QUEST.bas lines 5600..5610).
    /// Returns true if the 2 lost men were rescued, false if the rope broke and was consumed.
    /// </summary>
    public bool TryRopeRescue(PlayerState player, IRandom rng, IGameUI ui)
    {
        player.DisasterFlag = false;
        if (rng.Roll(100) < 80)
        {
            ui.ShowMessage("THE ROPE BROKE-IT'S USELESS NOW");
            player.AddQuantity(ItemId.Rope, -1);
            return false;
        }

        ui.ShowMessage("YOU SAVED THEM");
        player.Men += 2;
        return true;
    }

    /// <summary>
    /// Runs the inside-structure Search/Leave loop (QUEST.bas lines 5100..5400).
    /// </summary>
    public StructureOutcome RunStructureSearch(
        GameState state,
        IRandom rng,
        IGameUI ui,
        Func<bool>? onGuardAmbush = null)
    {
        var player = state.Player;
        var structureType = player.CurrentLocationType ?? EntityType.Castle;
        var entity = player.CurrentEntitySlot > 0 ? state.Map.GetEntity(player.CurrentEntitySlot) : null;

        ui.RenderMap(state);
        ui.ShowMessage($"YOU'RE IN A {EntityCatalog.Get(structureType).Name}");
        int searchChance = 0;

        while (true)
        {
            char choice = ui.ReadChoice("SEARCH OR LEAVE?", "SL");
            if (choice != 'S')
            {
                _exploration.StepAwayFromLocation(state, rng);
                return StructureOutcome.Left;
            }

            searchChance += 10;
            player.SavedStructureType = null;

            // Line 5210: 10% guard ambush (Soldiers, surprised!)
            if (rng.Roll(100) > 90)
            {
                player.SavedStructureType = structureType;
                player.CurrentLocationType = EntityType.Soldiers;
                bool survived = onGuardAmbush?.Invoke() ?? true;
                player.CurrentLocationType = structureType;
                player.SavedStructureType = null;

                if (!survived || player.Men <= 0)
                {
                    return StructureOutcome.AllMenDead;
                }

                // Line 7930 -> GOTO 5100: re-enter structure with reset searchChance
                ui.RenderMap(state);
                ui.ShowMessage($"YOU'RE IN A {EntityCatalog.Get(structureType).Name}");
                searchChance = 0;
                continue;
            }

            // Line 5220: Escalating chest discovery check (10%, 20%, 30%...)
            if (rng.Roll(100) > searchChance)
            {
                ui.ShowMessage("THERE'S NOTHING HERE!");
                continue;
            }

            // Line 5250: Chest found!
            ui.ShowMessage("THERE'S A CHEST HERE!");

            // Line 5250 -> 5390: 10% trap chance
            if (rng.Roll(100) > 90)
            {
                int deaths = player.Men > 20 ? rng.Roll(5) : rng.Roll(2);
                ui.ShowMessage($"IT'S A TRAP! {deaths} MEN ARE KILLED");
                player.Men = Math.Max(0, player.Men - deaths);
                ui.ShowMessage("BETTER LEAVE NOW!");
                _exploration.StepAwayFromLocation(state, rng);
                return player.Men <= 0 ? StructureOutcome.AllMenDead : StructureOutcome.Trapped;
            }

            // Line 5255: Already looted check (D(AL, 4) == -1)
            if (entity is not null && entity.IsLooted)
            {
                ui.ShowMessage("IT'S EMPTY!");
                ui.ShowMessage("BETTER LEAVE NOW!");
                _exploration.StepAwayFromLocation(state, rng);
                return StructureOutcome.EmptyChest;
            }

            // Lines 5260..5350: Award Large Key (20% if not owned) or 51..550 Gold
            if (entity is not null)
            {
                entity.Visibility = EntityVisibility.Looted;
            }

            if (!player.HasItem(ItemId.LargeKey) && rng.Roll(100) <= 20)
            {
                player.SetQuantity(ItemId.LargeKey, 1);
                ui.ShowMessage("CONTAINING A LARGE KEY");
            }
            else
            {
                int gold = rng.Roll(500) + 50;
                player.Gold += gold;
                ui.ShowMessage($"CONTAINING {gold} GOLD COINS");
            }

            ui.ShowMessage("BETTER LEAVE NOW!");
            _exploration.StepAwayFromLocation(state, rng);
            return StructureOutcome.Looted;
        }
    }

    private static int? ReadValidItemId(IGameUI ui)
    {
        while (true)
        {
            int? itemId = ui.ReadInt("WHICH ITEM?");
            if (!itemId.HasValue)
            {
                return null;
            }

            if (ItemCatalog.IsValidId(itemId.Value))
            {
                return itemId.Value;
            }
        }
    }
}
