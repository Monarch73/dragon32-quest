using Quest.Core.Models;

namespace Quest.Core.Services;

public enum GameResult
{
    Victory,
    Defeat,
    Quit,
}

/// <summary>
/// Top-level QUEST game loop orchestrating WorldGenerator, Inventory, Exploration,
/// Structures, City Market, and Combat/Siege services (QUEST.bas lines 10..1370).
/// </summary>
public sealed class GameEngine
{
    private readonly WorldGenerator _worldGenerator;
    private readonly InventoryService _inventory;
    private readonly ExplorationService _exploration;
    private readonly StructureService _structure;
    private readonly MarketService _market;
    private readonly CombatService _combat;

    public GameEngine()
    {
        _worldGenerator = new WorldGenerator();
        _inventory = new InventoryService();
        _exploration = new ExplorationService();
        _structure = new StructureService(_inventory, _exploration);
        _market = new MarketService(_inventory, _exploration);
        _combat = new CombatService(_inventory, _exploration);
    }

    public GameResult Run(IRandom rng, IGameUI ui, GameOptions? options = null)
    {
        options ??= new GameOptions();
        ui.ShowTitleScreen();
        var state = _worldGenerator.CreateNewGame(rng, options);
        return RunFromState(state, rng, ui);
    }

    public GameResult RunFromState(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        _inventory.RecalculateStats(player);
        ui.RenderMap(state);

        while (true)
        {
            // Line 1000: Check party survival & advance turn counter
            if (player.Men <= 0)
            {
                ui.ShowMessage("ALL YOUR MEN ARE DEAD!");
                return GameResult.Defeat;
            }

            player.ElapsedTurns++;

            // Lines 1004..1005: Carry limit check (skipped on disaster turn so player can USE Rope)
            if (!player.DisasterFlag)
            {
                if (_inventory.EnforceCarryLimit(state, ui))
                {
                    ui.RenderMap(state);
                }
            }

            // Lines 1008..1060: Main command prompt
            char cmd = ui.ReadChoice("WHAT NOW SIRE?", "IUNSEWQ");

            switch (cmd)
            {
                case 'Q':
                    if (ui.ReadYesNo("QUIT GAME?"))
                    {
                        return GameResult.Quit;
                    }

                    ui.RenderMap(state);
                    continue;

                case 'I':
                    _inventory.RunInventoryScreen(state, ui);
                    ui.RenderMap(state);
                    if (state.Options.ClassicBugs && !_exploration.ConsumeFoodTick(state, rng, ui))
                    {
                        ui.ShowMessage("ALL YOUR MEN ARE DEAD!");
                        return GameResult.Defeat;
                    }

                    continue;

                case 'U':
                    var useOutcome = _structure.RunUseItemScreen(
                        state,
                        rng,
                        ui,
                        onGuardAmbush: () =>
                        {
                            var ambushRes = _combat.RunBandEncounter(state, EntityType.Soldiers, playerSurprised: true, rng, ui);
                            return ambushRes != CombatOutcome.AllMenDead && state.Player.Men > 0;
                        });

                    if (useOutcome == StructureOutcome.AllMenDead || player.Men <= 0)
                    {
                        return GameResult.Defeat;
                    }

                    ui.RenderMap(state);
                    continue;

                case 'N':
                case 'S':
                case 'E':
                case 'W':
                    var dir = cmd switch
                    {
                        'N' => Direction.North,
                        'S' => Direction.South,
                        'E' => Direction.East,
                        _ => Direction.West,
                    };

                    var move = _exploration.ExecuteMove(state, dir, rng, ui);
                    switch (move.Kind)
                    {
                        case MoveOutcomeKind.AllMenDead:
                            ui.ShowMessage("ALL YOUR MEN ARE DEAD!");
                            return GameResult.Defeat;

                        case MoveOutcomeKind.MorlocksTower:
                            var siegeRes = _combat.RunMorlocksTower(state, rng, ui);
                            if (siegeRes == CombatOutcome.GameWon)
                            {
                                return GameResult.Victory;
                            }

                            if (siegeRes == CombatOutcome.AllMenDead || player.Men <= 0)
                            {
                                return GameResult.Defeat;
                            }

                            ui.RenderMap(state);
                            break;

                        case MoveOutcomeKind.EntityEncountered when move.EncounteredEntity is not null:
                            var entity = move.EncounteredEntity;
                            if (entity.Definition.IsCity)
                            {
                                ui.ShowMessage("YOU'VE COME TO A CITY");
                                _market.RunCityMenu(state, rng, ui);
                            }
                            else if (entity.Definition.IsStructure)
                            {
                                _structure.AnnounceStructureArrival(entity.Type, ui);
                            }
                            else if (entity.Definition.IsWanderingBand)
                            {
                                var battleRes = _combat.RunBandEncounter(state, entity.Type, playerSurprised: false, rng, ui);
                                if (battleRes == CombatOutcome.GameWon)
                                {
                                    return GameResult.Victory;
                                }

                                if (battleRes == CombatOutcome.AllMenDead || player.Men <= 0)
                                {
                                    return GameResult.Defeat;
                                }

                                ui.RenderMap(state);
                            }

                            break;
                    }

                    break;
            }
        }
    }
}
