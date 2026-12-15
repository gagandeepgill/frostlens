# Gear and inventory checks, December 14-15, 2026

Dated check notes moved from the README. Newest first within each note.

## Worn gear recovery, December 15, 2026

A centered tooltip can hide the inventory heading. A second problem occurs when Windows reads a percentage label but separates the number and range into another column. FrostLens checks the position of that column, the percent glyph and the displayed range. It can adjust contrast on the affected rows. If a known item loses a line, a small change to the crop padding can recover it. That retry must agree with the saved base, name and comparison values. All retries use the original capture. They never fill a missing number from history.

Some advanced tooltips show separate contributions to a total. Two distinct positioned rows and valid ranges can establish armour life, matching ring resistance or physical damage on Iron and Kinetic rings. A single component cannot overwrite a confirmed total. Changes to protected totals on a rerolled item with the same name may need a manual replacement or fresh import.

CenteredSlotChecks exercises shaded, clipped and offset slots, swapped icons and unrelated hovers. WornRetryChecks covers missing percentages, conflicting requirements and generated Windows OCR examples. SplitRollChecks covers verified totals, invalid ranges, restart and rereads. Local replay matched all ten saved positions using nine positions from one pass and two earlier matching frames for the chest. Eleven crops from the new pass produced matching saved values across 55 horizontal placements with a known profile. These checks cover one layout and set of gear. They do not establish recognition on every layout or a fresh profile.

## Worn Alt checks, December 14, 2026

Before #48, the live check recognized the bow but missed the Inventory heading over gloves, chest, boots and helmet. A single unclear number or a repeated stat could also reject the whole item. On eight previously saved frames, the revised heading check recognized all eight slots, up from four. The combined reader accepted all eight items, including partial reads. These frames cover four types of gear.

AltSlotChecks runs the real Alt path on generated tooltips at 2560 × 1369. With narrower tooltips on the other nine items, only the bow saved before the fix. The regression checks all ten saved positions after reopening the file, distinct rings and a backpack hover. PartialGearChecks covers encrypted file upgrades, partial reads and clear operations. A file containing partial items requires the newer reader. A previous version will report the file unavailable and leave it alone.

## Saved gear checks, December 14, 2026

The restart test originally lost tracked boots. A second test caught a matching Shift caption dropping the earlier Alt match after restart. GearStoreChecks covers all ten slots, per-preset isolation, imports, damaged files, overlapping writers, clearing and replacement. InventoryChecks uses generated tooltips and icons to exercise saving after Alt and Shift, including a changed chest and a canceled hold. Five separate test processes verified create, replace, clear, reopen and damaged-file handling under one Windows account. The native guide check used synthetic boots. These checks do not establish live icon recognition in PoE 2.

## Inventory key checks, December 14, 2026

InventoryChecks.InventoryKey originally failed to produce a capture after a short I tap. It exercises release before the delay, cursor movement away from equipment, held keys, stale readings, closed inventory, canceled reads, disabled tracking, and the transition back to Alt. The offscreen layout check counted ten slot regions on the [equipment reference](https://www.poe2wiki.net/images/thumb/3/33/Sampleequipmentinventory.png/600px-Sampleequipmentinventory.png) scaled to eight heights between 720 and 2160 pixels. A simulated boots change left nine of ten saved references available. A backpack tooltip covered all ten slots in the saved Shoreline frame. These checks don't establish live timing or coverage of other UI layouts.

InventoryChecks.StableIcons uses a generated chest to check hover tint, gradual changes, removal and a covered slot confirmed by Shift. Two changes of eight samples each used to hide a 16-sample difference from the first icon. Scans now compare against the first clear icon or the last confirmed reading. NearbyTooltip checks a title border crossing the left crop edge. When that border obscures the bow, nine slots remain visible. Cards without recognizable borders or text can still be missed.

InventoryChecks.InventoryKey also covers a brief Shift chord during I, Alt or Escape after release, and a fresh I tap after Alt. A sampled interruption cancels the queued scan. Presses entirely between timer samples can still be missed. These generated cases do not establish the cause of the live recheck prompts in [#16](https://github.com/gagandeepgill/frostlens/issues/16).

## Inventory OCR checks, December 14, 2026

The live check in [#16](https://github.com/gagandeepgill/frostlens/issues/16#issuecomment-7718071570) found two Shift comparisons without readable equipped labels and a bow tooltip ending 10 pixels from its slot. At a client height of 1369, the previous 34-pixel margin blocked a generated Alt inspection with the same gap. InventoryChecks.cs covers that gap, actual overlap, and the next icon change. Check.cs exercises unlabelled comparisons with and without a confirmed Alt reference. These are offline checks. Live alignment and recognition still need verification.

InventoryChecks.Run first failed to remember a generated chest on Alt. It now checks one capture per hold, canceled reads, backpack hovers, changed and obscured icons, both ring positions and turning tracking off. A changed chest masks the previous 279 evasion until the slot is inspected again.

The default tooltip OCR contrast missed the heading in the [equipment layout reference](https://www.poe2wiki.net/images/thumb/3/33/Sampleequipmentinventory.png/600px-Sampleequipmentinventory.png). An offscreen check with a separate title threshold recognized it at 720, 800, 973, 1080, 1369, 1440 and 2160 pixels high. The saved Shoreline frame showed the inventory heading, a backpack bow and a tooltip covering the equipment area. No covered slot was sampled. These are image checks. They don't establish live placement, ring ordering in an imported character or reliable detection of every icon change.

## Gear swap checks, December 14, 2026

LossChecks covers 10% to 11% attack speed against 240 Accuracy or two projectile levels, plus 100 life and 35% projectile speed during build transitions. RequirementChecks compares level 10 and 15 Dex with level 70 and 100 Dex, including 110 Dex reduced to 95 after removal. IdentityChecks and InventoryChecks cover stale slots across tracking changes, cancelled imports, separate rings and two fictional characters and weapon sets. These checks run offscreen. They don’t establish live OCR accuracy or native dialog behavior.

## Automatic tracking checks, December 14, 2026

Check.MotionChecks originally found no boots after a successful comparison. It now reads 63 life on the left and 105 after the equipped caption moves to the right. Canceled reads and focus loss leave the slot alone. Disabling tracking during recognition discards the pending update. Check.TrackingChecks verifies that a tracked evasion chest changes the next Hybrid helmet pick and replacing it reverses the advice. Check.BackgroundPickerChecks verifies the source label without opening a window. The OCR frames are generated. Actual game caption placement and timing still need the live check in #8.

