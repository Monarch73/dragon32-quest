using Quest.Core.Models;
using Xunit;

namespace Quest.Tests;

public sealed class CatalogTests
{
    [Fact]
    public void ItemCatalog_ContainsAll17Dragon32ItemsWithExactValues()
    {
        Assert.Equal(17, ItemCatalog.All.Count);

        var siege = ItemCatalog.Get(ItemId.SiegeTowers);
        Assert.Equal("SIEGE TOWERS", siege.Name);
        Assert.Equal(1500, siege.WeightLbs);
        Assert.Equal(2500, siege.BasePrice);
        Assert.Equal(0, siege.CombatValue);

        var plate = ItemCatalog.Get(ItemId.PlateArmor);
        Assert.Equal(50, plate.WeightLbs);
        Assert.Equal(100, plate.BasePrice);
        Assert.Equal(8, plate.CombatValue);

        var gold = ItemCatalog.Get(ItemId.GoldCoins);
        Assert.Equal("GOLD COINS", gold.Name);
        Assert.Equal(0.25, gold.WeightLbs);
        Assert.Equal(1, gold.BasePrice);
        Assert.Equal(0, gold.CombatValue);
    }

    [Fact]
    public void EntityCatalog_ContainsAll9EntitiesWithExactVdgCodes()
    {
        Assert.Equal(9, EntityCatalog.All.Count);
        Assert.Equal(EntityType.Castle, EntityCatalog.GetByVdgCode(212).Type);
        Assert.Equal(EntityType.Ruin, EntityCatalog.GetByVdgCode(214).Type);
        Assert.Equal(EntityType.Cave, EntityCatalog.GetByVdgCode(99).Type);
        Assert.Equal(EntityType.Tower, EntityCatalog.GetByVdgCode(94).Type);
        Assert.Equal(EntityType.City, EntityCatalog.GetByVdgCode(107).Type);
        Assert.Equal(EntityType.Pilgrims, EntityCatalog.GetByVdgCode(80).Type);
        Assert.Equal(EntityType.Wizards, EntityCatalog.GetByVdgCode(87).Type);
        Assert.Equal(EntityType.Ogres, EntityCatalog.GetByVdgCode(79).Type);
        Assert.Equal(EntityType.Soldiers, EntityCatalog.GetByVdgCode(83).Type);
    }
}
