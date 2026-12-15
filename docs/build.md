# Build and validation

Part of the [FrostLens player guide](../README.md#guides).

## Build and validation

From Git Bash on x64 Windows with .NET Framework 4.8 and the Windows 10 SDK installed, run:

    bash build.sh
    bash build.sh test
    ./bin/Check.exe
    ./bin/Check.exe background
    ./bin/Check.exe gear-store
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
