namespace Quest.Core.Services;

/// <summary>
/// Random number generator abstraction matching Dragon 32 BASIC's 1-based RND(N) semantics.
/// </summary>
public interface IRandom
{
    /// <summary>
    /// Returns a uniform integer in [1..max] inclusive.
    /// Returns 0 when max &lt;= 0 (safely mirrors Dragon 32 BASIC's INT(RND(0))).
    /// </summary>
    int Roll(int max);
}

public sealed class SystemRandom : IRandom
{
    private readonly Random _rng;

    public SystemRandom(int? seed = null)
    {
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    public int Roll(int max)
    {
        if (max <= 0)
        {
            return 0;
        }

        return _rng.Next(1, max + 1);
    }
}
