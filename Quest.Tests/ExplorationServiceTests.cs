using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class ExplorationServiceTests
{
    private readonly ExplorationService _service = new();

    private static GameState CreateCleanState(GameOptions? options = null)
    {
        var terrain = new TerrainType[WorldMap.Rows, WorldMap.Cols];
        for (int r = 0; r < WorldMap.Rows; r++)
        {
            for (int c = 0; c < WorldMap.Cols; c++)
            {
                terrain[r, c] = TerrainType.Wilderness;
            }
        }

        for (int c = 0; c < WorldMap.Cols; c++)
        {
            terrain[WorldMap.RiverRow - 1, c] = TerrainType.River;
        }

        terrain[14, 25] = TerrainType.CitadelLeft;
        terrain[14, 26] = TerrainType.CitadelCenter;
        terrain[14, 27] = TerrainType.CitadelRight;

        // Place all 28 entities far away on row 14 (cols 1..28) unless test moves them
        var entities = new List<MapEntity>();
        for (int slot = 1; slot <= WorldMap.EntitySlotCount; slot++)
        {
            var type = slot <= 2 ? EntityType.City
                : slot <= 22 ? EntityType.Castle
                : EntityType.Ogres;
            var vis = slot <= 2 ? EntityVisibility.Visible : EntityVisibility.Hidden;
            int row = slot <= 14 ? 13 : 14;
            int col = ((slot - 1) % 14) + 1;
            entities.Add(new MapEntity(slot, type, row, col, vis));
        }

        var map = new WorldMap(terrain, entities, swampOriginOffset: 1);
        var player = new PlayerState
        {
            Men = 10,
            Rations = 30,
            Row = 3,
            Col = 5,
            MarketCounter = 0,
            BandCounter = 0,
        };
        return new GameState(map, player, new MarketState(), options ?? new GameOptions());
    }

    [Fact]
    public void ExecuteMove_BlocksRiverWithoutSmallBoatAndBouncesBackFromBothSides()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        var rng = new ScriptedRandom([99]);

        // South into river from row 7 -> bounced back to row 7
        state.Player.Row = 7;
        state.Player.Col = 5;
        var south = _service.ExecuteMove(state, Direction.South, rng, ui);
        Assert.Equal(MoveOutcomeKind.BlockedByRiver, south.Kind);
        Assert.Equal(7, state.Player.Row);
        Assert.Contains("YOUR MEN CAN'T SWIM!", ui.Messages);

        // North into river from row 9 -> bounced back to row 9
        state.Player.Row = 9;
        var north = _service.ExecuteMove(state, Direction.North, rng, ui);
        Assert.Equal(MoveOutcomeKind.BlockedByRiver, north.Kind);
        Assert.Equal(9, state.Player.Row);

        // With Small Boat -> enters river cleanly
        state.Player.SetQuantity(ItemId.SmallBoat, 1);
        var crossed = _service.ExecuteMove(state, Direction.North, rng, ui);
        Assert.Equal(MoveOutcomeKind.Moved, crossed.Kind);
        Assert.Equal(8, state.Player.Row);
        Assert.Equal("RIVER", crossed.TerrainName);
    }

    [Fact]
    public void ConsumeFoodTick_DrainsRationsEvery10TicksAndCausesStarvation()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        state.Player.Men = 10;
        state.Player.Rations = 4; // After eating M/2 = 5 -> remaining = -1 (< M/2)
        state.Player.FoodCounter = 9.0;

        bool alive = _service.ConsumeFoodTick(state, new ScriptedRandom([2]), ui);

        Assert.True(alive);
        Assert.Equal(0.0, state.Player.FoodCounter);
        Assert.Equal(0.0, state.Player.Rations);
        Assert.Equal(8, state.Player.Men);
        Assert.Contains("FOOD LOW!", ui.Messages);
        Assert.Contains("2 MEN DIED!", ui.Messages);
    }

    [Fact]
    public void ConsumeFoodTick_SmallPartyClampsStarvationRollSafely()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        state.Player.Men = 2; // M/3 == 0 in integer math -> safe clamp to 1
        state.Player.Rations = 0;
        state.Player.FoodCounter = 9.0;

        bool alive = _service.ConsumeFoodTick(state, new ScriptedRandom([1]), ui);

        Assert.True(alive);
        Assert.Equal(1, state.Player.Men);
        Assert.Contains("1 MEN DIED!", ui.Messages);
    }

    [Fact]
    public void ExecuteMove_SwampQuicksandAndMountainRavineReduceMenAndSetDisasterFlag()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        state.Map.SetTerrain(3, 6, TerrainType.Swamp);
        state.Player.Row = 3;
        state.Player.Col = 5;

        // Roll 25 (< 50) triggers quicksand
        var swampRes = _service.ExecuteMove(state, Direction.East, new ScriptedRandom([25]), ui);
        Assert.Equal(MoveOutcomeKind.Moved, swampRes.Kind);
        Assert.Equal("SWAMP", swampRes.TerrainName);
        Assert.True(state.Player.DisasterFlag);
        Assert.Equal(8, state.Player.Men);
        Assert.Contains("2 MEN ARE STUCK IN QUICKSAND!", ui.Messages);

        // Move into Northeast Mountains (row 3, col 20): extra +0.5 food + ravine on roll 10 (< 50)
        state.Player.Row = 3;
        state.Player.Col = 19;
        state.Player.FoodCounter = 0;
        var mtnRes = _service.ExecuteMove(state, Direction.East, new ScriptedRandom([10]), ui);
        Assert.Equal(MoveOutcomeKind.Moved, mtnRes.Kind);
        Assert.Equal("MOUNTAINS", mtnRes.TerrainName);
        Assert.Equal(1.5, state.Player.FoodCounter, precision: 6);
        Assert.True(state.Player.DisasterFlag);
        Assert.Equal(6, state.Player.Men);
        Assert.Contains("2 MEN FELL INTO A DEEP RAVINE!", ui.Messages);
    }

    [Fact]
    public void ScanProximity_RevealsEntitiesWithinChebyshev2AndDetectsCitadel()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();

        // Place hidden Castle at distance 2 (5, 7) and hidden Ruin at distance 3 (6, 8)
        var castle = state.Map.GetEntity(3);
        castle.Row = 5;
        castle.Col = 7;
        castle.Visibility = EntityVisibility.Hidden;

        var farCastle = state.Map.GetEntity(4);
        farCastle.Row = 6;
        farCastle.Col = 8;
        farCastle.Visibility = EntityVisibility.Hidden;

        state.Player.Row = 3;
        state.Player.Col = 5;
        bool bandNear = _service.ScanProximity(state, ui);

        Assert.False(bandNear);
        Assert.Equal(EntityVisibility.Visible, castle.Visibility);
        Assert.Equal(EntityVisibility.Hidden, farCastle.Visibility);
        Assert.Contains("CASTLE NEAR", ui.Messages);

        // Near Morlock's Citadel (row > 12, col > 22)
        state.Player.Row = 14;
        state.Player.Col = 25;
        _service.ScanProximity(state, ui);
        Assert.Contains("CITADEL NEAR", ui.Messages);
    }

    [Fact]
    public void ExecuteMove_RelocatesWanderingBandsEvery3TurnsAndAmbushesWhenExperienced()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        state.Player.Row = 3;
        state.Player.Col = 5;
        state.Player.Experience = 1;
        state.Player.BandCounter = 2; // Next non-adjacent turn hits 3 -> relocate + ambush roll

        // Relocate 6 bands (12 rolls for row/col on row 1 cols 20..25), then ambush roll = 90 (> 80), then band pick = 1 (slot 23)
        var rng = new ScriptedRandom([
            1, 20,
            1, 21,
            1, 22,
            1, 23,
            1, 24,
            1, 25,
            90, // ambush triggers (> 80)
            1,  // slot 23
        ]);

        var outcome = _service.ExecuteMove(state, Direction.East, rng, ui);

        Assert.Equal(MoveOutcomeKind.EntityEncountered, outcome.Kind);
        Assert.NotNull(outcome.EncounteredEntity);
        Assert.Equal(23, outcome.EncounteredEntity!.Slot);
        Assert.Equal(state.Player.Row, outcome.EncounteredEntity.Row);
        Assert.Equal(state.Player.Col, outcome.EncounteredEntity.Col);
    }

    [Fact]
    public void ExecuteMove_SteppingOnMorlocksTowerTriggersFinalSiege()
    {
        var state = CreateCleanState();
        var ui = new ScriptedUI();
        state.Player.Row = 15;
        state.Player.Col = 26; // CitadelLeft -> move East onto CitadelCenter (15, 27)

        var outcome = _service.ExecuteMove(state, Direction.East, new ScriptedRandom([99]), ui);

        Assert.Equal(MoveOutcomeKind.MorlocksTower, outcome.Kind);
        Assert.Contains("THE DREADED MORLOCK'S TOWER!", ui.Messages);
    }
}
