using Quest.Core.Models;

namespace Quest.Core.Models;

/// <summary>
/// Complete root state of a running QUEST game.
/// </summary>
public sealed class GameState
{
    public WorldMap Map { get; }
    public PlayerState Player { get; }
    public MarketState Market { get; }
    public GameOptions Options { get; }

    public GameState(WorldMap map, PlayerState player, MarketState market, GameOptions options)
    {
        Map = map;
        Player = player;
        Market = market;
        Options = options;
    }
}
