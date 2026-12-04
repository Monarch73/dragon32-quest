namespace Quest.Core.Models;

/// <summary>
/// 1-based item identifiers matching Dragon 32 QUEST's O$(1..17) / O(1..17, 1..6) tables.
/// </summary>
public enum ItemId
{
    SiegeTowers = 1,
    SmallBoat = 2,
    GrapplingHooks = 3,
    OilLamps = 4,
    Axes = 5,
    Shovels = 6,
    Rope = 7,
    LeatherJerkins = 8,
    ChainMail = 9,
    PlateArmor = 10,
    Shields = 11,
    BroadSwords = 12,
    LongBows = 13,
    Crossbows = 14,
    Rations = 15,
    LargeKey = 16,
    GoldCoins = 17,
}

public sealed record ItemDefinition(
    ItemId Id,
    string Name,
    double WeightLbs,
    int BasePrice,
    int CombatValue);

/// <summary>
/// Complete static catalog of all 17 items from QUEST.bas lines 50 and 60.
/// </summary>
public static class ItemCatalog
{
    public const int ItemCount = 17;
    public const int MarketItemCount = 15;

    private static readonly ItemDefinition[] Items =
    [
        new(ItemId.SiegeTowers, "SIEGE TOWERS", 1500, 2500, 0),
        new(ItemId.SmallBoat, "SMALL BOAT", 150, 255, 0),
        new(ItemId.GrapplingHooks, "GRAPPLING HOOKS", 15, 30, 0),
        new(ItemId.OilLamps, "OIL LAMPS", 5, 20, 0),
        new(ItemId.Axes, "AXES", 10, 30, 0),
        new(ItemId.Shovels, "SHOVELS", 10, 20, 0),
        new(ItemId.Rope, "ROPE", 15, 25, 0),
        new(ItemId.LeatherJerkins, "LEATHER JERKINS", 15, 40, 2),
        new(ItemId.ChainMail, "CHAIN MAIL", 25, 60, 4),
        new(ItemId.PlateArmor, "PLATE ARMOR", 50, 100, 8),
        new(ItemId.Shields, "SHIELDS", 3, 20, 2),
        new(ItemId.BroadSwords, "BROAD SWORDS", 10, 50, 5),
        new(ItemId.LongBows, "LONG BOWS", 11, 50, 5),
        new(ItemId.Crossbows, "CROSSBOWS", 18, 40, 4),
        new(ItemId.Rations, "RATIONS", 4, 15, 0),
        new(ItemId.LargeKey, "LARGE KEY", 1, 5, 0),
        new(ItemId.GoldCoins, "GOLD COINS", 0.25, 1, 0),
    ];

    public static IReadOnlyList<ItemDefinition> All => Items;

    public static ItemDefinition Get(ItemId id) => Get((int)id);

    public static ItemDefinition Get(int id)
    {
        if (id < 1 || id > ItemCount)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, $"Item ID must be in [1..{ItemCount}].");
        }

        return Items[id - 1];
    }

    public static bool IsValidId(int id) => id is >= 1 and <= ItemCount;
}
