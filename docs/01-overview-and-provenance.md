# QUEST — Overview & Reverse-Engineering Provenance

## 1. Original Game Identity

- **Title:** *QUEST — A Different Kind of Adventure*
- **Copyright:** 1981 R. J. Retelle / Aardvark Technical Services (Licensed to Dragon Data)
- **Original Platform:** Dragon 32 / Dragon 64 (Motorola MC6809E, 32×16 MC6847 VDG text/semigraphics display)
- **Source Image:** `games_19.vdk` → `QUEST.BIN` (11,596 bytes on DragonDOS disk)

## 2. Binary & Loader Analysis (`QUEST.BIN`)

Using `vdktool`, `QUEST.BIN` was extracted and disassembled to reveal that it is **not** a pure machine-code game — it is a classic DragonDOS **tape-to-disk bootstrap wrapper** around a tokenized Dragon 32 BASIC program:

1. **DragonDOS 9-byte Header (`0x00..0x08`):** `LOAD = $0C00`, `EXEC = $0C00`, `LENGTH = 11,587` (`$2D43`).
2. **Stage-1 Loader (`$0C00..$0C39`, 58 bytes, 22 instructions):**
   - Disables the DragonDOS FDC latch (`CLR $FF48`).
   - Copies 256 bytes of Dragon 32 ROM cold-start initialization (`$B3BA`) to `$0200` via `ROM_MEMCPY` (`$B7CC`).
   - Copies the 29-byte Stage-2 relocator from `$0C3A` to `$0300`, patches `$02AD` to jump to `$0300`, patches low-RAM init bytes, and jumps to `$0200`.
3. **Stage-2 Relocator (`$0C3A..$0C56`, 29 bytes):**
   - Sets stack (`LDS #$7F36`), disables interrupts (`ORCC #$50`), and copies `$2CE7` (11,495) bytes backwards from `$3943` down to `$0C5C` into `$4AD4` down to `$1DED`.
   - Re-enables interrupts (`ANDCC #$AF`) and jumps to `$1DED` (originally `$0C5C`).
4. **BASIC Launcher (`$0C5C..$0C6E`, relocated to `$1DED..$1DFF`):**
   - Sets `TXTTAB` (`<$19`) = `$1E01` and `VARTAB` (`<$1B`) = `$4AD5`.
   - Calls Dragon 32 BASIC ROM relink/init routines (`$841F`, `$83ED`) and starts execution via `JMP $849F` (`RUN`).
5. **Tokenized Dragon 32 BASIC Payload (`$0C70..end`, file offset `0x79`):**
   - 233 lines of Dragon 32 Extended Color BASIC (`10` through `20000`), cleanly detokenized with zero warnings.

### Extracted Reference Artifacts

- Detokenized BASIC source (included in repository): [QUEST.bas.txt](../QUEST.bas.txt)
- Extracted offline from `games_19.vdk` using `vdktool`: `QUEST.BIN` (raw DragonDOS binary) and `QUEST_loader.asm` (6809E loader disassembly)

## 3. Game Summary

*QUEST* is a turn-based, top-down wilderness expedition and strategy adventure:

- You lead a band of **10 men** (expandable through recruitment and diplomacy) starting north of a river with random gold, rations, and starting armor/weapons.
- Explore a **32×15 overworld grid** (plus a 1-line bottom prompt/status bar) containing **Wilderness**, a **River** (crossable only with a Small Boat), **Mountains** (ravines & extra food drain), a **Swamp** (quicksand), **2 Cities** (for buying/selling via interactive haggling), **20 hidden Structures** (Castles, Ruins, Caves, Towers — each requiring a specific tool to enter and search for treasure/Large Key), **6 wandering Bands** (Pilgrims, Wizards, Ogres, Soldiers), and **Morlock's Citadel** in the southeast corner.
- **Victory:** Build a strong enough army, acquire a **Siege Tower** (from the northern city), march to **Morlock's Tower**, and defeat Morlock's garrison (161–200 heavily armed defenders).
- **Defeat:** All your men die (from starvation, terrain hazards, chest traps, or combat).

## 4. Recreation Goals (.NET 11 / C# Console)

- Faithfully recreate the complete gameplay, map layout, text messages, formulas, trading haggling, and combat mechanics of the 1981 Dragon 32 release.
- Target **.NET 11** (`net11.0`, C#) with clean separation between a testable headless game engine (`Quest.Core`) and a cross-platform ANSI console frontend (`Quest.Console`).
- Support a **faithful default experience** with critical 1981 BASIC bugs fixed (documented in [04-original-quirks-and-compatibility.md](04-original-quirks-and-compatibility.md)), plus an optional `--classic-bugs` mode for strict 1981 authenticity.

## 5. Specification Index

1. [01-overview-and-provenance.md](01-overview-and-provenance.md) — Provenance, loader analysis, and recreation goals (this document)
2. [02-world-map-and-rendering.md](02-world-map-and-rendering.md) — 32×16 screen geometry, VDG tile mapping, UI screens, and console rendering
3. [03-game-mechanics-and-data.md](03-game-mechanics-and-data.md) — Complete data tables, formulas, state machines, combat, trading, and exploration rules
4. [04-original-quirks-and-compatibility.md](04-original-quirks-and-compatibility.md) — Original 1981 BASIC bugs, `-1` boolean traps, and recommended handling
5. [05-dotnet11-architecture-and-plan.md](05-dotnet11-architecture-and-plan.md) — .NET 11 architecture and phased implementation plan
