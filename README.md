# Neon Reels — Slot Machine (Unity 6)

A complete, playable 3×3 slot machine built in **Unity 6.3 LTS (6000.3.10f1)** from the supplied art pack, following the reference GIF (`Assets/Art/Slot Machine/4tXlXs.gif`): three reels, three horizontal paylines, a lever on the right, a growing **progressive jackpot**, **free spins with a ×2 multiplier**, and a **double-or-nothing gamble** — wrapped in a glass-and-neon cabinet with fully code-generated UI, synthesised sound effects and a browser-ready WebGL build.

It is a **play-money** game: credits have no real-world value, there are no purchases and no server component.

![Main screen](Docs/screenshots/01_main_screen.png)

---

## Game Overview

| | |
|---|---|
| **Reels / rows** | 3 reels × 3 rows (9 independent weighted draws per spin) |
| **Paylines** | 3 horizontal lines (top, middle, bottom) — a line wins when all three reels show the same symbol |
| **Symbols** | Cherry (×2), Bell (×4), BAR (×4), Lucky Seven (×15) |
| **Bets** | 10 G / 50 G / 100 G per spin (covers all three lines) |
| **Starting credits** | 1,000 G (out-of-credits bailout: +500 G) |
| **Progressive jackpot** | Starts at 1,000 G, grows by 3 % of every paid bet, resets to 100 G when won |
| **Free spins** | 5 free spins at ×2 for three Bells on the middle line; retriggerable |
| **Return to player** | ≈ 95 % (see [RTP & odds](#rtp--odds)) |
| **Platforms** | WebGL (shipped in `Build/WebGL`), Windows/macOS/Linux Editor Play Mode |
| **Tests** | 37 EditMode unit tests, all passing |

### What is on screen

* **Left column** — Credits, Win (this spin), Jackpot pot + hint, and a compact *Line Payouts* legend.
* **Centre** — the cabinet: the "JACKPOT" arch, three reel windows with a glass sheen, the pull-down lever, coin tray ticker and the animated announcement banner (win / free spins / jackpot).
* **Right column** — Bet per spin (arrow steppers + 10G/50G/100G chips), the big gold **SPIN** button, Autoplay toggle, Gamble panel, Paytable, Sound and Reset.

| Spinning (blur + pulled lever) | Line win (payline capsule, row glows, coin burst) |
|---|---|
| ![Spinning](Docs/screenshots/02_spinning.png) | ![Line win](Docs/screenshots/03_line_win.png) |

---

## How to Run

### Option A — Play the WebGL build (no install)

The ready-to-host build lives in **`Build/WebGL`**.

![WebGL build running in Chrome](Docs/screenshots/10_webgl_chrome.png)

1. Serve the folder over HTTP. The build uses Unity's default **Brotli** compression, so the server must send `Content-Encoding: br` for the `*.br` files. The repo ships a tiny helper that does exactly that:

   ```bash
   python Tools/serve_webgl.py            # http://localhost:8000
   # or a custom port:
   python Tools/serve_webgl.py 9000
   ```

   Then open **<http://localhost:8000>** in Chrome, Edge, Firefox or Safari (WebGL 2 required).

   > Why not `python -m http.server`? It does not add the `Content-Encoding: br` header, so the browser refuses to decode `WebGL.framework.js.br` and the page shows an error. Any production static host that serves pre-compressed files correctly (GitHub Pages, Netlify, Cloudflare Pages, nginx with `brotli_static on`) works without the helper. If you deploy somewhere that cannot send those headers, rebuild with *Player Settings → Publishing Settings → Compression Format = Disabled* (larger download, works everywhere).

2. Click the game once so the canvas has keyboard focus, then use the mouse or the keyboard:

   | Input | Action |
   |---|---|
   | **SPIN** button / `Space` / `Enter` / `Numpad Enter` | Start a spin (or a free spin while free spins remain) |
   | `Esc` | Close the open popup (Paytable, Reset, Gamble, Bailout) |
   | `P` | Open the Paytable |
   | Click lever, chips, steppers, toggles | Mouse / touch equivalents of every control |

### Option B — Open the project in Unity

1. Install **Unity 6000.3.10f1** (Unity 6.3 LTS) with *WebGL Build Support* for your OS.
2. In Unity Hub choose **Add → Add project from disk** and pick the repository root.
3. Open `Assets/Scenes/Main.unity` and press **Play**.
4. Recommended Game view aspect: **16:9** (the canvas scales cleanly to 16:10, 21:9 and mobile landscape too — see [Canvas scaling](#canvas-scaling)).

### Rebuilding from source

| Menu item | What it does |
|---|---|
| **Slot Game ▸ Rebuild Main Scene** | Regenerates `Assets/Config/SlotGameConfig.asset`, `Assets/Prefabs/*.prefab`, `Assets/Animations/BannerPop.anim` and the whole of `Assets/Scenes/Main.unity` from code (`Assets/Editor/SlotGameSceneBuilder*.cs`). |
| **Slot Game ▸ Build WebGL** | Rebuilds `Build/WebGL` with the custom full-window web page in `Assets/WebGLTemplates/SlotGame/`. |

The scene is deliberately **built by code** instead of hand-edited YAML: every position, colour, font size and wiring in `Main.unity` is reproducible, reviewable in C# and regenerable after tweaking the art.

### Running the tests

* **In the Editor:** *Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All* (37 tests).
* **From a terminal with the Unity CLI:**

  ```bash
  unity command test run --project-path "<repo>" --mode editor --timeout 300 --save true
  ```

---

## Game Rules & Paytable

A spin draws each of the nine cells independently from a weighted table. A **horizontal line of three identical symbols** pays:

| Symbol | Weight | Chance per cell | Line payout (× bet) | Special on the middle line |
|---|---:|---:|---:|---|
| 🍒 Cherry | 36 | 36 % | **×2** | — |
| 🔔 Bell | 24 | 24 % | **×4** | **3 Bells award 5 free spins** (the line still pays) |
| 🎰 BAR | 30 | 30 % | **×4** | — |
| 7️⃣ Lucky Seven | 10 | 10 % | **×15** | **3 Sevens win the whole jackpot** (replaces ×15, never multiplied) |

All three lines pay independently, so a single spin can win on 0, 1, 2 or 3 lines. The bet applies to every line (there is no separate line-bet selector), so a single Bell line at a 50 G bet returns 200 G.

### Bonus features

| Feature | Rule |
|---|---|
| **Progressive jackpot** | Pot starts at 1,000 G (seed). Every **paid** spin adds 3 % of the bet to the pot. Three Sevens on the middle line pay `floor(pot)` G, are never multiplied by free spins, cannot be gambled and restart the pot at 100 G. |
| **Free spins** | Three Bells on the middle line award **5 free spins**. Free spins cost nothing, keep the bet that triggered them, pay **×2** on every line win and play automatically. Three Bells during free spins **retrigger +5**. The bet and gamble are locked while the feature runs. The jackpot is *not* doubled. |
| **Gamble — double or nothing** | After any non-jackpot win, press **GAMBLE ×2** to stake the win on a **50/50** chance to double it. Up to **3 rounds** per win. Losing takes the win back. Disabled during free spins, after a jackpot, and when a win is already at round 3. |
| **Autoplay** | Toggles continuous spins at the current bet. Stops automatically on a jackpot, when a popup needs attention, or when credits drop below the minimum bet. |
| **Out-of-credits bailout** | When credits are below the minimum bet (10 G) and no free spins remain, a dialog offers **+500 G** so the game can never dead-end. |
| **Bail-safe bet fallback** | If the balance is below the selected bet, the game drops to the highest affordable bet (e.g. 50 G → 10 G) instead of blocking the spin. |
| **Paytable popup** (button or `P`) | Full rules, payouts, bonus descriptions and the play-money disclaimer. |
| **Reset** with confirmation | Restores 1,000 credits, a 1,000 G jackpot and a 10 G bet only after pressing **YES**. |
| **Sound toggle** | 14 synthesised effects (reels, lever, clicks, wins, jackpot, free spins, gamble, bailout, coins) with independent volume; the on/off choice is remembered. |
| **Persistence** | Credits, jackpot pot (stored as an invariant-culture double so the slow 3 % growth is never rounded away), selected bet and sound preference are saved through `PlayerPrefs` (browser IndexedDB in WebGL). Free spins and an uncommitted win are intentionally not persisted. |

| Free spins banner | Jackpot celebration |
|---|---|
| ![Free spins](Docs/screenshots/04_free_spins.png) | ![Jackpot](Docs/screenshots/05_jackpot.png) |

| Paytable popup | Gamble confirmation |
|---|---|
| ![Paytable](Docs/screenshots/06_paytable.png) | ![Gamble](Docs/screenshots/07_gamble_confirm.png) |

| Reset confirmation | Autoplay running |
|---|---|
| ![Reset](Docs/screenshots/08_reset_confirm.png) | ![Autoplay](Docs/screenshots/09_autoplay.png) |

### RTP & odds

Because every cell is an independent draw, the expected line payout has a closed form:

* One line matches with probability `pCherry³ + pBell³ + pBAR³ + pSeven³ = 0.36³ + 0.24³ + 0.30³ + 0.10³ = 0.068608`.
* Expected line return per 1 G bet: `0.36³×2 + 0.24³×4 + 0.30³×4 + 0.10³×15 = 0.298208 G`.
* Three lines ⇒ **89.46 %** from regular line pays.
* Free spins: 5 free spins at ×2 triggered by `0.24³ = 1.3824 %` of spins (plus retriggers) add ≈ **10.0 %**.
* Jackpot: 3 % of each paid bet funds the pot (plus the seeded 1,000 → 100 reset cycle) and pays out ≈ **3–4 %**.

`Tools/rtp_simulation.py` is an independent Python re-implementation of the same rules used to tune these numbers. A 1,000,000-paid-spin run per bet option (`--seed 2026`):

| Bet per spin | Base-game line pays | Free-spin line pays | Progressive jackpot | **Total RTP** | Avg win per paid spin |
|---:|---:|---:|---:|---:|---:|
| 10 G | 79.85 % | 11.59 % | 4.11 % | **95.55 %** | 9.55 G |
| 50 G | 79.85 % | 11.59 % | 3.22 % | **94.66 %** | 47.33 G |
| 100 G | 79.85 % | 11.59 % | 3.11 % | **94.55 %** | 94.55 G |

Hit rates from the same run (identical across bets because the same seed draws the same grids):

| Metric | Value |
|---|---|
| Paid base spins that paid something | **24.22 %** (1 in 4.13) |
| Free-spin awards per 100 paid spins (incl. retriggers) | **1.46** (≈ 1 in 68) |
| Free spins played per paid spin | 0.073 (≈ 5.0 per award) |
| Jackpot wins | **110.3 per 100,000 paid spins** (≈ 1 in 907) |
| Free-spin RTP contribution over 1M paid spins | +11.59 % (free spins are where the ×2 multiplier lives) |

Reading the numbers:

* **Hit rate ≈ 24 %** — roughly one paying spin in four, which keeps the game lively without trivialising wins.
* **Free spins are rare but meaningful:** about 1.5 free-spin awards per 100 paid spins, each worth ≈ 5 free spins on average after retriggers, adding ≈ 11.6 percentage points of RTP.
* **Jackpot ≈ once per 900–1,000 paid spins.** The pot grows by 3 % of every paid bet and restarts at 100 G, so a bigger bet makes the pot (and therefore the average jackpot payout) larger; as a share of the stake this slightly *lowers* RTP at higher bets, from **95.55 %** at 10 G to **94.55 %** at 100 G. The 1,000 G seed is relatively more generous at the lowest bet.
* **Systems that do not change RTP by design:** the gamble is a fair 50/50 (EV-neutral, capped at 3 rounds), the bailout only adds a fixed 500 G after the player is already broke, and autoplay uses the same paid spins.

> Reproduce with `python Tools/rtp_simulation.py 1000000 --bet 10 --seed 2026` (numbers move by a few tenths of a percent with a different seed — that is normal sampling noise, not a different paytable).

---

## Thought Process & Approach

### 1. Reading the reference and the art pack

The supplied GIF shows a fixed 3×3 cabinet with a "JACKPOT" arch, three glass windows, a red-knob lever on the right, credits at the top-left and a vertical menu on the right. Its reel motion is a choppy jump-cut rather than a real spin, so the brief's "smooth, realistic spin" was the first thing to improve.

The art pack is a stack of full-canvas layers. I measured their bounding boxes and alpha openings to reconstruct the exact draw order:

1. `slot-machine1` (base cabinet) behind `bg_gradient` + dots,
2. two glass strips (`slot-machine5`) marking the reel windows,
3. our **reel viewports**, placed exactly over the openings (`x = 229 / 359 / 489`, `y = 246`, `108 × 210` art pixels = three 70 px row cells, centred on the paylines at art `y = 291 / 351 / 411`). Every row cell carries its own `RectMask2D` and each symbol is drawn at 70 px inside that cell, so a symbol is clipped to its own row and can never draw over a neighbour while the strip scrolls,
4. payline capsules and row glows,
5. `slot-machine4` (bezel with holes) and the `slot_machine_Middle_box` tray panel,
6. the lever (`slot-machine2` up / `slot-machine3` pulled down) clipped by a `RectMask2D` on the cabinet root so it disappears naturally behind the machine's base.

The entire cabinet sits in a 1920×1080 "Stage" at scale 1.68 (art 816×624 → 1370×1048), which puts the cabinet at almost exactly the reference framing.

### 2. Architecture — a testable core, a thin Unity shell

```
SlotGameController (MonoBehaviour: timing, coroutines, persistence, keyboard)
├── SlotGameSession  (pure C#: credits, pot, free spins, gamble, bailout)
│   └── SpinEvaluator, WeightedSymbolPicker, SymbolGrid, SlotConfig
├── ReelView ×3      (spinning, easing, landing, glow, blur)
├── LeverView        (pull / release tween, crossfade between two art poses)
├── FxController     (banner, coin/sparkle pools, payline bars, cabinet shake)
├── AudioManager     (pooled AudioSources, looping reels, mute)
└── HudView / PopupManager (labels, buttons, dialogs)
```

The rules live in `Assets/Scripts/Core` with **no UnityEngine dependency except the ScriptableObject config**, so they are unit-tested in milliseconds. The view layer never computes a payout; it only asks the session what happened.

Two design choices in the core are worth calling out:

* **Two-phase spins.** `BeginSpin(rng)` validates the spin, takes the stake (or a free spin), adds the jackpot contribution, draws the grid and evaluates it, but **does not credit the win yet**. The controller animates the reels, then calls `CommitPendingWin()` to credit credits, start free spins, reset the pot on a jackpot and arm the gamble. This keeps the accounting atomic (no double-pay on a re-entrant click) while letting the UI lag behind the animation — and every intermediate state is testable.
* **Single source of truth for numbers.** All weights, payouts, bet options, jackpot parameters and free-spin/gamble settings live in `SlotConfig` (`Assets/Config/SlotGameConfig.asset`), validated at construction. Changing a weight in the Inspector does not require touching code.

### 3. Fairness & RNG

Outcomes must be unpredictable and statistically exact:

* Each of the nine cells is drawn **independently** by `WeightedSymbolPicker`: one uniform integer roll in `[0, totalWeight)` is mapped onto the cumulative weight table, so a symbol is chosen with probability exactly `weight / totalWeight` (no floating-point accumulation error).
* The roll comes from `CryptoRandomSource`, which reads the operating system's cryptographic RNG (`RandomNumberGenerator.Fill`), keeps 53 bits for a double, and uses **rejection sampling** for integers so modulo bias is impossible. If a restricted platform denies OS randomness, it transparently falls back to a seeded `SystemRandomSource` — the game keeps running instead of crashing.
* There is no re-spin, near-miss logic or outcome correction anywhere: every grid the player sees is the grid that was evaluated.

### 4. Tuning the math

I wrote `Tools/rtp_simulation.py` first and used it to choose weights and payouts. Starting from a simple 30/25/25/10 split the RTP was too high, and simply lowering payouts made wins feel mean. The shipped table (36/24/30/10) gives a ~95 % RTP built from ~89.5 % base line pays + ~10 % free spins + ~3–4 % jackpot, with a 24 % hit rate and a jackpot roughly every thousand paid spins. The simulation was also used to confirm that the free-spin retrigger loop always terminates (expected free spins per award is finite) and that the gamble is EV-neutral.

### 5. Making it feel like a slot machine

* **Reels.** Each reel is a strip of 70 px row cells, every cell masked by its own `RectMask2D`, so one row always shows exactly one symbol — nothing can overlap, at rest or mid-spin. Each reel accelerates, cruises at constant speed, then decelerates and lands with a small overshoot, using a different duration per reel (about 0.75 s → 1.15 s → 1.55 s from left to right) so they stop one after another. A soft motion-blur overlay fades in at speed and out at landing, reel ticks play as symbols pass, and a heavier "clunk" plays as each reel stops.
* **Lever.** Pressing SPIN tweens the lever down in 0.15 s, holds, then releases over 0.36 s while crossfading between the two provided poses; the same lever also responds to a drag-free click (the button is the primary input on touch devices).
* **Wins.** Winning rows light up simultaneously with (a) a golden capsule payline bar pulsing across the whole reel area, (b) radial row glows behind the symbols, (c) a floating banner whose text scales in/out (`BannerPop.anim` + a small pop script), (d) a physics-lite coin fountain from the payout tray, and (e) a short cabinet shake for big wins and the jackpot. Strictly pooled particles (no per-win instantiation).
* **Banner system.** One banner root with four styles — *Win*, *Big Win*, *Free Spins* (cyan), *Jackpot* (gold with heavy coin fountain + shake) — each with a custom-generated dark-indigo ribbon with a glowing gold rim so white/gold text stays readable over the bright reels.
* **Sound.** All 14 effects are synthesised from scratch by `Tools/generate_audio.py` (sine/FM bell tones, filtered-noise reel whirr, coin clinks, fanfare arpeggio, etc.), so there are no licensing questions. `AudioManager` pools sources, loops the reel whirr while reels spin, and persists the mute toggle.
* **HUD polish.** Numbers ease toward their targets (credits, win, jackpot), the SPIN button pulses subtly when ready, its label shrinks when it becomes "FREE SPIN", the bet panel explains when the bet is locked during free spins, and the status ticker always explains in plain language what just happened.

### 6. Canvas scaling

The game is authored against a 1920×1080 reference. `CanvasScaler` uses **Expand** mode (so the canvas is never smaller than 1920×1080 in either axis), the background and vignette stretch to the full canvas, and everything else lives under a centred 1920×1080 `Stage` root. On 16:10 or 21:9 windows the extra space is filled with the same indigo dotted backdrop, and on 16:9 nothing is cropped. This fixed the 16:10 Game-view clipping found early in development.

### 7. Building the scene from code

Hand-wiring ~250 UI objects and sprite references in YAML is error-prone, so the entire scene is produced by `SlotGameSceneBuilder` (split into core/canvas/HUD partial classes) plus `UiKit` helpers. It imports and configures textures (9-slice borders, full-rect sprites), creates the config asset, prefabs (`Reel`, `CoinFx`, `SparkleFx`) and the `BannerPop` animation clip, then assembles the canvas hierarchy and injects every serialized reference. The result is saved to `Assets/Scenes/Main.unity` and registered in Build Settings. A rebuild is one menu click and the diff is simply the regenerated scene.

### 8. Testing & verification

* **37 EditMode tests** (`Assets/Tests/EditMode`) cover: weighted picker distribution and edge weights, RNG determinism, grid indexing, payline evaluation (all symbols, multiple lines, jackpot vs. regular Seven line, free-spin multiplier, no jackpot multiplication in free spins), session lifecycle (betting, two-phase commit, insufficient credits, bet fallback, free-spin award/retrigger/termination, jackpot payout/reset, gamble win/loss/limits, bailout, save/restore), and payout math.
* **Play Mode walkthrough** with scripted RNG injection: first spin, line win, free-spin trigger and auto-play, jackpot, gamble win, bailout, reset, every popup button, sound toggle, bet steppers, keyboard Space/Escape and autoplay — each checked by screenshot and by asserting game state.
* **WebGL smoke test** in headless Chrome (driven over the DevTools Protocol): served with `Tools/serve_webgl.py`, loaded in ~2 s at full-window 16:9, mouse click on **SPIN** produced a real +20 G Cherry win on the payline, the **Paytable** opened on click and closed with `Esc`, `Space` triggered another spin, and after a full page reload the saved credits and jackpot pot were restored from IndexedDB (e.g. 1,000 G and pot 1000.6) — no console errors or exceptions.

---

## Project Structure

```
Assets/
├── Animations/            BannerPop.anim (legacy scale-pop clip)
├── Art/Slot Machine/      provided layers, symbols, background, reference GIF
├── Config/                SlotGameConfig.asset (all tunables)
├── Editor/
│   ├── BuildScript.cs             menu: Build WebGL
│   ├── SlotGameSceneBuilder*.cs   generator for config, prefabs, animation, scene
│   └── UiKit.cs                   UGUI factory + palette helpers
├── Prefabs/               Reel.prefab, CoinFx.prefab, SparkleFx.prefab
├── Scenes/                Main.unity (generated)
├── Scripts/
│   ├── Core/              pure C# rules: session, evaluator, picker, RNG, config
│   ├── Game/              SlotGameController, ReelView, LeverView, FxController
│   ├── Audio/             AudioManager
│   └── UI/                HudView, PopupManager, UiButtonFx
├── Sounds/                14 synthesised WAV effects
├── Tests/EditMode/        37 unit tests
├── UI/Sprites/Provided/   original button sheets, popup, middle box
├── UI/Sprites/Generated/  generated glass panels, pills, glow, coin, sparkle, ribbon…
└── WebGLTemplates/SlotGame/  custom full-window web page template
Build/WebGL/               ready-to-serve WebGL build (index.html + Build/*.br + loader)
Docs/screenshots/          images used in this README
Tools/
├── generate_audio.py      synthesises all SFX
├── generate_ui_sprites.py generates panels, pills, coin, sparkle, ribbon, blur…
├── slice_provided_buttons.py crops the provided button sheets into sprite states
├── rtp_simulation.py      independent Monte Carlo check of RTP and hit rates
└── serve_webgl.py         local web server with correct Brotli/MIME headers
```

---

## Notes & Limitations

* **Play money only.** No purchases, cash-out, accounts, or server-side validation; everything runs in the client and persistence is per browser/device (WebGL IndexedDB) or per OS user (Editor `PlayerPrefs`).
* **Persistence scope.** Credits, jackpot pot, bet index and sound preference persist. Free spins in progress and an uncommitted win are not saved (reloading mid-feature simply returns to the base game at the saved balance). Reset intentionally wipes saved progress.
* **Gamble EV.** The gamble is a fair 50/50, so it adds excitement and agency without changing RTP; it is capped at 3 rounds and excluded for jackpots.
* **WebGL hosting.** See *How to Run*: the Brotli build needs `Content-Encoding: br` (the bundled helper or a host that does this); otherwise rebuild with compression disabled.
* **Mobile.** The layout is UGUI-based and scales to landscape phones, but there are no dedicated portrait layouts; the custom web page asks for landscape-friendly 16:9 space and WebGL 2 is required.
* **Originality.** All code, UI sprites, the banner ribbon and all sound effects were created for this task. The cabinet, symbols, background, popup frame and button artwork are the assets supplied with the brief.

---

## Credits

* **Art:** supplied slot-machine pack (`Assets/Art/Slot Machine`, `Assets/UI/Sprites/Provided`) and reference GIF.
* **Code, generated sprites, synthesised audio, tools, README:** written for this submission.
* **Engine:** Unity 6000.3.10f1, URP 2D, Input System, UGUI (legacy `Text` with Unity's built-in LegacyRuntime font).
