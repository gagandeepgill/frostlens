# Inventory checks and saved gear

Part of the [FrostLens player guide](../../README.md#guides).

### Check equipment with I

Press **I** to open the inventory. No hover or long hold is needed. FrostLens waits at least 200 ms for the panel to appear, takes one crop of the right side and checks the ten supported positions, including both rings. A brief summary beside the panel counts visible slots and items with saved stats separately. Escaping the inventory before the capture can leave the panel unreadable.

The first scan records visible icons. FrostLens keeps an icon signature for each saved position when available. Later checks flag changes only for slots with saved stats and exclude stale numbers from recommendations. Inventory art cannot reveal hidden rolls. To load all supported items without hovering, [import your equipped gear from PoB 2](gear-references.md#load-your-equipped-gear-together). Refresh that import after changes or inspect just the changed items. If two items use the same art, the icon check can miss a replacement.

The shortcut listens for the physical **I** key while the game is in front and the pointer is inside it. It cannot tell in advance whether you're opening inventory, closing it or typing in chat. Any of those presses can cause a single local read. A missing Inventory heading leaves gear unchanged. Turn off **Check inventory on I** in the tray to keep only Alt and Shift.

### Keep gear after restarting

1. On the first run with saved gear support, hold **Alt** over each worn item once, releasing between items, or import your equipped gear. Older versions kept gear in memory and left no file to migrate.
2. Right-click the snowflake to check the number of saved slots. The count excludes slots marked for review. Each built-in preset has its own gear.
3. After restarting, press **I** to open inventory. A matching visible icon can recheck a saved slot. A detected change hides its old rolls, including after another restart. Inspect just the changed piece with **Alt**. Two items can share the same icon, so inspect a replacement even if there is no prompt.
4. A stored comparison stays available in the guide. Before a restored item can identify the equipped column or support a Hybrid or Critical gear swap, FrostLens needs a matching icon from the original inspection, a fresh equipped reading or a new import. A hidden slot or missing original icon may require Alt.

Windows protects `%LOCALAPPDATA%\FrostLens\profiles.gear` for your user account. It contains item names, bases, comparable rolls, requirements, small icon signatures, pending checks and the imported character and weapon set labels when applicable. It excludes images, raw OCR, credentials, PoB files and paths. Each change replaces the encrypted file after the new data is written. If the file cannot be read, the original stays intact and the tray warns that changes are temporary. Close FrostLens and move the unreadable file aside to start fresh.

### Inventory OCR and automatic gear updates

Open inventory with **I** and let the panel appear. Hold **Alt** over the center of each worn item, releasing between items. Right-click the snowflake for the last equipped Alt result if the tooltip has no room.

- **Saved** means the slot was confirmed and the readable comparison values were saved. The tray totals line reads `Gear saved: 7 of 10` and, on a second line, `Hold Alt again:` with up to three slot names (then `+N`) for slots that still need a fresh Alt, followed by slots never saved (`Hold Alt on:` when none is waiting). While any is listed the line and the tray icon are amber. The count includes complete slots only. After an Alt the card title says just **Saved**, and the tray's Last Alt line says `bow saved`, `partly saved` or `not saved`. The inventory summary after I reads `7 of 10 saved` with `Hold Alt again · amulet, boots, Ring 2`. Complete means all supported comparison values passed the checks. Some modifiers have no comparison metric.
- **Partial** keeps only unambiguous numbers. Unresolved duplicates and missing rolls stay unknown. The checklist names a problem stat when possible. A partial item cannot identify a Shift side, justify a change of build stage or replace a fuller reference. Try a fresh Alt hold for a better read.
- **Not saved** gives a reason. A missing Inventory heading or covered icon may need another inventory check. If rolls were unclear, try again with the full tooltip visible. An inconclusive read can mark an older item for review while keeping the original data.

The two ring positions are independent. In the desktop layout FrostLens calls the left ring Ring 1 and the right ring Ring 2. Check the selected position when comparing a ring from your backpack.

A fresh Alt or Shift press can also spot changed icons in the same capture. When it detects a changed icon, FrostLens stops using its old numbers. The tray and gear guide tell you which item needs another Alt inspection. For example, if a chest changes, its old evasion can no longer support a Hybrid helmet recommendation. A Shift comparison with one clear equipped caption also refreshes that slot and shows **Equipped · tracked**. Shift alone can't identify ring positions.

**Track equipped gear** enables all three tracking gestures by default. Right-click the snowflake to turn it off, discard automatic readings and icon data, and restore only unchanged manual and imported references. A changed slot stays pending until you confirm it, import again or clear the reference. Manually saving or clearing a slot replaces its automatic reading. A confirmed PoB import replaces that build's references. Choose **Pause all item checks** to pause without clearing anything. When changing characters, use **Clear saved gear for this build** or import a fresh set. Recheck your bow and quiver after switching weapon sets.

The icon check expects a right-aligned English desktop inventory at least 720 pixels high. The initial check needs the Inventory heading and red close button. If a tooltip later obscures the heading, Alt can compare three distinct neighboring icons with an inventory verified in this session. Centered gloves, boots and the right ring can use unobscured parts of neighboring icons alongside a whole icon. Gloves and boots can also use two neighboring icons when the inventory header colors, close button and worn icon agree. Restarting clears this panel evidence. A narrow tooltip needs matching title edges to separate it from nearby equipment. A partial crop, a covered slot, a different UI scale or unreadable text can prevent updates. Similar icons can hide a swap. Highlights and other changes can prompt a recheck. Inspect the new item with Alt even if its art looks identical. A swap offscreen cannot update a reference on its own.

