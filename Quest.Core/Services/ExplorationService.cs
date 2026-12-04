using Quest.Core.Models;

namespace Quest.Core.Services;

public enum Direction
{
    North,
    South,
    East,
    West,
}

public enum MoveOutcomeKind
{
    Moved,
    BlockedByRiver,
    EntityEncountered,
    MorlocksTower,
    AllMenDead,
}

public sealed record MoveOutcome(
    MoveOutcomeKind Kind,
    MapEntity? EncounteredEntity = null,
    bool BandNearby = false,
    string? TerrainName = null);

/// <summary>
/// Handles overworld movement, river crossing checks, food consumption/starvation,
/// terrain evaluation and hazards, fog-of-war proximity discovery, and wandering band
/// relocation/ambushes (QUEST.bas lines 1030..1370 and 3500..3510).
/// </summary>
public sealed class ExplorationService
{
    public const int ProximityRadius = 2;
    public const double FoodThreshold = 10.0;
    public const int BandRelocateInterval = 3;

    /// <summary>
    /// Executes a single directional move turn on the overworld map.
    /// </summary>
    public MoveOutcome ExecuteMove(GameState state, Direction direction, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        var map = state.Map;

        // Lines 1030..1060: Directional movement clamped to [1..15] x [1..32]
        switch (direction)
        {
            case Direction.East:
                if (player.Col < WorldMap.Cols) player.Col++;
                break;
            case Direction.South:
                if (player.Row < WorldMap.Rows) player.Row++;
                break;
            case Direction.West:
                if (player.Col > 1) player.Col--;
                break;
            case Direction.North:
                if (player.Row > 1) player.Row--;
                break;
        }

        // Lines 1065..1067: River crossing requires Small Boat
        if (player.Row == WorldMap.RiverRow && !player.HasItem(ItemId.SmallBoat))
        {
            ui.ShowMessage("YOUR MEN CAN'T SWIM!");
            player.Row = direction == Direction.North
                ? WorldMap.RiverRow + 1
                : WorldMap.RiverRow - 1;
            return new MoveOutcome(MoveOutcomeKind.BlockedByRiver);
        }

        // Lines 1070..1080: Food consumption & starvation
        if (!ConsumeFoodTick(state, rng, ui))
        {
            return new MoveOutcome(MoveOutcomeKind.AllMenDead);
        }

        // Line 1084: Market refresh counter & entity collision check
        player.MarketCounter++;
        var collided = map.FindEntityAt(player.Row, player.Col);
        if (collided is not null)
        {
            if (collided.Visibility == EntityVisibility.Hidden)
            {
                collided.Visibility = EntityVisibility.Visible;
            }

            player.CurrentEntitySlot = collided.Slot;
            player.CurrentLocationType = collided.Type;
            ui.RenderMap(state);
            return new MoveOutcome(MoveOutcomeKind.EntityEncountered, EncounteredEntity: collided);
        }

        // Lines 1100..1170: Terrain evaluation
        player.DisasterFlag = false;
        player.InSwamp = false;
        player.InMountains = false;
        player.CurrentLocationType = null;
        player.CurrentEntitySlot = 0;

        var terrain = map.GetTerrain(player.Row, player.Col);
        if (terrain == TerrainType.CitadelCenter)
        {
            ui.RenderMap(state);
            ui.ShowMessage("YOU ARE IN THE SHADOW OF");
            ui.ShowMessage("THE DREADED MORLOCK'S TOWER!");
            return new MoveOutcome(MoveOutcomeKind.MorlocksTower, TerrainName: "MORLOCK'S TOWER");
        }

        string terrainName = "WILDERNESS";
        if (player.Row == WorldMap.RiverRow)
        {
            terrainName = "RIVER";
        }

        if (WorldMap.IsMountainRegion(player.Row, player.Col))
        {
            terrainName = "MOUNTAINS";
            player.InMountains = true;
            player.FoodCounter += 0.5;
        }

        if (terrain == TerrainType.Swamp)
        {
            terrainName = "SWAMP";
            player.InSwamp = true;
        }

        ui.PlaySound(SoundCue.Footstep);
        ui.RenderMap(state);
        ui.ShowMessage($"YOU ARE IN THE {terrainName}", pause: true);

        // Lines 1200..1291: Proximity reveal (Chebyshev radius 2) & alerts
        bool bandNearby = ScanProximity(state, ui);

        // Lines 1300..1305: Swamp quicksand & Mountain ravine hazards
        if (player.InSwamp && rng.Roll(100) < 50)
        {
            ui.ShowMessage("2 MEN ARE STUCK IN QUICKSAND!");
            player.Men = Math.Max(0, player.Men - 2);
            player.DisasterFlag = true;
        }
        else if (player.InMountains && rng.Roll(100) < 50)
        {
            ui.ShowMessage("2 MEN FELL INTO A DEEP RAVINE!");
            player.Men = Math.Max(0, player.Men - 2);
            player.DisasterFlag = true;
        }

        if (player.Men <= 0)
        {
            return new MoveOutcome(MoveOutcomeKind.AllMenDead, BandNearby: bandNearby, TerrainName: terrainName);
        }

        // Lines 1319..1370: Wandering band relocation & post-experience ambush
        if (!bandNearby)
        {
            player.BandCounter++;
            if (player.BandCounter >= BandRelocateInterval)
            {
                RelocateWanderingBands(state, rng);

                if (player.Experience > 0 && rng.Roll(100) > 80)
                {
                    int ambushSlot = rng.Roll(6) + (WorldMap.FirstWanderingSlot - 1);
                    var band = map.GetEntity(ambushSlot);
                    band.Row = player.Row;
                    band.Col = player.Col;
                    band.Visibility = EntityVisibility.Visible;
                    player.MarketCounter++;
                    player.CurrentEntitySlot = band.Slot;
                    player.CurrentLocationType = band.Type;
                    ui.RenderMap(state);
                    return new MoveOutcome(MoveOutcomeKind.EntityEncountered, EncounteredEntity: band, BandNearby: true, TerrainName: terrainName);
                }
            }
        }

        return new MoveOutcome(MoveOutcomeKind.Moved, BandNearby: bandNearby, TerrainName: terrainName);
    }

    /// <summary>
    /// Increments the food counter and consumes M/2 rations every 10 ticks (QUEST.bas lines 1070..1080).
    /// Returns false if all men die from starvation.
    /// </summary>
    public bool ConsumeFoodTick(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        player.FoodCounter += 1.0;

        if (player.FoodCounter < FoodThreshold)
        {
            return true;
        }

        player.FoodCounter = 0.0;
        double remaining = player.Rations - (player.Men / 2.0);
        player.Rations = Math.Max(0.0, remaining);

        if (remaining < player.Men)
        {
            ui.ShowMessage("FOOD LOW!");
        }

        if (remaining < player.Men / 2.0)
        {
            int maxDeaths = state.Options.ClassicBugs
                ? player.Men / 3
                : Math.Max(1, player.Men / 3);
            int deaths = rng.Roll(maxDeaths);
            if (deaths > 0)
            {
                ui.ShowMessage($"{deaths} MEN DIED!");
                player.Men = Math.Max(0, player.Men - deaths);
            }
        }

        return player.Men > 0;
    }

    /// <summary>
    /// Reveals entities within Chebyshev distance 2 and emits "&lt;NAME&gt; NEAR" / "CITADEL NEAR" alerts.
    /// Returns true if any wandering band is within proximity.
    /// </summary>
    public bool ScanProximity(GameState state, IGameUI ui)
    {
        var player = state.Player;
        var map = state.Map;
        bool bandNearby = false;
        bool anyRevealed = false;

        foreach (var entity in map.GetEntitiesWithinChebyshev(player.Row, player.Col, ProximityRadius))
        {
            if (entity.Visibility == EntityVisibility.Hidden)
            {
                entity.Visibility = EntityVisibility.Visible;
                anyRevealed = true;
            }

            if (entity.Definition.IsWanderingBand)
            {
                bandNearby = true;
            }

            ui.ShowMessage($"{entity.Definition.Name} NEAR");
        }

        if (anyRevealed)
        {
            ui.RenderMap(state);
        }

        if (WorldMap.IsNearCitadel(player.Row, player.Col))
        {
            ui.ShowMessage("CITADEL NEAR");
        }

        return bandNearby;
    }

    /// <summary>
    /// Hides and teleports all 6 wandering bands (slots 23..28) to new unoccupied non-river tiles
    /// (QUEST.bas lines 1330..1360).
    /// </summary>
    public void RelocateWanderingBands(GameState state, IRandom rng)
    {
        var map = state.Map;
        state.Player.BandCounter = 0;

        for (int slot = WorldMap.FirstWanderingSlot; slot <= WorldMap.LastWanderingSlot; slot++)
        {
            var band = map.GetEntity(slot);
            if (band.Visibility == EntityVisibility.Visible)
            {
                band.Visibility = EntityVisibility.Hidden;
            }

            while (true)
            {
                int row = rng.Roll(WorldMap.Rows);
                int col = rng.Roll(WorldMap.Cols);
                if (row == WorldMap.RiverRow)
                {
                    continue;
                }

                bool occupied = false;
                foreach (var other in map.Entities)
                {
                    if (other.Slot != slot && other.Row == row && other.Col == col)
                    {
                        occupied = true;
                        break;
                    }
                }

                if (!occupied)
                {
                    band.Row = row;
                    band.Col = col;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Steps the player 1 column left or right when leaving a City or searched Structure
    /// (QUEST.bas lines 3500..3510).
    /// </summary>
    public void StepAwayFromLocation(GameState state, IRandom rng)
    {
        var player = state.Player;
        player.CurrentLocationType = null;
        player.CurrentEntitySlot = 0;
        player.BandCounter = BandRelocateInterval;

        int delta = rng.Roll(10) > 5 ? 1 : -1;
        player.Col = Math.Clamp(player.Col + delta, 1, WorldMap.Cols);
    }
}
