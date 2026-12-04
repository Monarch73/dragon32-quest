namespace Quest.Core.Models;

/// <summary>
/// 1-based entity types matching Dragon 32 QUEST's D$(1..9) table (line 40).
/// </summary>
public enum EntityType
{
    Castle = 1,
    Ruin = 2,
    Cave = 3,
    Tower = 4,
    City = 5,
    Pilgrims = 6,
    Wizards = 7,
    Ogres = 8,
    Soldiers = 9,
}

public sealed record EntityDefinition(
    EntityType Type,
    byte VdgCode,
    string Name,
    bool IsStructure,
    bool IsCity,
    bool IsWanderingBand);

/// <summary>
/// Complete static catalog of all 9 entity types from QUEST.bas line 40.
/// </summary>
public static class EntityCatalog
{
    public const int EntityTypeCount = 9;

    private static readonly EntityDefinition[] Entities =
    [
        new(EntityType.Castle, 212, "CASTLE", IsStructure: true, IsCity: false, IsWanderingBand: false),
        new(EntityType.Ruin, 214, "RUIN", IsStructure: true, IsCity: false, IsWanderingBand: false),
        new(EntityType.Cave, 99, "CAVE", IsStructure: true, IsCity: false, IsWanderingBand: false),
        new(EntityType.Tower, 94, "TOWER", IsStructure: true, IsCity: false, IsWanderingBand: false),
        new(EntityType.City, 107, "CITY", IsStructure: false, IsCity: true, IsWanderingBand: false),
        new(EntityType.Pilgrims, 80, "PILGRIMS", IsStructure: false, IsCity: false, IsWanderingBand: true),
        new(EntityType.Wizards, 87, "WIZARDS", IsStructure: false, IsCity: false, IsWanderingBand: true),
        new(EntityType.Ogres, 79, "OGRES", IsStructure: false, IsCity: false, IsWanderingBand: true),
        new(EntityType.Soldiers, 83, "SOLDIERS", IsStructure: false, IsCity: false, IsWanderingBand: true),
    ];

    public static IReadOnlyList<EntityDefinition> All => Entities;

    public static EntityDefinition Get(EntityType type) => Get((int)type);

    public static EntityDefinition Get(int index)
    {
        if (index < 1 || index > EntityTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Entity type index must be in [1..{EntityTypeCount}].");
        }

        return Entities[index - 1];
    }

    public static EntityDefinition GetByVdgCode(byte vdgCode)
    {
        foreach (var def in Entities)
        {
            if (def.VdgCode == vdgCode)
            {
                return def;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(vdgCode), vdgCode, "Unknown Dragon 32 VDG entity code.");
    }
}
