# FrostLens development

Windows tray app for Path of Exile 2: a C# (.NET Framework 4.8) click-through overlay that reads item tooltips on a deliberate keypress and advises which gear to wear. Optional Path of Building (PoB) helpers in Python and Lua. It is for the owner's personal use. Current state, design decisions and open work: [the handoff](docs/handoff.md). Player behavior: [README](README.md).

## Hard rules

- Never read game memory or packets, inject, modify the client or send input to the game. Read only visible pixels, at most one local screen crop per fresh manual I, Alt or Shift press, and reprocess that same image for OCR retries. No hover scanning or timer capture. See [the screen reading policy](README.md#screen-reading-policy); no individual GGG approval is claimed.
- While Path of Exile 2 runs, only the one installed FrostLens runs beside it: no second copy, test build or measuring script, or ad-hoc command that names the game. A screen recording of the owner's own play is allowed for testing when the owner starts it (Game Bar, OBS) or asks in the thread for a Claude session to start one; a session records only with `bash tools/record.sh start [minutes]` (whole desktop, 10 fps, at most 30 minutes, into `Videos\FrostLensCaptures`), never on its own initiative and never by sending a key press. A recording stays on the PC, out of the repo and project files, and is reviewed after the game closes. Build in a clean checkout away from the running executable. Test offline from saved frames, generated checks and synthetic data while the owner plays. Ask separately before any new live session, recording or deployment, and never restart the running app while the owner plays. On the PC, Claude sessions are held to this by the [PC guard hook](tools/pc_guard.py), which needs Python there and refuses every capture started by a session while the game runs except that exact script; Codex sessions are not, so the rule itself still binds.
- Keep private data out of the repo: `profiles.gear` and `profiles.tsv`, `poe_api_response.json`, saved PoB XML, character JSON, screenshots, captured frames and crops, logs and local copies of external engines. Back up the save locally before a migration test and use an isolated profile for development. Never overwrite an unreadable or externally changed save.
- Keep `Exile-UI-LICENSE.txt`, `Path-of-Upgrading-LICENSE.txt` and the pinned PoB engine versions intact.
- Never manufacture an upgrade. Never fill an unseen number from the save. When identity or a roll is missing, show the evidence and a next step.
- Design before code: mock UI changes on real PoE 2 tooltip frames, or write a plan for non-UI work, present it as a one-page visual explainer, and wait for the owner's go-ahead before committing.
- Make three self-critique passes and fix what you can: correctness, data preservation, then each claim against its evidence. Report only the gaps that need the owner or their PC.
- Keep the app light on CPU and RAM. Anything that runs all the time (key timer, worker, poll) needs its interval and measured cost in the PR.
- Get 1920x1080, English client, windowed or borderless, right-aligned inventory flawless before other layouts.

## Where things are

- Start with [the handoff](docs/handoff.md): where work stopped, gestures, source map, what failed and how to reproduce it.
- Build and checks: Git Bash on x64 Windows, .NET Framework 4.8, Windows 10 SDK, English OCR. `bash build.sh`, `bash build.sh test`, `./bin/Check.exe gear-store`, `./bin/Check.exe background`. PoB extras: `bash setup-pob.sh`, then `./bin/Check.exe gear-lab integration`, `python -B tests/new_candidate.py`, `python -I -B tests/greatbow.py`, `python -I -B tests/pob_memory.py`. PC guard and recorder: `python -I -B tests/test_pc_guard.py`, `python -I -B tests/test_record.py` (both run in the cloud too). GitHub CI: see "CI" below.
- Cloud threads cannot build or run the C# app themselves. They can read, plan, mock, review and edit, and they verify through CI (below). Anything CI cannot run goes to the owner's PC through a Remote Control session, and the PR says which checks ran where.
- CI: `.github/workflows/windows-checks.yml` runs on a hosted `windows-2025` runner for PRs and main pushes that touch C#, build scripts, PoB files, `rolls.tsv`, `tests/` or the workflow; `docs-check.yml` (Linux) runs `tools/check_docs.py`. Trust the `build` job ("Build and stable checks": both builds, `gear-lab`, `gear-store`, `Check.exe`, `background`, `slots`, `import`, the OCR probe, `new_candidate.py`; `replay-cards` is report-only) and the `pob` job (`greatbow.py`, `pob_memory.py` (worker peak memory, under 650 MB), `gear-lab integration`). A red step is a regression until shown otherwise. `picker`, `stage`, `guide-stage`, `motion-stage` and live checks stay PC-only. A PR run tests the PR merged with main, so counts differ from the PC's. Read a run with `gh api repos/gagandeepgill/frostlens/commits/<sha>/check-runs` and `gh api repos/gagandeepgill/frostlens/actions/jobs/<check_run_id>/logs`. Cite the job results, with the tested SHA, in the PR.
- Owner decisions already made: [docs/decisions.md](docs/decisions.md), newest first, with the date and the owner's words. Add a line when the owner decides something that will matter after the thread ends.
- Keep new docs under 15 KB: start a new note rather than grow one past it.

## Branches and PRs

After the go-ahead, work on a descriptive branch from updated main, one implementation owner per checkout, and keep the primary checkout clean. Preserve other sessions' work. Open a draft PR filled from the template, then read back the published diff and post a comment review (correctness, data preservation and evidence, separately). The owner merges and deploys. After a merge, remove the clean worktree and delete the local branch, but first move any frames, crops or saves in it to a local folder outside the worktree and say where. On the owner's PC, never touch their own checkout or the running executable. To verify an authorized upgrade, check the running executable path, build hash and save state before and after restarting only that instance.

## Models and threads

In Claude sessions (owner's decisions, carried over from Maple Pal Field Guide):

- Pick the model for the job when the thread starts: plans, audits and designs on Fable at medium effort; research on Opus at medium; builds, fixes, reader work, mocks and reviews on Opus at medium; recipe jobs (measuring recordings, doc splits, clean-up, to-do lists) on Sonnet at medium. A session on a PC is started with the full model id.
- Never change your own model. After two failed tries at the same check, stop and hand up with your notes. Hard-to-undo changes never go below Opus.
- One goal per thread. After a merge, or at about 40 replies, write a short handoff note (goal, done, open, decisions, files, what not to redo) and let the next ask start a new thread from it.
- The owner prefers parallel investigations for hard problems. Bulk reading that would flood the thread (frames, long logs, long file lists) may go to the `recording-reader` or `lookup` helper in `.claude/agents/`; each returns a summary only.
