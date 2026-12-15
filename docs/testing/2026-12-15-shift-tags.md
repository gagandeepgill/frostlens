# Shift answer tags and the shorter banner (15 Dec 2026)

Owner's design A from the comparison banner thread: a tag on each card, a short banner below, two answers (**Swap to this**, **Keep yours**) and two questions (**Which one do you wear?**, **Read your worn item again**). Decision: [decisions.md](../decisions.md).

## What changed

- `VerdictBanner` (Compare.cs): title, one reason, small note. Every GearPick "check first" state with a known worn side becomes **Keep yours** with a reason sentence (`Unproven`); GearPick itself is unchanged, so a swap needs the same proof as before. Rings keep the earlier wording (`Ring`) until the owner's ring recording exists.
- `Comparison.Place`: tags above both cards when both card tops are known and neither tag would cover the pointer; else under both cards; else none, and the headline names the card in words. The banner goes below the lower card or the tags. When space is tight the note goes before the answer moves.
- `Comparison.Render(size)`: the size Place returned draws banner and tags on one transparent layer (one `ShowLayer`, as before). Any other size draws the banner alone.
- `Detect.Top`: a card's top is the coloured title rule `Detect.Find` already found (h/18 below its box), checked on the same capture. No new capture.

## Checks

`Check.exe slots` runs `CompareTagChecks` (no OCR, also in CI's build job): the three ShiftFrameChecks pairs at 2560 x 1369 and scaled to 1920 x 1080 (right edge anchored). It checks the found card top against the drawn one (2 px), tags card-wide and at most 6 px above each card, one green border on the card to wear, the banner clear of tags, cards and pointer, a question with plain tags, a pointer on a tag's spot, and a card at the top of the window (tags and banner under the cards).

Verdict, compare, loss, requirement and partial gear checks now test the answer, the winning card (`Winner`) and the reason instead of "left"/"right" in the text. Cloud run (mono, OCR stubbed) of the non-OCR checks: same 12 OCR-only misses as main 529502b, no new ones.

## Cost (measured)

Per Shift press, nothing on a timer. Place and draw, mean of 20 after warm-up, mono on the cloud box, on the owner's clip 2 frames at 2560 x 1372:

| | main 529502b | this change |
| --- | --- | --- |
| Plain Shift | 1.3 to 2.2 ms | 1.8 to 3.3 ms |
| Shift + Alt | 1.6 to 2.8 ms | 3.4 to 5.3 ms |

`Detect.Top` scans at most three rows of a third of the window height per card. The layer is the union of banner and tags (up to about 1700 x 830 at 2560), drawn once per press like the banner before it. Windows timing: on the PC after install.

## Not checked here

- Real fonts (Cambria) and how the tags read over a busy scene: one live look on the PC (Shift on three items) after install.
- Real 1920 x 1080 game frames: none exist yet. The 1080 checks scale drawn cards and redraw their 1 px top rule; the game's own title frame is thicker.
