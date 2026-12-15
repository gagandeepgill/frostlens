---
name: frostlens-done
description: Use before reporting a FrostLens build or fix done or opening its PR. Lists the evidence the PR must carry (build, checks, saved gear, private files, cost), does the three self-critique passes and ends the report with "Critique (3 passes)".
source: local
license: repo
---

> Project rules in AGENTS.md and CLAUDE.md win where this skill differs. This skill only says when to run what the repo already has ([list](../README.md)).

# FrostLens: done

A build or fix is not done until its PR body carries the evidence below and the report ends with "Critique (3 passes)". Plans, audits and research threads skip this skill. GitHub CI (see AGENTS.md) runs the build and stable checks, but the PR body is still the record: cite the CI job results with the tested SHA, and anything CI cannot run.

## Evidence the PR body carries

Each point is pasted output, a link, or `not applicable, because <reason>`. Never just "done" or "checked".

1. **Build.** `bash build.sh` and `bash build.sh test`: exit status, and the commit they ran on.
2. **Checks.** `./bin/Check.exe gear-store` and `./bin/Check.exe background`: the counts they print. If PoB code changed (`GearLab.cs`, `pob_swap.py`, `pob_range.lua`, `Equipment.cs`), also `./bin/Check.exe gear-lab integration`, `python -B tests/new_candidate.py` and `python -I -B tests/greatbow.py`. Name the check this PR added, by file and message.
3. **Where it ran.** Cloud threads can't build or run checks themselves; CI can. Cite the `build` job (it runs the OCR checks too) and, when PoB files change, the `pob` job; a red step is a regression until shown otherwise. Say which checks ran on the owner's PC through Remote Control, from which clean checkout, and which did not run. Never in the owner's own checkout or beside the running app while they play.
4. **Saved gear.** If the change touches finding, reading or saving gear (`Detect.cs`, `Inventory.cs`, `WornBounds.cs`, `Reader.cs`, `Model.cs`, `Reference.cs`, `GearStore.cs`): the active preset and the complete, partial and pending counts after reopening, from an isolated profile. Highlights alone prove nothing about what was saved.
5. **Layout.** 1920x1080, English client, windowed or borderless, right-aligned inventory first. Name any other layout checked, and any not checked.
6. **Private files.** `git diff --name-only origin/main...HEAD` shows no `*.gear`, `profiles.tsv`, `poe_api_response.json`, PoB XML, character JSON, screenshots, frames, crops, logs or external engine copies. `Exile-UI-LICENSE.txt`, `Path-of-Upgrading-LICENSE.txt` and the pinned PoB versions are unchanged.
7. **Cost.** Anything that runs all the time (a key timer, a worker, a poll): its interval and measured CPU and memory. Otherwise say why nothing new runs all the time.
8. **Explainer.** The link to the one-page before/after explainer the owner approved.

Use the `verification-before-completion` skill: no claim without a fresh run.

## The three critique passes

Each pass reads the diff again with one question, fixes what it finds, and names what the fix needs re-run:

1. **Correctness:** does it do what was asked, for each gesture (I, Alt, Shift, Shift + Alt), each of the ten positions it touches, and when the card is clipped, covered, partial or missing? Does it still fail closed: right, or evidence and a next step, never a manufactured upgrade or a number filled from the save?
2. **Data preservation:** can it overwrite, weaken or lose a saved value, a richer reference or another preset's gear? Does an unreadable or externally changed save stay untouched?
3. **Claims and evidence:** is every sentence in the body and report backed by output that ran this session, on the machine it names? Remove or mark anything that isn't.

End the report, and the PR body, with:

```
Critique (3 passes)
- Pass 1 (correctness): what it found and what was fixed.
- Pass 2 (data preservation): ...
- Pass 3 (claims and evidence): ...
```

After the draft PR is up, read back the published diff and post a comment review that covers correctness, data preservation and evidence separately. Report only the gaps that need the owner or their PC.
