using Quest.Core.Models;

namespace Quest.Core.Services;

/// <summary>
/// Generates a fresh QUEST world map, entities, and initial player state
/// matching QUEST.bas lines 20, 80-110, and 9000-9030.
/// </summary>
public sealed class WorldGenerator
{
    private static readonly EntityType[] StaticAndBandLayout =
    [
        // Slots 3..22: 5 sets of (Castle, Tower, Cave, Ruin) — line 80
        EntityType.Castle, EntityType.Tower, EntityType.Cave, EntityType.Ruin,
        EntityType.Castle, EntityType.Tower, EntityType.Cave, EntityType.Ruin,
        EntityType.Castle, EntityType.Tower, EntityType.Cave, EntityType.Ruin,
        EntityType.Castle, EntityType.Tower, EntityType.Cave, EntityType.Ruin,
        EntityType.Castle, EntityType.Tower, EntityType.Cave, EntityType.Ruin,
        // Slots 23..28: 6 wandering bands — line 80
        EntityType.Pilgrims, EntityType.Pilgrims,
        EntityType.Wizards,
        EntityType.Ogres,
        EntityType.Soldiers, EntityType.Soldiers,
    ];

    public GameState CreateNewGame(IRandom rng, GameOptions? options = null)
    {
        options ??= new GameOptions();

        // Line 20: Initial player stats & gold
        var player = new PlayerState
        {
            Gold = rng.Roll(155) + 100,
            Speed = rng.Roll(6),
            Strategy = rng.Roll(10),
            Charisma = rng.Roll(6),
            Men = 10,
            MarketCounter = 6,
        };

        // Lines 85..100: Place 2 cities + 20 structures + 6 wandering bands
        var entities = GenerateEntities(rng);

        // Lines 100..110: Starting armor/weapons (items 8..14) and rations (item 15)
        for (int id = (int)ItemId.LeatherJerkins; id <= (int)ItemId.Crossbows; id++)
        {
            if (rng.Roll(10) > 5)
            {
                player.SetQuantity((ItemId)id, rng.Roll(8));
            }
        }

        player.Rations = rng.Roll(25) + 15;
        player.Row = rng.Roll(7);
        player.Col = rng.Roll(WorldMap.Cols);

        // Line 110: SL = RND(384) + 1024 (stored as 0-based screen offset 1..384)
        int swampOriginOffset = rng.Roll(384);
        var terrain = GenerateTerrain(rng, swampOriginOffset);
        var map = new WorldMap(terrain, entities, swampOriginOffset);

        // Line 120: F1=1:GOSUB 3030:GOSUB 6100 (compute initial weight-derived speed)
        new InventoryService().RecalculateStats(player);

        return new GameState(map, player, new MarketState(), options);
    }

    /// <summary>
    /// Generates the 32x15 terrain grid matching QUEST.bas lines 9000..9030.
    /// </summary>
    public static TerrainType[,] GenerateTerrain(IRandom rng, int swampOriginOffset)
    {
        var grid = new TerrainType[WorldMap.Rows, WorldMap.Cols];

        // 1. Default Wilderness (CLS(6))
        for (int r = 0; r < WorldMap.Rows; r++)
        {
            for (int c = 0; c < WorldMap.Cols; c++)
            {
                grid[r, c] = TerrainType.Wilderness;
            }
        }

        // 2. Swamp 11x4 patch (line 9000: FOR I=0 TO 10 : FOR J=0 TO 3 : IF RND(10)>5)
        for (int i = 0; i <= 10; i++)
        {
            for (int j = 0; j <= 3; j++)
            {
                if (rng.Roll(10) > 5)
                {
                    int cell = swampOriginOffset + i + j * WorldMap.Cols;
                    int r = cell / WorldMap.Cols;
                    int c = cell % WorldMap.Cols;
                    if (r >= 0 && r < WorldMap.Rows && c >= 0 && c < WorldMap.Cols)
                    {
                        grid[r, c] = TerrainType.Swamp;
                    }
                }
            }
        }

        // 3. River across row 8 (line 9010: POKE 1248+I, 175)
        for (int c = 0; c < WorldMap.Cols; c++)
        {
            grid[WorldMap.RiverRow - 1, c] = TerrainType.River;
        }

        // 4. Mountains in Northeast quadrant (line 9010: I=1..14 STEP 2, J=0..6, 1041+I+J*32)
        for (int i = 1; i <= 14; i += 2)
        {
            for (int j = 0; j <= 6; j++)
            {
                if (rng.Roll(10) > 6)
                {
                    int colLeft = 17 + i; // 0-based: 18, 20, 22, 24, 26, 28, 30 (1-based: 19..31)
                    grid[j, colLeft] = TerrainType.MountainLeft;
                    grid[j, colLeft + 1] = TerrainType.MountainRight;
                }
            }
        }

        // 5. Morlock's Citadel at (row 15, cols 26..28) (line 9030: POKE 1497..1499)
        grid[WorldMap.CitadelRow - 1, WorldMap.CitadelLeftCol - 1] = TerrainType.CitadelLeft;
        grid[WorldMap.CitadelRow - 1, WorldMap.CitadelCenterCol - 1] = TerrainType.CitadelCenter;
        grid[WorldMap.CitadelRow - 1, WorldMap.CitadelRightCol - 1] = TerrainType.CitadelRight;

        return grid;
    }

    private static List<MapEntity> GenerateEntities(IRandom rng)
    {
        var entities = new List<MapEntity>(WorldMap.EntitySlotCount);

        // Slots 1..2: Cities (always visible)
        entities.Add(new MapEntity(
            slot: 1,
            type: EntityType.City,
            row: rng.Roll(6),
            col: rng.Roll(30) + 1,
            visibility: EntityVisibility.Visible));

        entities.Add(new MapEntity(
            slot: 2,
            type: EntityType.City,
            row: rng.Roll(6) + 8,
            col: rng.Roll(30) + 1,
            visibility: EntityVisibility.Visible));

        // Slots 3..28: 20 structures + 6 wandering bands (initially hidden, unique non-river coords)
        for (int idx = 0; idx < StaticAndBandLayout.Length; idx++)
        {
            int slot = idx + 3;
            int row;
            int col;
            while (true)
            {
                row = rng.Roll(14);
                col = rng.Roll(30) + 1;
                if (row == WorldMap.RiverRow)
                {
                    continue;
                }

                if (!HasCollision(entities, row, col))
                {
                    break;
                }
            }

            entities.Add(new MapEntity(
                slot: slot,
                type: StaticAndBandLayout[idx],
                row: row,
                col: col,
                visibility: EntityVisibility.Hidden));
        }

        return entities;
    }

    private static bool HasCollision(List<MapEntity> existing, int row, int col)
    {
        foreach (var entity in existing)
        {
            if (entity.Row == row && entity.Col == col)
            {
                return true;
            }
        }

        return false;
    }
}
