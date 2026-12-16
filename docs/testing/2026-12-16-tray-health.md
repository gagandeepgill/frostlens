# Tray health line and amber icon (16 Dec 2026)

Step 4 of the miss-loop plan. The owner chose **Go, as mocked** on 16 Dec 2026 ([decision](../decisions.md)). The rules live in `Health.cs` (pure: facts in, rows and level out); `LensTray.cs` fills the facts and paints the menu; `Lens.cs` has three hooks (start read, a dirty flag after a save, the helper's warm answer).

## What the menu shows

| Row | Grey (fine) | Amber (needs you) |
| --- | --- | --- |
| First line | `FrostLens / Ready`, green dot | `FrostLens / N things need you`, amber dot |
| Status line | as before | replaced by `Off: Shift, I / tick them below` or `Paused / untick Pause all item checks below` |
| Gear line | `Gear saved: 10 of 10 · 1 partial` | `… / Hold Alt again: boots, quiver` (waiting first, then never saved; `Hold Alt on:` when nothing is waiting) or `Gear file unavailable` |
| PoB line | `PoB: LabelDE · Deadeye 71 · saved …` | `PoB: not linked / link your character below`, `… not found`, `… could not be read`, `… newer passive tree` |
| Helper row | hidden | `Character helper did not start / restart FrostLens` |
| Last session | `Last session: 42 presses, 3 missed` (`kept` while misses are kept), `closed cleanly` (older exit line), `did not close cleanly` | never amber |

The tray icon is the whole snowflake disc in amber while anything needs you, and its hover is `FrostLens • Needs you: <first problem>` (63-character limit). Never amber: character age, partial saves, kept misses, an unclean last close, display ticks, custom builds (a custom build has no gear or PoB rows; a check turned off still counts).

Pop-ups, once per problem per run, only for faults that happen by themselves: the gear file (the existing pop-ups), the linked character file (not found, unreadable, newer tree) and the helper not getting ready. Never for a tick, a pause or a slot waiting for Alt.

An amber row is an enabled menu item with no action: a disabled item draws its text and image grey.

## When it runs and what it costs

No timer, no capture, nothing during a hold. Health is computed at start, when the menu opens, on a tray tick click, on a build switch or unlink, and after events FrostLens already has (a gear save after a read, a PoB save picked up when the game returns to the front, the helper's warm answer). Those set a flag; the existing 15/65 ms tick applies it only when no key is held and no read runs.

| Work | When | Cloud (mono, Linux) | Windows CI | Owner's PC |
| --- | --- | --- | --- | --- |
| Read the last 64 KB of a 1 MB `presses.log` | once at start | 0.94 to 1.50 ms | `Check.exe slots` prints it | not measured |
| Rules (`Health.Of`) | each refresh | 0.06 µs | printed | — |
| Refresh with the real menu (rules, rows, hover; icon unchanged) | each refresh, including each menu open | 0.023 ms | printed | not measured |
| Icon swap (draw a 32 px icon) | only when the level changes | 0.07 ms | printed | — |

The Windows CI runner is the Windows number; nothing here is measured on the owner's PC. A menu open already reads the linked XML again (`CheckPob`) and counts saved reads; the health refresh adds the row above to that. Memory: two 16 px dot bitmaps and one icon, kept for the run.

## Checks

`HealthChecks.cs`, run by `Check.exe slots`: every state in the mock, the order and count of problems, hover text, pop-up wording and once-per-run, the last-session row (clean, older exit line, unclean, 1 MB tail, cut first line), the gear line's Alt ask, and the real tray menu built in test mode (verdict line, amber rows enabled with the amber colour, status row replaced, helper row, icon amber pixel, icon swapped only on a level change, a pending refresh applied by a free tick).

## On the PC after install (game closed)

1. Open the tray menu: the first line says Ready or names what needs you; with the owner's save every Ice Shot slot should be saved (a slot that can never be saved fully would keep the icon amber; partial does not count). Check against the deploy gate's backup copy of the save before install.
2. Look at the menu in the light Windows theme and the icon at 100% and 150% scale (16 and 24 px). Amber text must be readable; the dot must sit in the tick gutter.
3. Untick **Compare visible items on Shift**: the icon turns amber and hover says `Needs you: Off: Shift`. Tick it back: blue again.
4. `Last session:` matches the press log's last `exit, …` line.

If Windows keeps the icon in the hidden overflow, drag it onto the taskbar once; only the owner can do that.
