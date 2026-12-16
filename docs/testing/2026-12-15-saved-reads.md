# Saved reads tick (15 Dec 2026)

Always on since PR 101 (owner, 15 Dec 2026: "have it on always"; see [decisions](../decisions.md)). The tray shows **Keeping the last 200 reads on this PC** (greyed, no tick); `reads\keep-reads.txt` from older builds is ignored. Two more lines show: **Open saved reads / n of 200** (opens the folder) and **Delete saved reads…** (asks, No by default, deletes only folders the tick wrote).

## What a press leaves

`%LOCALAPPDATA%\FrostLens\reads\<yyyyMMdd-HHmmss-fff>-<i|alt|shift|detail>\` with:

- `frame.png`: the crop that press already took (`Game.Take`). No extra capture. The bitmap is handed over instead of freed, so nothing is copied on the key path.
- `read.case`: a replay case in the clip replay runner's format (section "Saved reads" of its format doc), for example:

```
# Saved by the "Keep my last 200 reads for testing" tick. Add expect lines to label it.
source saved read 2026-12-15 16:02:11.384
stamp 5ad67cb
build 1
step Alt frame.png 2268 308 game 2560 1369 at 1560 0
observed slot amulet
observed item amulet
observed outcome Not saved
observed status No readable gear
observed pending boots,ring2
```

Pointer and crop origin are in game-window coordinates. `observed` fields: `slot` (hovered worn slot), `item` (read item's slot; both rings read as `ring`), `outcome` (Saved, Partial, Not saved), `detail` (the Alt save's reason, such as Rolls unclear), `verdict`, `worn` and `character` (Shift; see the [press log](2026-12-15-press-log.md)), `status` (what the tray said), `pending`. There is no `expect` line, so the runner counts a saved read as unlabelled until someone writes the right answer. Copy a folder under `Documents\FrostLensReplay` to make it a case.

The writer works on a background task, one read at a time, into `<name>.tmp` then renames it, so a crash never leaves a half case. After each write it deletes folders past 200, oldest name first, and any leftover `.tmp`. A failed write is skipped and never touches saved gear. A read that missed goes to `reads\misses` instead, apart from the 200 (see [missed reads](2026-12-16-missed-reads.md)); the tray line then reads **Open saved reads / n of 200, m missed kept**. Exit waits up to 2 s for a write in progress.

## Cost

In the app always; with `On` false (checks only), the per-press record is still made for the press log (no frame), and the crop is freed as before.

| Work | Where | Measured |
|---|---|---|
| Hand-over (queue the bitmap) | UI thread, after the answer is shown | 0.10 ms per press (cloud mono, 1000 x 1369 crop); Windows CI prints its own in `Check.exe slots` |
| PNG encode, write, prune | background task | 53 ms per read (cloud mono); Windows CI prints its own |
| Disk | `reads` folder | PNG crops from the owner's clips at 2560 x 1369 (cloud encode): I 1.3 MB, Alt 1.6 MB, Shift 4.9 MB; at most 200, about 0.3 to 1 GB, expect about 0.5 GB |

## Checks

`SavedReadsChecks` runs in `Check.exe slots` (CI build job) and the focused run: tick off writes nothing, 202 writes keep the newest 200, the remembered tick (in `PressLogChecks`), folder names and `read.case` lines, frame pixels match the crop, delete keeps foreign folders, slot names match replay cases, and a real I press through `Lens` saves the same crop it read with the same answer with the tick on and off.
