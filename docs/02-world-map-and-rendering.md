# QUEST — World Map, Screen Geometry & Console Rendering

## 1. Original 32×16 Display Layout

The Dragon 32 text screen is **32 columns × 16 rows** (512 cells, memory `$0400..$05FF` = `1024..1535`):

- **Rows `0..14` (1-based `A = 1..15`, columns `0..31` / 1-based `B = 1..32`):** The **Overworld Map** (32×15 playable cells).
  - Original address mapping: `addr = 991 + A*32 + B` (`C = 991`, `L = 32`), so `(A=1, B=1)` is `1024` (top-left) and `(A=15, B=32)` is `1503` (bottom-right of map).
- **Row `15` (`PRINT @480`, `PL = 480`, addresses `1504..1535`):** Single-line **Prompt & Message Bar** (31 visible characters; cell `1535` is set to green block `143` by `GOSUB 10010` to prevent hardware scroll when printing to the last column).

For the .NET 11 console recreation, render inside a crisp **32×16 viewport** (optionally framed with a subtle border and an optional side/bottom legend HUD via a `--hud` flag while preserving the classic 32×16 core view).

## 2. Title Screen (Lines `13000..14200`)

Displayed at startup on a green-background text screen (`CLS`) until the user presses a key (in original BASIC, `INKEY$` also spins `RND(100)` to seed RNG):

```text
********************************
*            QUEST             *
*           *******            *
*     A DIFFERENT KIND OF      *
*          ADVENTURE           *
*                              *
********************************
*                              *
* COPYRIGHT 1981 R.J.RETELLE/  *
* AARDVARK TECHNICAL SERVICES  *
* LICENSED TO DRAGON DATA      *
*                              *
*         -PRESS ENTER-        *
*                              *
********************************
```

*(Note: original `PRINT @32` starts on row 1 and ends at row 15 `PRINT @480`, leaving row 0 blank.)*

## 3. Overworld Terrain Generation (Lines `110`, `9000..9030`)

| Terrain | Coordinates (1-based `A` row, `B` col) | Original VDG Code | Suggested Console Glyph & Color | Effect |
| :--- | :--- | :--- | :--- | :--- |
| **Wilderness** | Default background (`CLS(6)`) | `223` (solid cyan) | ` ` or `·` on DarkCyan/Cyan | Standard travel |
| **River** | Full row `A = 8`, all cols `B = 1..32` (`POKE 1248+I, 175`) | `175` (solid blue) | `~` (White/Cyan on Blue) | Impassable without **Small Boat** (`O[2] > 0`) |
| **Mountains** | Northeast quadrant: `A = 1..7`, `B = 19..32` (`POKE 1041+I+J*32, 111` & `+1, 92`, ~40% density `RND(10) > 6`) | `111` `'/'` + `92` `'\'` | `/\` (DarkGray/White on Cyan) | Extra food drain (`F += 0.5`), 49% chance per step of ravine (`-2` men) |
| **Swamp** | 11×4 patch starting at random cell `SL = RND(384) + 1024` (rows `1..12`), ~50% density (`RND(10) > 5`) | `125` `'='` | `=` (DarkGreen/Black on Cyan) | 49% chance per step of quicksand (`-2` men) |
| **Morlock's Citadel** | Fixed at row `A = 15`, cols `B = 26, 27, 28` (`POKE 1497,216 : 1498,220 : 1499,212`) | `216`, `220`, `212` (cyan blocks) | `▖▀▗` or `[M]` (BrightRed/Yellow on DarkRed) | Stepping on center tile `(A=15, B=27)` (`220`) triggers the Final Siege! |
| **Player Party** | Current `(A, B)` | `207` (solid buff/white) | `@` or `█` (BrightWhite on Black/Magenta) | Restores underlying terrain byte `S1` when moving away |

> **Terrain Persistence Note:** In the original BASIC (`GOSUB 9000`), returning from Inventory/Market/Combat re-rolled the random placement of swamp `=` cells inside the `SL` 11×4 box and mountain `/\` pairs. In C#, generate the terrain grid **once per new game** so terrain stays stable (unless `--classic-bugs` is enabled).

## 4. Map Entities & Fog of War (Lines `40`, `80..100`, `1200..1291`, `9100..9120`)

All 28 dynamic/static map entities have a visibility state `D(I, 4)`:
- `1` = **Hidden** (not drawn on map until discovered)
- `0` = **Visible** (drawn on map)
- `-1` = **Visible & Looted** (drawn on map; chest already emptied)

| Type Index `Z` | Name | Original VDG Code | Meaning | Suggested Console Glyph & Color | Count | Initial State |
| :---: | :--- | :---: | :--- | :--- | :---: | :--- |
| 1 | `CASTLE` | `212` | Cyan SG4 block | `♜` or `C` (Yellow/White) | 5 | Hidden (`1`) |
| 2 | `RUIN` | `214` | Cyan SG4 block | `▒` or `R` (Gray) | 5 | Hidden (`1`) |
| 3 | `CAVE` | `99` | `'#'` | `#` (DarkYellow/Brown) | 5 | Hidden (`1`) |
| 4 | `TOWER` | `94` | `'^'` | `^` (Magenta/White) | 5 | Hidden (`1`) |
| 5 | `CITY` | `107` | `'+'` | `+` (BrightGreen) | 2 | **Always Visible (`0`)** |
| 6 | `PILGRIMS` | `80` | `'P'` | `P` (White) | 2 | Hidden (`1`), wanders |
| 7 | `WIZARDS` | `87` | `'W'` | `W` (BrightMagenta) | 1 | Hidden (`1`), wanders |
| 8 | `OGRES` | `79` | `'O'` | `O` (Red) | 1 | Hidden (`1`), wanders |
| 9 | `SOLDIERS` | `83` | `'S'` | `S` (BrightRed) | 2 | Hidden (`1`), wanders |

### Discovery & Proximity Alerts (Lines `1200..1291`)

After every move:
1. Scan all 28 entities. Any entity within Chebyshev distance 2 (`|A - row| <= 2` AND `|B - col| <= 2`):
   - If hidden (`state == 1`), reveal it (`state = 0`) so it renders on the map.
   - Display `<ENTITY NAME> NEAR` in the bottom prompt bar (e.g., `CASTLE NEAR`, `OGRES NEAR`).
   - If the entity is a wandering band (`Z > 5`), set `BT = Z` (pauses band teleportation while a band is nearby).
2. If `A > 12` and `B > 22`, display `CITADEL NEAR`.

## 5. Full-Screen Views

Aside from the overworld map, the game switches to full-screen text panels (`CLS(0)` / `CLS`) for:

1. **Inventory Screen (`3000..3185`)**:
   - Title: `INVENTORY`, columns `ITEM`, `QUANTITY`, `WT.`, `TOTAL`.
   - Paginated 7 items per page (`PRESS ENTER TO CONTINUE`).
   - Footer: `TOTAL WEIGHT <TW> LBS.` and `YOUR <M> MEN CAN CARRY <M*100>`.
   - Prompts: `WANT TO DROP ANYTHING?` (normal) or `WANT TO SELL ANYTHING?` (when opened inside a City, `Z == 5`).
2. **Use Item Screen (`5000..5060`)**:
   - Displays Inventory table without footer, prompts `WHICH ITEM?` on bottom bar.
3. **City Market Screen (`8000..8610`)**:
   - Columns `ITEM`, `PRICE`, `WT.`, `QUANTITY`, paginated 7 items per page (`PRESS ENTER TO CONTINUE, OR SPACE BAR TO BUY`).
   - Footer: `YOU HAVE <gold> GOLD COINS` and `YOUR <M> MEN ARE CARRYING <TW> LBS`.
   - Interactive haggling prompts on the bottom line.
4. **Combat Screen (`7470..7960`)**:
   - Side-by-side comparison table (`YOU` vs `THEM`): `MEN`, `WEAPONS`, `EXPERIENCE`, and an animated spinning **`LUCK`** counter (`1..100`) that stops when the player presses any key!
   - Followed by `SURVIVORS`, combat outcome, and `FIGHT, RUN OR TERMS?` prompt.

## 6. Timing & Sound Cues

The original uses simple `SOUND pitch, duration` calls and `FOR WT=1 TO 1000` busy loops:
- **Footsteps** (`1150`): two short low tones on move.
- **Encounter** (`7300`): high-then-low alert tones.
- **Spinning Luck** (`7480`): rapid high-pitched ticks while waiting for keypress.
- **Battle Victory** (`7950`): two-note fanfare repeated twice.
- **Game Victory** (`9500`): five-cycle victory fanfare.

In C#, wrap delays and beeps behind `IGameConsole` so tests run instantaneously and users can toggle `--fast` (shorter message pauses) or `--mute` (silent mode).
