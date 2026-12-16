# Visible fit and saved PoB swaps

Part of the [FrostLens player guide](../../README.md#guides).

## Visible fit and saved PoB swaps

Hold Alt over an identified item for its fit on the Ice Shot checklist. Shift compares fit by side. The verdict and its damage or trade-off reason come first. A higher fit can still mean lower DPS. Identity, ambiguous numbers, missing reads and safety gates can suppress the scores without hiding useful stats.

The [Path of Upgrading scoring approach](https://github.com/coreydeli/path-of-upgrading/blob/034c8e3778d3860028137c710269ff3cc14af876/src/core/gearscore.cpp) uses FrostLens benchmarks in GearScore.cs. The first two slot priorities weigh 3 and 2. Others weigh 1. Each gets at most full credit. Missing stats earn zero. Custom presets and detected penalties suppress the score, except for the verified Greatbow range line described below. Keep Path-of-Upgrading-LICENSE.txt with the executable. Fit needs no external engine.

For optional PoB calculations use 64-bit Python 3.13 on PATH. Run `bash build.sh` and `bash setup-pob.sh`. Setup downloads about 420 MiB of SHA-256 checked archives into ignored bin/ and extracts [ExileLens](https://github.com/arewoz/ExileLens/tree/26968f47dadf71fa1e5055be8459dc069c9a4d22) and [PoB 2 v0.26.0](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/tree/v0.26.0). Existing release folders are reused. Keep pob_swap.py, pob_range.lua and both release folders alongside the executable.

Choose **Link saved PoB build for Shift + Alt** in the tray once per preset. The dialog starts at your newest PoB save. FrostLens remembers the link across restarts: only the preset name and the file path, in `%LOCALAPPDATA%\FrostLens\profiles.pob-link.tsv` on your PC, never the build itself. At each start and each time you open the tray menu it reads the file again, so a newer save of the same file is used without linking again, and the tray shows "PoB: <save> · <class> <level> · saved <age>". A save that is missing, unreadable or has a newer passive tree than FrostLens's pinned engine shows why on that line and gives no PoB lines until you save it again in PoB. An import still removes the link (the status says "PoB link removed"). **Refresh my character in PoB…** opens Path of Building when the save sits in a portable copy's Builds folder; load the build there, press Import and Save, and FrostLens picks up the new save. FrostLens never signs in to or imports from Path of Exile itself. Hold Shift + Alt on the pair. No paste, sample fallback or extra screen read is involved. The same overlay can show the main skill’s map DPS change and effective hit pool change against the saved active loadout. The saved build may differ from your character.

### Faster checks

Linking a saved build starts one local Python worker in the background. The first load can take about ten seconds. While it loads, Shift + Alt can still show the regular comparison. Keep both keys down for the PoB result. A fast repeat skips the pending label. The 20-second total limit and eight-second result limit still apply. Releasing a key cancels an active swap. A canceled request waiting for startup leaves the background load alone.

The worker remembers up to 16 successful results in memory. It checks the linked XML content and exact evidence for both items, including ring verification, before using a result again. A changed file is picked up the next time you open the tray menu or start FrostLens. The worker starts on the first Shift + Alt that needs it, never at start, link or preset change: with a real level 70 character it peaked near 650 MB before December 16. PoB's engine only cleans up its own leftovers at four times its last live size, and each comparison leaves about 70 MB, so the worker now runs one full clean-up after it starts and after each answer is sent (about 0.2–0.4 s, after the card is on screen; a press that arrives during it waits for it). On the public bow fixture 12 comparisons peaked at 418 MB instead of 918 MB, with the same comparison time (`python -I -B tests/pob_memory.py`). Unlinking, importing, changing the preset, pausing or exiting retires it. It also closes after five minutes without a simulation request. The next eligible comparison can start it again. Keep the matching pob_swap.py and pob_range.lua beside FrostLens.exe.

Each inspection still takes at most one screenshot. The two Shift cards use separate Windows OCR engines with a fallback if the second is unavailable. The last four successful text reads are reusable only when the original crop pixels, dimensions and recognition settings match. The cache keeps text and coordinates in memory. It never stores a screenshot on disk. Each check rebuilds the verdict for the current preset and references.

In the December 14 offscreen timer test, seven repeated reads of identical images had median times of 142 ms for Alt, 138 ms for Shift and 187 ms for Shift + Alt. The earlier medians were 325, 437 and 468 ms. A saved Dire Bane frame and generated boots were used. The timer included the initial hold delay and ended at the mock display step. A different tooltip or a moving background can need fresh OCR. The test excludes live game capture and desktop drawing.

The named equipped rare and its slot must match the linked XML. The candidate can match another saved item or qualify as a new ring. A character equipment JSON alone has no skill tree or calculation settings. A changed file, unverified swap or expired hold gets no PoB numbers. The ordinary comparison still works.

### New rings in Shift + Alt

The equipped caption and both exact bases must be visible in the same capture. A new candidate must be a named rare Ruby, Sapphire, Topaz or Amethyst Ring with its level requirement, one resistance implicit and six explicit rolls. Each roll needs a legible advanced range. The reader checks explicit ranges against rolls.tsv. The worker requires three supported prefixes and three supported suffixes. It checks the implicit against the pinned PoB base, the level against the linked character and the slot against the equipped item.

The new path skips fuzzy base matches, unsupported modifiers, missing rows, quality, sockets, corruption, uncertain costs and ambiguous slots. It never removes a penalty to make a swap parse. The original saved-item path remains available. OCR can still mistake a digit for a different valid roll. Check the tooltip before swapping.

On December 14, 2026 a generated two-card frame went through Windows OCR and local PoB 0.26.0. The public Spark build contained the equipped ring only. The new Sapphire Ring changed displayed primary DPS by +0.0% and EHP by −2.1%. Dropping one row suppressed the simulation. The XML hash stayed unchanged. Run `python -B tests/new_candidate.py` and the integration command below. Live tooltip layouts and timing remain unverified.

### Greatbow range and quality

The pinned PoB parser read the first word of “Projectile Range” as a projectile count and left part of the modifier unparsed. FrostLens loads pob_range.lua in its own worker. It applies the exact 50% reduced range line to the active skill's range multiplier. The installed PoB files stay unchanged.

The checklist needs an exact Greatbow base, displayed physical damage and quality, +20% to Maximum Quality and 50% reduced Projectile Range. Fit measures the selected priorities. The range drawback stays visible. For a PoB swap, both rare bows must already be saved in the linked XML. FrostLens checks the full modifiers, actual quality, physical damage endpoints and attack rate. The game can round a halfway attack rate to 1.27 where PoB reports 1.26. The maximum quality implicit does not grant free quality. A mismatch, unsupported modifier, unverified range or failed restore suppresses the delta.

**In range** means the shot reaches the target. The result does not predict how many shots will miss because the target is too far away. A saved map setup can differ from your character.

On December 14, 2026 the public Ice Shot fixture with synthetic bows produced a range multiplier of 1, then 0.5 with the Greatbow, then 1 again. The reverse swap also restored equipment and left the XML unchanged. The public fixture logged missing passive nodes, so its absolute DPS is unsuitable as a character benchmark. A separate offline replay of the saved stash pair recovered the clipped modifier from the same capture. Live timing still needs verification.

Run bash build.sh test, bin/Check.exe background, bin/Check.exe gear-lab integration, python -I -B tests/greatbow.py and python -I -B tests/pob_memory.py after installing the pinned dependencies. InventoryChecks covers movement across a highlighted item and exit to its neighbor. The utility checks use synthetic item text and offscreen rendering.
