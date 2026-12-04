# QUEST — A Different Kind of Adventure (.NET 11 / C#)

A faithful **.NET 11 / C#** console recreation of the 1981 Dragon 32 classic ***QUEST — A Different Kind of Adventure*** (originally written by R. J. Retelle / Aardvark Technical Services and licensed to Dragon Data).

Reverse-engineered directly from a DragonDOS `.vdk` floppy disk image (`QUEST.BIN`, a two-stage Motorola MC6809E tape-to-disk loader wrapping 233 lines of tokenized Dragon 32 BASIC — included as [`QUEST.bas.txt`](QUEST.bas.txt)).

```text
┌────────────────────────────────┐
│                  /\/\    /\    │
│                  /\/\  /\      │
│                  /\  /\/\      │
│                  /\   +  /\  /\│
│=====  =            /\/\  /\  ==│
│ = ====           @ /\  /\/\  /\│
│  = = = =             /\  /\    │
│~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~│
│                                │
│                                │
│         +                      │
│                                │
│                         [M]    │
├────────────────────────────────┤
│WHAT NOW SIRE?                  │
└────────────────────────────────┘
 MEN:10  GOLD:201   FOOD:36    WT:716.3/1000
 SP:2  WV:132  EX:0   POS:(6,19)
```

---

## Features

- **Faithful 1981 Gameplay:** Complete port of the 32×15 overworld, fog-of-war discovery, 17-item equipment/weight/speed system, river crossing, quicksand & ravine hazards, structure exploration (Castles, Ruins, Caves, Towers), interactive City Market buy/sell haggling, wandering bands (Pilgrims, Wizards, Ogres, Soldiers), diplomacy/recruitment, live spinning **LUCK** combat rolls, and the final siege of **Morlock's Tower**.
- **Authentic Dragon 32 Square-Wave Audio (Windows):** Pre-baked in-memory 16-bit PCM square-wave synthesis reproducing Dragon 32 BASIC's `SOUND` pitches and timings via `winmm.dll` with zero external packages (gracefully silent on non-Windows or with `--mute`).
- **Fixed Defaults + `--classic-bugs` Mode:** Fixes original 1981 BASIC bugs by default (such as the unreachable retreat from Morlock's Tower and the speed-vs-column escape typo), while letting purists enable `--classic-bugs` for strict 1981 behavior.
- **Clean, Testable Architecture:** Pure headless game engine (`Quest.Core`) decoupled from console I/O (`IGameUI`) and RNG (`IRandom`), backed by **48 deterministic xUnit tests** (`Quest.Tests`).

---

## Quick Start

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/) (`net11.0`)

### Run the Game

```bash
dotnet run --project Quest.Console
```

With optional flags:

```bash
dotnet run --project Quest.Console -- --seed 1981 --fast
```

### Build & Run Tests

```bash
dotnet build Quest.slnx
dotnet test Quest.slnx
```

---

## Controls & Map Legend

### Controls

| Key | Action |
| :--- | :--- |
| `N` `S` `E` `W` or **Arrow Keys** | Move North, South, East, West |
| `I` | Open Inventory & Drop items (or **Sell** while inside a City) |
| `U` | **Use** an item (unlock a structure, or throw **Rope** right after quicksand/ravine) |
| `Q` | Quit game (with confirmation) |

### Map Symbols

| Symbol | Meaning | Tip |
| :---: | :--- | :--- |
| `@` | Your Party | Highlighted with a white background when standing on a location |
| `~` | River | Requires a **Small Boat** to cross |
| `/\` | Mountains | Extra food drain and ravine hazard risk |
| `=` | Swamp | Quicksand hazard risk |
| `+` | City | Buy/sell gear and rations (only northern cities stock a **Siege Tower**) |
| `C` | Castle | Use a **Large Key** (found in chests) to enter |
| `R` | Ruin | Use **Shovels** to enter |
| `#` | Cave | Use **Oil Lamps** to enter |
| `^` | Tower | Use **Grappling Hooks** to enter |
| `P` `W` `O` `S` | Pilgrims / Wizards / Ogres / Soldiers | Attack, run, or try friendly diplomacy to recruit men & loot |
| `[M]` | Morlock's Citadel | Bring a strong army and a **Siege Tower** to conquer the forces of evil |

### CLI Options

| Option | Description |
| :--- | :--- |
| `--seed <int>` | Fixed RNG seed for reproducible worlds and rolls |
| `--classic-bugs` | Reproduce original 1981 Dragon 32 BASIC bugs and quirks |
| `--fast` | Shorter message pauses (`450 ms`) and faster luck spinner |
| `--delay <ms>` | Custom status message pause in milliseconds (default: `1500`) |
| `--mute` | Disable square-wave sound effects |
| `--no-hud` | Hide the status HUD and legend (pure 32×16 viewport) |
| `-h`, `--help` | Show CLI usage |

---

## How This Project Was Created

Turning a 45-year-old virtual floppy image into a modern `.NET 11` console game took a five-step retro-computing detective journey:

1. **Reading the `.vdk` Floppy Image:** Starting from a 184 KB Dragon 32 virtual floppy (`games_19.vdk`) and the disk-container structures in the XRoar emulator (`vdisk.c` / `vdisk.h`), a custom Go CLI tool (`vdktool`) was built to parse the VDK container, validate DragonDOS Track 20 geometry checksums (`0xFC..0xFF`), traverse 25-byte directory entries and sector chains, and extract `QUEST.BIN` (11,596 bytes, `LOAD=$0C00`, `EXEC=$0C00`).
2. **Disassembling Motorola MC6809E Machine Code:** Next, a recursive-descent **MC6809E disassembler** with Dragon 32 hardware/ROM symbol annotations was added to `vdktool`. Inspecting `QUEST.BIN` revealed an unexpected twist: only the first 58 bytes were active at `$0C00` — shutting down the DragonDOS floppy controller (`CLR $FF48`), copying Dragon 32 cold-start ROM (`$B3BA`) to `$0200` via `$B7CC`, and handing off to a 29-byte Stage-2 relocator at `$0C3A`.
3. **Uncovering the Hidden BASIC Program Inside `QUEST.BIN`:** Following `$0C3A` exposed a backwards memory-copy loop relocating 11,495 bytes up to `$1DED..$4AD4`, followed by a tiny 19-byte launcher:
   ```asm
   LDX #$1E01      ; Set cassette-mode BASIC start pointer (TXTTAB)
   STX <$19
   LDX #$4AD5      ; Set BASIC end pointer (VARTAB)
   STX <$1B
   JSR $841F       ; Dragon 32 ROM BASIC init / relink
   JSR $83ED
   JMP $849F       ; Auto-RUN the BASIC program
   ```
   Because DragonDOS normally reserves extra RAM below `$2401`, 1980s tape-to-disk copiers wrapped cassette BASIC games inside a `.BIN` bootstrap that disables DragonDOS, restores the lower `$1E01` cassette memory map, moves the BASIC program into place, and jumps straight to `RUN`.
4. **Detokenizing the 1981 Source:** Slicing past the 9-byte DragonDOS header and 112-byte 6809E loader (`offset 0x79`) and running the payload through a Dragon 32 / DragonDOS BASIC detokenizer recovered the complete **233-line 1981 BASIC source code** ([`QUEST.bas.txt`](QUEST.bas.txt)) cleanly with zero warnings.
5. **Spec-Driven `.NET 11` Reimplementation:** Every formula, VDG semigraphics tile, haggling loop, combat equation (including Microsoft BASIC's `-1` boolean math), and original 1981 quirk was documented in [`docs/`](docs/), then implemented across 7 phases as a clean headless C# engine + 32×16 retro console UI + in-memory square-wave synthesizer, verified by 48 automated tests.

---

## Project Structure

```text
.
├── Quest.slnx                 # .NET 11 solution
├── Quest.Core/                # Headless game engine, models, and services
│   ├── Models/                # ItemCatalog (17), EntityCatalog (9), WorldMap, PlayerState, MarketState
│   └── Services/              # WorldGenerator, Inventory, Exploration, Structure, Market, Combat, GameEngine
├── Quest.Console/             # 32x16 color console frontend & Dragon 32 square-wave SoundPlayer
├── Quest.Tests/               # xUnit unit & end-to-end playthrough tests (48 tests)
├── docs/                      # Complete reverse-engineering specs & architecture docs
└── QUEST.bas.txt              # Detokenized 1981 Dragon 32 BASIC source reference
```

---

## Documentation

Detailed reverse-engineering notes and specifications are included in [`docs/`](docs/):

1. [Overview & Reverse-Engineering Provenance](docs/01-overview-and-provenance.md)
2. [World Map, Screen Geometry & Console Rendering](docs/02-world-map-and-rendering.md)
3. [Complete Game Mechanics, Data Tables & Formulas](docs/03-game-mechanics-and-data.md)
4. [Original 1981 BASIC Quirks, Bugs & Compatibility Modes](docs/04-original-quirks-and-compatibility.md)
5. [.NET 11 Architecture & Phased Implementation Plan](docs/05-dotnet11-architecture-and-plan.md)

---

## Credits

- **Original Game:** *QUEST — A Different Kind of Adventure*, © 1981 R. J. Retelle / Aardvark Technical Services, Licensed to Dragon Data.
- This project is a clean-room `.NET 11` / C# tribute and preservation study of the 1981 Dragon 32 edition.
