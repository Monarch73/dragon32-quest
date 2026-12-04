using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class InventoryServiceTests
{
    private readonly InventoryService _service = new();

    [Fact]
    public void CalculateMetrics_ComputesGoldFractionalWeightAndCapsWeaponValueAtMen()
    {
        var player = new PlayerState { Men = 10 };
        player.SetQuantity(ItemId.GoldCoins, 101);     // 101 * 0.25 = 25.25 lbs
        player.SetQuantity(ItemId.BroadSwords, 15);    // 15 * 10 = 150 lbs; WV capped at 10 * 5 = 50
        player.SetQuantity(ItemId.PlateArmor, 4);      // 4 * 50 = 200 lbs; WV = 4 * 8 = 32
        player.SetQuantity(ItemId.Rations, 20);        // 20 * 4 = 80 lbs; WV = 0

        var metrics = _service.CalculateMetrics(player);

        Assert.Equal(455.25, metrics.TotalWeight, precision: 6);
        Assert.Equal(1000.0, metrics.CarryCapacity, precision: 6);
        Assert.False(metrics.IsOverencumbered);
        Assert.Equal(82, metrics.WeaponValue);
        // 455.25 / 10 = 45.525 -> smallest SP in 1..9 with 10*SP >= 45.525 is 5 -> 10 - 5 = 5
        Assert.Equal(5, metrics.Speed);
    }

    [Theory]
    [InlineData(0, 10, 9)]
    [InlineData(100, 10, 9)]    // 10.0 lbs/man -> SP = 10 - 1 = 9
    [InlineData(101, 10, 8)]    // 10.1 lbs/man -> SP = 10 - 2 = 8
    [InlineData(500, 10, 5)]    // 50.0 lbs/man -> SP = 10 - 5 = 5
    [InlineData(900, 10, 1)]    // 90.0 lbs/man -> SP = 10 - 9 = 1
    [InlineData(901, 10, 0)]    // 90.1 lbs/man -> loop hits 10 -> SP = 0
    [InlineData(1000, 10, 0)]   // 100.0 lbs/man -> SP = 0
    [InlineData(100, 0, 0)]     // 0 men -> SP = 0
    public void CalculateSpeed_MatchesDragon32Breakpoints(double totalWeight, int men, int expectedSpeed)
    {
        Assert.Equal(expectedSpeed, InventoryService.CalculateSpeed(totalWeight, men));
    }

    [Fact]
    public void TryDrop_ValidatesBoundsAndUpdatesStats()
    {
        var player = new PlayerState { Men = 10 };
        player.SetQuantity(ItemId.PlateArmor, 10); // 500 lbs -> SP = 5

        Assert.Equal(DropStatus.InvalidItem, _service.TryDrop(player, 0, 1).Status);
        Assert.Equal(DropStatus.InvalidItem, _service.TryDrop(player, 18, 1).Status);
        Assert.Equal(DropStatus.NoneOwned, _service.TryDrop(player, (int)ItemId.Rope, 1).Status);
        Assert.Equal(DropStatus.InvalidQuantity, _service.TryDrop(player, (int)ItemId.PlateArmor, -2).Status);
        Assert.Equal(DropStatus.NotEnoughOwned, _service.TryDrop(player, (int)ItemId.PlateArmor, 11).Status);

        var ok = _service.TryDrop(player, (int)ItemId.PlateArmor, 8);
        Assert.Equal(DropStatus.Success, ok.Status);
        Assert.Equal(2, player.GetQuantity(ItemId.PlateArmor));
        // Remaining 100 lbs / 10 men = 10 lbs/man -> SP = 9
        Assert.Equal(9, player.Speed);
    }

    [Fact]
    public void EnforceCarryLimit_ForcesDropUntilWithinCapacity()
    {
        var state = new WorldGenerator().CreateNewGame(new SystemRandom(7), new GameOptions { Seed = 7 });
        state.Player.Men = 10; // Capacity = 1000 lbs
        state.Player.SetQuantity(ItemId.SiegeTowers, 1); // +1500 lbs -> overencumbered

        // Answer: Yes drop -> item 1 (Siege Towers) -> qty 1 -> No don't drop more
        var ui = new ScriptedUI()
            .QueueYesNo(true, false)
            .QueueInts((int)ItemId.SiegeTowers, 1);

        bool wasOver = _service.EnforceCarryLimit(state, ui);

        Assert.True(wasOver);
        Assert.Contains("CARRYING TOO MUCH!", ui.Messages);
        Assert.Equal(0, state.Player.GetQuantity(ItemId.SiegeTowers));
        Assert.False(_service.CalculateMetrics(state.Player).IsOverencumbered);
    }

    [Fact]
    public void RunInventoryScreen_InCityInvokesSellCallbackInsteadOfDropPrompt()
    {
        var state = new WorldGenerator().CreateNewGame(new SystemRandom(9), new GameOptions { Seed = 9 });
        state.Player.CurrentLocationType = EntityType.City;

        var ui = new ScriptedUI();
        bool sellInvoked = false;

        _service.RunInventoryScreen(state, ui, onCitySell: () => sellInvoked = true);

        Assert.True(sellInvoked);
        Assert.Equal(1, ui.InventoryRenderCount);
    }
}
