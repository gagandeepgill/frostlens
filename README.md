# FrostLens

FrostLens is an independent project. Grinding Gear Games has no affiliation with it and does not endorse it.

For development, start with the [project rules](AGENTS.md) and [handoff](docs/handoff.md). The handoff covers the current build, design decisions, test evidence and open work.

## Inspect with Alt

Hover an identified item and **hold Alt**. Start in one inventory square until the tooltip appears. You can then move inside the recognized item. PoE 2 handles its normal inspection key. FrostLens waits at least 125 ms after detecting Alt, then reads one local screen area. It highlights readable stats in place and compares them with the reference saved for your build. **Release Alt** to clear the overlay. Press it again for the next item.

Read the slot checklist beside the tooltip. **Has** marks a stat the active preset found. **Look for** means the read didn’t confirm it. **Check** means a number was unclear. Shift compares the same stat types. A match doesn’t tell you how strong the roll is or whether your total resistances are capped. Custom builds show up to six rules and a count of any others.

The checklist looks for clear space first. It can sit over scenery beside a single tooltip, outside the inventory and details panel. If neither fits, the usual marks and hints still work. The [Ice Shot guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye) explains why priorities vary by slot, including damage and speed on quivers. FrostLens uses the selected local preset.

I, Alt and Shift are enabled by default for the built-in Ice Shot presets. A fresh hold can read the screen even during chat or combat while PoE 2 is in front and the pointer is over the game. Right-click the tray snowflake to turn off **Check one item on Alt**, **Compare visible items on Shift**, or both with **Pause all item checks**. Keep I separate from the inspection keys. A quick tap can end before the tooltip draws.

## Flasks, charms and belts

Alt highlights the readable values on life flasks, mana flasks and charms. Use Shift for shared numbers or Shift + Alt for their meaning. Compare life to life, mana to mana and charms with the same base. Check recovery, time and charge cost together. A higher number can mean a slower recovery or a more expensive use. FrostLens leaves these comparisons neutral and does not add them to the ten saved gear positions.

Belts keep their usual gear comparison. Check Strength, life, resistances and available charm slots. If a replacement has fewer readable charm slots or the new count is unclear, the banner warns you before swapping.

## Compare in detail with Shift + Alt

Hold **Shift + Alt** in either order over an item with two visible English tooltips. Keep both Alt and Shift checks enabled. FrostLens shows one comparison panel. Each build target gets a row with its effect when space allows. The game keeps its own advanced values and tier labels. FrostLens uses the actual rolls for the comparison. Release either key to clear the panel, then release both before checking again.

Pressing the second key cancels a pending single-key check. If the first check already ran, the second press starts one fresh comparison after at least 165 ms. Holding both keys never repeats the read. If the pair is unreadable, the game stays visible without a separate Alt panel.

Use the usual in-game price check click while holding both keys. FrostLens passes clicks through and never sends input. A sampled mouse press cancels the comparison, including one still being read. A click entirely between timer samples can pass through without clearing the panel. Releasing either key also clears it.

## Compare with Shift

Hover an identified spare and hold **Shift** while PoE 2 displays both tooltips. Start in one square until the cards appear. You can then move within a recognized item while holding Shift or Shift + Alt. A multi-cell item needs a clear selection highlight. In the stash, the highlight must be isolated and match the expected item size. Leaving the recognized area clears the comparison, even if you move back during recognition. Release and press again for another item. FrostLens shows the selected build’s checklist and up to six shared numbers beside the tooltips. Release Shift to dismiss the comparison. Press again over the next item. No import or clipboard is needed.

The banner sits centered below the lower of the two tooltips. If space is tight, the table shrinks before the verdict moves above or beside the pair. The pointer can also block placement.

If the worn item is missing rolls from a previous reading of the same item, both comparison modes show **CHECK FIRST** and name the slot to inspect. The previous numbers help detect an incomplete read but never fill in missing rolls. A ring caption cannot identify a ring position, so neither ring gets overwritten. Check.PartialEquippedChecks covers the 30% versus 15% boots case, both tooltip orders, the manual left setting, both ring positions and a new pair.

Read the verdict and symbol at the top of the comparison first. **Left** and **right** follow the tooltips on screen.

- **REPLACE** (green, double chevron) points to the candidate. At least one build priority improves. For bows, read the range and accuracy costs below the choice. Check **Still need** for missing targets.
- **KEEP** (red, shield) points to the equipped item. It wins on the readable build priorities.
- **CHECK FIRST** (amber, warning triangle) calls out losses, ties, an uncertain reading or a build transition. For example, two pairs of boots can both match 3/3 targets, but the faster pair might cost you 12 points of fire resistance and 3 Dexterity. Check your totals and requirements before swapping.

A green bow recommendation can include a gold Dexterity warning. This requires both a gain of at least 10% in displayed bow DPS and higher projectile skill levels. Dexterity must be the only lost attribute or resistance, with no Spirit loss. Check the amount in the warning against your spare Dexterity. If the swap disables a skill or item, keep your old bow until you can make up the difference. FrostLens cannot see your full character requirements.

For bows, read the side first. **Equip the right bow** means the right tooltip is the recommendation. The gain and costs describe that bow compared with the other one. **Keep the left bow for now** in amber means stay with your current bow until the trade or missing information is clear. If FrostLens cannot identify the equipped side, it gives no direction.

For Ice Shot, a bow can win despite up to 50% reduced projectile range and a loss of up to 50 points of accuracy rating. Shorter range means you may need to stand closer. The recommendation requires at least 10% more displayed bow DPS or a projectile skill level gain without lower DPS. Bow DPS here adds the displayed physical and elemental rates. A loss in either damage type, an extra arrow, a projectile level or another build priority still blocks the swap. When only the spare shows elemental DPS, KEEP can still appear if the worn bow’s physical DPS alone beats the spare’s combined damage by at least 10%, it has more arrows and projectile skill levels, and the other checks pass. This rule can’t recommend equipping a different bow. These are FrostLens rules of thumb. Your hit chance and total character damage aren't available from the two cards.

A faster quiver can cost you Accuracy or projectile skill levels. The banner shows those losses even when both items meet the same number of targets. If a number is unreadable, check the original item. A missing line in the image can still look like a missing stat.

**Check requirements before a swap.** Both modes show the candidate’s visible level and attribute requirements alongside the verdict. A higher unverified requirement blocks a green recommendation. For one comparison, right-click the snowflake and choose **Confirm totals for next comparison…**. Enter your level, Strength, Dexterity and Intelligence with the worn item equipped. FrostLens subtracts its readable flat bonuses, including all attributes, without counting bonuses from the new piece. Unclear scaling or pending gear can leave eligibility unknown. The next Shift or Shift + Alt read consumes the totals even if recognition fails. Check other gear and skill requirements separately.

**Changing builds.** Hybrid helmets and boots and Critical quivers and amulets can cost stats you still need for Early. Check the interim advice before swapping. A saved energy shield helmet and evasion chest can support Hybrid, but can’t confirm Ghost Dance. Once you’ve made the switch, check **I use Ghost Dance now** or **I use critical hits now** in the selected preset’s tray menu. Critical is optional. These checks apply for the session and reset when you replace the loadout or disable tracking. A trade-off can still need review after the switch.

The recommendation uses readable build stats on both cards. Each target can be gained or lost. Shared stats compare like rolls, including both endpoints of a damage range. Bow damage rates already include local scaling and speed. Mixed gains and losses can be a **Trade-off**. Different elements, overlapping rolls and unclear readings can prevent a pick. Custom keywords still get the checklist without an automatic recommendation.

**Gain** lists targets only the candidate meets. **Lose** lists targets only the equipped item meets. **Still need** lists targets neither meets, and **Both** lists targets they share. The checklist uses Alt’s rules for the active build and slot. Two elemental resistance rolls can meet one target. If both items meet that target, check the individual resistances before you swap.

A trade-off means you gain one priority and lose another. More targets can still come with weaker rolls. These counts cover the visible items alone. FrostLens cannot determine your character’s resistance caps or total damage. A target can appear without a numerical comparison, for example when only one item has movement speed. Check the tooltips if text is obscured or unclear.

**Hold Shift over the spare item.** The item you wear can appear on either side as the tooltips move. If the banner says **WORN ITEM UNKNOWN**, the two columns still show visible stats. The first line highlights a difference on each side when available. It does not rank the items.

1. Release Shift. In the equipment slots above your backpack, hover the item you wear and hold **Alt**. Look for **Saved** and the slot count. A **Partial** result cannot confirm which side is equipped.
2. Release Alt. Move to the spare in your backpack or stash and hold **Shift**. **Worn · Alt match** identifies the equipped column. Repeat after a swap.

If Shift has already seen an Alt inspection but cannot match the item, it explains the problem. Check the two names and rolls before swapping. An unchanged Equipped caption preserves an earlier Alt match. A changed item needs a new inspection.

For named bows, advanced Alt can show two separate flat Accuracy bonuses where Shift shows one total. FrostLens matches +74 and +57 to +131 when both rows are distinct, aligned and on an exact bow base. Equal repeats, overlapping lines, percentages mixed with flat rolls and partial matches cannot confirm the item. Check.BowIdentityChecks covers both column orders and both comparison modes.

This needs both Alt and equipped tracking. After a restart, press **I** to check saved icons before using an Alt match. When a quiver covers the Inventory title, Alt can check the dim title and retry unclear advanced rolls from the same image. A repeated physical damage roll on the spare can leave the total uncertain even after the worn quiver matches. **KEEP FOR NOW** means the swap is unproven. **CHECK REQUIREMENTS** means the spare may need a higher level or more attributes. On a trade-off, green **Gain** and red **Lose** show what would change if you swapped. A gain line shows up to two increases in readable shared stats. It is not a total damage estimate.

An English “Equipped” or “Currently equipped” label takes priority. If both labels are absent, FrostLens can use the last confirmed Alt inspection for that slot on this preset. The item name, base and all stored comparison numbers must match one side exactly, with at least two numbers. Rings, matching names on both sides, changed icons and incomplete matches cannot establish a side automatically. Items saved manually, imported or tracked only through Shift cannot establish a side this way. An Alt match never overwrites your references.

Leave the manual setting off when the tooltips flip. If your backpack comparisons always show the worn item on the left and the game omits its label, right-click the snowflake and select **My equipped item is on the left in backpack comparisons**. This optional setting lasts until you exit. Look for **Worn · Manual** or **Manual left**. Turn it off if the layout changes. It uses the pointer’s approximate backpack region, skips rings and custom builds, and never saves an item. A readable caption or exact Alt match takes priority.

The columns follow the tooltips on screen. Once the equipped side is known, the other column shows the change. For example, 20% to 30% shows +10%, a gain of ten percentage points. Ranges keep both endpoints. Otherwise compare **Left only** and **Right only**. When space is tight, the verdict and reason take priority over the checklist and shared rows. If even the banner cannot fit outside the tooltips and cursor, it stays hidden. The panel skips unknown values, mixed slots, ambiguous pairs and layouts with no space.

### Check equipment with I

Press **I** to open the inventory. No hover or long hold is needed. FrostLens waits at least 200 ms for the panel to appear, takes one crop of the right side and checks the ten supported positions, including both rings. A brief summary beside the panel counts visible slots and items with saved stats separately. Escaping the inventory before the capture can leave the panel unreadable.

The first scan records visible icons. FrostLens keeps an icon signature for each saved position when available. Later checks flag changes only for slots with saved stats and exclude stale numbers from recommendations. Inventory art cannot reveal hidden rolls. To load all supported items without hovering, [import your equipped gear from PoB 2](#load-your-equipped-gear-together). Refresh that import after changes or inspect just the changed items. If two items use the same art, the icon check can miss a replacement.

The shortcut listens for the physical **I** key while the game is in front and the pointer is inside it. It cannot tell in advance whether you're opening inventory, closing it or typing in chat. Any of those presses can cause a single local read. A missing Inventory heading leaves gear unchanged. Turn off **Check inventory on I** in the tray to keep only Alt and Shift.

### Keep gear after restarting

1. On the first run with saved gear support, hold **Alt** over each worn item once, releasing between items, or import your equipped gear. Older versions kept gear in memory and left no file to migrate.
2. Right-click the snowflake to check the number of saved slots. The count excludes slots marked for review. Each built-in preset has its own gear.
3. After restarting, press **I** to open inventory. A matching visible icon can recheck a saved slot. A detected change hides its old rolls, including after another restart. Inspect just the changed piece with **Alt**. Two items can share the same icon, so inspect a replacement even if there is no prompt.
4. A stored comparison stays available in the guide. Before a restored item can identify the equipped column or support a Hybrid or Critical gear swap, FrostLens needs a matching icon from the original inspection, a fresh equipped reading or a new import. A hidden slot or missing original icon may require Alt.

Windows protects `%LOCALAPPDATA%\FrostLens\profiles.gear` for your user account. It contains item names, bases, comparable rolls, requirements, small icon signatures, pending checks and the imported character and weapon set labels when applicable. It excludes images, raw OCR, credentials, PoB files and paths. Each change replaces the encrypted file after the new data is written. If the file cannot be read, the original stays intact and the tray warns that changes are temporary. Close FrostLens and move the unreadable file aside to start fresh.

### Inventory OCR and automatic gear updates

Open inventory with **I** and let the panel appear. Hold **Alt** over the center of each worn item, releasing between items. Right-click the snowflake for the last equipped Alt result if the tooltip has no room.

- **Saved** means the slot was confirmed and the readable comparison values were saved. The count includes complete slots only. The inventory summary and tray show the partial count separately. Complete means all supported comparison values passed the checks. Some modifiers have no comparison metric.
- **Partial** keeps only unambiguous numbers. Unresolved duplicates and missing rolls stay unknown. The checklist names a problem stat when possible. A partial item cannot identify a Shift side, justify a change of build stage or replace a fuller reference. Try a fresh Alt hold for a better read.
- **Not saved** gives a reason. A missing Inventory heading or covered icon may need another inventory check. If rolls were unclear, try again with the full tooltip visible. An inconclusive read can mark an older item for review while keeping the original data.

The two ring positions are independent. In the desktop layout FrostLens calls the left ring Ring 1 and the right ring Ring 2. Check the selected position when comparing a ring from your backpack.

A fresh Alt or Shift press can also spot changed icons in the same capture. When it detects a changed icon, FrostLens stops using its old numbers. The tray and gear guide tell you which item needs another Alt inspection. For example, if a chest changes, its old evasion can no longer support a Hybrid helmet recommendation. A Shift comparison with one clear equipped caption also refreshes that slot and shows **Equipped · tracked**. Shift alone can't identify ring positions.

**Track equipped gear** enables all three tracking gestures by default. Right-click the snowflake to turn it off, discard automatic readings and icon data, and restore only unchanged manual and imported references. A changed slot stays pending until you confirm it, import again or clear the reference. Manually saving or clearing a slot replaces its automatic reading. A confirmed PoB import replaces that build's references. Choose **Pause all item checks** to pause without clearing anything. When changing characters, use **Clear saved gear for this build** or import a fresh set. Recheck your bow and quiver after switching weapon sets.

The icon check expects a right-aligned English desktop inventory at least 720 pixels high. The initial check needs the Inventory heading and red close button. If a tooltip later obscures the heading, Alt can compare three distinct neighboring icons with an inventory verified in this session. Centered gloves, boots and the right ring can use unobscured parts of neighboring icons alongside a whole icon. Gloves and boots can also use two neighboring icons when the inventory header colors, close button and worn icon agree. Restarting clears this panel evidence. A narrow tooltip needs matching title edges to separate it from nearby equipment. A partial crop, a covered slot, a different UI scale or unreadable text can prevent updates. Similar icons can hide a swap. Highlights and other changes can prompt a recheck. Inspect the new item with Alt even if its art looks identical. A swap offscreen cannot update a reference on its own.

### Screen reading policy

[GGG's third-party policy](https://www.pathofexile.com/developer/docs) limits screen or clipboard access to one read per manual keypress and requires user awareness. [Terms of Use, sections 1 and 7](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy) cover both games and restrict automation. FrostLens takes at most one local screen crop per fresh manual I, Alt or Shift press. The title, icon checks and tooltip OCR use that same image. The key timer never scans inventory periodically. Hovering alone cannot trigger a capture. This design is not an individual approval from GGG.

## Getting started with Ice Shot

Hover an identified item and hold **Alt**. Read the short check by the tooltip first. Diamonds identify useful stats. Three matching stats can still have small values, so check the numbers before swapping. If the area around an item is busy, open the snowflake in the tray to see the same advice on the last item.

- During the campaign, follow [Fubgun’s leveling guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye-leveling-guide). Look for movement speed on boots and added attack damage on rings and gloves.
- At your first maps, use Early. If you keep dying, compare life, evasion and elemental resistances before chasing more damage.
- Once you survive comfortably, try Midgame for quiver damage and speed. Hybrid is for Ghost Dance. Critical is optional if you invest in critical hits. See [the build guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye).

## Compare your gear

### Load your equipped gear together

The bundled PoB calculation engine does not download a character or create an import file. The desktop app handles the import. Gear references persist. Link the XML and confirm character totals again after restarting. Pressing I checks icons and cannot read hidden rolls. The tray’s XML link is for calculations and does not write your rolls to disk.

1. In [Path of Building Community for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2), import your character’s **items**. Selecting a character list alone won’t work.
2. Right-click the FrostLens snowflake. Choose **Import equipped gear from PoB 2…**, pick weapon set 1 or 2 and select `poe_api_response.json` in Path of Building’s working folder. [PoB’s downloader](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/blob/dev/src/Classes/PoEAPI.lua) writes the latest response there when it has write access. Another request may replace it. Keep that file private.
3. Verify the character, league, active build and matched positions before choosing **Yes**. This replaces the current build’s saved references and clears unmatched positions. Choose **No** to keep your existing set. The selected weapon set determines the weapon and offhand. Both rings keep their own positions.
4. Hover a candidate and hold **Alt**. The arrow goes from equipped to candidate. For boots, 20% → 30% means ten percentage points more movement speed. Click the snowflake for the full list of shared stats. Select Ring 1 or Ring 2 when comparing rings.

Each preset keeps a separate loadout. The build menu and gear guide show its imported character and weapon set. Confirming a different character or set clears automatic readings from other presets and marks their old saved gear for review. Nothing is copied across presets. Import the same character and set into each preset you want to use.

This is a snapshot. Repeat the import to refresh all slots together or after restarting FrostLens. No login or API key goes into FrostLens. If the file is missing, the base is unknown, or the values can’t be read, you can still set an individual reference.

### Set or clear one reference

1. Hold **Alt** over an equipped item until the highlights appear, then release it. Open the snowflake and check the name and values under Last check.
2. For rings, choose **Ring 1** or **Ring 2**. Select **Use as my …** and **Apply changes**.
3. To remove a reference, select the gear type, choose **Clear**, then apply. **Undo** reverts a pending edit. **Cancel** exits without applying it.

Each built-in Ice Shot profile can remember a bow, quiver, helmet, body armour, gloves, boots, belt, amulet and two rings. These ten positions are saved locally. Shift refreshes supported slots when the equipped item is visible. Examples cannot replace real items.

Compare only the numbers shown. FrostLens keeps physical and elemental bow damage rates separate and compares added attack damage within the same element. It uses displayed evasion, armour and energy shield totals. Unreadable or missing values don't become zero. It can't measure total character damage, resistance caps or all unique effects. Custom rules still highlight stats. The [comparison mockups](concepts/README.md) are separate experiments.

## Setup

Run FrostLens.exe on Windows with English OCR installed. Use the English PoE 2 client in windowed or borderless mode. Release the key to clear the highlights. They clear on loss of focus and normally expire after eight seconds. A linked Shift + Alt calculation can stay open for up to 20 seconds while held. A detected click or leaving the recognized item clears Alt. Unrecognized layouts keep the six-pixel movement limit. When the backpack grid is visible but the item size is unclear, stay within the starting cell. If the tooltip changes without moving the cursor, the old marks can remain until timeout. Press again for a fresh check.

The legend fits under the name on the left. A current Greatbow estimate can appear on the right. Each side shrinks independently to fit clear space. Crowded tooltips use an external bar above or below the item. Narrow bars wrap the legend into two rows. If both the corners and bars are blocked, Alt puts the missing legend or price in the build checklist when it fits. Hiding the legend leaves pricing on. Only matching Greatbows get the dated estimate. After 24 hours the price changes to a reminder to check listings in the tray. If space runs out, the stat colors still work. Green means damage, blue defense, purple high priority for this build and yellow situational. Original means no tint. Diamonds mark targets for the selected gear slot. Verify actual rolls, resistance caps and skill requirements before switching items.

Click the snowflake in the Windows system tray, or run FrostLens.exe again, to switch builds. The picker can rescore the last checked item. Right-click the snowflake to hide the color legend, show the detailed side panel, pause or exit. The build is saved under %LOCALAPPDATA%/FrostLens/profiles.tsv. Display toggles last for the session.

## How it works

The external click-through window tints blue, pale cyan and muted gold pixels in recognized stat rows. PoE 2 still renders the original letters. The legend and hint use Cambria. Alt checks one item. Shift reads both cards from the same crop. The timer checks foreground focus, cursor position, expiry and modifier state. A held key cannot trigger a second read. It sends no game input and uses no clipboard, process memory, saved screenshots or network service. It leaves game files untouched. Inventory tracking also reads visible equipment icons and the Inventory heading from that crop.

Windows OCR can miss modifiers or read numbers incorrectly. Overlapping cards, tinted displays, very small text and unusual layouts may affect recognition. Tier labels in details are estimates from value ranges. Use the game's advanced display to confirm.

## Build references

Early, Midgame and Hybrid follow the Ice Shot Deadeye guide at https://mobalytics.gg/poe-2/builds/ice-shot-deadeye . Critical is an optional local preset for players switching to crit. The profiles are editable through custom rules, and do not auto-sync with the guide.

The embedded base and roll data comes from https://github.com/Lailloken/Exile-UI/tree/9685d0110fa518f7a38b09dee959810c57f9d43a . See Exile-UI-LICENSE.txt. import_data.py verifies the two inputs by Git blob ID. The generated rolls.tsv is included.

## Build and validation

From Git Bash on x64 Windows with .NET Framework 4.8 and the Windows 10 SDK installed, run:

    bash build.sh
    bash build.sh test
    ./bin/Check.exe
    ./bin/Check.exe background
    ./bin/Check.exe gear-store
    ./bin/Check.exe shift-preview bin/shift-sample.png
    ./bin/Check.exe shift-checklist bin/shift-hybrid.png
    ./bin/Check.exe shift-pick bin/helmet
    ./bin/Check.exe shift-verdicts bin/verdict
    ./bin/Check.exe shift-bows bin/bow
    ./bin/Check.exe stage
    ./bin/Check.exe picker
    ./bin/Check.exe guide-stage

Use the background command for generated equipment, OCR and detached picker checks. The shift commands render PNGs offscreen. Other stages can open native test windows. No test requires PoE 2.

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

## Dire Bane follow-up, Dec 14

The first live check missed a pale cyan attack-speed row below the last periwinkle modifier. The old fallback legend covered it. Detect.cs now extends anchored groups through adjacent pale cyan and muted gold lettering. Marks.cs tints gold glyphs on recognized priority rows. Check.cs reproduces the original cutoff on a generated 11-modifier Greatbow, verifies the final line and title clearance and checks that light radius stays untouched.

The price is a dated asking-price estimate for Conquerors of Wraeclast. The displayed 177–350 physical damage averaged over 1.27 attacks per second is 334.645 physical DPS. The market check used the official site's available listings around 13:25 Toronto time. The four +3 Greatbows at 290–380 physical DPS asked 5, 14, 20 and 25 Divine. The two with an extra arrow were at 291.01 and 291.85 physical DPS. Across other bow bases with an extra arrow and +3 projectile skills at 310–365 physical DPS, four sellers asked 6, 10, 12 and 15 Divine. No exact match in that narrower band was listed on the Greatbow base.

The 12–15 Divine range is a judgment from these asks. No transaction or completed sale is implied. It expires after 24 hours. Market.cs checks the base, physical DPS, +3 projectile skills, additional arrow, maximum quality and projectile range before showing it. It stores the two official search links. Right-click the tray icon and choose Greatbow prices to check current listings in a browser. The overlay doesn't poll the site or read login credentials.

[Greatbow comparison](https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl1QW2rDMBC8y3yLoNhJ6-oCPUQJYRNtikCWVGuVB0Z3L66bYne_dhnmtSOykJQMMyImcTHAgK7kPJ08oyrIIzEM3gcmOcUb1A8jw3yMT4yChcLFeeFhBpyFAd-Td2cnm4lw3Da6afX25bWFwpV84cmzdwGmVejpDtNWBevy5GxhLuQzV_UrNpTAs1Dbdfud3jd6txBaMWUoXA_1sMg0Zz0u7sV6JuHPODxWT7gxpRg2U-VaqwJ_FZd6DrIU-Zd2ZZhsyn8Vmzf9LNnpOs03Jq-2hXoBAAA)

[Additional-arrow bow comparison](https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl2P3arCMBCE32Wug6SN9UheRUSiWWUhTWKT-kPJu0vsOVjPXu0y7HwzE1I2eUzQE0LMHDw0zM2wM0dHKOKtJ-jdhPyMVFVvIXBml2mYBbbQoEd0fOK8qg-HppWtks3mR0HgZtxIldCzh1YCvXlAqyJgOVWOhT4bl6iIX7Nh9DQbqe22W8uulWuUfdkvwHOgw-JerCeT6RKG51evO5kY_OoY7iilCNB15NiTz0uTf5G-gNHG9OnRyL8mm67UeQHtdwx5TQEAAA)

Final check, Dec 14 at 13:29 Toronto time. With the cursor immediately below Dire Bane, the bottom price hint initially disappeared. The price now uses the available space above the legend in this case. The live game window showed “Strong fit”, 335 pDPS and 12–15 div above the legend, the full title, green physical damage and attack speed, purple additional arrow and projectile levels, yellow accuracy and unchanged light radius. The app sent no game input. The native test executable passed 159 checks while the estimate was in date. Run Check.exe bow-preview Dire-Bane-preview.png to produce a synthetic preview. Its default cursor position allows the price below the item. The live market can change independently of that preview.

## Moving inside an item

Alt uses the original screen read for the entire hold. With the right-hand inventory visible, the cursor can move within a worn slot or a green backpack highlight that matches the item size. A partial, oversized or ambiguous highlight limits movement to the starting square. During the initial delay, stay in one square or one worn slot. Release Alt and press again after changing items. If the inventory header is hidden, the layout is unusual or the item is unreadable, retry with the cursor still.

The six-pixel cutoff used to clear a worn chest on the first move. InventoryChecks now exercises movement while Windows reads the text, the neighboring slot, a return to the original slot, an Alt click and disabled tracking. The saved 2560 × 1369 Dire Bane frame had a bright header above the bow. The earlier crop missed the item. Detect.Single isolates the title and includes the final modifier while leaving the Shift caption crop unchanged. The offscreen replay read 11 modifiers and held one highlight across 351 simulated positions, then cleared it on exit.

The 125 ms delay gives the game time to draw. Pulse checks the deadline on each active timer tick. The inventory title and item text use separate Windows OCR engines because overlapping calls to one engine can abort. These tests use synthetic input or a saved image. Check live timing and placement in [#5](https://github.com/gagandeepgill/frostlens/issues/5).

## Responsive tooltip layout, Dec 14

Detect.Find estimates the capture width from the game height. A dark capture margin alone doesn't tell us how wide the item is. Corners.Find checks for the title border on each side and reserves space around the cursor, all OCR boxes and the first modifier. It also checks pixels for content OCR missed. The external bars use the original screen crop. Bright inventory art can suppress a label. The checks run when a hover is recognized.

Check.CornerChecks covers 720, 900, 1080, 1369, 1440 and 2160 pixel heights. It also uses the ten example item types with short headers and a long line across both corners. The native Skull Wrap test passed a click through the left legend. A saved Dire Bane capture had room for two 166 × 136 pixel panels and still matched the hover detector after compositing. These are fixture and capture checks. The earlier live results above predate this layout.


## Gear guide checks, Dec 14

Check.GuideChecks covers four Ice Shot profiles and ten example item types. Boots with 1% movement speed, 1 life and 1% fire resistance used to earn “Strong fit”. They now prompt a speed comparison. A bow with attack speed in the fourth property lost its comparison when the calculation read only the three-line summary. Market.PhysicalDps now checks the complete property list and rejects duplicate or malformed values.

Check.GuidePickerChecks covers confirming, undoing, canceling and clearing a reference. The native guide-stage uses fictional boots and exits without writing a profile. The saved Dire Bane capture read 335 physical damage per second. The 290 comparison value came from an example bow. A busy background can suppress the inline strip. No live game test was performed for the guide change.

## All-slot checks, Dec 14

The original reference reader rejected the quiver fixture. Check.SlotChecks now covers every supported gear type with each of the four built-in profiles. It also exercises individual ring replacement, mixed damage types, duplicate lines, missing values and total defenses. The background suite passed 539 checks. BackgroundPickerChecks uses detached controls and verifies that the picker never creates a desktop window. It doesn't exercise window activation or visual alignment.

The 2560 × 1369 PoE 2 session showed stable overlays on gloves, body armour, a helmet, a quiver, boots and a belt. The overlay hid when the game lost focus. No shared comparison was recorded in that session. The numeric comparisons, including rings, were verified using fixtures.

### Alt checklist checks

Run `bash build.sh test` and `bin/Check.exe background` with an optional existing output directory after `background` to export two generated PNGs. Check.StatGuideChecks covers nine slots, four presets, placement from 720p to 2160p and combined attack and cast speed. Check.AltFrame compares the original overlay pixels with the same region after composition. These checks use generated frames and don’t exercise a live window.

## Visible fit and saved PoB swaps

Hold Alt over an identified item for its fit on the Ice Shot checklist. Shift compares fit by side. The verdict and its damage or trade-off reason come first. A higher fit can still mean lower DPS. Identity, ambiguous numbers, missing reads and safety gates can suppress the scores without hiding useful stats.

The [Path of Upgrading scoring approach](https://github.com/coreydeli/path-of-upgrading/blob/034c8e3778d3860028137c710269ff3cc14af876/src/core/gearscore.cpp) uses FrostLens benchmarks in GearScore.cs. The first two slot priorities weigh 3 and 2. Others weigh 1. Each gets at most full credit. Missing stats earn zero. Custom presets and detected penalties suppress the score, except for the verified Greatbow range line described below. Keep Path-of-Upgrading-LICENSE.txt with the executable. Fit needs no external engine.

For optional PoB calculations use 64-bit Python 3.13 on PATH. Run `bash build.sh` and `bash setup-pob.sh`. Setup downloads about 420 MiB of SHA-256 checked archives into ignored bin/ and extracts [ExileLens](https://github.com/arewoz/ExileLens/tree/26968f47dadf71fa1e5055be8459dc069c9a4d22) and [PoB 2 v0.26.0](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/tree/v0.26.0). Existing release folders are reused. Keep pob_swap.py, pob_range.lua and both release folders alongside the executable.

Choose **Link saved PoB build for Shift + Alt** in the tray once per session and preset. Select a trusted saved XML for your current build. Relink after changing the file or importing equipment. Hold Shift + Alt on the pair. No paste, sample fallback or extra screen read is involved. The same overlay can show the main skill’s map DPS change and effective hit pool change against the saved active loadout. The saved build may differ from your character.

### Faster checks

Linking a saved build starts one local Python worker in the background. The first load can take about ten seconds. While it loads, Shift + Alt can still show the regular comparison. Keep both keys down for the PoB result. A fast repeat skips the pending label. The 20-second total limit and eight-second result limit still apply. Releasing a key cancels an active swap. A canceled request waiting for startup leaves the background load alone.

The worker remembers up to 16 successful results in memory. It checks the linked XML content and exact evidence for both items, including ring verification, before using a result again. A changed file requires relinking. Unlinking, importing, changing the preset, pausing or exiting retires the worker. It also closes after five minutes without a simulation request. The next eligible comparison can start it again. Keep the matching pob_swap.py and pob_range.lua beside FrostLens.exe.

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

Run bash build.sh test, bin/Check.exe background, bin/Check.exe gear-lab integration and python -I -B tests/greatbow.py after installing the pinned dependencies. InventoryChecks covers movement across a highlighted item and exit to its neighbor. The utility checks use synthetic item text and offscreen rendering.
