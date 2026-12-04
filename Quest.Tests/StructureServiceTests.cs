using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class StructureServiceTests
{
    private readonly InventoryService _inventory = new();
    private readonly ExplorationService _exploration = new();
    private readonly StructureService _service;

    public StructureServiceTests()
    {
        _service = new StructureService(_inventory, _exploration);
    }

    private static GameState CreateStateAtStructure(EntityType type, int slot = 3)
    {
        var state = new WorldGenerator().CreateNewGame(new SystemRandom(123), new GameOptions { Seed = 123 });
        var entity = state.Map.GetEntity(slot);
        // Ensure entity slot matches desired type by searching for one
        foreach (var e in state.Map.Entities)
        {
            if (e.Type == type)
            {
                entity = e;
                break;
            }
        }

        entity.Visibility = EntityVisibility.Visible;
        state.Player.Row = entity.Row;
        state.Player.Col = entity.Col;
        state.Player.CurrentEntitySlot = entity.Slot;
        state.Player.CurrentLocationType = entity.Type;
        return state;
    }

    [Theory]
    [InlineData(ItemId.LargeKey, EntityType.Castle, true)]
    [InlineData(ItemId.Shovels, EntityType.Ruin, true)]
    [InlineData(ItemId.OilLamps, EntityType.Cave, true)]
    [InlineData(ItemId.GrapplingHooks, EntityType.Tower, true)]
    [InlineData(ItemId.Axes, EntityType.Castle, false)]
    [InlineData(ItemId.OilLamps, EntityType.Ruin, false)]
    public void IsMatchingTool_MatchesExactDragon32ToolStructurePairs(ItemId item, EntityType structure, bool expected)
    {
        Assert.Equal(expected, StructureService.IsMatchingTool(item, structure));
    }

    [Fact]
    public void RunUseItemScreen_WrongToolShowsNoEffect()
    {
        var state = CreateStateAtStructure(EntityType.Cave);
        state.Player.SetQuantity(ItemId.Axes, 1);

        var ui = new ScriptedUI()
            .QueueInts((int)ItemId.Axes)
            .QueueYesNo(false);

        var result = _service.RunUseItemScreen(state, new ScriptedRandom([50]), ui);

        Assert.Equal(StructureOutcome.Done, result);
        Assert.Contains("AXES - NO EFFECT", ui.Messages);
    }

    [Fact]
    public void TryRopeRescue_BreaksUnder80AndSavesAt80OrAbove()
    {
        var player = new PlayerState { Men = 8, DisasterFlag = true };
        player.SetQuantity(ItemId.Rope, 2);
        var ui = new ScriptedUI();

        bool saved1 = _service.TryRopeRescue(player, new ScriptedRandom([79]), ui);
        Assert.False(saved1);
        Assert.False(player.DisasterFlag);
        Assert.Equal(8, player.Men);
        Assert.Equal(1, player.GetQuantity(ItemId.Rope));
        Assert.Contains("THE ROPE BROKE-IT'S USELESS NOW", ui.Messages);

        player.DisasterFlag = true;
        bool saved2 = _service.TryRopeRescue(player, new ScriptedRandom([80]), ui);
        Assert.True(saved2);
        Assert.False(player.DisasterFlag);
        Assert.Equal(10, player.Men);
        Assert.Equal(1, player.GetQuantity(ItemId.Rope)); // Rope is kept on rescue
        Assert.Contains("YOU SAVED THEM", ui.Messages);
    }

    [Fact]
    public void RunUseItemScreen_FindsLargeKeyThenSubsequentVisitFindsEmptyChest()
    {
        var state = CreateStateAtStructure(EntityType.Cave);
        var cave = state.Map.GetEntity(state.Player.CurrentEntitySlot);
        state.Player.SetQuantity(ItemId.OilLamps, 1);
        state.Player.SetQuantity(ItemId.LargeKey, 0);

        // Search #1: guard roll 50 (no ambush), find roll 15 (>10 nothing)
        // Search #2: guard roll 50 (no ambush), find roll 20 (<=20 chest!), trap roll 50 (no trap), key roll 15 (<=20 Large Key!), stepAway roll 6
        var ui = new ScriptedUI()
            .QueueInts((int)ItemId.OilLamps)
            .QueueChoices('S', 'S');
        var rng = new ScriptedRandom([50, 15, 50, 20, 50, 15, 6]);

        var outcome = _service.RunUseItemScreen(state, rng, ui);

        Assert.Equal(StructureOutcome.Looted, outcome);
        Assert.True(state.Player.HasItem(ItemId.LargeKey));
        Assert.True(cave.IsLooted);
        Assert.Contains("THERE'S NOTHING HERE!", ui.Messages);
        Assert.Contains("CONTAINING A LARGE KEY", ui.Messages);

        // Re-enter same looted cave -> chest is empty
        state.Player.Row = cave.Row;
        state.Player.Col = cave.Col;
        state.Player.CurrentEntitySlot = cave.Slot;
        state.Player.CurrentLocationType = cave.Type;

        var ui2 = new ScriptedUI()
            .QueueInts((int)ItemId.OilLamps)
            .QueueChoices('S');
        var rng2 = new ScriptedRandom([50, 5, 50, 4]); // no ambush, find <=10, no trap, stepAway

        var outcome2 = _service.RunUseItemScreen(state, rng2, ui2);
        Assert.Equal(StructureOutcome.EmptyChest, outcome2);
        Assert.Contains("IT'S EMPTY!", ui2.Messages);
    }

    [Fact]
    public void RunStructureSearch_TrapKillsMenAndRespectsLargePartyScaling()
    {
        var state = CreateStateAtStructure(EntityType.Ruin);
        state.Player.Men = 25; // > 20 -> rolls RND(5)

        var ui = new ScriptedUI().QueueChoices('S');
        // guard roll 50, find roll 5 (<=10), trap roll 95 (>90 -> trap!), deaths roll 4, stepAway roll 5
        var rng = new ScriptedRandom([50, 5, 95, 4, 5]);

        var outcome = _service.RunStructureSearch(state, rng, ui);

        Assert.Equal(StructureOutcome.Trapped, outcome);
        Assert.Equal(21, state.Player.Men);
        Assert.Contains("IT'S A TRAP! 4 MEN ARE KILLED", ui.Messages);
    }

    [Fact]
    public void RunStructureSearch_GuardAmbushSetsSoldiersThenRestoresStructureOnSurvival()
    {
        var state = CreateStateAtStructure(EntityType.Tower);
        var ui = new ScriptedUI().QueueChoices('S', 'L');
        // Search #1: guard roll 95 (>90 ambush!), then Leave -> stepAway roll 6
        var rng = new ScriptedRandom([95, 6]);

        EntityType? seenDuringAmbush = null;
        var outcome = _service.RunStructureSearch(state, rng, ui, onGuardAmbush: () =>
        {
            seenDuringAmbush = state.Player.CurrentLocationType;
            return true;
        });

        Assert.Equal(EntityType.Soldiers, seenDuringAmbush);
        Assert.Equal(StructureOutcome.Left, outcome);
        Assert.Null(state.Player.SavedStructureType);
    }
}
