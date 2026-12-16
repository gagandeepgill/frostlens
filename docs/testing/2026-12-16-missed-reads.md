# Missed reads keep themselves (16 Dec 2026)

Step 1 of the miss-loop plan (owner, 16 Dec 2026, "Go, as planned"; see [decisions](../decisions.md)). Before this, a read that missed rolled away with the other 200 unless the owner reported it in time. Now it stays until a log check (step 2, `tools/miss_sweep.py`) learns from it. Code: `SavedReads.cs` (`Miss`, `Pin`, `Move`), hooks in `LensTray.HandRead` and `Lens.Simulate`.

## Where

`%LOCALAPPDATA%\FrostLens\reads\misses\<same folder name as a saved read>\` with `frame.png` and `read.case`, newest 100 (oldest name out first). The rolling 200 in `reads\` never deletes a miss and never counts one. Each `read.case` gets one line per miss, as an `observed` line so an older build's replay runner still reads the case:

```
observed miss alt-not-saved Slot unclear. Reopen with I, retry Alt.
```

| Kind | When | Detail |
|---|---|---|
| `alt-not-saved` | Alt outcome Not saved | the Alt detail (Slot unclear, Rolls unclear, Item type unclear, Hold Alt until the tooltip appears, File unavailable) |
| `alt-partial` | Alt outcome Partial | the recheck reason |
| `shift-no-compare` | Shift or Shift + Alt found one or more cards but built no comparison | `cards <n>, types A / B, <reason>` as in the press log |
| `shift-character` | a plain Shift asked the linked character, and its late line was `not shown, …` or `priorities, <why>` | that outcome |
| `read-dropped` | the crop was taken, the answer not shown | why (key released, pointer moved, …) |
| `check-failed` | an error inside the check | exception type |

Not misses: a Shift with no card in view (Shift used in play), an Alt the player clicked through, an Alt away from the inventory, every I, and presses that never read (no crop; they stay log-only).

## Late misses

The character's answer comes after the read is handed over. `Pin` before the hand-over only marks the read, so it is written straight to `misses`. After, a move is queued behind the write on the same background task: the folder moves from `reads\` to `reads\misses\` and the line is appended once. The press log line written at the read still ends `crop <folder>`, so a reader looks in `misses\<folder>` first, then `reads\<folder>`.

## Tray and exit

- **Open saved reads / n of 200, m missed kept** (the part after the comma only when m > 0); the tooltip says misses are kept apart, newest 100.
- **Delete saved reads…** names both counts and deletes both; folders FrostLens did not write stay.
- Exit: `exit, N presses, R read, M missed`. Presses are all press lines (no reads included), reads are `<key> read N ms` lines (misses included), misses count every miss above, also one with no crop kept. `tools/press_report.py` sums them per build.

## Cost

Per miss only, nothing between presses and no extra capture. Classifying a read is a few string compares on the UI thread after the answer is shown; the pin itself only adds a line to a list under the writer's lock. A miss written at once costs the same as a saved read (one PNG + case, background task); a late miss adds one folder rename and one line append on the background task. Disk: at most 100 more crops, about 0.15 to 0.5 GB on top of the 200 (Shift crops are the large ones).

## Checks

`SavedReadsChecks.Misses` (in `Check.exe slots`, CI build job): the kinds and non-misses, a miss written to `misses`, a late pin moving the folder with one line, a pin racing the writer, a press without a crop pinning nothing, the 100 cap with the rolling 200 untouched, only `observed` lines added, tray and delete wording, delete clearing misses and keeping foreign folders, the exit line. `PressLogChecks` checks the exit line's press count against the lines the run wrote. `tests/test_press_report.py` checks the exit sum.
