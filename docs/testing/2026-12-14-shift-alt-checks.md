# Shift, Alt and bow checks, December 14, 2026

Dated check notes moved from the README. Newest first within each note.

## Bow recommendations, December 14, 2026

The [live bow reversal in #8](https://github.com/gagandeepgill/frostlens/issues/8#issuecomment-7718768373) reached a penalty warning. The exact modifier wasn't logged. Check.BowVerdicts reproduces the previous warning with sample bows at 200 and 335 physical DPS, 165 and 131 accuracy, and 50% reduced range on the stronger bow. The same bow now wins in either order. The tests also cover an equal-DPS projectile skill gain, a 9.9% versus 10% gain, 50 versus 51 accuracy lost, missing data and the 360-pixel layout.

## Shift verdicts, December 14, 2026

The compact banner uses Cambria on a dark background with brass rules. Check.VerdictChecks verifies all three accents and the narrow layout. On the saved Dire Bane frame with a sample equipped bow, the 629-pixel-wide Early comparison went from 468 to 434 pixels high on Shift and from 499 to 465 on Shift + Alt. Both kept the same top edge and four shared rolls. These are offscreen measurements.

The previous Shift card failed the amber banner check for a 12-point fire resistance loss and a 3-point Dexterity loss. Check.VerdictChecks renders three boot comparisons, reverses the equipped side, and checks for a visible verdict at the 360-pixel minimum width with 60, 130 and 220 pixels of free height. The first layout dropped a three-row checklist with no shared numbers. The compact checklist now reclaims unused table padding. The PNGs use sample gear and the same renderer as the overlay. These tests do not establish live timing or placement.

## Shift recommendations, December 14, 2026

Check.PickChecks uses the same two helmets for both previews. A 90-life helmet wins before Hybrid. The 212-energy-shield candidate pairs with a saved 279-evasion chest for Ghost Dance. The shift-pick command writes helmet-before.png and helmet-ready.png. The extra Dexterity loss case used to hide the stage choice. It now keeps the pre-switch advice. Reversing the equipped marker reverses the comparison. Without a readable caption or a unique confirmed Alt match, Shift gives no directional pick.

Check.CompareChecks and Check.ChecklistChecks exercise the recommendation on generated frames through Windows OCR. These checks use sample values. They cannot establish actual equipment, passive allocation, complete character stats or live overlay placement.

## Build checklist checks, December 14, 2026

Check.ChecklistChecks compares Shift results with Alt’s target list for nine gear types across four presets. The generated Hybrid boots each match two of four targets. Frost March gains movement speed, loses fire resistance, keeps evasion and still lacks energy shield. The separate Early preview uses different boots that both meet all three targets.

The previous comparison could disappear when two items shared no numbers. The regression covers two boots with only Strength and Dexterity, where the entire Early target list is still needed. Windows OCR also misread an evasion total as a range on one generated card. Shift rejects malformed defense totals and checks for a missing percent sign on speed and single-element resistance rows. Recognition can still miss an entire modifier. These checks use generated frames with simulated keys. Physical timing and placement in the game remain unverified.

## Alt checks, December 14, 2026

The previous build failed the Alt hold test with zero captures. Check.MotionChecks now covers a single read per hold, release before and during OCR, movement, focus loss, timeout, disabled checks and overlapping modifiers. A missed read requires a fresh press.

Check.AdvancedChecks initially failed on tier labels and roll ranges. Windows OCR now reads 16 from a generated +16 (13-19) life modifier. The test also checks the rendered tint against its text row. The original OCR boxes remain reserved for layout. Physical Alt timing, the game’s advanced layout and native overlay placement still require a desktop check.

## Detailed comparison checks, December 14, 2026

Check.MotionChecks failed on the first Shift then Alt hold before support was added. The generated tests cover both key orders, cancellation before and during recognition, opt-outs and clicks with tracking off. Check.AdvancedChecks compares +63 (60–69) and +105 (100–109) life on two generated tooltips and expects +42. These checks don’t exercise native price checking or physical keyboard timing.

## Bow and placement check, December 14, 2026

With two unlabelled bows, the equipped bow supplied Dexterity. The spare gained physical DPS and projectile levels but gave CHECK FIRST because of that loss. The opposite comparison gave KEEP. The regression is covered in Check.BowVerdicts. Check.CompareChecks covers a lower tooltip on either side, a bright background and a blocked cursor.

In the temporary 2560 × 1369 live test with the left layout confirmed, Shift showed three green right-bow recommendations with a Dexterity warning and one red left-bow recommendation after the swap. The panel started 7 px below the detected lower edge and was within half a pixel of center. This verifies the user-confirmed layout. Automatic side recognition and other layouts still need live checks in [#8](https://github.com/gagandeepgill/frostlens/issues/8).

## Shift checks, December 14, 2026

Before this change the synthetic Shift press in Check.MotionChecks produced zero reads. The test now counts one capture for a hold and checks release during OCR, focus changes, movement, a disabled shortcut and expiry. The timer waits at least 110 ms from detecting a press to let the comparison draw. The delay needs a native check with the game open.

Check.CompareChecks runs Windows OCR on generated English tooltips and uses the same drawing code as the overlay. The boots preview shows +42 life, +10 percentage points of movement speed and −12 percentage points of fire resistance. It also tests swapped positions, missing labels, a third card and placement near the pointer. The background run passed 643 checks. The preview uses sample items. No physical Shift input, live game layout or native overlay interaction was tested.

## Equipment import and screen reads, December 14, 2026

[GGG’s developer rules](https://www.pathofexile.com/developer/docs) limit screen and clipboard reads to one per manual keypress. Earlier builds repeatedly captured the screen on hover. Keep those builds closed. The old live test modes have also been removed. The [character endpoint](https://www.pathofexile.com/developer/docs/reference#account-characters) requires account:characters. FrostLens makes no API calls and only reads a selected JSON file. [GGG’s terms](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy) restrict reverse engineering. The app never inspects the game installation.

The old timer failed the zero-capture test before a keypress. Check.MotionChecks counts reads on synthetic frames, including focus loss during OCR, overlapping presses, movement, timeout and a missing tooltip. Check.EquipmentChecks exercises all ten positions across four presets, including separate rings, partial replacement, linked keywords and malformed input. No real export, physical shortcut or native dialog has been verified for this change.

## Earlier checks on December 14, 2026

These notes describe older builds. The continuous hover tests below are historical.

1. Correctness. The picker originally colored added cold damage but omitted it from the target count. Stripping digits leaves the word “to” between the two damage values. Targets.cs now accepts that form on quivers, gloves, rings and bows. Check.cs reproduces the original failure and checks the corrected quiver and bow counts.
2. Regressions. A click on the native test legend reached the underlying test form. Coverage includes cursor and edge fallbacks, ambiguous rows, unchanged original colors, loss of a stable tooltip and recovery from a corrupt profile without overwriting it.
3. Evidence. The 146 automated checks passed. The opt-in LiveCheck.cs test observed Early, Midgame, Hybrid and Critical on a quiver, boots, belt and gloves. The sampled legend appeared above the boots and belt, below the quiver and gloves. On the quiver, 2,269 of 2,464 bright source pixels on one line matched yellow for Early and 2,346 matched green for Critical. A subsequent bow test found that the original mask missed pale cyan text and the parser rejected a complete additional-arrow modifier without a numeral. After the fix, all four presets showed the legend below the bow. On the same bow, 1,695 of 1,771 sampled bright pixels matched green for physical damage and 1,970 of 2,130 matched purple for the additional arrow. The other four gear types were sampled before that final change. The metric compares RGB values at the same coordinates with a summed absolute tolerance of 100. It checks alignment, not whether every OCR reading or gear recommendation is correct.

FrostLens-preview.png is the generated Skull Wrap fixture, not a gameplay capture. To reproduce the preview, pass an output PNG filename to Check.exe.

