using Quest.Core.Services;

namespace Quest.Tests.TestDoubles;

/// <summary>
/// Deterministic RNG test double that replays queued roll values.
/// </summary>
public sealed class ScriptedRandom : IRandom
{
    private readonly Queue<int> _rolls;
    private readonly int _fallback;

    public ScriptedRandom(IEnumerable<int> rolls, int fallback = 1)
    {
        _rolls = new Queue<int>(rolls);
        _fallback = fallback;
    }

    public int Roll(int max)
    {
        if (max <= 0)
        {
            return 0;
        }

        int value = _rolls.Count > 0 ? _rolls.Dequeue() : _fallback;
        return Math.Clamp(value, 1, max);
    }
}
