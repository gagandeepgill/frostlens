# FrostLens handoff

Last checked December 15, 2026. The rules are in [AGENTS.md](../AGENTS.md). Start with [the player guide](../README.md) and the [open issues](https://github.com/gagandeepgill/frostlens/issues). This file records the decisions behind the current implementation. Check the current branch and GitHub before assuming this snapshot is still current.

## Where work stopped

- [PR #50](https://github.com/gagandeepgill/frostlens/pull/50) merged as `588b516` and closed [#48](https://github.com/gagandeepgill/frostlens/issues/48). To see which commit the installed copy was built from, read the second line of its tray menu or the exe's Product version ([how](build.md#which-build-is-installed)); copies built before the stamp show neither. All implementation branches were merged at handoff. The handoff itself changes documentation only.
- The Windows tray app was running the regular build with diagnostics off. The active Ice Shot Early profile reopened with **10 complete positions, zero partial, zero pending**. There is no need to clear it or ask the player to scan all ten again. The running process and profile are local to that PC.
- The owner wants reliable advice for a beginner, with no manual stat entry. The recurring question is “Which item should I wear, what gets better, and what do I lose?” Favor a short action, a reason and the most important downside. Keep more detail available on demand.

## Player experience and constraints

Use the [Ice Shot Deadeye guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye) as the build reference. Early, Midgame, Hybrid and Critical are local presets. Hybrid depends on Ghost Dance. Critical is optional. Each preset owns its gear. Check the active preset before investigating a missing save.

| Gesture | Expected behavior |
| --- | --- |
| I | Wait at least 200 ms, check the visible inventory panel once, flag changed icons and show progress. An icon cannot supply hidden rolls. |
| Hold Alt | After 125 ms, inspect the identified item, highlight priorities and show the checklist. Save only a confirmed worn position. Release between items. Alt held onto another item after a result shows "Release Alt, then hold it over the item." (no capture). |
| Hold Shift over a spare | After 110 ms, compare both visible cards. The equipped card can move to either side in inventory or stash. Use an equipped caption or a verified item match. Never assume left means equipped. |
| Hold Shift + Alt | After 165 ms, show a single detailed comparison, with a PoB delta only when the evidence supports it. Release both before the next check. |

Keep the overlay visible as the pointer moves inside the recognized item. Clear it on release, exit from the item, focus loss or timeout. The normal hold expires after eight seconds. An active linked calculation can extend it to twenty. A second key can start a new check if the first already completed. A Windows foreground event (`Game.WatchFocus` in `Reader.cs`) runs one tick as soon as the game comes to the front, so a press right after focus arms; the 65 ms timer stays as the fallback, and pulses stay at 15 ms while the game is in front even with the pointer outside it. A key held across the focus change never reads.

Preserve the external click-through overlay and the game's original glyphs. Green marks damage, blue defense, purple build priorities and yellow situational stats. Leave everything else unchanged. Fit the legend and eligible price in clear space under the name. Move or omit them when crowded. Center the comparison under the lower edge of the two cards when possible. Shift answers **Swap to this** or **Keep yours** with a green tag on the card to wear; anything not proven better is Keep yours with one reason (owner, 15 Dec 2026, [decisions](decisions.md)). When identity is missing, ask **Which one do you wear?** or **Read your worn item again** with the one Alt step. Never manufacture an upgrade.

Use one local screen read per deliberate keypress. Reprocess the same pixels for OCR retries. No unattended hover scanning, simulated game input, client modification, memory reads or injection. See the [screen reading policy and source links](../README.md#screen-reading-policy). No individual GGG approval is claimed. Keep the game under the player's control. Prefer offline tests while they play. Ask separately before any new live session, recording or deployment.

## Source map

| Area | Start here |
| --- | --- |
| Tray, hold lifecycle, capture, cancellation, preset changes | `Lens.cs` (holds, capture, Scan, PoB session) and `Reader.cs`. The tray menu, dialogs, PoB import and guide text are in `LensTray.cs`, the same class. Saved reads (always on, last 200) write replay cases through `SavedReads.cs`; every press writes one line to the press log through `PressLog.cs` (hooks: `StartPress`, `NotRead`, `Unread`, `HandRead` in `LensTray.cs`). Check the active build, gesture and focus again before publishing asynchronous results. |
| Finding an item and proving a worn slot | `Detect.cs`, `Inventory.cs`, `WornBounds.cs`. Look for clipping, obscured headings, neighboring icon evidence and a second tooltip. Never learn an icon from covered pixels. |
| Parsing and saving | `Model.cs`, `WornReader.cs`, `Reference.cs`, `Build.cs`, `GearStore.cs`. Follow `WornSlot` (the worn re-read rules in `WornReader.cs`) → `CheckWorn` → `Inspect` → `SaveGear`. Preserve unknown values and richer references. |
| Advice | `Targets.cs`, `Guide.cs`, `GearScore.cs`, `GearPick.cs`, `Requirements.cs`, `Compare.cs`. Fit weights start at 3, 2, then 1. Fit measures visible priority coverage. A stronger fit can still lower DPS. |
| Rendering | `Marks.cs`, `StatGuide.cs`, `Legend.cs`, `Corners.cs`, `Panel.cs`, `Picker.cs`. The [concepts](../concepts/README.md) are historical mockups. |
| Import and simulation | `Equipment.cs`, `GearLab.cs`, `pob_swap.py`, `pob_range.lua`. Keep the pinned engines and their license notices intact. |
| Checks | `Check.cs` holds the `Check.exe` modes, their run order and `Expect`. Checks live in one file per area: `CompareChecks.cs` (Shift and Alt comparison), `VerdictChecks.cs` (verdicts and picks), `TrackingChecks.cs`, `HoldChecks.cs` (timer and motion), `OverlayChecks.cs`, `GuideChecks.cs`, `GreatbowChecks.cs`, plus the focused `*Checks.cs` files. Synthetic tooltip frames are in `CheckFixtures.cs`. Add a new check file to the test list in `build.sh`. |
| Pricing | `Market.cs` has a dated, narrowly matched Greatbow asking-price estimate with a 24-hour cutoff and trade links. No universal live appraisal exists. |

## Gear state and integrations

The ten positions are bow, quiver, helmet, body armour, gloves, boots, belt, amulet and two rings. Ring 1 is the left **equipment slot**, Ring 2 the right. This says nothing about tooltip order. A Shift caption can refresh a confirmed non-ring slot. Rings need an explicit position. Flasks and charms have neutral comparison support outside the ten slots.

Windows protects `%LOCALAPPDATA%\FrostLens\profiles.gear` with current-user DPAPI. Settings live in `profiles.tsv` beside it. Keep the encrypted file, private XML, character JSON, screenshots and logs off GitHub. Back up the save locally before migration tests. Use an isolated profile for development. Never overwrite an unreadable or externally changed save. The reader supports gear formats 1 and 2. Format 2 stores partial status. A partial item cannot decide the equipped side or establish a build transition. `Reference.Savable` is the one rule for what the file can hold; the reader enforces it and every door (Alt, Shift caption, picker, import) checks it first, so a refused save is a bug: the read-back in `SaveGear` keeps the old file and the balloon names the slot. Presets are matched by name in any order; to rename one, add the old name to `Build.OldNames` (never reuse an old name). A file rejected at start blocks every save until the tray's "Set the unreadable gear file aside and save again…" renames it to `profiles.gear.unreadable-<date>` beside it. `Check.exe gear-load <copy>` reads a copy read-only; the deploy gate runs it on the backup.

A complete reference covers supported comparison values. It does not certify every modifier, eligibility or actual character DPS. On restart, fresh icon or item evidence may be required before using a reference to identify a side. Identical art can hide a swap. Inspect just the changed item. Pausing preserves automatic references. Turning off tracking clears them across presets.

- [PoB item import](guide/gear-references.md#load-your-equipped-gear-together) uses the private `poe_api_response.json` from a desktop PoB 2 item import. Verify character, weapon set and preset before replacing references.
- [PoB calculations](guide/pob-swaps.md) use a trusted saved XML linked per preset; the path is remembered across restarts in `profiles.pob-link.tsv` and the file is read again at start and on each tray open. Both rare bows must already be in the XML. [New rings](guide/pob-swaps.md#new-rings-in-shift--alt) have narrow eligibility rules. Reject incomplete matches and verify restoration. The [Greatbow simulation](guide/pob-swaps.md#greatbow-range-and-quality) handles the range penalty in a private worker. In-range DPS cannot predict misses from shorter reach. Maximum quality is a limit.
- The bundled roll data and visible fit scoring have separate license notices. Retain `Exile-UI-LICENSE.txt` and `Path-of-Upgrading-LICENSE.txt`. Do not upload local copies of external engines.

## What failed and how to reproduce it

[#49](https://github.com/gagandeepgill/frostlens/pull/49) passed a generated ten-slot test, but the next real run had one complete slot, four partials and five missing. Highlights alone prove nothing about persistence. Diagnose slot recognition, numeric evidence and file writing separately.

1. **Position.** Centered gloves and boots obscured the heading. The right ring shifted inward and the amulet clipped at the edge. The left ring changed contrast. Reproduce with `CenteredSlotChecks.cs`, `AltSlotChecks.cs` and `InventoryChecks.cs`, including empty, swapped, covered and backpack negatives.
2. **Reading.** Windows sometimes separated percentages and ranges from the label. Advanced cards also split life and physical damage into distinct rows. Verify line geometry, units and valid ranges before combining. Recheck a damaged range against independent pixels from the same frame. Never fill an unseen number from the save. See `WornRetryChecks.cs` and `SplitRollChecks.cs`.
3. **Persistence.** Confirm the active preset, complete count, partial count and pending flags after reopening. Protect earlier values from weaker rereads. A genuine reroll of a protected total on a same-name item can require an explicit replacement. See `PartialGearChecks.cs`, `GearStoreChecks.cs` and `IdentityChecks.cs`.

The verified ten-slot result combined nine positions from a fresh pass with two earlier chest frames that matched the stored name, base, armour and evasion and agreed on resistance. It was not a fresh ten-slot run on the final executable. Eleven temporary crops matched the known profile at 55 horizontal placements on `755f240`. Those temporary crops were deleted. Eight older frames matched at 39 of 40 placements before the last helmet fix and 40 of 40 on `aa267e7`. Private replays are not in the repository. These results do not guarantee 100% OCR accuracy.

## Build and check

Use Git Bash on x64 Windows with .NET Framework 4.8, the Windows 10 SDK and English OCR. The game layout tested was English, windowed or borderless, with a right-aligned inventory. Build in a clean checkout away from the running executable.

```bash
git status -sb
git fetch origin main
bash build.sh
bash build.sh test
./bin/Check.exe gear-store
./bin/Check.exe background
```

The last release passed 156 focused checks and 3,068 background checks. The counts overlap. The native guide was also checked with synthetic data for partial display, Clear, Apply and reopen. There was no GitHub CI on #50; CI now runs on PRs (see AGENTS.md, CI). The [validation section](build.md) lists generated previews and native checks. For optional PoB integration use 64-bit Python 3.13 and the pinned dependencies from `bash setup-pob.sh`, then run `./bin/Check.exe gear-lab integration`, `python -B tests/new_candidate.py` `python -I -B tests/greatbow.py` and `python -I -B tests/pob_memory.py`.

The app is a singleton. Starting another copy can open the existing picker. To verify an authorized upgrade, check the running executable path, build hash and save state before and after restarting only that instance. Never infer a successful upgrade from the tray icon alone.

## Open work at handoff

Check the tracker before starting. No new live test is scheduled.

- [#5](https://github.com/gagandeepgill/frostlens/issues/5) covers native PoB import and Alt validation. [#16](https://github.com/gagandeepgill/frostlens/issues/16) covers the I summary and changed icons. If the player reports another miss, use the tray result and isolate that slot first.
- [#8](https://github.com/gagandeepgill/frostlens/issues/8) covers live Shift timing, card order and placement. Test both directions, movement inside a multi-cell item and stash layouts.
- [#34](https://github.com/gagandeepgill/frostlens/issues/34) covers candidates absent from the PoB XML. Preserve exact evidence and swap restoration.
- [#6](https://github.com/gagandeepgill/frostlens/issues/6) tracks character refresh if approved access becomes available. No client credentials are included.

## Collaboration

The owner prefers parallel investigations for difficult problems, one implementation owner per checkout, and Git Bash on Windows. Keep the primary checkout clean. Work on a descriptive branch from updated main. Preserve other sessions' work. Push a draft PR and post a comment review of the published diff. Review correctness, data preservation and evidence separately. Report any remaining gaps. Merge or deploy only when requested. Keep future handoffs current as decisions change.
