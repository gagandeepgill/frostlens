# FrostLens

FrostLens is an independent project. Grinding Gear Games has no affiliation with it and does not endorse it.

For development, start with the [project rules](AGENTS.md) and [handoff](docs/handoff.md). The handoff covers the current build, design decisions, test evidence and open work.

## Getting started with Ice Shot

Hover an identified item and hold **Alt**. Read the short check by the tooltip first. Diamonds identify useful stats. Three matching stats can still have small values, so check the numbers before swapping. If the area around an item is busy, open the snowflake in the tray to see the same advice on the last item.

- During the campaign, follow [Fubgun’s leveling guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye-leveling-guide). Look for movement speed on boots and added attack damage on rings and gloves.
- At your first maps, use Early. If you keep dying, compare life, evasion and elemental resistances before chasing more damage.
- Once you survive comfortably, try Midgame for quiver damage and speed. Hybrid is for Ghost Dance. Critical is optional if you invest in critical hits. See [the build guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye).

### Screen reading policy

[GGG's third-party policy](https://www.pathofexile.com/developer/docs) limits screen or clipboard access to one read per manual keypress and requires user awareness. [Terms of Use, sections 1 and 7](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy) cover both games and restrict automation. FrostLens takes at most one local screen crop per fresh manual I, Alt or Shift press. The title, icon checks and tooltip OCR use that same image. The key timer never scans inventory periodically. Hovering alone cannot trigger a capture. The crop each press already read is always kept in `%LOCALAPPDATA%\FrostLens\reads` on your PC, newest 200 only, plus up to 100 reads that missed in `reads\misses` until a log check learns from them (about 0.5 GB in all; **Delete saved reads…** in the tray clears them). It adds no capture. A short text line per press (key, slot names, what FrostLens said or why it did not read; no item names or numbers) is always kept in `%LOCALAPPDATA%\FrostLens\log` on your PC, at most 2 MB. The log adds no screen capture. Coarse outlines of your worn slot icons from the last inventory FrostLens saw (a few hundred bytes, no item names or numbers) are kept in `%LOCALAPPDATA%\FrostLens\panel.tsv`, so the first Alt after a restart can tell the inventory is open without an I. This design is not an individual approval from GGG.


## Guides

- [Alt checks, setup and how it works](docs/guide/alt-and-setup.md)
- [Shift and Shift + Alt comparisons](docs/guide/shift-compare.md) and [finding the worn item](docs/guide/shift-worn-item.md)
- [Inventory checks and saved gear](docs/guide/inventory-tracking.md)
- [Gear references and build references](docs/guide/gear-references.md), including [loading your equipped gear](docs/guide/gear-references.md#load-your-equipped-gear-together)
- [Visible fit and saved PoB swaps](docs/guide/pob-swaps.md)
- [Build and validation](docs/build.md)
- Dated check notes: [gear and inventory](docs/testing/2026-12-14-gear-inventory-checks.md), [Shift, Alt and bows](docs/testing/2026-12-14-shift-alt-checks.md), [layout and guide](docs/testing/2026-12-14-layout-and-guide-checks.md), [saved reads tick](docs/testing/2026-12-15-saved-reads.md), [press log](docs/testing/2026-12-15-press-log.md), [missed reads](docs/testing/2026-12-16-missed-reads.md), [clip replay](docs/testing/2026-12-15-clip-replay.md), [deploy gate](docs/testing/2026-12-15-deploy-gate.md)
