# QUEST — .NET 11 / C# Architecture & Phased Implementation Plan

## 1. Target Stack & Solution Structure

- **Runtime / SDK:** .NET 11 (`net11.0`, C# latest, nullable reference types enabled, implicit usings enabled)
- **Zero external UI framework dependencies required** (pure `System.Console` + ANSI escape sequences for crisp 32×16 color rendering, with automatic fallback if ANSI isn't supported).

```text
.
├── README.md
├── QUEST.bas.txt                      # Detokenized 1981 Dragon 32 BASIC reference
├── Quest.slnx                         # .NET 11 solution file
├── docs/                              # Specification documents (01..05)
├── Quest.Core/                        # Headless, deterministic game engine (100% unit-testable)
    │   ├── Quest.Core.csproj
    │   ├── GameOptions.cs             # Seed, ClassicBugs, FastMode, Mute, ShowHud
    │   ├── Models\
    │   │   ├── ItemCatalog.cs         # Static definitions for items 1..17
    │   │   ├── EntityCatalog.cs       # Static definitions for entity types 1..9
    │   │   ├── MapEntity.cs           # Position, type, visibility/loot state
    │   │   ├── TerrainType.cs         # Wilderness, River, Mountain, Swamp, Citadel
    │   │   ├── WorldMap.cs            # 32x15 terrain grid + 28 entities + Morlock's Citadel
    │   │   ├── PlayerState.cs         # Men, ST, CH, SP, EX, EG, F, MC, BC, inventory, pos
    │   │   └── MarketState.cs         # City stock & prices for items 1..15
    │   ├── Services\
    │   │   ├── IRandom.cs             # Roll(n) -> [1..n], RollDouble(), seeded SystemRandom
    │   │   ├── IGameUI.cs             # Abstraction over console rendering, input, luck spinner, sounds
    │   │   ├── WorldGenerator.cs      # Deterministic map, cities, structures, bands, starting inventory
    │   │   ├── InventoryService.cs    # TW, WV, SP calculations, drop & encumbrance rules
    │   │   ├── ExplorationService.cs  # Movement, river, rations, hazards, proximity, band wandering/ambush
    │   │   ├── StructureService.cs    # USE item logic, rope rescue, structure search/chests/traps
    │   │   ├── MarketService.cs       # Stock refresh, buying & selling haggling state machines
    │   │   ├── CombatService.cs       # Encounter setup, luck spin, combat rounds, run, diplomacy, loot, siege
    │   │   └── GameEngine.cs          # Top-level game loop orchestrating all screens/services
    ├── Quest.Console\                 # Cross-platform ANSI terminal frontend
    │   ├── Quest.Console.csproj
    │   ├── Program.cs                 # CLI args (--seed, --classic-bugs, --fast, --mute, --hud)
    │   ├── ConsoleGameUI.cs           # Implements IGameUI: 32x16 ANSI map, title screen, tables, luck spinner
    │   └── SoundPlayer.cs             # Optional Console.Beep / silent no-op cues
    └── Quest.Tests\                   # Automated unit & integration tests (xUnit)
        ├── Quest.Tests.csproj
        ├── TestDoubles\
        │   ├── ScriptedRandom.cs      # Deterministic sequence RNG for exact formula assertions
        │   └── ScriptedUI.cs          # Headless scripted input/output recorder
        ├── WorldGeneratorTests.cs
        ├── InventoryServiceTests.cs
        ├── ExplorationServiceTests.cs
        ├── StructureServiceTests.cs
        ├── MarketServiceTests.cs
        ├── CombatServiceTests.cs
        └── EndToEndPlaythroughTests.cs
```

### Architectural Principles

1. **Pure Headless Core (`Quest.Core`):** Zero calls to `System.Console`, `Thread.Sleep`, or `Random.Shared` inside `Quest.Core`. Everything flows through `IGameUI` and `IRandom`, enabling 100% deterministic unit tests and even automated AI playtesting!
2. **Faithful Data & Formulas:** All 17 items, 9 entity types, weights, prices, weapon values, and combat/haggling formulas match [03-game-mechanics-and-data.md](03-game-mechanics-and-data.md) exactly.
3. **Clean Input & Boundary Safety:** Single-key navigation (`N/S/E/W/I/U`, `A/R/F`, `F/R/T`, `L/B/I`, `Y/N`) plus safe integer input parsing (with Backspace + Enter, rejecting negative/out-of-range inputs cleanly).

---

## 2. Phased Implementation Plan

### Phase 1 — Solution Scaffolding, Domain Models & World Generation
- **Deliverables:**
  - Create `Quest.slnx`, `Quest.Core`, `Quest.Console`, and `Quest.Tests` targeting `net11.0`.
  - Implement `ItemCatalog` (17 items), `EntityCatalog` (9 entity types), `TerrainType`, `WorldMap`, `PlayerState`, `MarketState`, `GameOptions`, `IRandom` (`SystemRandom` + `Roll(int max)`).
  - Implement `WorldGenerator` (cities north/south of river, 20 non-overlapping structures, 6 wandering bands, river on row 8, northeast mountains, random 11×4 swamp patch, Morlock's Citadel at `(15, 26..28)`, player start north of river, starting gold/rations/armor/weapons).
- **Verification:**
  - `WorldGeneratorTests`: verify 28 unique entity coordinates, none on river row `8`, City 1 in rows `1..6`, City 2 in rows `9..14`, player starts in rows `1..7`, starting gold in `101..255`, rations in `16..40`.

### Phase 2 — Inventory, Weight, Speed & Encumbrance
- **Deliverables:**
  - Implement `InventoryService`: exact `TotalWeight` (including `0.25` lb per gold coin), `WeaponValue` (capped at `M` men per item type), `Speed` (`0..9`), capacity check (`M * 100`), and item dropping flow.
- **Verification:**
  - `InventoryServiceTests`: verify gold weight fractional math, weapon capping when owning more swords than men, speed breakpoints (`<=10`, `50`, `>90` lbs/man), and invalid drop quantity guards.

### Phase 3 — Overworld Exploration, Hazards & Wandering Bands
- **Deliverables:**
  - Implement `ExplorationService`: directional movement (`N/S/E/W`) with map clamping, river blocking without Small Boat (plus bounce-back), food consumption (`F += 1`, `+0.5` in mountains) & starvation casualties, Chebyshev-2 fog-of-war reveal & `<NAME> NEAR` / `CITADEL NEAR` notifications, swamp quicksand & mountain ravine hazards (`DF = 1`, `-2` men), and 3-turn wandering band relocation + post-experience (`EX > 0`) 20% direct ambush.
- **Verification:**
  - `ExplorationServiceTests`: test river block/pass with boat, starvation with low `M` (`M = 1, 2, 10`), fog-of-war discovery radius, hazard triggers, and wandering band relocation/ambush using `ScriptedRandom`.

### Phase 4 — Structures, `USE` Item & Treasure Searching
- **Deliverables:**
  - Implement `StructureService`: arrival clue messages for Castles/Ruins/Caves/Towers, `USE` tool matching (`Large Key`→Castle, `Shovels`→Ruin, `Oil Lamps`→Cave, `Grappling Hooks`→Tower), `Rope` rescue when `DF == 1` (20% save `+2` men / 80% rope breaks), escalating search probability (`+10%` per search), 10% soldier guard ambush returning to structure, 10% chest trap, already-looted empty chests, and 20% Large Key / `51..550` Gold reward.
- **Verification:**
  - `StructureServiceTests`: verify each tool-to-structure pairing, wrong-tool `"NO EFFECT"`, rope break vs. rescue, escalating chest discovery, looted chest state `-1`, and trap deaths.

### Phase 5 — City Market & Interactive Haggling
- **Deliverables:**
  - Implement `MarketService`: 6-turn stock refresh (`MC >= 6`), northern-only Siege Tower rule (`A <= 8`, qty `1`), guaranteed Rations stock, full Buying haggling state machine (1/3 lowball rejection, repeat-bid strikes, merchant counter-discounts, price inflation on walkout, lucky 1/30 accept, patience boost, gold & stock checks), and full Selling haggling state machine (with `OL` decrement fix in default mode).
- **Verification:**
  - `MarketServiceTests`: verify northern vs. southern Siege Tower availability, lowball price inflation, repeat-bid rejection, successful buy/sell gold & stock updates, and `ClassicBugs` toggle differences.

### Phase 6 — Encounters, Combat, Diplomacy & Morlock's Tower Siege
- **Deliverables:**
  - Implement `CombatService`: enemy band generation (`BM`, `BS`, `BX`, `SB`, `IW` scaling when `EX > 2`), escort announcements, Attack/Run/Friendly options, surprise mechanics (`SU = -1 / 0 / +1`), animated Luck spinner via `IGameUI`, round power & casualty math (with verified BASIC `-1` boolean conversions!), enemy morale surrender (`BM < BI/4`), Terms diplomacy, loot/salvage generation, and Morlock's Tower final siege (161–200 defenders, `IW = 20`, 1/5 penalty without Siege Tower, fixed Leave + arrow volley, and Victory ending).
- **Verification:**
  - `CombatServiceTests`: test every branch (surprise bonus, Siege Tower vs. no Siege Tower, friendly recruitment, escape speed check `SP > BS`, terms negotiation, victory & defeat conditions).

### Phase 7 — .NET 11 Console UI, CLI Runner & End-to-End Verification
- **Deliverables:**
  - Implement `ConsoleGameUI` in `Quest.Console`:
    - Authentic 32×16 colorized map renderer + title screen + bottom prompt bar.
    - Paginated Inventory & Market tables (7 rows/page).
    - Live animated Combat `LUCK` spinner (`Console.KeyAvailable` polling).
    - Optional `--hud` compact status line (Men, Gold, Rations, Weight/Cap, Speed, Pos) without cluttering the 32×16 map.
    - CLI options: `--seed <int>`, `--classic-bugs`, `--fast`, `--mute`, `--hud`.
  - Implement `EndToEndPlaythroughTests` driving `GameEngine` via `ScriptedUI` through full scenarios (title → move → city buy → structure search → combat → Morlock's Tower victory & defeat).
- **Verification:**
  - `dotnet build` and `dotnet test` pass cleanly on .NET 11 with zero warnings.
  - Manual interactive playtest in Windows Terminal / PowerShell verifying title screen, map colors, keyboard responsiveness, luck spinner, haggling, and clean terminal restoration on exit/Ctrl+C.
