# QUEST — Complete Game Mechanics, Data Tables & Formulas

> **IMPORTANT RNG CONVENTION:** Throughout Dragon 32 BASIC, `RND(N)` (for integer `N >= 1`) returns a uniform integer in **`[1, N]` inclusive** (equivalent to `rng.Next(1, N + 1)` in C#). All formulas below use `RND(N) ∈ [1..N]`.
>
> **IMPORTANT BOOLEAN CONVENTION:** In Dragon 32 Microsoft BASIC, a true comparison evaluates to **`-1`** and false evaluates to **`0`**. All formulas below have been converted to clear algebraic math.

---

## 1. Player & World State Variables

| Variable | Initial Value | Meaning |
| :--- | :--- | :--- |
| `M` | `10` | Number of men in your army (game over if `M <= 0`) |
| `ST` | `RND(6)`? No: `RND(10)` (`1..10`) | Strategy / Strength attribute (adds `ST * 5` in combat) |
| `CH` | `RND(6)` (`1..6`) | Charisma attribute (governs diplomacy/friendly encounters & surrender terms) |
| `SP` | Recomputed via `6100` | Party movement speed (`0..9`), inversely proportional to weight per man |
| `EX` | `0` | Experience count (increments `+1` after every completed encounter/battle/escape) |
| `EG` | `0` | Elapsed game turns (scales enemy band size, enemy experience, and gold loot) |
| `F` | `0` | Food consumption counter (`+1` per move, `+0.5` extra in mountains; triggers eating at `F >= 10`) |
| `MC` | `6` | Move counter since last city market stock refresh (refreshes when entering a city with `MC >= 6`) |
| `BC` | `0` | Band movement counter (wandering bands relocate when `BC >= 3` and no band is near) |
| `A`, `B` | `A = RND(7)`, `B = RND(32)` | Player position: row `1..15`, col `1..32` (starts north of river) |
| `DF` | `0` (`false`) | Disaster Flag — set to `1` immediately after quicksand or ravine loss so **Rope** can be used on the next turn |
| `SWF`, `MF` | `0` (`false`) | Currently in Swamp / Mountains |
| `Z` | `0` | Current location/encounter type (`1..9`, or `0` in open wilderness) |
| `AL` | `0` | Index (`1..28`) of the currently entered structure/entity |
| `SF` | `0` | Saved structure type (`1..4`) if ambushed by Soldiers while searching inside a structure |
| `FA` | `0` (`false`) | Final Attack flag (`true` during siege of Morlock's Tower) |

---

## 2. Item Catalog (`O(1..17)`)

| ID | Item Name | Weight `O(I,2)` (lbs) | Base Price `O(I,3)` | Combat Value `O(I,4)` | Starting Qty `O(I,1)` | Special Rules |
| :-: | :--- | :---: | :---: | :---: | :--- | :--- |
| 1 | `SIEGE TOWERS` | `1500` | `2500` | `0` | `0` | Required to attack Morlock's Tower at full strength; sold only in northern cities (`A <= 8`), stock = 1 |
| 2 | `SMALL BOAT` | `150` | `255` | `0` | `0` | Required to enter/cross River (`A == 8`) |
| 3 | `GRAPPLING HOOKS` | `15` | `30` | `0` | `0` | `USE` at a **Tower** (`Z=4`) to enter & search |
| 4 | `OIL LAMPS` | `5` | `20` | `0` | `0` | `USE` at a **Cave** (`Z=3`) to enter & search |
| 5 | `AXES` | `10` | `30` | `0` | `0` | Carryable/tradeable item (no `USE` effect) |
| 6 | `SHOVELS` | `10` | `20` | `0` | `0` | `USE` at a **Ruin** (`Z=2`) to enter & search |
| 7 | `ROPE` | `15` | `25` | `0` | `0` | `USE` immediately after quicksand/ravine (`DF == 1`) to try saving the 2 lost men |
| 8 | `LEATHER JERKINS` | `15` | `40` | `2` | 50% chance: `RND(8)` | Combat equipment |
| 9 | `CHAIN MAIL` | `25` | `60` | `4` | 50% chance: `RND(8)` | Combat equipment |
| 10 | `PLATE ARMOR` | `50` | `100` | `8` | 50% chance: `RND(8)` | Combat equipment |
| 11 | `SHIELDS` | `3` | `20` | `2` | 50% chance: `RND(8)` | Combat equipment |
| 12 | `BROAD SWORDS` | `10` | `50` | `5` | 50% chance: `RND(8)` | Combat equipment |
| 13 | `LONG BOWS` | `11` | `50` | `5` | 50% chance: `RND(8)` | Combat equipment |
| 14 | `CROSSBOWS` | `18` | `40` | `4` | 50% chance: `RND(8)` | Combat equipment |
| 15 | `RATIONS` | `4` | `15` | `0` | `RND(25) + 15` (`16..40`) | Food supply |
| 16 | `LARGE KEY` | `1` | `5` | `0` | `0` | `USE` at a **Castle** (`Z=1`); found in chests (not sold in cities) |
| 17 | `GOLD COINS` | `0.25` | `1` | `0` | `RND(155) + 100` (`101..255`) | Currency (4 coins = 1 lb!) |

### Weight, Weapon Value & Speed Formulas (`3030..3058`, `6100..6120`)

- **Total Weight (`TW`):**
  $$\text{TW} = \sum_{i=1}^{17} O(i,1) \times O(i,2)$$
- **Carry Capacity:** `M * 100` lbs. If `TW > M * 100` at the start of a turn (and `DF == 0`), display `"CARRYING TOO MUCH!"` and force the Inventory/Drop screen until `TW <= M * 100`.
- **Weapon / Combat Value (`WV`):**
  $$\text{WV} = \sum_{i=1}^{17} \min(O(i,1), M) \times O(i,4)$$
  *(Each item type only equips up to `M` men; excess pieces beyond `M` add weight without combat power.)*
- **Party Speed (`SP`):**
  - Let `avgWeight = TW / M`.
  - Find smallest integer `s ∈ [1..9]` such that `10 * s >= avgWeight`; if none (`avgWeight > 90`), `s = 10`.
  - `SP = 10 - s` (range `0..9`, higher is faster).

---

## 3. World Placement (`85..110`)

1. **Cities (slots `1..2`, visible `D(I,4) = 0`):**
   - City 1 (North): `row = RND(6)` (`1..6`), `col = RND(30) + 1` (`2..31`).
   - City 2 (South): `row = RND(6) + 8` (`9..14`), `col = RND(30) + 1` (`2..31`).
2. **Structures & Wandering Bands (slots `3..28`, hidden `D(I,4) = 1`):**
   - 5× `(Castle, Tower, Cave, Ruin)` in slots `3..22`, then `2× Pilgrims, 1× Wizards, 1× Ogres, 2× Soldiers` in slots `23..28`.
   - For each slot `I = 3..28`: pick `row = RND(14)` (`1..14`, reroll if `row == 8`), `col = RND(30) + 1` (`2..31`), reroll if `(row, col)` collides with any earlier slot `1..I-1`.
3. **Swamp origin:** `SL = RND(384) + 1024`.
4. **Player start:** `A = RND(7)`, `B = RND(32)`.

---

## 4. Main Turn Loop (`1000..1370`)

1. Check `M <= 0` → `"ALL YOUR MEN ARE DEAD!"` (Game Over).
2. `EG = EG + 1`.
3. If `DF == 0`: recalculate `TW`, `WV`, `SP`. If `TW > M * 100`: display `"CARRYING TOO MUCH!"`, open Inventory to drop items, loop to step 1.
4. Prompt `"WHAT NOW SIRE?"` and accept single keypress from `I`, `U`, `N`, `S`, `E`, `W`:
   - `I` (**Inventory**): open Inventory/Drop screen, redraw map, and continue to step 5 (note: in original BASIC, `I` and `U` do NOT return immediately — after `GOSUB 3000`/`5000`, execution falls through `1030..1070`, incrementing `F` and `MC` and checking the current cell!).
   - `U` (**Use Item**): open Use Item screen (`5000`), then redraw map.
   - `N` (`A > 1` → `A--`), `S` (`A < 15` → `A++`), `E` (`B < 32` → `B++`), `W` (`B > 1` → `B--`).
5. **River Check (`1065`):** If `A == 8` and `O(2,1) == 0` (no Small Boat):
   - Print `"YOUR MEN CAN'T SWIM!"`, bounce player back across the river (`A = 7` if moving South, `A = 9` if moving North), return to step 1.
6. **Rations & Starvation (`1070..1080`):**
   - `F = F + 1`.
   - If `F >= 10`:
     - Reset `F = 0`.
     - `P = O(15,1) - M / 2.0` (floating-point in BASIC; or exact half-ration tracking).
     - `O(15,1) = max(0, P)`.
     - If `P < M`: print `"FOOD LOW!"`.
     - If `P < M / 2.0`: `dead = RND(max(1, M / 3))`, print `"<dead> MEN DIED!"`, `M -= dead`.
7. **Entity Collision (`1084`):**
   - `MC = MC + 1`.
   - If `(A, B)` matches any entity `D(I, 2..3)` (`I = 1..28`): jump to **Entity Arrival (`7000`)**.
8. **Terrain Evaluation (`1090..1170`):**
   - Clear `DF = 0`, `SWF = 0`, `MF = 0`.
   - Determine terrain at `(A, B)`:
     - Morlock's Tower tile (`(A=15, B=27)`): print `"SHADOW OF THE DREADED MORLOCK'S TOWER!"` → jump to **Final Siege (`6000`)**.
     - Swamp (`S1 == 125`): `SWF = 1`, `"YOU ARE IN THE SWAMP"`.
     - Mountains (`B > 18 && A < 8`): `MF = 1`, `F += 0.5`, `"YOU ARE IN THE MOUNTAINS"`.
     - River (`A == 8`): `"YOU ARE IN THE RIVER"`.
     - Otherwise: `"YOU ARE IN THE WILDERNESS"`.
9. **Proximity Scan (`1200..1291`):** Reveal entities within Chebyshev distance 2 and announce `<NAME> NEAR` / `CITADEL NEAR`. Track `BT` if a wandering band is nearby.
10. **Terrain Hazards (`1300..1305`):**
    - If `SWF` and `RND(100) < 50` (49%): `"2 MEN ARE STUCK IN QUICKSAND!"`, `M -= 2`, `DF = 1`.
    - Else if `MF` and `RND(100) < 50` (49%): `"2 MEN FELL INTO A DEEP RAVINE!"`, `M -= 2`, `DF = 1`.
11. **Wandering Band Movement & Ambush (`1319..1370`):**
    - If `BT == 0` (no band nearby): increment `BC`.
    - When `BC >= 3`:
      - Reset `BC = 0`.
      - For each wandering band `J = 23..28`: hide it (`D(J,4) = 1`), pick a new unoccupied `(row, col)` with `row ∈ 1..15` (`row != 8`), `col ∈ 1..32`.
      - **Ambush check:** If `EX > 0` and `RND(100) > 80` (20%): pick a random band `J = RND(6) + 22` (`23..28`), place it directly at `(A, B)`, and immediately trigger collision!

---

## 5. Structures, `USE` Command & Treasure Searching (`5000..5610`, `7000..7090`)

### Arriving at a Structure (`Z ∈ 1..4`)

Prints `"YOU'VE COME TO A <STRUCTURE>"` followed by a clue indicating the required tool, then returns to the main prompt (so the player can press `U` to Use the matching item, or walk away):

| `Z` | Structure | Clue Message | Required Item (`U`) |
| :-: | :--- | :--- | :--- |
| 1 | `CASTLE` | `"THE WAY IS BARRED BY A STOUT, DOOR WITH AN IRON LOCK!"` | Item `16` (`LARGE KEY`) |
| 2 | `RUIN` | `"THE ENTRANCE IS FILLED WITH DRIFTED SAND!"` | Item `6` (`SHOVELS`) |
| 3 | `CAVE` | `"IT'S TOO DARK TO SEE!"` | Item `4` (`OIL LAMPS`) |
| 4 | `TOWER` | `"THERE'S NO VISIBLE ENTRANCE!"` | Item `3` (`GRAPPLING HOOKS`) |

### Using Rope After a Hazard (`5030`, `5600`)

If `item == 7` (`ROPE`) and `DF == 1`:
- `DF = 0`.
- If `RND(100) < 80` (79%): `"THE ROPE BROKE-IT'S USELESS NOW"`, decrement `O(7,1)` by 1.
- Else (21%): `"YOU SAVED THEM"`, restore `M += 2` (rope is kept!).

### Searching Inside a Structure (`5100..5400`)

Once entered with the right tool (tools are **not** consumed on entry):
- Print `"YOU'RE IN A <STRUCTURE>"`. Initialize search bonus `J = 0`.
- Loop prompting `"SEARCH OR LEAVE?"` (`S` to search, any other key to leave via `GOSUB 3500`, which steps the player 1 column left or right):
  1. `J = J + 10` (each consecutive search increases chest discovery chance by +10%: 10%, 20%, 30%...).
  2. **Guard Ambush (`5210`):** 10% chance (`RND(100) > 90`) → set `SF = Z`, `SU = 1` (you are surprised!), `Z = 9` (Soldiers), jump to **Combat (`7300`)**. Winning/escaping returns you to the structure search screen (`5100`)!
  3. **Find Check (`5220`):** If `RND(100) > J`: print `"THERE'S NOTHING HERE!"`, repeat prompt.
  4. **Chest Found (`5250..5400`):** Print `"THERE'S A CHEST HERE!"`:
     - **Trap (`5390`, 10% chance, `RND(100) > 90`):** Kill `RND(2)` men (or `RND(5)` if `M > 20`), print `"IT'S A TRAP! <dead> MEN ARE KILLED"`, then force exit (`"BETTER LEAVE NOW!"`).
     - **Already Looted (`D(AL,4) == -1`):** Print `"IT'S EMPTY!"`, force exit.
     - **Treasure (`5260..5300`):** Mark `D(AL,4) = -1`.
       - If player does **not** already own a `LARGE KEY` (`O(16,1) == 0`) AND `RND(100) <= 20` (20%): award `1 LARGE KEY` (`O(16,1) = 1`).
       - Otherwise: award `RND(500) + 50` (`51..550`) **Gold Coins**.
       - Print `"BETTER LEAVE NOW!"` and exit structure.

---

## 6. City Market & Interactive Haggling (`7100..7220`, `8000..8990`)

### Stock Refresh (`7100..7190`)

When entering a City (`Z = 5`) with `MC >= 6`, reset `MC = 0` and restock items `1..15`:
- For each `I = 1..15`:
  - Items `1..14`: 50% chance to be out of stock (`RND(100) > 50`). Additionally, **Item 1 (`SIEGE TOWERS`) is NEVER stocked in southern cities (`A > 8`)!**
  - Item `15` (`RATIONS`) is **always** stocked (`O(15,5) = RND(100) + M`).
  - If stocked:
    - Quantity: `O(I,5) = RND(20)` (except Item 1 = `1`, Item 15 = `RND(100) + M`).
    - Asking price: `O(I,6) = basePrice - RND(basePrice / 4)` (0–25% discount off `O(I,3)`).

### City Menu (`7200..7220`)

Prompt `"LEAVE,BUY AT MARKET,INVENTORY?"` (`L`, `B`/`M`, `I`):
- `L`: exit city (`GOSUB 3500`, step 1 col left or right).
- `I`: open Inventory — because `Z == 5`, instead of Drop it offers **Sell** (`8700`)!
- `B` or `M`: open Market Buy screen (`8000`).

### Buying & Haggling State Machine (`8280..8610`)

1. Player chooses item `X` (`1..15`, must have `O(X,5) > 0`).
2. Merchant's hidden target price `V = O(X,6) - RND(O(X,6) / 4)`.
3. Merchant's patience limit `OL = 3 + RND(4) + (V > 150 ? 5 : 0)` (note BASIC `-5 * (-1) = +5`).
4. Initialize `HB = 0` (player's highest bid so far), `HC = 0` (repeat-bid strikes), `OC = 0` (rounds).
5. Loop (`8300`):
   - Prompt `"YOUR OFFER?"` → integer `Q`.
   - If `Q >= V`: accepted at `V = Q` → go to quantity purchase (`8400`).
   - 1-in-30 lucky accept (`RND(30) == 15`): accepted at `V = Q` → `8400`.
   - 1-in-20 patience boost (`RND(20) == 12`): `OL += 10`.
   - 1-in-100 price spike (`RND(100) == 74`): `V *= 2`.
   - If `Q < V / 3`: print `"NOT INTERESTED!"`, inflate city price `O(X,6) += O(X,6) / 4`, return to City Menu.
   - If `Q == HB`: `HC++`. If `Q < HB` or (`Q == HB` and `HC == 2`): print `"YOU'RE WASTING MY TIME!"`, inflate `O(X,6) += O(X,6)/4`, return to City Menu.
   - `HB = Q`. Merchant lowers price: `"TELL YOU WHAT I'M GOING TO DO--"`, `ZZ = max(1, int(V * (RND(15) + 5) * 0.01))`, `V = max(HB, V - ZZ)`.
   - If `Q >= V`: accepted at `V = Q` → `8400`.
   - Merchant counters: `"FOR YOU I'LL MAKE IT <V> OK?"` or `"WHAT DO YOU SAY TO <V>?"`.
   - If player presses `Y` → `8400`. Else `OC++`; if `OC < OL` loop to step 5, else `"YOU'RE WASTING MY TIME!"` + inflate price.
6. **Quantity Purchase (`8400..8430`):**
   - Prompt `"HOW MANY?"` → `Q`. Validate `Q <= O(X,5)` (`"DON'T HAVE THAT MANY!"`) and `Q * V <= O(17,1)` (`"NOT ENOUGH GOLD!"`).
   - Transfer stock: `O(X,1) += Q`, `O(17,1) -= Q * V`, `O(X,5) -= Q`. Return to City Menu.

### Selling & Haggling State Machine (`8700..8810`)

1. Prompt `"WANT TO SELL ANYTHING?"` (`Y` to continue).
2. Player chooses item `I` (`1..17`, must have `O(I,1) > 0`).
3. Merchant opens with `V = int(O(I,3) / (RND(3) + 2))` (20%–33% of base price).
4. Patience `OL = 5 + RND(5) + (V > 80 ? 10 : 0)`. Ceiling `HB = O(I,3) + 1`, `HC = 0`.
5. Loop (`8720`):
   - Merchant offers `"I'LL GIVE YOU <V> OK?"` or `"WILL YOU TAKE <V>?"`. If `Y` → `8800`.
   - Prompt `"HOW MUCH DO YOU WANT?"` → `J`. If `J == HB`, `HC++`, else `HC = 0`.
   - If `J <= V` → accepted at `V` → `8800`.
   - If `J > HB` or (`J == HB && HC == 2`) or `OL == 0`: `"YOU'RE WASTING MY TIME!"`, exit.
   - `HB = J`. Merchant raises offer: `ZZ = max(1, int(V * (RND(20) + 10) * 0.01))`, `V += ZZ`.
   - If `V < J` loop to step 5, else accepted at `V` → `8800`.
6. **Quantity Sale (`8800..8810`):** Prompt `"HOW MANY?"` → `Q` (`<= O(I,1)`), `O(17,1) += V * Q`, `O(I,1) -= Q`.

---

## 7. Encounters, Diplomacy & Combat (`7300..7960`, `6000..6050`)

### Encounter Setup (`7300..7340`)

Triggered when colliding with a wandering band (`Z ∈ 6..9`) or ambushed in a structure (`Z = 9, SU = 1`):
- Band size: `BM = RND(M + M/4) + int(EG / 10)` (initial size saved in `BI = BM`).
- Band stats: `BS = RND(10)` (speed), `BX = (EG/10 > 0) ? RND(EG/10) : 0` (experience), `SB = RND(10)` (strategy).
- If `Z < 8` (Pilgrims or Wizards): print `"THEY HAVE AN ESCORT!"`.
- Enemy weapon level per man: `IW = RND(8) + (EX > 2 ? 10 : 0)` (`1..8` early game, `11..18` once `EX > 2`).
  - Description: `< 6` = `"LIGHTLY ARMED"`, `6..14` = `"WELL ARMED"`, `>= 15` = `"HEAVILY ARMED"`.
- If not already surprised (`SU == 0`), prompt `"ATTACK, RUN OR BE FRIENDLY?"` (`A`, `R`, `F`):
  - **`A` (Attack):** 50% chance to surprise them (`SU = -1`), else `SU = 0` → Combat (`7470`).
  - **`R` (Run, `7800`):** Escape if `SP > BS` (original bug: `SP > B`) OR `RND(100) > 90` OR `FA == 1`. On escape: `"YOU GOT AWAY!"`, `EX++`, relocate bands. On failure: `"THEY CAUGHT YOU!"`, `SU = 1` (you are surprised!) → Combat.
  - **`F` (Friendly, `7900`):** If `RND(10) > CH`: `"THEY ATTACKED ANYWAY!"`, `SU = 1` → Combat. Else `BM = RND(BM)` join you (`7901`)!

### Combat Round (`7470..7510`)

1. Recalculate `WV` (`GOSUB 3030`) and `BW = BM * IW`.
2. Display table (`YOU` vs `THEM`: `MEN`, `WEAPONS`, `EXPERIENCE`) and rapidly cycle `LUCK` numbers `I = RND(100)`, `J = RND(100)` until keypress.
3. Apply surprise modifier: `I = I - SU * 10`, `J = J + SU * 10` (`SU = -1` gives you `+10` / them `-10`; `SU = +1` gives you `-10` / them `+10`).
4. Compute round power:
   - Your power: `myPower = WV + I + ST * 5 + EX * 5`. If `FA == 1` (Final Siege) and `O(1,1) == 0` (no Siege Tower): **`myPower = myPower / 5`**.
   - Their power: `enemyPower = BW + J + SB * 2 + BX * 2`.
5. Apply casualties (resolving BASIC `-1` booleans cleanly!):
   - If `enemyPower > myPower`:
     - Your losses: `RND(max(1, M / 10))`
     - Enemy losses: `RND(max(1, BM / 20)) - 1`
   - Else if `myPower > enemyPower`:
     - Your losses: `RND(max(1, M / 20)) - 1`
     - Enemy losses: `RND(max(1, BM / 10))`
   - Clamp `BM = max(0, BM)`. Check `M <= 0` → Game Over!
6. Display `SURVIVORS`:
   - If `BM == 0`: **Victory (`7950`)**!
     - If `FA == 1` → **Game Won (`9500`)**: `"YOU'VE CONQUERED THE FORCES OF EVIL! ALL HAIL THE VICTOR!!!!"`.
     - Else: `"YOU WON!"`, `"YOU MANAGED TO SALVAGE:"`, run loot routine with `BM = 2` (without adding men).
   - Else if `BM < BI / 4.0` AND `RND(100) > 50` AND `FA == 0`: remaining enemies **surrender and join you** (`7901`)!
   - Else prompt `"FIGHT, RUN OR TERMS?"` (`F`, `R`, `T`):
     - `F`: next round (`7470`).
     - `R`: attempt escape (`7800`).
     - `T` (Terms, `7820`): if `myPower * RND(10) * CH > enemyPower * RND(100)` AND `FA == 0` → `BM = RND(BM)` surrender and join you (`7901`); else `"THEY ATTACKED ANYWAY!"`, `SU = 1`.

### Joining & Loot (`7901..7930`)

- If joining: `"<BM> WILL JOIN YOU!"`, `M += BM`, `"THEY HAVE:"`.
- For each armor/weapon/ration item `I = 8..15`: 50% chance (`RND(100) > 50`) to gain `RND(BM)` units.
- Gold: 90% chance (`RND(100) <= 90`) to gain `int(RND(5) * ((EG / 10.0) + 1) * BM)` gold coins; 10% `"TOO BAD THEY HAD NO GOLD!"`.
- Increment `EX++`, wait for keypress (`"READY TO GO ON?"`), return to structure (`SF`) or map (`1330`).

---

## 8. Final Siege — Morlock's Tower (`6000..6050`, `9500`)

Triggered when stepping onto `(A=15, B=27)`:
1. Warnings:
   - If army strength `< 2400` (`WV < 2400`; original checked `TW < 2400`): `"YOUR ARMY IS NOT STRONG ENOUGH TO MAKE SUCCESS LIKELY!"`
   - If `O(1,1) == 0` (no Siege Tower): `"THE WALLS ARE TOO HIGH FOR YOU TO BESIEGE THE TOWER!"`
2. Prompt `"WANT TO ATTACK OR LEAVE?"` (`A` / `L`):
   - `L` (Leave — broken in original BASIC, fixed in default mode): 30% chance (`RND(100) > 70`) that `"A VOLLEY OF ARROWS FROM THE TOWER HAS KILLED <RND(M/10)> OF YOUR MEN!"`; step north (`A = A - 1`).
   - `A` (Attack): set `FA = 1`, `BM = RND(40) + 160` (`161..200` defenders), `IW = 20`, `BW = BM * 20` (note: line 6050 sets `BW=2000`, immediately overwritten by `BW = BM * IW` = `3220..4000` at line 7470!), `SU = 0`, enter Combat (`7470`).
   - Defeating all defenders triggers the Victory Ending (`9500`).
