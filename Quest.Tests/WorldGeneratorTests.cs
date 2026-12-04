using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Xunit;

namespace Quest.Tests;

public sealed class WorldGeneratorTests
{
    [Fact]
    public void CreateNewGame_EnforcesGeometryEntityAndStatInvariantsAcrossManySeeds()
    {
        var generator = new WorldGenerator();

        for (int seed = 1; seed <= 50; seed++)
        {
            var state = generator.CreateNewGame(new SystemRandom(seed), new GameOptions { Seed = seed });
            var map = state.Map;
            var player = state.Player;

            // Player initial stats & position
            Assert.Equal(10, player.Men);
            Assert.Equal(6, player.MarketCounter);
            Assert.InRange(player.Gold, 101, 255);
            Assert.InRange(player.Strategy, 1, 10);
            Assert.InRange(player.Charisma, 1, 6);
            Assert.InRange(player.Rations, 16, 40);
            Assert.InRange(player.Row, 1, 7);
            Assert.InRange(player.Col, 1, 32);

            // Exact entity counts & uniqueness
            Assert.Equal(28, map.Entities.Count);
            var coords = new HashSet<(int Row, int Col)>();
            foreach (var entity in map.Entities)
            {
                Assert.NotEqual(WorldMap.RiverRow, entity.Row);
                Assert.InRange(entity.Col, 2, 31);
                Assert.True(coords.Add((entity.Row, entity.Col)), $"Duplicate coordinate ({entity.Row},{entity.Col}) for seed {seed}");
            }

            // City 1 north of river, City 2 south of river, both visible
            var cityNorth = map.GetEntity(1);
            var citySouth = map.GetEntity(2);
            Assert.Equal(EntityType.City, cityNorth.Type);
            Assert.Equal(EntityType.City, citySouth.Type);
            Assert.Equal(EntityVisibility.Visible, cityNorth.Visibility);
            Assert.Equal(EntityVisibility.Visible, citySouth.Visibility);
            Assert.InRange(cityNorth.Row, 1, 6);
            Assert.InRange(citySouth.Row, 9, 14);

            // Slots 3..28 start hidden
            for (int slot = 3; slot <= 28; slot++)
            {
                Assert.Equal(EntityVisibility.Hidden, map.GetEntity(slot).Visibility);
            }

            // Exact entity type breakdown
            Assert.Equal(5, map.Entities.Count(e => e.Type == EntityType.Castle));
            Assert.Equal(5, map.Entities.Count(e => e.Type == EntityType.Tower));
            Assert.Equal(5, map.Entities.Count(e => e.Type == EntityType.Cave));
            Assert.Equal(5, map.Entities.Count(e => e.Type == EntityType.Ruin));
            Assert.Equal(2, map.Entities.Count(e => e.Type == EntityType.City));
            Assert.Equal(2, map.Entities.Count(e => e.Type == EntityType.Pilgrims));
            Assert.Equal(1, map.Entities.Count(e => e.Type == EntityType.Wizards));
            Assert.Equal(1, map.Entities.Count(e => e.Type == EntityType.Ogres));
            Assert.Equal(2, map.Entities.Count(e => e.Type == EntityType.Soldiers));

            // River spans full row 8
            for (int col = 1; col <= WorldMap.Cols; col++)
            {
                Assert.Equal(TerrainType.River, map.GetTerrain(WorldMap.RiverRow, col));
            }

            // Morlock's Citadel fixed at row 15, cols 26..28
            Assert.Equal(TerrainType.CitadelLeft, map.GetTerrain(15, 26));
            Assert.Equal(TerrainType.CitadelCenter, map.GetTerrain(15, 27));
            Assert.Equal(TerrainType.CitadelRight, map.GetTerrain(15, 28));
        }
    }

    [Fact]
    public void CreateNewGame_IsDeterministicWithSameSeed()
    {
        var generator = new WorldGenerator();
        var s1 = generator.CreateNewGame(new SystemRandom(1981), new GameOptions { Seed = 1981 });
        var s2 = generator.CreateNewGame(new SystemRandom(1981), new GameOptions { Seed = 1981 });

        Assert.Equal(s1.Player.Row, s2.Player.Row);
        Assert.Equal(s1.Player.Col, s2.Player.Col);
        Assert.Equal(s1.Player.Gold, s2.Player.Gold);
        Assert.Equal(s1.Player.Rations, s2.Player.Rations);
        Assert.Equal(s1.Map.SwampOriginOffset, s2.Map.SwampOriginOffset);

        for (int slot = 1; slot <= WorldMap.EntitySlotCount; slot++)
        {
            Assert.Equal(s1.Map.GetEntity(slot).Row, s2.Map.GetEntity(slot).Row);
            Assert.Equal(s1.Map.GetEntity(slot).Col, s2.Map.GetEntity(slot).Col);
        }
    }

    [Fact]
    public void SystemRandom_RollZeroOrNegativeReturnsZero()
    {
        var rng = new SystemRandom(42);
        Assert.Equal(0, rng.Roll(0));
        Assert.Equal(0, rng.Roll(-5));
    }
}
