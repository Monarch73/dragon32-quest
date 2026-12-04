using Quest.Core.Models;

namespace Quest.Core.Services;

/// <summary>
/// Handles City stock refreshes, the City menu, and interactive Buy/Sell haggling
/// state machines (QUEST.bas lines 7100..7220 and 8000..8990).
/// </summary>
public sealed class MarketService
{
    public const int RestockMoveThreshold = 6;

    private readonly InventoryService _inventory;
    private readonly ExplorationService _exploration;

    public MarketService(InventoryService inventory, ExplorationService exploration)
    {
        _inventory = inventory;
        _exploration = exploration;
    }

    /// <summary>
    /// Refreshes city market stock and asking prices when MarketCounter >= 6
    /// (QUEST.bas lines 7100..7190). Returns true if stock was refreshed.
    /// </summary>
    public bool RefreshStockIfDue(GameState state, IRandom rng)
    {
        var player = state.Player;
        if (player.MarketCounter < RestockMoveThreshold)
        {
            return false;
        }

        player.MarketCounter = 0;

        for (int i = 1; i <= ItemCatalog.MarketItemCount; i++)
        {
            var id = (ItemId)i;
            var def = ItemCatalog.Get(id);
            var slot = state.Market.Get(id);
            slot.Stock = 0;
            slot.Price = 0;

            // Line 7110: items 1..14 have 50% availability; Siege Towers (1) never sold south of river (A > 8)
            if (i < ItemCatalog.MarketItemCount)
            {
                bool unavailable = rng.Roll(100) > 50 || (id == ItemId.SiegeTowers && player.Row > WorldMap.RiverRow);
                if (unavailable)
                {
                    continue;
                }
            }

            // Lines 7120..7130: stock & discounted asking price
            slot.Stock = rng.Roll(20);
            slot.Price = ApplyQuarterDiscount(def.BasePrice, rng);

            if (id == ItemId.SiegeTowers)
            {
                slot.Stock = 1;
            }
            else if (id == ItemId.Rations)
            {
                slot.Stock = rng.Roll(100) + player.Men;
            }
        }

        return true;
    }

    /// <summary>
    /// Runs the top-level City interaction loop (QUEST.bas lines 7100..7220).
    /// </summary>
    public void RunCityMenu(GameState state, IRandom rng, IGameUI ui)
    {
        state.Player.CurrentLocationType = EntityType.City;
        RefreshStockIfDue(state, rng);

        while (true)
        {
            char choice = ui.ReadChoice("LEAVE,BUY AT MARKET,INVENTORY?", "LBMI");
            if (choice == 'L')
            {
                _exploration.StepAwayFromLocation(state, rng);
                ui.RenderMap(state);
                return;
            }

            if (choice == 'I')
            {
                _inventory.RunInventoryScreen(state, ui, onCitySell: () => RunSellFlow(state, rng, ui));
                continue;
            }

            // 'B' or 'M': Buy at Market
            RunBuyFlow(state, rng, ui);
        }
    }

    /// <summary>
    /// Runs one Market Buy &amp; Haggle interaction (QUEST.bas lines 8000..8610).
    /// </summary>
    public bool RunBuyFlow(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        var rows = GetStockedRows(state.Market);
        var metrics = _inventory.RecalculateStats(player);
        ui.ShowMarket(player, rows, metrics);

        int? itemNum = ReadValidItemId(ui);
        if (!itemNum.HasValue)
        {
            return false;
        }

        if (itemNum.Value > ItemCatalog.MarketItemCount)
        {
            ui.ShowMessage("DON'T HAVE ANY!");
            return false;
        }

        var id = (ItemId)itemNum.Value;
        var marketItem = state.Market.Get(id);
        if (marketItem.Stock <= 0)
        {
            ui.ShowMessage("DON'T HAVE ANY!");
            return false;
        }

        // Line 8280: hidden merchant target price V & patience OL
        int v = marketItem.Price;
        int ol = 3 + rng.Roll(4) + (v > 150 ? 5 : 0);
        v = ApplyQuarterDiscount(v, rng);

        int hb = 0;
        int hc = 0;
        int oc = 0;

        while (true)
        {
            int? offerOpt = ui.ReadInt("YOUR OFFER?");
            if (!offerOpt.HasValue)
            {
                return false;
            }

            int q = Math.Max(0, offerOpt.Value);
            if (q >= v)
            {
                v = q;
                return CompletePurchase(player, marketItem, v, ui);
            }

            // Lines 8305..8307: random market quirks
            if (rng.Roll(30) == 15)
            {
                v = q;
                return CompletePurchase(player, marketItem, v, ui);
            }

            if (rng.Roll(20) == 12)
            {
                ol += 10;
            }

            if (rng.Roll(100) == 74)
            {
                v *= 2;
            }

            // Line 8310: insulting lowball (< V/3)
            if (q < v / 3.0)
            {
                ui.ShowMessage("NOT INTERESTED!");
                InflateMarketPrice(marketItem);
                return false;
            }

            // Lines 8315..8320: repeat or lower bid check
            if (q == hb)
            {
                hc++;
            }

            if (q < hb || (q == hb && hc == 2))
            {
                ui.ShowMessage("YOU'RE WASTING MY TIME!");
                InflateMarketPrice(marketItem);
                return false;
            }

            // Lines 8330..8360: merchant counter-offer
            hb = q;
            ui.ShowMessage("TELL YOU WHAT I'M GOING TO DO--");
            int discount = Math.Max(1, (int)(v * (rng.Roll(15) + 5) * 0.01));
            v = Math.Max(hb, v - discount);

            if (q >= v)
            {
                v = q;
                return CompletePurchase(player, marketItem, v, ui);
            }

            string prompt = rng.Roll(100) > 50
                ? $"FOR YOU I'LL MAKE IT {v} OK?"
                : $"WHAT DO YOU SAY TO {v}?";

            if (ui.ReadYesNo(prompt))
            {
                return CompletePurchase(player, marketItem, v, ui);
            }

            oc++;
            if (oc >= ol)
            {
                ui.ShowMessage("YOU'RE WASTING MY TIME!");
                InflateMarketPrice(marketItem);
                return false;
            }
        }
    }

    /// <summary>
    /// Runs the City Selling &amp; Haggling flow (QUEST.bas lines 8700..8810).
    /// </summary>
    public bool RunSellFlow(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;

        while (true)
        {
            if (!ui.ReadYesNo("WANT TO SELL ANYTHING?"))
            {
                return false;
            }

            int? itemNum = ReadValidItemId(ui);
            if (!itemNum.HasValue)
            {
                return false;
            }

            var id = (ItemId)itemNum.Value;
            if (!player.HasItem(id))
            {
                ui.ShowMessage("DON'T HAVE ANY!");
                continue;
            }

            var def = ItemCatalog.Get(id);
            int divisor = rng.Roll(3) + 2; // 3..5
            int v = state.Options.ClassicBugs
                ? def.BasePrice / divisor
                : Math.Max(1, def.BasePrice / divisor);

            int ol = 5 + rng.Roll(5) + (v > 80 ? 10 : 0);
            int hb = def.BasePrice + 1;
            int hc = 0;

            while (true)
            {
                string prompt = rng.Roll(100) > 50
                    ? $"I'LL GIVE YOU {v} OK?"
                    : $"WILL YOU TAKE {v}?";

                if (ui.ReadYesNo(prompt))
                {
                    return CompleteSale(player, id, v, ui);
                }

                int? askOpt = ui.ReadInt("HOW MUCH DO YOU WANT?");
                if (!askOpt.HasValue || askOpt.Value < 0)
                {
                    return false;
                }

                int j = askOpt.Value;
                hc = j == hb ? hc + 1 : 0;

                if (j <= v)
                {
                    return CompleteSale(player, id, v, ui);
                }

                if (!state.Options.ClassicBugs)
                {
                    ol--;
                }

                if (j > hb || (j == hb && hc == 2) || ol <= 0)
                {
                    ui.ShowMessage("YOU'RE WASTING MY TIME!");
                    return false;
                }

                hb = j;
                int raise = Math.Max(1, (int)(v * (rng.Roll(20) + 10) * 0.01));
                v += raise;

                if (v >= j)
                {
                    if (!state.Options.ClassicBugs)
                    {
                        v = Math.Min(v, j);
                    }

                    return CompleteSale(player, id, v, ui);
                }
            }
        }
    }

    public static IReadOnlyList<MarketRow> GetStockedRows(MarketState market)
    {
        var rows = new List<MarketRow>();
        foreach (var slot in market.Items)
        {
            if (slot.Stock > 0)
            {
                rows.Add(new MarketRow(ItemCatalog.Get(slot.Id), slot.Price, slot.Stock));
            }
        }

        return rows;
    }

    /// <summary>
    /// GOSUB 8990: V = V - RND(V / 4).
    /// </summary>
    public static int ApplyQuarterDiscount(int price, IRandom rng)
    {
        int quarter = price / 4;
        return quarter > 0 ? price - rng.Roll(quarter) : price;
    }

    private static void InflateMarketPrice(MarketItemState item)
    {
        item.Price += item.Price / 4;
    }

    private static bool CompletePurchase(PlayerState player, MarketItemState marketItem, int unitPrice, IGameUI ui)
    {
        while (true)
        {
            int? qtyOpt = ui.ReadInt("HOW MANY?");
            if (!qtyOpt.HasValue || qtyOpt.Value <= 0)
            {
                return false;
            }

            int qty = qtyOpt.Value;
            if (qty > marketItem.Stock)
            {
                ui.ShowMessage("DON'T HAVE THAT MANY!");
                continue;
            }

            if (qty * unitPrice > player.Gold)
            {
                ui.ShowMessage("NOT ENOUGH GOLD!");
                continue;
            }

            player.AddQuantity(marketItem.Id, qty);
            player.Gold -= qty * unitPrice;
            marketItem.Stock -= qty;
            return true;
        }
    }

    private static bool CompleteSale(PlayerState player, ItemId id, int unitPrice, IGameUI ui)
    {
        while (true)
        {
            int? qtyOpt = ui.ReadInt("HOW MANY?");
            if (!qtyOpt.HasValue || qtyOpt.Value <= 0)
            {
                return false;
            }

            int qty = qtyOpt.Value;
            if (qty > player.GetQuantity(id))
            {
                ui.ShowMessage("DON'T HAVE THAT MANY!");
                continue;
            }

            player.Gold += unitPrice * qty;
            player.AddQuantity(id, -qty);
            return true;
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
