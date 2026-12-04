namespace Quest.Core.Models;

/// <summary>
/// Visibility and loot state matching Dragon 32 QUEST's D(I, 4) column.
/// </summary>
public enum EntityVisibility
{
    Looted = -1,
    Visible = 0,
    Hidden = 1,
}

/// <summary>
/// Represents one of the 28 map entities in D(1..28, 1..4).
/// Coordinates use 1-based Row (1..15) and Col (1..32) matching BASIC variables A and B.
/// </summary>
public sealed class MapEntity
{
    public int Slot { get; }
    public EntityType Type { get; }
    public int Row { get; set; }
    public int Col { get; set; }
    public EntityVisibility Visibility { get; set; }

    public MapEntity(int slot, EntityType type, int row, int col, EntityVisibility visibility)
    {
        if (slot < 1 || slot > WorldMap.EntitySlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"Entity slot must be in [1..{WorldMap.EntitySlotCount}].");
        }

        Slot = slot;
        Type = type;
        Row = row;
        Col = col;
        Visibility = visibility;
    }

    public EntityDefinition Definition => EntityCatalog.Get(Type);
    public bool IsVisible => Visibility != EntityVisibility.Hidden;
    public bool IsLooted => Visibility == EntityVisibility.Looted;
}
