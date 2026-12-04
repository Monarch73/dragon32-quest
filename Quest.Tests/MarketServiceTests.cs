using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class MarketServiceTests
{
    private readonly InventoryService _inventory = new();
    private readonly ExplorationService _exploration = new();
    private readonly MarketService _service;

    public MarketServiceTests()
    {
        _service = new MarketService(_inventory, _exploration);
    }

    private static GameState CreateCityState(int cityRow, GameOptions? options = null)
    {
        var state = new WorldGenerator().CreateNewGame(new SystemRandom(42), options ?? new GameOptions { Seed = 42 });
        state.Player.Row = cityRow;
        state.Player.Col = 15;
        state.Player.Men = 10;
        state.Player.Gold = 500;
        state.Player.MarketCounter = 6;
        state.Player.CurrentLocationType = EntityType.City;
        return state;
    }

    [Fact]
    public void RefreshStockIfDue_NorthernCityCanStockSiegeTowerWhileSouthernNeverDoes()
    {
        // Northern city (row 4 <= 8): all availability rolls = 10 (<= 50) -> Siege Tower stock = 1, Rations always stocked
        var north = CreateCityState(cityRow: 4);
        Assert.True(_service.RefreshStockIfDue(north, new ScriptedRandom([], fallback: 10)));
        Assert.Equal(0, north.Player.MarketCounter);
        Assert.Equal(1, north.Market.Get(ItemId.SiegeTowers).Stock);
        Assert.True(north.Market.Get(ItemId.Rations).Stock >= 11);

        // Second call before 6 moves does not refresh
        Assert.False(_service.RefreshStockIfDue(north, new ScriptedRandom([], fallback: 99)));

        // Southern city (row 12 > 8): even with availability roll = 10, Siege Tower stock stays 0
        var south = CreateCityState(cityRow: 12);
        Assert.True(_service.RefreshStockIfDue(south, new ScriptedRandom([], fallback: 10)));
        Assert.Equal(0, south.Market.Get(ItemId.SiegeTowers).Stock);
        Assert.True(south.Market.Get(ItemId.Rations).Stock >= 11);
    }

    [Fact]
    public void RunBuyFlow_LowballRejectedAndInflatesMarketPrice()
    {
        var state = CreateCityState(cityRow: 4);
        var swords = state.Market.Get(ItemId.BroadSwords);
        swords.Stock = 10;
        swords.Price = 40; // quarter = 10; roll 4 -> hidden V = 36

        // Roll sequence:
        // 1. ol roll(4) = 2
        // 2. ApplyQuarterDiscount roll(10) = 4 -> V = 36
        // 3. lucky roll(30) = 1 (not 15)
        // 4. patience roll(20) = 1 (not 12)
        // 5. spike roll(100) = 1 (not 74)
        var rng = new ScriptedRandom([2, 4, 1, 1, 1]);
        var ui = new ScriptedUI()
            .QueueInts((int)ItemId.BroadSwords, 5); // 5 < 36/3 (12) -> lowball!

        bool bought = _service.RunBuyFlow(state, rng, ui);

        Assert.False(bought);
        Assert.Contains("NOT INTERESTED!", ui.Messages);
        Assert.Equal(50, swords.Price); // 40 + 40/4 = 50
    }

    [Fact]
    public void RunBuyFlow_HagglesCounterOfferAndValidatesStockAndGold()
    {
        var state = CreateCityState(cityRow: 4);
        state.Player.Gold = 100;
        state.Player.SetQuantity(ItemId.BroadSwords, 0);
        var swords = state.Market.Get(ItemId.BroadSwords);
        swords.Stock = 5;
        swords.Price = 40; // quarter = 10; roll 4 -> V = 36

        // Rolls: ol(4)=2, discount(10)=4 (V=36), lucky(30)=1, pat(20)=1, spike(100)=1,
        //        counter discount(15)=15 (+5=20% of 36 = 7 -> V=29), phrase(100)=80
        var rng = new ScriptedRandom([2, 4, 1, 1, 1, 15, 80]);

        // Item 12 -> offer 20 -> accept counter (29) -> qty 10 (too many in stock) -> qty 4 (4*29=116 > 100 gold) -> qty 3 (3*29=87 OK!)
        var ui = new ScriptedUI()
            .QueueInts((int)ItemId.BroadSwords, 20, 10, 4, 3)
            .QueueYesNo(true);

        bool bought = _service.RunBuyFlow(state, rng, ui);

        Assert.True(bought);
        Assert.Contains("TELL YOU WHAT I'M GOING TO DO--", ui.Messages);
        Assert.Contains("DON'T HAVE THAT MANY!", ui.Messages);
        Assert.Contains("NOT ENOUGH GOLD!", ui.Messages);
        Assert.Equal(3, state.Player.GetQuantity(ItemId.BroadSwords));
        Assert.Equal(13, state.Player.Gold); // 100 - 3*29 = 13
        Assert.Equal(2, swords.Stock);       // 5 - 3 = 2
    }

    [Fact]
    public void RunSellFlow_HagglesUpwardAndCapsAtAskedPriceInFixedMode()
    {
        var state = CreateCityState(cityRow: 4);
        state.Player.Gold = 100;
        state.Player.SetQuantity(ItemId.PlateArmor, 3); // BasePrice = 100

        // Rolls: divisor(3)=2 (+2=4 -> V=25), ol(5)=3 (ol=8), phrase(100)=60, raise(20)=20 (+10=30% of 25=7 -> V=32 >= ask 30 -> capped at 30)
        var rng = new ScriptedRandom([2, 3, 60, 20]);

        // Yes sell -> item 10 -> No to 25 -> ask 30 -> sell qty 2
        var ui = new ScriptedUI()
            .QueueYesNo(true, false)
            .QueueInts((int)ItemId.PlateArmor, 30, 2);

        bool sold = _service.RunSellFlow(state, rng, ui);

        Assert.True(sold);
        Assert.Equal(1, state.Player.GetQuantity(ItemId.PlateArmor));
        Assert.Equal(160, state.Player.Gold); // 100 + 2*30
    }

    [Fact]
    public void RunCityMenu_LeaveStepsAwayFromCity()
    {
        var state = CreateCityState(cityRow: 4);
        int startCol = state.Player.Col;
        var ui = new ScriptedUI().QueueChoices('L');

        // RefreshStock rolls (fallback 99 -> only rations stocked) + StepAway roll = 10 (+1 col)
        _service.RunCityMenu(state, new ScriptedRandom([], fallback: 99), ui);

        Assert.Null(state.Player.CurrentLocationType);
        Assert.Equal(startCol + 1, state.Player.Col);
    }
}
