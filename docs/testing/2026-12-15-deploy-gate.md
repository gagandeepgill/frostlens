# Deploy gate (15 Dec 2026)

`tools/deploy_check.sh` is the reliability plan's part C: one command before every swap of the installed FrostLens and one after it. It reports and swaps nothing. It never starts, stops or restarts FrostLens, and `check` refuses to start while any `PathOfExile*` program runs (the PC guard's own test, by process name only).

## Before the swap: `bash tools/deploy_check.sh check <commit>`

Run in Git Bash on the PC, game closed, from any checkout at or past this script. Rows, in order (a failed row stops the rows that depend on it):

| row | passes when |
|---|---|
| installed | the installed folder is known: `--installed DIR`, else the running FrostLens's folder, else the folder the last passed check used |
| commit | the commit is on `main` (fresh clone, `git fetch origin main`) |
| clean clone | `Projects\frostlens-deploy-<short>` (or `--work DIR`) is a new clone, or an existing clean one at that commit. A folder that is anything else is left alone and the row fails |
| CI build job | "Build and stable checks" succeeded on that exact commit. A docs-only commit runs no Windows checks: run the workflow by hand or deploy the commit that ran it. A cancelled run (a newer push to main) fails too |
| CI PoB job | success or skipped |
| CI OCR job | from PR 99 there is none: the build job runs gear-store, Check.exe and background (info row). For an older commit: success, or failed only on the known runner case (`advanced ranged percent recovery for belt`); if the log can't be read, the PC rows judge |
| new build, new stamp | `bash build.sh` prints `Build <short> (<date>)` with no "local changes" and the exe's Product version says the same |
| PC gear-store, Check.exe, background, gear-lab | each exits 0 on this PC with real Windows OCR |
| installed test build | the installed build's commit is cloned and built (`build.sh test` only), before the replay, so the sweep and every comparison can use it |
| miss sweep | `tools/miss_sweep.py` ([miss sweep](2026-12-16-miss-sweep.md)) with the installed build and this one: new labelled misses are written under `<replay>\misses` before the replay runs them. Shows the sweep's summary; fails only if the sweep fails. Info when there is no log or saved read yet |
| replay | `bin/Check.exe replay Documents\FrostLensReplay` (or `--replay DIR`) exits 0: no WRONG, no broken |
| vs installed | the installed build replayed on the same cases; no case is worse than it was (pass to retry, anything to WRONG or broken). An installed build without `replay` is reported, not compared |
| miss cases | every case under `misses` answers. One the installed build passed and this one doesn't fails; one that misses on both is listed as open (owner, 16 Dec 2026: "Block only if it got worse", so open misses never hold back other fixes; `STRICT_MISSES` would fail them too). Without the installed build's results, any miss case that doesn't pass fails |
| real reads | the saved reads (`%LOCALAPPDATA%\FrostLens\reads`, the last 200 and the pinned misses) replayed on this build and the installed one, comparing only `checked saved read panel verdict worn hint`. The first check replays them twice on this build and writes the fields that came out the same to `deploy\real-reads-stable.txt`; that run is info. After it, a read that loses an answer on a stable field (an Alt save gone, a panel gone, a worn side to unknown, fewer slots checked) fails. A different answer is counted, not failed |
| character ready | the active preset's PoB link (`profiles.tsv` first line, `profiles.pob-link.tsv`): this build's `pob_swap.py`, on the installed folder's PoB engine and Python, starts and loads the character (`ready`), with the engine and character times. Info when no preset has a link or the active one has none; fails when the linked file is gone, the engine is missing or the answer isn't `ready`. It loads the character only; judging a pair is the CI `pob` job's |
| save backup | `profiles.gear`, `profiles.tsv` and `profiles.pob-link.tsv` (whichever exist) copied to `Documents\FrostLensBackups\<date-time>-<short>\` with `SHA256SUMS`; each copy re-hashed. Never writes into an earlier backup |
| saved gear readable | the new build's `Check.exe gear-load` reads the backup copy of `profiles.gear` (read-only) and prints each preset's stored, pending and partial counts. Fails when it can't read it; info when there is no save |
| saved gear vs installed | the installed build's `gear-load` on the same copy gives the same counts. Info when the installed build has no `gear-load` (before the save safety PR) or wasn't built here. A row `saved gear copy` fails if the copy's SHA-256 changed |
| swap files | the build has the four files below |

Exit 0 only when every row passes; then it prints the swap steps and writes the state that `verify` needs. Reports, PC check output and replay output stay on the PC in `%LOCALAPPDATA%\FrostLens\deploy\`: replay output names private cases.

## The swap (by hand)

Game closed. Close FrostLens with the installed exe: `"<installed>\FrostLens.exe" --exit`. It takes the tray Exit path (saves, flushes reads and the press log, removes the icon) and answers 0 closed, 1 still running (a FrostLens dialog is open: it exits once that closes), 2 none running, or 3 the running copy is too old for `--exit` (builds before PR "clean close"; exit it from the tray, or force-close it with the owner's OK). It never force-stops. The PC guard refuses `--exit` while the game runs. Start the new copy through Explorer, like a double-click: `explorer.exe "<installed>\FrostLens.exe"`.

In the installed folder rename `FrostLens.exe`, `pob_swap.py`, `pob_range.lua` and `Path-of-Upgrading-LICENSE.txt` to `<name>.<old short>-backup`, then copy the same four from the clone's `bin`. Nothing else is copied (no Check.exe, pdb or BuildInfo.cs) and nothing is deleted; the `ExileLens` and `PathOfBuilding` folders stay. If a backup name is taken, stop and ask.

## After the swap: `bash tools/deploy_check.sh verify <commit>`

Once the owner has started FrostLens again: exactly one FrostLens runs, from the installed folder; its Product version is the checked stamp; the four files are byte-identical to the checked build; `FrostLens.exe.<old>-backup` is the old exe (same SHA-256 as before); `profiles.gear` is unchanged since the backup (a change is expected only if an Alt save or import happened in between); **link kept**: `profiles.tsv` and `profiles.pob-link.tsv` are unchanged (or a link, preset choice or import happened in between); **owed checks**: the owed in-game checks are ticked from the press log and the open ones listed (info).

Roll back: `FrostLens.exe --exit`, rename each new file to `<name>.<new short>-bad`, then each `*.<old>-backup` back to its name.

## Limits

- The save is checked by SHA-256 and size, not slot counts: `profiles.gear` is encrypted to the Windows account and reading it needs app code (owner's "Go as planned", 15 Dec 2026).
- The gate needs `Check.exe replay` (PR 77) in the build being deployed; before it, the replay row fails.
- `gh` is used when present for GitHub reads, else the public API without a token (60 requests an hour; one check uses two or three).

## Tests

`python -I -B tests/test_deploy_check.py` (cloud and the Windows CI build job): a local git repo whose `build.sh` writes stand-in exes, a folder standing in for the GitHub API and a JSON process list (`FROSTLENS_DEPLOY_*` settings, tests only). Nothing is built, captured or started. The miss-loop rows have their own tests there: a miss case worse than the installed build, an open miss, the sweep before the replay, real reads info then judged, the character link states and a stub helper's ready time, link kept and owed checks in `verify`.
