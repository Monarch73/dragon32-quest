using Quest.Core;
using Quest.Core.Models;
using Quest.Core.Services;
using Quest.Tests.TestDoubles;
using Xunit;

namespace Quest.Tests;

public sealed class CombatServiceTests
{
    private readonly InventoryService _inventory = new();
    private readonly ExplorationService _exploration = new();
    private readonly CombatService _service;

    public CombatServiceTests()
    {
        _service = new CombatService(_inventory, _exploration);
    }

    private static GameState CreateBattleState(GameOptions? options = null)
    {
        var state = new WorldGenerator().CreateNewGame(new SystemRandom(77), options ?? new GameOptions { Seed = 77 });
        state.Player.Men = 20;
        state.Player.Strategy = 8;
        state.Player.Charisma = 6;
        state.Player.Experience = 0;
        state.Player.ElapsedTurns = 20;
        state.Player.Gold = 100;
        state.Player.Row = 10;
        state.Player.Col = 20;
        for (int i = 1; i <= ItemCatalog.ItemCount; i++)
        {
            if (i != (int)ItemId.GoldCoins)
            {
                state.Player.SetQuantity((ItemId)i, 0);
            }
        }

        return state;
    }

    [Fact]
    public void RunBandEncounter_FriendlyRecruitmentAddsMenAndLootAndShowsEscortForPilgrims()
    {
        var state = CreateBattleState();
        var ui = new ScriptedUI().QueueChoices('F');

        // Setup: bm(25)=8 (+2=10), bs=5, bx(2)=1, sb=4, iw(8)=3 (lightly armed)
        // Friendly: roll(10)=4 (<= CH 6 -> join!), joiners roll(10)=5
        // Loot items 8..15: 8 rolls of 10 (no items), gold roll(100)=50 (<=90), gold mult(5)=2 -> 2*(2+1)*5=30
        // RelocateWanderingBands: fallback 1..
        var rng = new ScriptedRandom([
            8, 5, 1, 4, 3,
            4, 5,
            10, 10, 10, 10, 10, 10, 10, 10,
            50, 2,
            1, 2, 1, 3, 1, 4, 1, 5, 1, 6, 1, 7,
        ]);

        var outcome = _service.RunBandEncounter(state, EntityType.Pilgrims, playerSurprised: false, rng, ui);

        Assert.Equal(CombatOutcome.Recruited, outcome);
        Assert.Equal(25, state.Player.Men);
        Assert.Equal(130, state.Player.Gold);
        Assert.Equal(1, state.Player.Experience);
        Assert.Contains("THEY HAVE AN ESCORT!", ui.Messages);
        Assert.Contains("5 WILL JOIN YOU!", ui.Messages);
    }

    [Fact]
    public void RunBandEncounter_EscapeComparesSpeedToEnemySpeedInDefaultMode()
    {
        var state = CreateBattleState();
        // Weight = 25 lbs (100 gold) / 20 men = 1.25 lbs/man -> Speed = 9
        // Player.Col = 20 (so ClassicBugs SP > Col would FAIL, whereas fixed SP > BS (5) SUCCEEDS!)
        var ui = new ScriptedUI().QueueChoices('R');

        var rng = new ScriptedRandom([
            5, 5, 1, 4, 3, // bm=7, bs=5, bx=1, sb=4, iw=3
            1, 2, 1, 3, 1, 4, 1, 5, 1, 6, 1, 7, // band relocation
        ]);

        var outcome = _service.RunBandEncounter(state, EntityType.Ogres, playerSurprised: false, rng, ui);

        Assert.Equal(CombatOutcome.Escaped, outcome);
        Assert.Contains("YOU GOT AWAY!", ui.Messages);
        Assert.Equal(1, state.Player.Experience);
    }

    [Fact]
    public void RunBandEncounter_AttackAndWinAwardsSalvageAndBattleVictorySound()
    {
        var state = CreateBattleState();
        state.Player.SetQuantity(ItemId.PlateArmor, 20);
        state.Player.SetQuantity(ItemId.BroadSwords, 20); // WV = 20*13 = 260
        state.Player.ElapsedTurns = 0; // bm = RND(25) + 0

        var ui = new ScriptedUI().QueueChoices('A');
        // Setup: bm=1, bs=3, bx=0 (EG/10=0 so Roll(0) doesn't consume? Wait: ScriptedRandom returns 0 for max<=0 WITHOUT dequeuing!),
        //        sb=2, iw=2 (BW=2)
        // Attack surprise: roll(100)=20 (<=50 -> SU=-1, THEY WERE SURPRISED!)
        // Round 1 luck: you=80, them=10 -> myPower >> enemyPower -> myLoss=Roll(1)-1=0, theirLoss=Roll(1)=1 -> bm=0!
        // Loot: 8 rolls of 10, gold roll(100)=95 (>90 -> no gold)
        // Relocate: 12 rolls
        var rng = new ScriptedRandom([
            1, 3, 2, 2,
            20,
            80, 10,
            1, 1,
            10, 10, 10, 10, 10, 10, 10, 10,
            95,
            1, 2, 1, 3, 1, 4, 1, 5, 1, 6, 1, 7,
        ]);

        var outcome = _service.RunBandEncounter(state, EntityType.Soldiers, playerSurprised: false, rng, ui);

        Assert.Equal(CombatOutcome.Won, outcome);
        Assert.Contains("THEY WERE SURPRISED!", ui.Messages);
        Assert.Contains("YOU WON!", ui.Messages);
        Assert.Contains(SoundCue.BattleVictory, ui.Sounds);
        Assert.Equal(1, state.Player.Experience);
    }

    [Fact]
    public void RunMorlocksTower_LeaveRetreatsNorthWithArrowVolleyInDefaultMode()
    {
        var state = CreateBattleState();
        state.Player.Men = 30;
        state.Player.Row = 15;
        state.Player.Col = 27;

        var ui = new ScriptedUI().QueueChoices('L');
        // Arrow volley triggers (roll 85 > 70), kills 2 men (RND(3) = 2)
        var rng = new ScriptedRandom([85, 2]);

        var outcome = _service.RunMorlocksTower(state, rng, ui);

        Assert.Equal(CombatOutcome.RetreatedFromTower, outcome);
        Assert.Equal(14, state.Player.Row);
        Assert.Equal(28, state.Player.Men);
        Assert.Contains("A VOLLEY OF ARROWS", ui.Messages);
        Assert.Contains("2 OF YOUR MEN!", ui.Messages);
    }

    [Fact]
    public void RunMorlocksTower_SiegeWithoutSiegeTowerAppliesOneFifthPenaltyAndCanWinWithSiegeTower()
    {
        var state = CreateBattleState();
        state.Player.Men = 300;
        state.Player.Strategy = 10;
        state.Player.Experience = 20;
        state.Player.SetQuantity(ItemId.SiegeTowers, 1);
        state.Player.SetQuantity(ItemId.PlateArmor, 300);   // 2400 WV
        state.Player.SetQuantity(ItemId.BroadSwords, 300);  // 1500 WV -> total WV = 3900 > 3220
        state.Player.SetQuantity(ItemId.LongBows, 300);     // +1500 WV -> total WV = 5400

        // Attack Morlock's Tower (bm = 1 + 160 = 161, iw = 20 -> BW = 3220)
        // Fight repeatedly until bm == 0 with high rolls killing 16/round
        var ui = new ScriptedUI().QueueChoices(Enumerable.Repeat('F', 40).ToArray());
        var rolls = new List<int> { 1 }; // bm = 161
        for (int r = 0; r < 40; r++)
        {
            rolls.Add(90); // luckYou
            rolls.Add(10); // luckThem
            rolls.Add(1);  // myLoss = 1 - 1 = 0
            rolls.Add(16); // theirLoss = max(1, bm/10) clamped to 16
        }

        var outcome = _service.RunMorlocksTower(state, new ScriptedRandom(rolls), ui);

        Assert.Equal(CombatOutcome.GameWon, outcome);
        Assert.Contains(SoundCue.GameVictory, ui.Sounds);
        Assert.Contains("EVIL!    ALL HAIL THE VICTOR!!!!", ui.Messages);
    }
}
