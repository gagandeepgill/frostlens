# Claude skills for FrostLens

Claude Code loads every `<name>/SKILL.md` here in cloud threads, project threads and Remote Control sessions. A skill's `description` decides when Claude uses it; `grill-me` only runs when typed (`/grill-me`). Project rules in AGENTS.md and CLAUDE.md win where a skill differs, and every skill says so at its top.

Every skill has `name`, `description`, `source` and `license` in its front matter, stays under 15 KB, and loads nothing from another site when it runs.

## Our own

| Skill | Use |
|---|---|
| [frostlens-done](frostlens-done/SKILL.md) | The evidence a build or fix PR carries (build, checks, saved gear, private files, cost) and "Critique (3 passes)" |

`source: local`, `license: repo`: it only says when to run what `build.sh`, `Check.exe` and `tests/` already do.

## Copied from upstream

Each was read in full before it was committed: `test-driven-development` for this PR, the rest when the Maple Pal Field Guide repo vetted the same upstream commits. This PR copies Maple Pal's versions and replaces its Field Guide paths with FrostLens ones. Licence texts are in [LICENSES](LICENSES/).

| Skill | From (pinned commit) | Licence | Used for | Changed here |
|---|---|---|---|---|
| `systematic-debugging` | obra/superpowers `522986d` | MIT | slot, reading and saving bugs | Hand up after 2 failed fixes, not 3; failing case is a saved frame or synthetic bitmap check; FrostLens layers (slot, numbers, file) named; links to our `test-driven-development`; `.ts`/`.sh` helpers left out |
| `test-driven-development` | obra/superpowers `522986d` | MIT | write the failing `*Checks.cs` check first | "In FrostLens" section: checks, `build.sh test`, `Check.exe` suites, RED/GREEN on the owner's PC from cloud threads; `npm test` lines replaced. Upstream's `writing-good-tests.md` kept as is |
| `verification-before-completion` | obra/superpowers `522986d` | MIT | prove it before saying done | Header line only |
| `grilling`, `grill-me` | mattpocock/skills `7dd7987` | MIT | plans: question the ask before writing | Facts looked up yourself, not by sub-agents; one round per reply; don't re-ask owner decisions |
| `to-questionnaire` | mattpocock/skills `7dd7987` | MIT | open owner decisions on one sheet | Writes under `/mnt/project-files/<topic>/`, never the repo |
| `improve-codebase-architecture`, `codebase-design` | mattpocock/skills `7dd7987` | MIT | audits, such as splitting `Check.cs` or `Lens.cs` | Uses the CLAUDE.md source map for domain names; report is an offline page under 15 KB with no CDN; no sub-agents; `HTML-REPORT.md`, `DESIGN-IT-TWICE.md`, `domain-modeling` left out |

Considered and left out: dotnet/skills `winforms-expert` (`cc7c2a0`, MIT). Most of it is Visual Studio Designer and data-binding guidance, FrostLens has no designer files, and it steers DPI toward `SystemAware` where FrostLens uses per-monitor v2.

## Updating one to a newer commit

1. Clone the upstream repo, note `git rev-parse HEAD`, and read the new `SKILL.md` and its files in full.
2. Diff them against the upstream copy at the old commit, not against ours, and apply only that upstream diff to our file, keeping the "Changed here" edits above.
3. Update the commit in `source:` and in the table.

Never point a skill at `main`, and never add a script that downloads its rules when it runs.
