using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class EndToEndPlaythroughTests
{
    private static GameState CreateControlledWorld()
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

        // Place entities cleanly out of the way, with specific test entities at known coordinates
        var entities = new List<MapEntity>();
        for (int slot = 1; slot <= WorldMap.EntitySlotCount; slot++)
        {
            var type = slot <= 2 ? EntityType.City
                : slot == 5 ? EntityType.Cave
                : slot <= 22 ? EntityType.Castle
                : EntityType.Ogres;
            var vis = slot <= 2 ? EntityVisibility.Visible : EntityVisibility.Hidden;
            int row = slot <= 14 ? 1 : 2;
            int col = ((slot - 1) % 14) + 1;
            entities.Add(new MapEntity(slot, type, row, col, vis));
        }

        // City 1 (north) at (5, 5), Cave (slot 5) at (5, 4)
        entities[0].Row = 5;
        entities[0].Col = 5;
        entities[4].Row = 5;
        entities[4].Col = 4;

        var map = new WorldMap(terrain, entities, swampOriginOffset: 1);
        var player = new PlayerState
        {
            Men = 300,
            Strategy = 10,
            Charisma = 6,
            Experience = 20,
            Gold = 3000,
            Rations = 500,
            Row = 5,
            Col = 3,
            MarketCounter = 6,
        };
        player.SetQuantity(ItemId.OilLamps, 1);
        player.SetQuantity(ItemId.SmallBoat, 1);
        player.SetQuantity(ItemId.PlateArmor, 300);
        player.SetQuantity(ItemId.BroadSwords, 300);
        player.SetQuantity(ItemId.LongBows, 300);

        return new GameState(map, player, new MarketState(), new GameOptions());
    }

    [Fact]
    public void Playthrough_ExploreCaveLootGoldBuySiegeTowerAndConquerMorlocksTower()
    {
        var state = CreateControlledWorld();
        var engine = new GameEngine();

        // Pre-stock Northern City with 1 Siege Tower at 2000 gold so RefreshStockIfDue doesn't overwrite
        state.Player.MarketCounter = 0;
        state.Market.Get(ItemId.SiegeTowers).Stock = 1;
        state.Market.Get(ItemId.SiegeTowers).Price = 2000;

        // Place Cave at (14,24), City at (14,26), Player at (14,23) -> 1 step South of Morlock's Tower (15,27)
        state.Map.GetEntity(5).Row = 14;
        state.Map.GetEntity(5).Col = 24;
        state.Map.GetEntity(1).Row = 14;
        state.Map.GetEntity(1).Col = 26;
        state.Player.Row = 14;
        state.Player.Col = 23;

        // Journey: East->Cave, Use Oil Lamp, Search Cave (step East to 14,25), East->City,
        //          Buy Siege Tower, Leave City (step East to 14,27), South->Morlock's Tower (15,27), Attack & Fight!
        var shortChoices = new List<char> { 'E', 'U', 'S', 'E', 'B', 'L', 'S', 'A' };
        shortChoices.AddRange(Enumerable.Repeat('F', 35));

        var ui2 = new ScriptedUI()
            .QueueChoices(shortChoices.ToArray())
            .QueueInts((int)ItemId.OilLamps, (int)ItemId.SiegeTowers, 2000, 1);

        var shortRolls = new List<int>
        {
            // Cave search: guard=50, find=5, trap=50, key=80, gold=200 (+50=250), stepAway=10 (East -> 14,25)
            50, 5, 50, 80, 200, 10,
            // City buy Siege Tower: ol=2, discount=100 (V=1900 <= offer 2000)
            2, 100,
            // City leave stepAway=10 (East -> 14,27)
            10,
            // Morlock's Tower attack: bm = 1 + 160 = 161
            1,
        };
        for (int r = 0; r < 35; r++)
        {
            shortRolls.Add(90); // luckYou
            shortRolls.Add(10); // luckThem
            shortRolls.Add(1);  // myLoss = 0
            shortRolls.Add(16); // theirLoss = 16
        }

        var result = engine.RunFromState(state, new ScriptedRandom(shortRolls), ui2);

        Assert.Equal(GameResult.Victory, result);
        Assert.True(state.Player.HasItem(ItemId.SiegeTowers));
        Assert.True(state.Map.GetEntity(5).IsLooted);
        Assert.Contains("CONTAINING 250 GOLD COINS", ui2.Messages);
        Assert.Contains("EVIL!    ALL HAIL THE VICTOR!!!!", ui2.Messages);
    }

    [Fact]
    public void Playthrough_StarvationToZeroMenEndsInDefeat()
    {
        var state = CreateControlledWorld();
        state.Player.Men = 1;
        state.Player.Rations = 0;
        state.Player.FoodCounter = 9.0;
        state.Player.Row = 5;
        state.Player.Col = 10;
        state.Player.SetQuantity(ItemId.PlateArmor, 0);
        state.Player.SetQuantity(ItemId.BroadSwords, 0);
        state.Player.SetQuantity(ItemId.LongBows, 0);
        state.Player.SetQuantity(ItemId.SmallBoat, 0);
        state.Player.Gold = 0;

        var ui = new ScriptedUI().QueueChoices('E');
        var engine = new GameEngine();

        var result = engine.RunFromState(state, new ScriptedRandom([1]), ui);

        Assert.Equal(GameResult.Defeat, result);
        Assert.Equal(0, state.Player.Men);
        Assert.Contains("ALL YOUR MEN ARE DEAD!", ui.Messages);
    }

    [Fact]
    public void Playthrough_InventoryThenQuitReturnsQuit()
    {
        var state = CreateControlledWorld();
        state.Player.SetQuantity(ItemId.PlateArmor, 0);
        state.Player.SetQuantity(ItemId.BroadSwords, 0);
        state.Player.SetQuantity(ItemId.LongBows, 0);

        var ui = new ScriptedUI()
            .QueueChoices('I', 'Q')
            .QueueYesNo(false, true); // Don't drop anything -> Yes quit

        var engine = new GameEngine();
        var result = engine.RunFromState(state, new SystemRandom(1), ui);

        Assert.Equal(GameResult.Quit, result);
        Assert.Equal(1, ui.InventoryRenderCount);
    }
}
