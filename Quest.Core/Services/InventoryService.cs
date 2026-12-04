using Quest.Core.Models;

namespace Quest.Core.Services;

public enum DropStatus
{
    Success,
    InvalidItem,
    NoneOwned,
    NotEnoughOwned,
    InvalidQuantity,
}

public sealed record DropResult(DropStatus Status, string? Message = null);

/// <summary>
/// Calculates party weight (TW), combat weapon value (WV), speed (SP),
/// enforces encumbrance limits, and handles the Inventory/Drop screen (QUEST.bas lines 1004-1005, 3000-3185, 6100-6120).
/// </summary>
public sealed class InventoryService
{
    public const double CarryCapacityPerMan = 100.0;

    /// <summary>
    /// Computes TotalWeight (TW), CarryCapacity (M*100), WeaponValue (WV), and Speed (SP).
    /// </summary>
    public InventoryMetrics CalculateMetrics(PlayerState player)
    {
        double totalWeight = 0;
        double weaponValue = 0;
        int men = Math.Max(0, player.Men);

        foreach (var item in ItemCatalog.All)
        {
            double qty = player.GetQuantity(item.Id);
            if (qty <= 0)
            {
                continue;
            }

            totalWeight += qty * item.WeightLbs;

            if (item.CombatValue > 0 && men > 0)
            {
                double effectiveQty = Math.Min(qty, men);
                weaponValue += effectiveQty * item.CombatValue;
            }
        }

        double capacity = men * CarryCapacityPerMan;
        int speed = CalculateSpeed(totalWeight, men);

        return new InventoryMetrics(
            TotalWeight: totalWeight,
            CarryCapacity: capacity,
            WeaponValue: (int)Math.Floor(weaponValue),
            Speed: speed);
    }

    /// <summary>
    /// Recomputes metrics and updates <see cref="PlayerState.Speed"/> (BASIC GOSUB 3030 + GOSUB 6100).
    /// </summary>
    public InventoryMetrics RecalculateStats(PlayerState player)
    {
        var metrics = CalculateMetrics(player);
        player.Speed = metrics.Speed;
        return metrics;
    }

    /// <summary>
    /// Speed formula from QUEST.bas lines 6100..6120:
    /// I = TW / M; find smallest SP in [1..9] with 10*SP >= I (else 10); return 10 - SP.
    /// </summary>
    public static int CalculateSpeed(double totalWeight, int men)
    {
        if (men <= 0)
        {
            return 0;
        }

        double weightPerMan = totalWeight / men;
        int sp = 1;
        for (; sp <= 9; sp++)
        {
            if (10 * sp >= weightPerMan)
            {
                break;
            }
        }

        return Math.Max(0, 10 - sp);
    }

    /// <summary>
    /// Returns all currently owned items in catalog order (1..17).
    /// </summary>
    public IReadOnlyList<InventoryRow> GetOwnedItems(PlayerState player)
    {
        var rows = new List<InventoryRow>();
        foreach (var item in ItemCatalog.All)
        {
            double qty = player.GetQuantity(item.Id);
            if (qty > 0)
            {
                rows.Add(new InventoryRow(item, qty, qty * item.WeightLbs));
            }
        }

        return rows;
    }

    /// <summary>
    /// Validates and drops a quantity of an item from the player's inventory.
    /// </summary>
    public DropResult TryDrop(PlayerState player, int itemId, double quantity)
    {
        if (!ItemCatalog.IsValidId(itemId))
        {
            return new DropResult(DropStatus.InvalidItem, "INVALID ITEM!");
        }

        var id = (ItemId)itemId;
        double owned = player.GetQuantity(id);
        if (owned <= 0)
        {
            return new DropResult(DropStatus.NoneOwned, "DON'T HAVE ANY!");
        }

        if (quantity < 0)
        {
            return new DropResult(DropStatus.InvalidQuantity, "INVALID QUANTITY!");
        }

        if (quantity > owned)
        {
            return new DropResult(DropStatus.NotEnoughOwned, "DON'T HAVE THAT MANY!");
        }

        player.SetQuantity(id, owned - quantity);
        RecalculateStats(player);
        return new DropResult(DropStatus.Success);
    }

    /// <summary>
    /// Runs the interactive Inventory screen (QUEST.bas lines 3000..3160).
    /// If the player is inside a City (Z == City) and <paramref name="onCitySell"/> is provided,
    /// invokes the city selling flow instead of the drop prompt.
    /// </summary>
    public void RunInventoryScreen(GameState state, IGameUI ui, Action? onCitySell = null)
    {
        var player = state.Player;

        while (true)
        {
            var metrics = RecalculateStats(player);
            var rows = GetOwnedItems(player);
            ui.ShowInventory(player, rows, metrics, showFooter: true);

            if (player.CurrentLocationType == EntityType.City && onCitySell is not null)
            {
                onCitySell();
                RecalculateStats(player);
                return;
            }

            if (!ui.ReadYesNo("WANT TO DROP ANYTHING?"))
            {
                return;
            }

            int? chosenId = ReadValidItemId(ui);
            if (!chosenId.HasValue)
            {
                continue;
            }

            var id = (ItemId)chosenId.Value;
            double owned = player.GetQuantity(id);
            if (owned <= 0)
            {
                ui.ShowMessage("DON'T HAVE ANY!");
                continue;
            }

            int? qty = ui.ReadInt("HOW MANY?");
            if (!qty.HasValue || qty.Value < 0)
            {
                continue;
            }

            var result = TryDrop(player, chosenId.Value, qty.Value);
            if (result.Status != DropStatus.Success && result.Message is not null)
            {
                ui.ShowMessage(result.Message);
            }
        }
    }

    /// <summary>
    /// Enforces the party carry capacity (QUEST.bas lines 1004..1005).
    /// Returns true if the party was overencumbered and forced to drop items.
    /// </summary>
    public bool EnforceCarryLimit(GameState state, IGameUI ui)
    {
        var player = state.Player;
        bool wasOverencumbered = false;

        while (player.Men > 0)
        {
            var metrics = RecalculateStats(player);
            if (!metrics.IsOverencumbered)
            {
                break;
            }

            wasOverencumbered = true;
            ui.ShowMessage("CARRYING TOO MUCH!");
            RunInventoryScreen(state, ui);
        }

        return wasOverencumbered;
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
