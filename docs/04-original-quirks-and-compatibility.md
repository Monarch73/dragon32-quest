# QUEST — Original 1981 BASIC Quirks, Bugs & Compatibility Modes

During line-by-line analysis of the detokenized 233-line Dragon 32 BASIC source ([QUEST.bas.txt](../QUEST.bas.txt)), several original bugs and Microsoft BASIC language subtleties were identified.

The C# implementation should run in **Fixed Mode (default)** so the game is fair, crash-free, and plays as R. J. Retelle intended, while supporting an optional **`--classic-bugs`** flag (stored in `GameOptions.ClassicBugs`) for anyone wanting 100% bug-for-bug 1981 fidelity.

---

## 1. Critical Language Semantic Differences (Always Apply!)

| # | BASIC Line(s) | Original Code | Explanation & Required C# Behavior |
| :-: | :--- | :--- | :--- |
| 1 | `7330`, `7500`, `8280`, `8710` | `IW=RND(8)-10*(EX>2)`<br>`(WT>TW)*RND(...)`<br>`-(5*(V>150))` | **Microsoft BASIC booleans are `-1` (true) and `0` (false).** Translating `(EX>2)` as `+1` would subtract 10 instead of adding 10, and would heal men in combat instead of killing them! Always translate explicitly using `if`/ternary expressions. |
| 2 | Everywhere | `RND(N)` | In Dragon 32 BASIC, `RND(N)` for `N >= 1` returns **`1..N` inclusive**. For `0 <= N < 1` (e.g., `RND(INT(EG/10))` when `EG < 10`, or `RND(M/3)` when `M < 3`), BASIC returns a float in `(0, 1)` rather than throwing. Provide a safe `IRandom.Roll(int max)` helper returning `0` when `max <= 0` (or `1` where a minimum of 1 is intended). |
| 3 | `3110`, `5000`, `8280`, `8710` | `IF Q>17 THEN ...` | In BASIC, entering `0` or non-numeric text gives `Q = 0` and reads unused array slot `O(0,1) = 0`. In C#, explicitly validate `1 <= Q <= 17` (and `Q >= 0` for quantities and gold offers) to avoid `IndexOutOfRangeException` or negative-quantity exploits. |

---

## 2. Original 1981 Gameplay Bugs (Fixed by Default; Toggleable via `--classic-bugs`)

| # | BASIC Line | Original Bug | Impact in 1981 Original | Default C# Fix |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `6030` | `IF Q=0 THEN 6030 ELSE IF 2 THEN 6050` | Typo (`IF 2` instead of `IF Q=2`): pressing **L (Leave)** at Morlock's Tower forces an attack anyway! Line `6040` (arrow volley on retreat) is dead code. | Check `Q == 2` (`'A'`), allowing `'L'` to retreat with the 30% arrow-volley risk (`6040`). |
| 2 | `7800` | `IF SP > B OR RND(100) > 90 ...` | Typo (`B` = player X-column `1..32`, instead of `BS` = enemy speed `1..10` initialized at `7310`). Running away depended on longitude instead of enemy speed! | Compare `SP > BS`. |
| 3 | `6000` | `IF TW < 2400 THEN ...` | `TW` holds Total Weight (lbs), not Weapon Value (`WV`), so the strength warning actually checked if you were carrying `< 2400` lbs (though a 1500 lb Siege Tower + gear often hit that!). | Check `WV < 2400` (or warn if `WV < 1000` — keep `< 2400` on `WV`? Wait: with 200 men armed with Plate+Sword (`13/man`), `WV = 2600`! So `WV < 2400` matches Morlock's `BW ~ 3600`!). |
| 4 | `7450` | `B$="THEY":IF SU=1 THEN B$="YOU":PRINT @PL, B$;" WERE SURPRISED!";` | Because `PRINT` is inside the `IF SU=1 THEN` chain, `"THEY WERE SURPRISED!"` never prints when `SU = -1` (even though `SU = -1` still applies the ±10 luck bonus). | Print `"THEY WERE SURPRISED!"` when `SU == -1` and `"YOU WERE SURPRISED!"` when `SU == 1`. |
| 5 | `8740` | `IF ... OR OL=0 THEN ...` | In the **Sell** haggling loop (`8710..8760`), `OL` (merchant patience) is initialized and checked against `0`, but never decremented. | Decrement `OL--` on each counter-offer round. |
| 6 | `9000..9020` | `GOSUB 9000` re-rolls `RND(10)` for swamp & mountain tiles | Opening Inventory or leaving a City visibly reshuffled which squares inside the swamp/mountain zones had `=` or `/\`. | Generate the static terrain grid once at game start and reuse it on every redraw. |
| 7 | `1020..1084` | `I` (Inventory) and `U` (Use) fall through to `1070` | Opening Inventory or pressing Use consumed a food tick (`F++`) and could trigger terrain hazards/encounters on your current square again. | Keep `I`/`U` non-moving (do not re-trigger movement hazards/footsteps unless entering/leaving a structure). |
| 8 | `1150` | `FOR J=0 TO 95 : SOUND ... : FOR J=0 TO 140` | Missing `NEXT J` statements (no-op sound loop). | Play clean optional footstep sound cue without leaking state. |
| 9 | `1070..1080` | `P = O(15,1) - M/2` | Fractional rations (`0.5`) when `M` is odd; `RND(M/3)` returns `<1` when `M < 3`. | Track rations cleanly (allow half-rations or round up `Math.Ceiling(M / 2.0)` — using `decimal`/`double` or half-units keeps exact fidelity) and clamp starvation casualties to `Math.Max(1, M / 3)`. |
| 10 | `8760` | `V = V + ZZ : IF V < J THEN 8720` (falls through to `8800` with `V >= J`) | If merchant's counter-raise overshot player's asking price `J`, the merchant happily paid `V` (more than player asked!). | Cap `V = Math.Min(V, J)` so the merchant pays what the player asked. |
