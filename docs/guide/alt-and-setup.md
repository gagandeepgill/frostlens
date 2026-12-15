# Alt checks, setup and how it works

Part of the [FrostLens player guide](../../README.md#guides).

## Inspect with Alt

Hover an identified item and **hold Alt**. Start in one inventory square until the tooltip appears. You can then move inside the recognized item. PoE 2 handles its normal inspection key. FrostLens waits at least 125 ms after detecting Alt, then reads one local screen area. It highlights readable stats in place and compares them with the reference saved for your build. **Release Alt** to clear the overlay. Press it again for the next item. If you keep Alt held and move to another item after FrostLens showed a result, it says **Release Alt, then hold it over the item.** for two seconds beside the pointer: a held key never starts a new check, and the note takes no capture. Alt held over ground labels in the world never shows it.

Read the slot checklist beside the tooltip. **Has** marks a stat the active preset found. **Look for** means the read didn’t confirm it. **Check** means a number was unclear. Shift compares the same stat types. A match doesn’t tell you how strong the roll is or whether your total resistances are capped. Custom builds show up to six rules and a count of any others.

The checklist looks for clear space first. It can sit over scenery beside a single tooltip, outside the inventory and details panel. If neither fits, the usual marks and hints still work. The [Ice Shot guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye) explains why priorities vary by slot, including damage and speed on quivers. FrostLens uses the selected local preset.

I, Alt and Shift are enabled by default for the built-in Ice Shot presets. A fresh hold can read the screen even during chat or combat while PoE 2 is in front and the pointer is over the game. Starting FrostLens a second time opens nothing: the running copy shows a tray notification, "FrostLens is already running", and keeps reading keys. Click the snowflake to open the gear guide. While one of FrostLens's own dialogs is open, keys are paused and the tray says `Dialog open, checks paused`; the dialogs stay on top of the game. If a check fails, the tray says `Check failed, press again`. Right-click the tray snowflake to turn off **Check one item on Alt**, **Compare visible items on Shift**, or both with **Pause all item checks**. Keep I separate from the inspection keys. A quick tap can end before the tooltip draws.

## Flasks, charms and belts

Alt highlights the readable values on life flasks, mana flasks and charms. Use Shift for shared numbers or Shift + Alt for their meaning. Compare life to life, mana to mana and charms with the same base. Check recovery, time and charge cost together. A higher number can mean a slower recovery or a more expensive use. FrostLens leaves these comparisons neutral and does not add them to the ten saved gear positions.

Belts keep their usual gear comparison. Check Strength, life, resistances and available charm slots. If a replacement has fewer readable charm slots or the new count is unclear, the banner warns you before swapping.

## Setup

Run FrostLens.exe on Windows with English OCR installed. Use the English PoE 2 client in windowed or borderless mode. Release the key to clear the highlights. They clear on loss of focus and normally expire after eight seconds. A linked Shift + Alt calculation can stay open for up to 20 seconds while held. A detected click or leaving the recognized item clears Alt. Unrecognized layouts keep the six-pixel movement limit. When the backpack grid is visible but the item size is unclear, stay within the starting cell. If the tooltip changes without moving the cursor, the old marks can remain until timeout. Press again for a fresh check.

The legend fits under the name on the left. A current Greatbow estimate can appear on the right. Each side shrinks independently to fit clear space. Crowded tooltips use an external bar above or below the item. Narrow bars wrap the legend into two rows. If both the corners and bars are blocked, Alt puts the missing legend or price in the build checklist when it fits. Hiding the legend leaves pricing on. Only matching Greatbows get the dated estimate. After 24 hours the price changes to a reminder to check listings in the tray. If space runs out, the stat colors still work. Green means damage, blue defense, purple high priority for this build and yellow situational. Original means no tint. Diamonds mark targets for the selected gear slot. Verify actual rolls, resistance caps and skill requirements before switching items.

Click the snowflake in the Windows system tray, or run FrostLens.exe again, to switch builds. The picker can rescore the last checked item. The second line of the right-click menu shows which build is installed (see [which build is installed](../build.md#which-build-is-installed)). Right-click the snowflake to hide the color legend, show the detailed side panel, pause or exit. The build is saved under %LOCALAPPDATA%/FrostLens/profiles.tsv. Display toggles last for the session.

## How it works

The external click-through window tints blue, pale cyan and muted gold pixels in recognized stat rows. PoE 2 still renders the original letters. The legend and hint use Cambria. Alt checks one item. Shift reads both cards from the same crop. The timer checks foreground focus, cursor position, expiry and modifier state. Windows also tells FrostLens when the front window changes (a foreground event, out of process, no key or mouse hook), so a key pressed right after you click into the game counts. A key already held when the game comes to the front, such as Alt from Alt+Tab, still never reads. A held key cannot trigger a second read. It sends no game input and uses no clipboard, process memory, saved screenshots or network service. It leaves game files untouched. Inventory tracking also reads visible equipment icons and the Inventory heading from that crop.

Windows OCR can miss modifiers or read numbers incorrectly. Overlapping cards, tinted displays, very small text and unusual layouts may affect recognition. Tier labels in details are estimates from value ranges. Use the game's advanced display to confirm.

