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

## Floor glow taken as a second card (16 Dec 2026)

A saved read of Shift on a worn ring (15 Dec, 2560 × 1369, pointer 1991,377) found two cards: the worn ring at the window top (score 1460) and a box at 1011,87 (score 37) seeded on the blue waypoint circle on the floor under the character. The game showed only one card, so the press ended with "a card unread".

- `Detect.Locate`, when looking for a second or third card, now drops a candidate that scores under 1/8 of the strongest place in reach (the first card). The two cards of a Shift pair are the same kind of item: the lowest ratio in 64 real and drawn presses is 0.31; the glow was 0.025. The first card and `Detect.Single` (Alt, I) are unchanged.
- A title-rule gate was tried first and dropped: real magic cards (blue name) show no bright rule, so it rejected the saved magic quiver's second card.
- `ShiftFrameChecks.WornRingGlow` (`Check.exe trace`) draws the ring card and two pixel-exact dashed glows (pen-drawn glows rendered differently on the Windows runner), at 2560 and 1080. The old `Detect` finds a second card on all four (box 1011,86 at 2560, as on the saved read); the new one finds none and `Comparison.Lone` returns the ring card.
- 64 Shift presses on real and drawn frames (the 15 Dec clips, the audit cases and 8 saved reads) give the same cards before and after.

## One-modifier magic card under the 1/8 bar (16 Dec 2026, issue 119)

A saved read of Shift on spare magic boots (Healthy Pious Leggings, one blue modifier) beside worn rare Nemesis Track boots (2560 × 1369, pointer 1943,1017) found only one card on febc869: the magic card scored 177 against the rare card's 1996 (0.089), under the 1/8 bar above. The magic name (151,185,255) is too green to count as a blue row, so the card's whole score is its one modifier line.

- `Detect.Locate` still drops a second or third card under 1/8, unless it holds a row of text (`Detect.TextRow`): bands on three sampled rows one after another within h/30. The boots line covers four sampled rows; the drawn glow strips never more than two.
- `ShiftFrameChecks.OneRowMagic` (`Check.exe trace`) draws an eight-row rare card beside a one-row magic card at 2560 and 1080 (drawn share about 0.07). febc869's `Detect` finds one card at both sizes; the fix finds both. `WornRingGlow` still finds no second card.
- Cloud (mono): the 28 saved Shift reads of 16 Dec morning give the same cards as f9fc721, the boots read included; 81 Shift steps in the clip and audit cases are unchanged; `replay_cloud --cards` 48 of 48. The real ring glow frame no longer exists, so the glow side rests on the drawn check.
