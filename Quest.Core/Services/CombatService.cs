using Quest.Core.Models;

namespace Quest.Core.Services;

public enum CombatOutcome
{
    Won,
    Recruited,
    Escaped,
    RetreatedFromTower,
    GameWon,
    AllMenDead,
}

/// <summary>
/// Handles wandering band encounters, diplomacy/recruitment, escape checks,
/// turn-based 6809/BASIC combat rounds, salvage/loot, and the Morlock's Tower
/// final siege (QUEST.bas lines 6000..6050, 7300..7960, 9500).
/// </summary>
public sealed class CombatService
{
    private readonly InventoryService _inventory;
    private readonly ExplorationService _exploration;

    public CombatService(InventoryService inventory, ExplorationService exploration)
    {
        _inventory = inventory;
        _exploration = exploration;
    }

    /// <summary>
    /// Runs an encounter with a wandering band or structure guard patrol (lines 7300..7960).
    /// </summary>
    public CombatOutcome RunBandEncounter(
        GameState state,
        EntityType bandType,
        bool playerSurprised,
        IRandom rng,
        IGameUI ui)
    {
        var player = state.Player;
        player.FinalAttack = false;

        ui.PlaySound(SoundCue.Encounter);
        ui.ShowMessage("YOU'VE ENCOUNTERED A BAND OF");
        ui.ShowMessage(EntityCatalog.Get(bandType).Name);

        // Line 7310: Enemy band stats
        int bm = rng.Roll(Math.Max(1, player.Men + player.Men / 4)) + (player.ElapsedTurns / 10);
        int bi = bm;
        int bs = rng.Roll(10);
        int bx = rng.Roll(player.ElapsedTurns / 10);
        int sb = rng.Roll(10);

        if (bandType is EntityType.Pilgrims or EntityType.Wizards)
        {
            ui.ShowMessage("THEY HAVE AN ESCORT!");
        }

        // Line 7330: IW = RND(8) + (EX > 2 ? 10 : 0)
        int iw = rng.Roll(8) + (player.Experience > 2 ? 10 : 0);
        string armLabel = iw < 6 ? "LIGHTLY ARMED"
            : iw < 15 ? "WELL ARMED"
            : "HEAVILY ARMED";
        ui.ShowMessage($"THERE ARE {bm}, {armLabel}");

        int surprise = playerSurprised ? 1 : 0;
        if (playerSurprised)
        {
            ui.ShowMessage("YOU WERE SURPRISED!");
            return RunCombatLoop(state, bm, bi, iw, bs, bx, sb, surprise, rng, ui);
        }

        char choice = ui.ReadChoice("WANT TO ATTACK, RUN OR BE FRIENDLY?", "ARF");
        switch (choice)
        {
            case 'A':
                surprise = rng.Roll(100) > 50 ? 0 : -1;
                if (surprise == -1 && !state.Options.ClassicBugs)
                {
                    ui.ShowMessage("THEY WERE SURPRISED!");
                }

                return RunCombatLoop(state, bm, bi, iw, bs, bx, sb, surprise, rng, ui);

            case 'R':
                if (TryEscape(state, bs, rng, ui))
                {
                    return CombatOutcome.Escaped;
                }

                surprise = 1;
                ui.ShowMessage("YOU WERE SURPRISED!");
                return RunCombatLoop(state, bm, bi, iw, bs, bx, sb, surprise, rng, ui);

            case 'F':
                if (rng.Roll(10) > player.Charisma)
                {
                    ui.ShowMessage("THEY ATTACKED ANYWAY!");
                    surprise = 1;
                    ui.ShowMessage("YOU WERE SURPRISED!");
                    return RunCombatLoop(state, bm, bi, iw, bs, bx, sb, surprise, rng, ui);
                }

                int joiners = rng.Roll(bm);
                GrantJoinersAndLoot(state, joiners, rng, ui);
                return CombatOutcome.Recruited;

            default:
                return RunCombatLoop(state, bm, bi, iw, bs, bx, sb, 0, rng, ui);
        }
    }

    /// <summary>
    /// Runs the approach and final siege of Morlock's Tower (lines 6000..6050, 9500).
    /// </summary>
    public CombatOutcome RunMorlocksTower(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        var metrics = _inventory.RecalculateStats(player);

        // Line 6000: Strength warning (original BASIC checked TW < 2400; fixed mode checks WV < 2400)
        bool weakArmy = state.Options.ClassicBugs
            ? metrics.TotalWeight < 2400
            : metrics.WeaponValue < 2400;

        if (weakArmy)
        {
            ui.ShowMessage("YOUR ARMY IS NOT STRONG ENOUGH");
            ui.ShowMessage("TO MAKE SUCCESS LIKELY!");
        }

        if (!player.HasItem(ItemId.SiegeTowers))
        {
            ui.ShowMessage("THE WALLS ARE TOO HIGH");
            ui.ShowMessage("FOR YOU TO BESIEGE THE TOWER!");
        }

        char choice = ui.ReadChoice("WANT TO ATTACK OR LEAVE?", "LA");

        // Line 6030: Original BASIC typo "ELSE IF 2 THEN 6050" forced attack even when pressing 'L'
        if (choice == 'L' && !state.Options.ClassicBugs)
        {
            if (rng.Roll(100) > 70)
            {
                int killed = rng.Roll(Math.Max(1, player.Men / 10));
                player.Men = Math.Max(0, player.Men - killed);
                ui.ShowMessage("A VOLLEY OF ARROWS");
                ui.ShowMessage("FROM THE TOWER HAS KILLED");
                ui.ShowMessage($"{killed} OF YOUR MEN!");
            }

            player.Row = Math.Max(1, player.Row - 1);
            return player.Men <= 0 ? CombatOutcome.AllMenDead : CombatOutcome.RetreatedFromTower;
        }

        // Line 6050: Final Attack setup
        player.FinalAttack = true;
        int bm = rng.Roll(40) + 160;
        const int iw = 20;
        return RunCombatLoop(state, bm, bm, iw, bs: 0, bx: 0, sb: 0, surprise: 0, rng, ui);
    }

    private CombatOutcome RunCombatLoop(
        GameState state,
        int bm,
        int bi,
        int iw,
        int bs,
        int bx,
        int sb,
        int surprise,
        IRandom rng,
        IGameUI ui)
    {
        var player = state.Player;

        while (true)
        {
            var metrics = _inventory.RecalculateStats(player);
            int bw = bm * iw;

            ui.ShowCombatStatus(new CombatSnapshot(
                PlayerMen: player.Men,
                EnemyMen: bm,
                PlayerWeapons: metrics.WeaponValue,
                EnemyWeapons: bw,
                PlayerExperience: player.Experience,
                EnemyExperience: bx));

            var (luckYou, luckThem) = ui.SpinCombatLuck(rng);

            // Lines 7490..7500: Surprise modifier, power calculation & casualties
            int adjLuckYou = luckYou - surprise * 10;
            int adjLuckThem = luckThem + surprise * 10;

            double myPower = metrics.WeaponValue + adjLuckYou + player.Strategy * 5 + player.Experience * 5;
            if (player.FinalAttack && !player.HasItem(ItemId.SiegeTowers))
            {
                myPower /= 5.0;
            }

            double enemyPower = bw + adjLuckThem + sb * 2 + bx * 2;

            if (enemyPower > myPower)
            {
                int myMax = state.Options.ClassicBugs ? player.Men / 10 : Math.Max(1, player.Men / 10);
                int theirMax = state.Options.ClassicBugs ? bm / 20 : Math.Max(1, bm / 20);
                int myLoss = rng.Roll(myMax);
                int theirLoss = Math.Max(0, rng.Roll(theirMax) - 1);
                player.Men = Math.Max(0, player.Men - myLoss);
                bm = Math.Max(0, bm - theirLoss);
            }
            else if (myPower > enemyPower)
            {
                int myMax = state.Options.ClassicBugs ? player.Men / 20 : Math.Max(1, player.Men / 20);
                int theirMax = state.Options.ClassicBugs ? bm / 10 : Math.Max(1, bm / 10);
                int myLoss = Math.Max(0, rng.Roll(myMax) - 1);
                int theirLoss = rng.Roll(theirMax);
                player.Men = Math.Max(0, player.Men - myLoss);
                bm = Math.Max(0, bm - theirLoss);
            }

            // Line 7505: Check party wipeout
            if (player.Men <= 0)
            {
                ui.ShowMessage("ALL YOUR MEN ARE DEAD!");
                return CombatOutcome.AllMenDead;
            }

            ui.ShowCombatSurvivors(player.Men, bm);

            // Victory!
            if (bm == 0)
            {
                if (player.FinalAttack)
                {
                    ui.PlaySound(SoundCue.GameVictory);
                    ui.ShowMessage("YOU'VE CONQUERED THE FORCES OF");
                    ui.ShowMessage("EVIL!    ALL HAIL THE VICTOR!!!!");
                    return CombatOutcome.GameWon;
                }

                ui.PlaySound(SoundCue.BattleVictory);
                ui.ShowMessage("YOU WON!");
                GrantSalvageAndFinish(state, "YOU MANAGED TO SALVAGE:", lootScale: 2, rng, ui);
                return CombatOutcome.Won;
            }

            // Line 7505: Enemy morale break (< 25% remaining & 50% chance, non-final)
            if (!player.FinalAttack && bm < bi / 4.0 && rng.Roll(100) > 50)
            {
                GrantJoinersAndLoot(state, bm, rng, ui);
                return CombatOutcome.Recruited;
            }

            // Line 7510: Mid-battle decision
            char choice = ui.ReadChoice("FIGHT, RUN OR TERMS?", "FRT");
            if (choice == 'R')
            {
                if (TryEscape(state, bs, rng, ui))
                {
                    return CombatOutcome.Escaped;
                }

                surprise = 1;
                ui.ShowMessage("YOU WERE SURPRISED!");
            }
            else if (choice == 'T')
            {
                double theirRoll = enemyPower * rng.Roll(100);
                double yourRoll = myPower * rng.Roll(10) * player.Charisma;

                if (!player.FinalAttack && yourRoll > theirRoll)
                {
                    int joiners = rng.Roll(bm);
                    GrantJoinersAndLoot(state, joiners, rng, ui);
                    return CombatOutcome.Recruited;
                }

                ui.ShowMessage("THEY ATTACKED ANYWAY!");
                surprise = 1;
                ui.ShowMessage("YOU WERE SURPRISED!");
            }
        }
    }

    private bool TryEscape(GameState state, int enemySpeed, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        _inventory.RecalculateStats(player);

        // Line 7800: Original BASIC typo compared SP > B (player col) instead of SP > BS (enemy speed)
        int speedThreshold = state.Options.ClassicBugs ? player.Col : enemySpeed;
        if (player.Speed > speedThreshold || rng.Roll(100) > 90 || player.FinalAttack)
        {
            ui.ShowMessage("YOU GOT AWAY!");
            player.FinalAttack = false;
            FinishEncounter(state, rng, ui);
            return true;
        }

        ui.ShowMessage("THEY CAUGHT YOU!");
        return false;
    }

    private void GrantJoinersAndLoot(GameState state, int joiners, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        ui.ShowMessage($"{joiners} WILL JOIN YOU!");
        player.Men += joiners;
        GrantSalvageAndFinish(state, "THEY HAVE:", lootScale: joiners, rng, ui);
    }

    private void GrantSalvageAndFinish(GameState state, string header, int lootScale, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        var lootLines = new List<string>();

        // Line 7910: Items 8..15 (armor, weapons, rations)
        for (int id = (int)ItemId.LeatherJerkins; id <= (int)ItemId.Rations; id++)
        {
            if (rng.Roll(100) > 50)
            {
                int qty = rng.Roll(Math.Max(1, lootScale));
                var itemId = (ItemId)id;
                player.AddQuantity(itemId, qty);
                lootLines.Add($"{qty} {ItemCatalog.Get(itemId).Name}");
            }
        }

        // Line 7920: Gold coins (90% chance)
        if (rng.Roll(100) > 90)
        {
            lootLines.Add("TOO BAD THEY HAD NO GOLD!");
        }
        else
        {
            int gold = (int)(rng.Roll(5) * ((player.ElapsedTurns / 10.0) + 1.0) * lootScale);
            player.Gold += gold;
            lootLines.Add($"{gold} {ItemCatalog.Get(ItemId.GoldCoins).Name}");
        }

        ui.ShowLootSummary(header, lootLines);
        FinishEncounter(state, rng, ui);
    }

    private void FinishEncounter(GameState state, IRandom rng, IGameUI ui)
    {
        var player = state.Player;
        player.Experience++;
        ui.WaitForAnyKey("READY TO GO ON?");

        // Line 7930: Only relocate bands if not returning to a structure search
        if (player.SavedStructureType is null)
        {
            ui.RenderMap(state);
            _exploration.RelocateWanderingBands(state, rng);
        }
    }
}
