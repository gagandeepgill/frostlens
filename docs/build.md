# Build and validation

Part of the [FrostLens player guide](../README.md#guides).

## Build and validation

From Git Bash on x64 Windows with .NET Framework 4.8 and the Windows 10 SDK installed, run:

    bash build.sh
    bash build.sh test
    ./bin/Check.exe
    ./bin/Check.exe background
    ./bin/Check.exe gear-store
    ./bin/Check.exe trace
    ./bin/Check.exe poll-cost
    ./bin/Check.exe shift-preview bin/shift-sample.png
    ./bin/Check.exe shift-checklist bin/shift-hybrid.png
    ./bin/Check.exe shift-pick bin/helmet
    ./bin/Check.exe shift-verdicts bin/verdict
    ./bin/Check.exe shift-bows bin/bow
    ./bin/Check.exe stage
    ./bin/Check.exe picker
    ./bin/Check.exe guide-stage

Use the background command for generated equipment, OCR and detached picker checks. The shift commands render PNGs offscreen. Other stages can open native test windows. No test requires PoE 2.


## Which build is installed

`build.sh` stamps every build with the commit it came from, and prints the stamp as it builds. Read it without starting anything new:

- Right-click the tray icon. The second line reads `Build 326a600   /   15 Dec 2026` for a clean commit, `Build 326a600 + local changes   /   built 15 Dec 13:40` when tracked files were edited, and `Build unknown   /   built 15 Dec 13:40` when the folder is not a git checkout. Edited and unknown builds show the build time in the PC's local time.
- Or, in File Explorer, right-click `FrostLens.exe`, Properties, Details, **Product version**. It holds the same facts in one line, such as `326a600 (15 Dec 2026)`.

Compare the id with the top commit on main, or with a PR's newest commit for a PR test build. After a PR merges, main's id is the merge commit, not the PR's last commit. Builds made before the stamp existed show no line. There is deliberately no `--version` flag: it would start a second `FrostLens.exe` beside the game.

## Testing from saved frames

`./bin/Check.exe replay <folder>` replays saved game frames through the whole app with real Windows OCR and a throwaway profile, one fresh press per step, and prints one line per case. It exits 0 only when no case is WRONG or broken. It reads files only, so it is safe beside the game. Cases can also slide a held key to a new frame, run a PoB import, restart the app and check what ended up saved. `./bin/Check.exe replay-cards <folder>` draws generated 1920 x 1080 frames with invented items and replays them. Frames and cases from play are private: keep them in a folder outside the checkout and never commit them. Details: [clip replay](testing/2026-12-15-clip-replay.md).

The tray tick **Keep my last 200 reads for testing** (stays as you leave it across restarts) keeps the newest 200 crops FrostLens read, with a replay case for each, in `%LOCALAPPDATA%\FrostLens\reads`. See [saved reads](testing/2026-12-15-saved-reads.md). Every press also writes one text line to `%LOCALAPPDATA%\FrostLens\log\presses.log` (tray: **Open press log**); see [press log](testing/2026-12-15-press-log.md).

## Checking a build before installing it

`bash tools/deploy_check.sh check <commit>` runs on the PC with the game closed. It checks that the commit is on main and its CI passed, builds it in a clean clone, runs the PC checks and the replay against the installed build, and backs up your saves. It installs nothing and never starts or stops FrostLens. After you swap the files and start FrostLens again, `bash tools/deploy_check.sh verify <commit>` confirms one copy runs from the installed folder with the checked version. Details and the swap steps: [deploy gate](testing/2026-12-15-deploy-gate.md).

## Test recordings

`bash tools/record.sh start [minutes]` records the desktop at 10 fps (1 to 30 minutes, default 10) into `Videos\FrostLensCaptures`; `stop` ends it and `status` reports it. It is for testing from a clip of your own play, starts only when you ask for it, and the clip stays on the PC and out of the repository. You can also use Game Bar or OBS.

## Trace of I and Alt reads

`--check-hover` writes a short trace to `%LOCALAPPDATA%\FrostLens\check-hover.txt` for 10 minutes from the first `Game found`, so loading in does not use up the window, and stops 60 minutes after start at the latest. Its last line says why it ended and gives FrostLens's own CPU time since start, the tick count and the longest gap in a hold: `Trace ended (10 minutes after the game was found): process CPU <ms> ms, ticks <count>, longest gap in a hold <ms> ms`. Exiting FrostLens from the tray writes the same line. Start it the same way as the normal app, with nothing else running: exit FrostLens from the tray, press Win+R and run

    "<install folder>\FrostLens.exe" --check-hover

No shell or redirect is needed, and it is not tested when started from Git Bash in the background (`./FrostLens.exe ... &`). On 15 Dec 2026 a copy started that way ignored I and Alt for a reason not yet known. Starting FrostLens again while it runs opens no window: the running copy shows an "already running" notification and keeps reading keys, and a running trace adds a `Second start` line. FrostLens's own dialogs stay on top of the game while open, and the tray says `Dialog open, checks paused`. An error inside a check shows `Check failed, press again` in the tray instead of an error box.

The file holds fixed words and counts only: no window titles, item names or rolls. It starts with the build and a `Start:` line (session, desktop, input desktop, elevation, DPI mode). It then adds one line whenever something changes: why FrostLens is waiting (`other window in front`, `game in front, title differs`, `pointer outside game`, `paused` and others), `Game found` with the client size and `(focus event)` or `(timer)` for what noticed the game first, each key state, an open dialog that blocks keys, and each I or Alt read. A trace whose last line is `Waiting: ...` or `Dialog open ...` says why nothing reacted. Without the switch none of this runs. With it, waiting adds one window check per 65 ms tick, the same check FrostLens already makes. The game is recognised by its process (`PathOfExile*`) and a title that starts with "Path of Exile 2"; the process is looked up once per foreground window, not on every tick.

Each I, Alt or Shift hold also adds `Hold Alt longest gap <ms> ms`: the longest time between two key looks while the key was down. Key looks are 15 ms apart in game, so a gap past 50 ms means the screen copy or the overlay held up FrostLens long enough to merge two quick presses, and moving card detection off the UI thread is the planned fix.

## Key timer cost

`./bin/Check.exe poll-cost` times the real Windows calls the key timer makes: one key look (12 key states) every 15 ms pulse in game, plus a front window check at most every 60 ms or on a key change. It prints microseconds per look and an estimate of CPU per second in game, and fails above 1% of one core. The CI `build` job runs it on every PR. On a machine without the game the window check stops at the title, so the in-game figure is a little higher; the trace's last line gives the real one from a normal session.

