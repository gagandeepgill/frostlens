# Clip replay: Check.exe replay, 15 Dec 2026

`Check.exe replay <folder>` drives the whole `Lens` (key and pointer mock in `Reader.cs`, `TestTick`) over saved game frames, one fresh press per step, with a throwaway profile and real Windows OCR. It prints one line per case and the totals, and exits 0 only when no case is WRONG or broken. Code: `ReplayChecks.cs`. It is the reliability plan's regression gate: a fault seen in play becomes a case before its fix, and the deploy check runs every case.

**Frames and cases are private.** They are the owner's play. On the PC they live in `Documents\FrostLensReplay` (outside every checkout); in cloud threads, in project files. Never commit a frame, crop or case file that came from play. The focused run's self-check uses one generated frame only.

## Running it

- PC, game closed or open (the PC guard allows it: it reads files only, captures nothing and uses its own temporary profile): `bash build.sh test && ./bin/Check.exe replay ~/Documents/FrostLensReplay`.
- Cloud (Linux): `apt-get install -y mono-devel xvfb`, then `bash tools/replay_cloud.sh <folder>`. It builds the app with mono and a stand-in for the Windows OCR half of `Reader.cs` (the inventory heading always reads "Inventory", every other read finds no text). Only `checked` and `pending` are judged; the OCR fields are reported as skipped, and a case with nothing left to judge says `skipped`. Where a case expects an Alt save, the cloud run stands in for it with a sample item of that slot, so the slot is saved and later steps can flag it.
- `REPLAY_VERBOSE=1` prints every step's answers, not only for failures.

## Generated 1920 x 1080 cards

All live frames so far are at 2560 wide. `Check.exe replay-cards <folder>` (code: `ReplayCards.cs`) draws 26 frames at 1920 x 1080 and writes a case beside each, then replays them: I on the open panel, Alt on each of the ten slots, Alt 2 px inside the corners of the amulet, Ring 1 and Ring 2 hover squares, the game's key hint box over a neighbour (Alt, and I with the pointer on body armour), a spare in the backpack, the three Shift pairs and a one-card Shift, and a bow card about 970 px wide (at 2560) on Alt and Shift. Geometry is the measured 2560 layout scaled the way the game scales its UI: right edge anchored, by client height. Names and rolls are invented, so these frames hold no play and may be generated anywhere; they are still never committed (the folder is made at run time).

- Cloud: `bash tools/replay_cloud.sh --cards <empty folder>`.
- CI: the `ocr` job runs `Check.exe replay-cards` with real OCR, **report only** (`continue-on-error`) while the two wide bow cases are WRONG (amulet, Ring 2 and boots flagged: the card width fix). Drop `continue-on-error` once that fix and the I and Alt fix are merged.
- The 43 clip cases also have private 1080 mirrors (resampled clip frames) in project files under `frostlens-reliability/replay-1080/`.

## Proof it catches a real fault

Seed case `i-alt-clip1-body-flags-ring2` (clip 1: I, Alt on ring 2, Alt on body armour with the game's key hint box over ring 2, I): with `Inventory.cs` from 8f84e45 (before PR 74) the cloud run says `WRONG ... pending: expected none, got ring2` on both later steps; on main 5ad67cb it passes. Seed cases (10, from the live-check frames) are in project files under `frostlens-reliability/replay/seed/`.

## Files

- One case per file, extension `.case`, plain UTF-8 text. Any folder depth under the replay folder; the runner finds every `*.case` below it, in name order.
- Name it `<area>-<what>.case`, for example `alt-amulet-after-clean-i.case`, `shift-gloves-pair.case`. Areas: `i`, `alt`, `shift`, `detail`, `import`, `startup`.
- Frame paths are relative to the case file's own folder. Frames are PNG, full game client frames (clip frames are 2560 x 1372; that is fine, the frame size is the game size).
- `#` starts a comment line. Blank lines are ignored. Fields are separated by spaces or tabs.

## Lines

```
# clip 1 0:10: Alt on the amulet after a clean I (#16 false recheck)
source clip1 0:10
build 1
step I    clip1_7.png   2300 900
expect checked 10
expect pending none
step Alt  clip1_10.png  2268 308
expect saved amulet
expect pending none
```

- `source <text>`: where the frame came from (clip and time). Optional, printed with failures.
- `stamp <commit>`: the FrostLens build that made the frame or the saved read. Optional, printed.
- `build <n>`: which default build the throwaway profile selects, 1 to 4 (1 Ice Shot Early, 2 midgame, 3 hybrid, 4 crit). Optional, default 1.
- `step <gesture> <frame> <x> <y> [game <w> <h> at <left> <top>]`
  - gesture: `I`, `Alt`, `Shift` or `Detail` (Shift + Alt).
  - `x y`: the pointer hot spot in frame pixels (the tip of the game's magenta crystal: its top-left point). `auto auto` lets the runner take the top-left magenta pixel in the right half of the frame, but magenta item icons (runes, gems) fool it: give real numbers.
  - The optional tail is for crops (the "Keep my last 20 reads" tick saves only the press's own crop): the frame is a crop whose top-left sits at `left top` inside a game client of `w x h`. The runner pastes it onto a black client of that size. `x y` are then client coordinates.
  - Each step is one fresh press: a neutral sample, the key down, the usual delay, one capture, wait for the read (5 s cap), check the expect lines, then release.
  - Steps share one FrostLens and one profile, in order. Each case starts from an empty throwaway profile, so give an earlier `step I` (and `step Alt` saves) when the answer depends on them.
- `seed <slot>[,<slot>...]` or `seed all`: no key press. Saves a sample item in each slot as if Alt had saved it (`Build.Inspect`), and takes the slot's icon from the last I or Alt as its baseline. Use it after a clean I, so that later steps can flag those slots. Works the same in the cloud and on the PC. The sample items are not the real gear, so don't use `seed` in a Shift case whose verdict depends on the saved item.
- `expect <field> <value>`: checked after the step above it. A step with no expect lines only sets up state.
- `observed <field> <value...>`: what FrostLens said when the read was made live (the saved reads tick writes these: `slot`, `item`, `outcome`, `pending`, `status`, `verdict`, `worn`). The runner never checks them and never treats them as truth; it prints them beside the replay's own answer so a person can label the case.
- A case with no `expect` line at all is **unlabelled**: it runs, its answers are printed, and it is counted as `unlabelled`, never as a pass. To label a saved read, copy its folder and add `expect` lines.

### Saved reads (tray tick)

One folder per read, `<yyyyMMdd-HHmmss-fff>-<gesture>\` holding `frame.png` and `read.case` side by side. Copying the folder anywhere under the replay folder makes it a case. `read.case` looks like:

```
source saved read 2026-12-15 16:02:11.384
stamp 3d97e94
build 1
step Alt frame.png 2268 308 game 2560 1369 at 1774 0
observed slot amulet
observed outcome Not saved
observed pending boots,ring2
observed status Slot unclear. Reopen with I, retry Alt.
```

## Expect fields

Slot names: `quiver helmet body gloves boots belt amulet ring1 ring2 bow` (`ring1` is the left ring, `ring2` the right).

| field | values | meaning |
|---|---|---|
| `checked` | `0`-`10` or `none` | I summary "N/10 slots checked"; `none` = "Inventory not visible" |
| `saved` | `<slot>`, `<slot> partial`, `<slot> any`, `none` | which worn slot's saved entry this step changed: a full save, a partial save, either, or nothing |
| `pending` | `none` or slots joined by commas, no spaces (`amulet,ring2`) | the exact recheck set after the step. Only a saved slot can be pending, so a false-recheck case must save that slot in an earlier step (`seed` or `step Alt`) |
| `read` | `yes`, `no` | Alt or Shift read a card at all |
| `panel` | `shown`, `none` | Shift / Detail comparison panel shown |
| `verdict` | `replace`, `keep`, `check`, `none` | the panel's banner (`check` = "check first") |
| `worn` | `left`, `right`, `unknown` | which Shift card FrostLens took as the worn one |
| `hint` | `one-card`, `held`, `none` | the Shift hint shown instead of a panel |

## Results

Each expect line gets one result; the case gets the worst of its lines.

- **pass**: FrostLens gave the expected answer.
- **retry**: FrostLens declined honestly where the case expects an answer: nothing saved ("Not saved", no card read), no panel, a one-card hint, verdict `check` or worn `unknown` where a side was expected, fewer slots checked than expected, "Inventory not visible". The owner would press again. Tracked as the retry rate.
- **WRONG**: FrostLens claimed something false: saved a different slot, saved where `none` was expected, a `pending` set with an extra slot (false recheck) or a missing one (missed change), more slots checked than expected, opposite verdict, the worn side swapped, a panel where `none` was expected.
- **broken**: the case could not run (bad line, missing frame). Counts like WRONG for the exit code.

Output: one line per case (`pass`, `retry`, `WRONG`, `broken`, `unlabelled`, `skipped` + case name and source), then under it each differing field with expected and actual, and each step's answers when the case did not pass; then totals: `cases N  pass P  retry R  WRONG W  broken B  unlabelled U  retry rate R/(P+R+W)`. Exit code 0 only with zero WRONG and zero broken.

## Not in v1

Key timing (holds shorter than the delay, slides while held, Alt-Tab), start-up and PoB import are not frame cases. Write those as findings with the steps to reproduce; if one needs a new step kind, tell the replay thread and it will add one.
