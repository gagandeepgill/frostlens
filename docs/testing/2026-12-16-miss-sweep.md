# Miss sweep (16 Dec 2026)

Step 2 of the miss-loop plan (owner's "Go, as planned", 16 Dec 2026; see [decisions](../decisions.md)). `tools/miss_sweep.py` turns the press log and saved reads into a list of misses sorted by what to do about them, and into labelled replay cases, without the owner reporting or labelling anything. It runs on the PC with the game closed, at every install and when the owner says "check the log". There is no daily sweep.

```
python -I -B tools/miss_sweep.py                 # clones and builds the installed commit and main
python -I -B tools/miss_sweep.py --no-replay     # tally and owed checks only, no builds
```

It never starts, stops or restarts FrostLens and captures nothing, so the PC guard needs no change. It refuses with exit 3 while any `PathOfExile*` program runs (the deploy gate's own test).

## What it reads and writes

| | Where | Stays |
|---|---|---|
| reads | `%LOCALAPPDATA%\FrostLens\log\presses.1.log`, `presses.log` | read only |
| reads | `%LOCALAPPDATA%\FrostLens\reads\<read>\` and the pinned `reads\misses\<read>\` (step 1) | read only; never changed |
| writes | `Documents\FrostLensReplay\misses\<kind>\<read>\frame.png + read.case` | new folders only, never over one |
| writes | `Documents\FrostLensOwedChecks.txt` | seeded once, ticks added |
| writes | `%LOCALAPPDATA%\FrostLens\deploy\sweep-cases\` (copies of the misses and twins, replaced by each sweep), `sweep-<time>\` (replay output), `sweep-<time>-report.txt`, `miss-kinds.tsv` | PC only |

Never the parent `FrostLens` folder, so `profiles.gear` is not read. Nothing goes to the repo or to project files.

## Steps

1. **Misses**: an Alt read whose outcome is not Saved (not a click during the read, not an Alt away from the inventory), a Shift or Shift + Alt read with cards but no comparison (not `0, no card`), `read dropped`, `check failed`, and a plain Shift whose `Shift character` line says `not shown` or `priorities, <why>`. These match what step 1 pins. A pinned read whose log line has rolled away is still found, by its `observed miss <kind>` line.
2. **Kind**: key, slot or item type (a Shift with no comparison uses its cards' types, such as `bow/quiver`) and the reason without numbers, for example `alt-amulet-not-saved-slot-unclear`, `shift-bow-quiver-cards-different-item-types`. Kinds are remembered in `miss-kinds.tsv`; one no earlier sweep saw is marked `NEW`.
3. **Label from the owner's retry**: the next press of the same key on the same slot (or one of the cards' types) within 90 s (`--window`) that gave a clean answer. Alt gives `expect saved <slot>`; Shift and Shift + Alt give `expect panel shown`, `expect worn <side>` and `expect verdict <verdict>`. The label counts only when the retry's own saved read (its twin) passes with the same lines on main; otherwise it is shown as `suggested:` for a thread to judge from the picture. A plain Shift that missed only the character's answer is not replayed (the replay has no character).
4. **Replay** every miss with a saved read, and each twin, with `Check.exe replay` on the installed build's checkout and on main (`Projects\frostlens-deploy-<short>`, `build.sh test` only, the deploy gate's clean clones; or `--installed-checkout` and `--main-checkout`).
5. **Sort**:

| Status | Means | Next |
|---|---|---|
| still missing | main does not give the retry's answer | a fix thread, case first |
| fixed on main | the installed build missed it, main passes | install |
| not reproduced | passes on both: timing, pointer or live state | watch the kind's count |
| needs a label | no clean retry within the window | a thread labels it from the picture |
| label unconfirmed | the retry's read rolled away, or its own frame fails the label on main | a thread judges the suggested lines |
| character answer missing | the comparison showed, the character's answer didn't | the gate's character row |
| no saved read | the read rolled away or the press had no crop | counted only |

Confirmed labels (the first three statuses) are written as cases under `FrostLensReplay\misses\<kind>\`, so the deploy gate's replay runs them from then on. The gate's `check` runs the sweep itself (row `miss sweep`) with its two clean builds, before its replay, and judges these cases in its `miss cases` row ([deploy gate](2026-12-15-deploy-gate.md)).

## Owed checks

`Documents\FrostLensOwedChecks.txt`, one line per thing a fix asked to see in the log:

```
[ ] 2026-12-16 | I once, then Alt saves the new boots | ^Alt read \d+ ms slot boots, .*outcome Saved
[x] 2026-12-16 | character helper ready, and how long it took | ^character helper ready after \d+ ms | seen 2026-12-16 18:02:11.204: character helper ready after 2840 ms
```

The pattern is a regular expression over the log line after its time. A line is ticked by the first match logged on or after its date, and the match (without its crop name) is kept beside it. Seeded with today's four: Alt on the new boots, helper ready time, first Shift judged by the character, Shift + Alt on a spare bow. A thread adds a line when its fix needs one.

## Report

```
FrostLens miss sweep (2026-12-16 18:10)

Build f9fc721: 42 presses, 3 missed

Misses: 3 in 2 kinds (1 new)
  alt-boots-not-saved-slot-unclear  NEW: 2 (builds f9fc721)
    2026-12-16 18:01:00.000  still missing  [installed retry, main retry]  20261216-180100-000-alt
    ...
New miss cases (1): ...
Owed checks:
  [x] I once, then Alt saves the new boots  (...)
```

At most 8 misses are listed per kind; the rest are counted.

## Cost

Offline only, on the owner's word or at an install, with the game closed. Nothing runs in FrostLens. The two `build.sh test` builds are reused when the clean clones exist; replay time is about the deploy gate's per case, for the misses and twins only.

## Tests

`python -I -B tests/test_miss_sweep.py` (cloud and the Windows CI build job): a made-up log and saved reads, and two stand-in checkouts whose `Check.exe` answers `replay` from a table. Checks the sort, the twin rule, the window, a pinned read without its log line, never overwriting a case, remembered kinds, owed checks and their date, the game-open refusal, and the private report.
