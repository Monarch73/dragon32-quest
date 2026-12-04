namespace Quest.Core.Models;

/// <summary>
/// 32x15 overworld map holding static terrain tiles and the 28 dynamic/static entities.
/// All public coordinates are 1-based: Row in [1..15], Col in [1..32].
/// </summary>
public sealed class WorldMap
{
    public const int Rows = 15;
    public const int Cols = 32;
    public const int RiverRow = 8;
    public const int EntitySlotCount = 28;
    public const int FirstWanderingSlot = 23;
    public const int LastWanderingSlot = 28;

    public const int CitadelRow = 15;
    public const int CitadelLeftCol = 26;
    public const int CitadelCenterCol = 27;
    public const int CitadelRightCol = 28;

    private readonly TerrainType[,] _terrain = new TerrainType[Rows, Cols];
    private readonly List<MapEntity> _entities;

    public int SwampOriginOffset { get; }

    public IReadOnlyList<MapEntity> Entities => _entities;

    public WorldMap(TerrainType[,] terrain, IEnumerable<MapEntity> entities, int swampOriginOffset)
    {
        if (terrain.GetLength(0) != Rows || terrain.GetLength(1) != Cols)
        {
            throw new ArgumentException($"Terrain grid must be {Rows}x{Cols}.", nameof(terrain));
        }

        Array.Copy(terrain, _terrain, terrain.Length);
        _entities = entities.ToList();
        if (_entities.Count != EntitySlotCount)
        {
            throw new ArgumentException($"WorldMap requires exactly {EntitySlotCount} entities.", nameof(entities));
        }

        SwampOriginOffset = swampOriginOffset;
    }

    public static bool IsInBounds(int row, int col) =>
        row is >= 1 and <= Rows && col is >= 1 and <= Cols;

    public static bool IsMountainRegion(int row, int col) =>
        row is >= 1 and < RiverRow && col is > 18 and <= Cols;

    public static bool IsNearCitadel(int row, int col) =>
        row > 12 && col > 22;

    public TerrainType GetTerrain(int row, int col)
    {
        ValidateBounds(row, col);
        return _terrain[row - 1, col - 1];
    }

    public void SetTerrain(int row, int col, TerrainType terrain)
    {
        ValidateBounds(row, col);
        _terrain[row - 1, col - 1] = terrain;
    }

    public MapEntity GetEntity(int slot)
    {
        if (slot < 1 || slot > EntitySlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"Entity slot must be in [1..{EntitySlotCount}].");
        }

        return _entities[slot - 1];
    }

    public MapEntity? FindEntityAt(int row, int col)
    {
        foreach (var entity in _entities)
        {
            if (entity.Row == row && entity.Col == col)
            {
                return entity;
            }
        }

        return null;
    }

    public IReadOnlyList<MapEntity> GetEntitiesWithinChebyshev(int row, int col, int radius)
    {
        var result = new List<MapEntity>();
        foreach (var entity in _entities)
        {
            if (Math.Abs(entity.Row - row) <= radius && Math.Abs(entity.Col - col) <= radius)
            {
                result.Add(entity);
            }
        }

        return result;
    }

    private static void ValidateBounds(int row, int col)
    {
        if (!IsInBounds(row, col))
        {
            throw new ArgumentOutOfRangeException($"Coordinates ({row}, {col}) are out of bounds [1..{Rows}] x [1..{Cols}].");
        }
    }
}
