# Shift pairs from a live recording, December 15, 2026

Issue [#8](https://github.com/gagandeepgill/frostlens/issues/8). On build 3d97e94 at 2560 × 1369, Shift at first showed no panel and later worked. The owner's Game Bar clip of that session has three real Shift pairs between 0:51 and 0:58: quiver, body armour and gloves. The clip is private and stays on the owner's PC and in project files. Only measurements are recorded here.

## What the frames showed

- **Card finding works.** `Detect.Find`, run twice as `Comparison.Read` does, found both cards on every two-card frame and one card on every other frame, about 130 frames in all. It never found a third card.
- **No Equipped caption.** The English client drew no "Equipped" or "Currently equipped" label on any of the three pairs. The worn card was on the left each time, beside the hovered spare. The side therefore comes only from an exact saved Alt match or the manual left setting. The older generated pairs all draw an EQUIPPED caption.
- **Cards run long over sand.** Sparse sandy ground under the translucent worn body armour card passes the gold-text test. The found card ran about 125 px below its own background, so the panel was placed about 130 px too low.
- **No fade.** The second card appears whole in a single frame.

The clip records no key presses, so it can't show which press failed. From the code, three things end a Shift press with nothing on screen and a message only in the tray. Shift was already held when the pointer reached the item, because a held key never rearms. The pointer left the first square within 110 ms. Or the capture saw only one card.

## Changes and checks

- `Comparison.CardEnd` cuts the found card at the first row below the last read modifier where the card's dark background ends. It only ever shortens a card.
- `ShiftHint` shows a two-second note for a one-card capture, found again in the same image by `Comparison.Lone`, and for Shift held onto another backpack square. The square is worked out from the pointer position alone. No extra capture is taken.
- `ShiftFrameChecks.cs` rebuilds the three layouts as generated 2560 × 1369 cards with no caption, over mottled sand and a dark inventory panel. Names and rolls are invented. It checks:
  - both cards are found, with the worn card on the left;
  - one card is found when the worn card is missing;
  - the card end matches the card's background;
  - placement of the hint and the panel;
  - through Windows OCR, a neutral comparison without an Alt reading and the worn side with one;
  - with mocked keys, the one-card and held-Shift hints, each with no extra capture.

These are generated frames. A live hold at the PC still has to confirm the hint wording and timing.
