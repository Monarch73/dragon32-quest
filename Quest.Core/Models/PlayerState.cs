namespace Quest.Core.Models;

/// <summary>
/// Mutable player, party, and session state matching the Dragon 32 BASIC variables.
/// </summary>
public sealed class PlayerState
{
    private readonly double[] _quantities = new double[ItemCatalog.ItemCount];

    /// <summary>Number of men in the player's army (BASIC: M).</summary>
    public int Men { get; set; }

    /// <summary>Strategy / strength stat in [1..10] (BASIC: ST).</summary>
    public int Strategy { get; set; }

    /// <summary>Charisma stat in [1..6] (BASIC: CH).</summary>
    public int Charisma { get; set; }

    /// <summary>Party speed in [0..9], derived from weight per man (BASIC: SP).</summary>
    public int Speed { get; set; }

    /// <summary>Encounter/combat experience count (BASIC: EX).</summary>
    public int Experience { get; set; }

    /// <summary>Elapsed game turns (BASIC: EG).</summary>
    public int ElapsedTurns { get; set; }

    /// <summary>Food counter; triggers ration consumption when >= 10 (BASIC: F).</summary>
    public double FoodCounter { get; set; }

    /// <summary>Moves since last city market refresh; restocks at >= 6 (BASIC: MC).</summary>
    public int MarketCounter { get; set; }

    /// <summary>Moves since last wandering band relocation; relocates at >= 3 (BASIC: BC).</summary>
    public int BandCounter { get; set; }

    /// <summary>1-based player row in [1..15] (BASIC: A).</summary>
    public int Row { get; set; }

    /// <summary>1-based player column in [1..32] (BASIC: B).</summary>
    public int Col { get; set; }

    /// <summary>True right after quicksand/ravine loss, enabling Rope rescue (BASIC: DF).</summary>
    public bool DisasterFlag { get; set; }

    /// <summary>True if currently standing on a Swamp tile (BASIC: SWF).</summary>
    public bool InSwamp { get; set; }

    /// <summary>True if currently in the Northeast Mountains region (BASIC: MF).</summary>
    public bool InMountains { get; set; }

    /// <summary>Current structure/city/encounter type (BASIC: Z; null when in open terrain).</summary>
    public EntityType? CurrentLocationType { get; set; }

    /// <summary>1-based entity slot currently entered (BASIC: AL; 0 if none).</summary>
    public int CurrentEntitySlot { get; set; }

    /// <summary>Saved structure type when ambushed by guards inside a structure (BASIC: SF).</summary>
    public EntityType? SavedStructureType { get; set; }

    /// <summary>True during the final siege of Morlock's Tower (BASIC: FA).</summary>
    public bool FinalAttack { get; set; }

    public int Gold
    {
        get => (int)GetQuantity(ItemId.GoldCoins);
        set => SetQuantity(ItemId.GoldCoins, Math.Max(0, value));
    }

    public double Rations
    {
        get => GetQuantity(ItemId.Rations);
        set => SetQuantity(ItemId.Rations, Math.Max(0, value));
    }

    public double GetQuantity(ItemId id) => _quantities[(int)id - 1];

    public int GetWholeQuantity(ItemId id) => (int)Math.Floor(_quantities[(int)id - 1]);

    public void SetQuantity(ItemId id, double amount)
    {
        _quantities[(int)id - 1] = Math.Max(0, amount);
    }

    public void AddQuantity(ItemId id, double delta)
    {
        SetQuantity(id, GetQuantity(id) + delta);
    }

    public bool HasItem(ItemId id) => GetQuantity(id) > 0;
}
