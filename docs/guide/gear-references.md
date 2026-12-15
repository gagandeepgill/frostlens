# Gear references and build references

Part of the [FrostLens player guide](../../README.md#guides).

## Compare your gear

### Load your equipped gear together

The bundled PoB calculation engine does not download a character or create an import file. The desktop app handles the import. Gear references persist. Link the XML and confirm character totals again after restarting. Pressing I checks icons and cannot read hidden rolls. The tray’s XML link is for calculations and does not write your rolls to disk.

1. In [Path of Building Community for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2), import your character’s **items**. Selecting a character list alone won’t work.
2. Right-click the FrostLens snowflake. Choose **Import equipped gear from PoB 2…**, pick weapon set 1 or 2 and select `poe_api_response.json` in Path of Building’s working folder. [PoB’s downloader](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/blob/dev/src/Classes/PoEAPI.lua) writes the latest response there when it has write access. Another request may replace it. Keep that file private.
3. Verify the character, league, file time, active build and matched positions before choosing **Yes**. The dialog warns when the file is more than an hour old; an old import waits for your next I press before Shift uses it. Yes replaces the current build’s saved references. A position the file shows empty is cleared. A position with an item the import can’t read (unidentified, unknown base, unreadable rolls, no swap weapon) keeps its saved item, marked Hold Alt again, and the dialog says why. Yes also removes this preset’s PoB build link. Choose **No** to keep your existing set. The selected weapon set determines the weapon and offhand. Both rings keep their own positions.
4. Hover a candidate and hold **Alt**. The arrow goes from equipped to candidate. For boots, 20% → 30% means ten percentage points more movement speed. Click the snowflake for the full list of shared stats. Select Ring 1 or Ring 2 when comparing rings.

Each preset keeps a separate loadout. The build menu and gear guide show its imported character and weapon set. Importing the same character, either weapon set, leaves other presets alone. Importing a different character removes other presets’ Alt saves and marks their imported gear Hold Alt again; the dialog names each preset and what it loses first. A preset that was never imported keeps its Alt saves and takes the imported character as its own. Nothing is copied across presets. Import the same character and set into each preset you want to use.

This is a snapshot. Repeat the import to refresh all slots together or after restarting FrostLens. No login or API key goes into FrostLens. If the file is missing, the base is unknown, or the values can’t be read, you can still set an individual reference.

### Set or clear one reference

1. Hold **Alt** over an equipped item until the highlights appear, then release it. Open the snowflake and check the name and values under Last check.
2. For rings, choose **Ring 1** or **Ring 2**. Select **Use as my …** and **Apply changes**.
3. To remove a reference, select the gear type, choose **Clear**, then apply. **Undo** reverts a pending edit. **Cancel** exits without applying it.

Each built-in Ice Shot profile can remember a bow, quiver, helmet, body armour, gloves, boots, belt, amulet and two rings. These ten positions are saved locally. Shift refreshes supported slots when the equipped item is visible. Examples cannot replace real items.

Compare only the numbers shown. FrostLens keeps physical and elemental bow damage rates separate and compares added attack damage within the same element. It uses displayed evasion, armour and energy shield totals. Unreadable or missing values don't become zero. It can't measure total character damage, resistance caps or all unique effects. Custom rules still highlight stats. The [comparison mockups](../../concepts/README.md) are separate experiments.

## Build references

Early, Midgame and Hybrid follow the Ice Shot Deadeye guide at https://mobalytics.gg/poe-2/builds/ice-shot-deadeye . Critical is an optional local preset for players switching to crit. The profiles are editable through custom rules, and do not auto-sync with the guide.

The embedded base and roll data comes from https://github.com/Lailloken/Exile-UI/tree/9685d0110fa518f7a38b09dee959810c57f9d43a . See Exile-UI-LICENSE.txt. import_data.py verifies the two inputs by Git blob ID. The generated rolls.tsv is included.

