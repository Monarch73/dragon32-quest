namespace Quest.Core;

/// <summary>
/// Runtime configuration options for a QUEST game session.
/// </summary>
public sealed record GameOptions
{
    /// <summary>Optional RNG seed for reproducible worlds and combat rolls.</summary>
    public int? Seed { get; init; }

    /// <summary>When true, reproduces original 1981 Dragon 32 BASIC quirks/bugs.</summary>
    public bool ClassicBugs { get; init; }

    /// <summary>Shortens pause delays between status messages.</summary>
    public bool FastMode { get; init; }

    /// <summary>Custom delay in milliseconds for status messages (defaults to 1500ms, or 450ms in FastMode).</summary>
    public int? MessageDelayMs { get; init; }

    /// <summary>Disables console sound cues.</summary>
    public bool Mute { get; init; }

    /// <summary>Displays an optional compact status HUD alongside the 32x16 viewport.</summary>
    public bool ShowHud { get; init; }
}
