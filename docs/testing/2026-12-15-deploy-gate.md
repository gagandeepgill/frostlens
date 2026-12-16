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
| replay | `bin/Check.exe replay Documents\FrostLensReplay` (or `--replay DIR`) exits 0: no WRONG, no broken |
| vs installed | the installed build's commit is cloned and built (`build.sh test` only) and replayed on the same cases; no case is worse than it was (pass to retry, anything to WRONG or broken). An installed build without `replay` is reported, not compared |
| save backup | `profiles.gear` and `profiles.tsv` (whichever exist) copied to `Documents\FrostLensBackups\<date-time>-<short>\` with `SHA256SUMS`; each copy re-hashed. Never writes into an earlier backup |
| saved gear readable | the new build's `Check.exe gear-load` reads the backup copy of `profiles.gear` (read-only) and prints each preset's stored, pending and partial counts. Fails when it can't read it; info when there is no save |
| saved gear vs installed | the installed build's `gear-load` on the same copy gives the same counts. Info when the installed build has no `gear-load` (before the save safety PR) or wasn't built here. A row `saved gear copy` fails if the copy's SHA-256 changed |
| swap files | the build has the four files below |

Exit 0 only when every row passes; then it prints the swap steps and writes the state that `verify` needs. Reports, PC check output and replay output stay on the PC in `%LOCALAPPDATA%\FrostLens\deploy\`: replay output names private cases.

## The swap (by hand)

Game closed. Close FrostLens with the installed exe: `"<installed>\FrostLens.exe" --exit`. It takes the tray Exit path (saves, flushes reads and the press log, removes the icon) and answers 0 closed, 1 still running (a FrostLens dialog is open: it exits once that closes), 2 none running, or 3 the running copy is too old for `--exit` (builds before PR "clean close"; exit it from the tray, or force-close it with the owner's OK). It never force-stops. The PC guard refuses `--exit` while the game runs. Start the new copy through Explorer, like a double-click: `explorer.exe "<installed>\FrostLens.exe"`.

In the installed folder rename `FrostLens.exe`, `pob_swap.py`, `pob_range.lua` and `Path-of-Upgrading-LICENSE.txt` to `<name>.<old short>-backup`, then copy the same four from the clone's `bin`. Nothing else is copied (no Check.exe, pdb or BuildInfo.cs) and nothing is deleted; the `ExileLens` and `PathOfBuilding` folders stay. If a backup name is taken, stop and ask.

## After the swap: `bash tools/deploy_check.sh verify <commit>`

Once the owner has started FrostLens again: exactly one FrostLens runs, from the installed folder; its Product version is the checked stamp; the four files are byte-identical to the checked build; `FrostLens.exe.<old>-backup` is the old exe (same SHA-256 as before); the saves are unchanged since the backup (a change is expected only if an Alt save or import happened in between).

Roll back: `FrostLens.exe --exit`, rename each new file to `<name>.<new short>-bad`, then each `*.<old>-backup` back to its name.

## Limits

- The save is checked by SHA-256 and size, not slot counts: `profiles.gear` is encrypted to the Windows account and reading it needs app code (owner's "Go as planned", 15 Dec 2026).
- The gate needs `Check.exe replay` (PR 77) in the build being deployed; before it, the replay row fails.
- `gh` is used when present for GitHub reads, else the public API without a token (60 requests an hour; one check uses two or three).

## Tests

`python -I -B tests/test_deploy_check.py` (cloud and the Windows CI build job): a local git repo whose `build.sh` writes stand-in exes, a folder standing in for the GitHub API and a JSON process list (`FROSTLENS_DEPLOY_*` settings, tests only). Nothing is built, captured or started.
