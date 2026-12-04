namespace Quest.Core.Models;

/// <summary>
/// City market stock (O(I, 5)) and asking price (O(I, 6)) for items 1..15.
/// </summary>
public sealed class MarketItemState
{
    public ItemId Id { get; }
    public int Stock { get; set; }
    public int Price { get; set; }

    public MarketItemState(ItemId id, int stock = 0, int price = 0)
    {
        Id = id;
        Stock = stock;
        Price = price;
    }
}

public sealed class MarketState
{
    private readonly MarketItemState[] _items;

    public MarketState()
    {
        _items = new MarketItemState[ItemCatalog.MarketItemCount];
        for (int i = 0; i < ItemCatalog.MarketItemCount; i++)
        {
            _items[i] = new MarketItemState((ItemId)(i + 1));
        }
    }

    public IReadOnlyList<MarketItemState> Items => _items;

    public MarketItemState Get(ItemId id)
    {
        int idx = (int)id - 1;
        if (idx < 0 || idx >= ItemCatalog.MarketItemCount)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "Only items 1..15 are sold in city markets.");
        }

        return _items[idx];
    }
}
