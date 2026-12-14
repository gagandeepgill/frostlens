`# FrostLens
`
`## Getting started with Ice Shot
`
`Hover an identified item. Read the short check by the tooltip first. Diamonds identify useful stats. Three matching stats can still have small values, so check the numbers before swapping. If the area around an item is busy, open the snowflake in the tray to see the same advice on the last item.
`
`- During the campaign, follow [Fubgun’s leveling guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye-leveling-guide). Look for movement speed on boots and added attack damage on rings and gloves.
`- At your first maps, use Early. If you keep dying, compare life, evasion and elemental resistances before chasing more damage.
`- Once you survive comfortably, try Midgame for quiver damage and speed. Hybrid is for Ghost Dance. Critical is optional if you invest in critical hits. See [the build guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye).
`
`## Compare your gear
`
`1. Hover a piece you're wearing. Click the snowflake in the Windows tray to open the gear guide.
`2. Check the name and numbers under Last hover. For rings, choose **Ring 1** or **Ring 2**. Select **Use as my …** and **Apply changes**. The active ring is the one future hovers compare against. You can switch rings without overwriting either one.
`3. Hover another item of the same type. The arrow goes from saved to hovered. For example, 20% → 30% means ten percentage points more movement speed. The guide lists the shared stats, with changed values first.
`4. After a swap, repeat the first two steps. To remove a reference, select the gear type, choose **Clear**, then apply. **Undo** reverts a pending edit. **Cancel** exits without applying it.
`
`Each built-in Ice Shot profile can remember a bow, quiver, helmet, body armour, gloves, boots, belt, amulet and two rings. These references last until you close FrostLens. FrostLens can't see what you equip. You choose the references. Examples cannot replace real items.
`
`Compare only the numbers shown. FrostLens keeps physical and elemental bow damage rates separate and compares added attack damage within the same element. It uses displayed evasion, armour and energy shield totals. Unreadable or missing values don't become zero. It can't measure total character damage, resistance caps or all unique effects. Custom rules still highlight stats. The [comparison mockups](concepts/README.md) are separate experiments.
`
`## Setup
`
`Run FrostLens.exe on Windows with English OCR installed. Use the English PoE 2 client in windowed or borderless mode. Hover an identified item. You can move within its inventory box or across a visible tooltip. FrostLens follows the tooltip until PoE 2 hides or changes it, or loses focus.
`
`The legend fits under the name on the left. A current Greatbow estimate can appear on the right. Each side shrinks independently to fit clear space. Crowded tooltips use an external bar above or below the item. Narrow bars wrap the legend into two rows. If there’s no clear space, FrostLens skips that label and keeps the stat colors. Green means damage, blue defense, purple high priority for this build and yellow situational. Original means no tint. Diamonds mark targets for the selected gear slot. Verify actual rolls, resistance caps and skill requirements before switching items.
`
`Click the snowflake in the Windows system tray, or run FrostLens.exe again, to switch builds. The picker can rescore the last hover. Right-click the snowflake to hide the color legend, show the detailed side panel, pause or exit. The build is saved under %LOCALAPPDATA%/FrostLens/profiles.tsv. Display toggles last for the session.
`
`## How it works
`
`The external click-through window tints blue, pale cyan and muted gold pixels in recognized stat rows. PoE 2 still renders the original letters. The legend and hint use Cambria. The app samples visible screen pixels locally when the game is active. It sends no game input and uses no clipboard, process memory, saved screenshots or network service. It does not modify game files or expose hidden Alt data or market prices.
`
`Windows OCR can miss modifiers or read numbers incorrectly. Overlapping cards, tinted displays, very small text and unusual layouts may affect recognition. Tier labels in details are estimates from value ranges. Use the game's advanced display to confirm.
`
`## Build references
`
`Early, Midgame and Hybrid follow the Ice Shot Deadeye guide at https://mobalytics.gg/poe-2/builds/ice-shot-deadeye . Critical is an optional local preset for players switching to crit. The profiles are editable through custom rules, and do not auto-sync with the guide.
`
`The embedded base and roll data comes from https://github.com/Lailloken/Exile-UI/tree/9685d0110fa518f7a38b09dee959810c57f9d43a . See Exile-UI-LICENSE.txt. import_data.py verifies the two inputs by Git blob ID. The generated rolls.tsv is included.
`
`## Build and validation
`
`From Git Bash on x64 Windows with .NET Framework 4.8 and the Windows 10 SDK installed, run:
`
`    bash build.sh
`    bash build.sh test
`    ./bin/Check.exe
`    ./bin/Check.exe background
`    ./bin/Check.exe stage
`    ./bin/Check.exe picker
`    ./bin/Check.exe guide-stage
`
`Run Check.exe motion with the normal app closed to observe how long each highlight stays visible as you move. The test tracks movement distance and highlight changes for up to three minutes. It sends no input and saves no screenshots.
`
`The stage and picker tests use a generated card and a separate test profile. The optional Check.exe live test cycles the four built-in presets on a stationary game hover for up to 45 seconds. Exit the normal app before that test. The test prints counts of matching screen pixels. No image is saved.
`
`## Checks on December 14, 2026
`
`1. Correctness. The picker originally colored added cold damage but omitted it from the target count. Stripping digits leaves the word “to” between the two damage values. Targets.cs now accepts that form on quivers, gloves, rings and bows. Check.cs reproduces the original failure and checks the corrected quiver and bow counts.
`2. Regressions. A click on the native test legend reached the underlying test form. Coverage includes cursor and edge fallbacks, ambiguous rows, unchanged original colors, loss of a stable tooltip and recovery from a corrupt profile without overwriting it.
`3. Evidence. The 146 automated checks passed. The opt-in LiveCheck.cs test observed Early, Midgame, Hybrid and Critical on a quiver, boots, belt and gloves. The sampled legend appeared above the boots and belt, below the quiver and gloves. On the quiver, 2,269 of 2,464 bright source pixels on one line matched yellow for Early and 2,346 matched green for Critical. A subsequent bow test found that the original mask missed pale cyan text and the parser rejected a complete additional-arrow modifier without a numeral. After the fix, all four presets showed the legend below the bow. On the same bow, 1,695 of 1,771 sampled bright pixels matched green for physical damage and 1,970 of 2,130 matched purple for the additional arrow. The other four gear types were sampled before that final change. The metric compares RGB values at the same coordinates with a summed absolute tolerance of 100. It checks alignment, not whether every OCR reading or gear recommendation is correct.
`
`FrostLens-preview.png is the generated Skull Wrap fixture, not a gameplay capture. To reproduce the preview, pass an output PNG filename to Check.exe.
`
`## Dire Bane follow-up, Dec 14
`
`The first live check missed a pale cyan attack-speed row below the last periwinkle modifier. The old fallback legend covered it. Detect.cs now extends anchored groups through adjacent pale cyan and muted gold lettering. Marks.cs tints gold glyphs on recognized priority rows. Check.cs reproduces the original cutoff on a generated 11-modifier Greatbow, verifies the final line and title clearance and checks that light radius stays untouched.
`
`The price is a dated asking-price estimate for Conquerors of Wraeclast. The displayed 177–350 physical damage averaged over 1.27 attacks per second is 334.645 physical DPS. The market check used the official site's available listings around 13:25 Toronto time. The four +3 Greatbows at 290–380 physical DPS asked 5, 14, 20 and 25 Divine. The two with an extra arrow were at 291.01 and 291.85 physical DPS. Across other bow bases with an extra arrow and +3 projectile skills at 310–365 physical DPS, four sellers asked 6, 10, 12 and 15 Divine. No exact match in that narrower band was listed on the Greatbow base.
`
`The 12–15 Divine range is a judgment from these asks. No transaction or completed sale is implied. It expires after 24 hours. Market.cs checks the base, physical DPS, +3 projectile skills, additional arrow, maximum quality and projectile range before showing it. It stores the two official search links. Right-click the tray icon and choose Greatbow prices to check current listings in a browser. The overlay doesn't poll the site or read login credentials.
`
`[Greatbow comparison](https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl1QW2rDMBC8y3yLoNhJ6-oCPUQJYRNtikCWVGuVB0Z3L66bYne_dhnmtSOykJQMMyImcTHAgK7kPJ08oyrIIzEM3gcmOcUb1A8jw3yMT4yChcLFeeFhBpyFAd-Td2cnm4lw3Da6afX25bWFwpV84cmzdwGmVejpDtNWBevy5GxhLuQzV_UrNpTAs1Dbdfud3jd6txBaMWUoXA_1sMg0Zz0u7sV6JuHPODxWT7gxpRg2U-VaqwJ_FZd6DrIU-Zd2ZZhsyn8Vmzf9LNnpOs03Jq-2hXoBAAA)
`
`[Additional-arrow bow comparison](https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACl2P3arCMBCE32Wug6SN9UheRUSiWWUhTWKT-kPJu0vsOVjPXu0y7HwzE1I2eUzQE0LMHDw0zM2wM0dHKOKtJ-jdhPyMVFVvIXBml2mYBbbQoEd0fOK8qg-HppWtks3mR0HgZtxIldCzh1YCvXlAqyJgOVWOhT4bl6iIX7Nh9DQbqe22W8uulWuUfdkvwHOgw-JerCeT6RKG51evO5kY_OoY7iilCNB15NiTz0uTf5G-gNHG9OnRyL8mm67UeQHtdwx5TQEAAA)
`
`Final check, Dec 14 at 13:29 Toronto time. With the cursor immediately below Dire Bane, the bottom price hint initially disappeared. The price now uses the available space above the legend in this case. The live game window showed “Strong fit”, 335 pDPS and 12–15 div above the legend, the full title, green physical damage and attack speed, purple additional arrow and projectile levels, yellow accuracy and unchanged light radius. The app sent no game input. The native test executable passed 159 checks while the estimate was in date. Run Check.exe bow-preview Dire-Bane-preview.png to produce a synthetic preview. Its default cursor position allows the price below the item. The live market can change independently of that preview.
`
`## Moving inside an item
`
`The previous six-pixel movement threshold canceled both an in-flight read and an existing highlight. The timer now uses movement to request a fresh check of the visible text. A matching tooltip keeps its overlay without another OCR pass. Title glyphs are checked separately so switching between similar items can invalidate the result. A small region around the cursor is skipped during comparison. The app cannot hold open a tooltip that the game itself dismisses.
`
`Check.cs drives the timer with synthetic game frames and pointer positions. The regression failed on the original movement reset, then caught a stale highlight on a title-only change. It also covers a cursor over text, loss of focus during OCR, an empty frame and tint without the underlying text. The pointer substitute is compiled only into Check.exe.
`
`On Dec 14, the live motion test held one highlight across 87 samples with up to 96 pixels of movement. The next highlight appeared 328 ms after the previous one cleared. The second stayed for 182 samples and up to 72 pixels of movement. The live window showed Brood Flight, a Fire Quiver, with its own highlights. The distances measure the larger horizontal or vertical displacement from each starting position. The test tracked visible overlay instances and did not record the game screen. Check.exe motion-stage opens a standalone native card for reproducing movement without a game session.
`
`
`## Responsive tooltip layout, Dec 14
`
`Detect.Find estimates the capture width from the game height. A dark capture margin alone doesn't tell us how wide the item is. Corners.Find checks for the title border on each side and reserves space around the cursor, all OCR boxes and the first modifier. It also checks pixels for content OCR missed. The external bars use the original screen crop. Bright inventory art can suppress a label. The checks run when a hover is recognized.
`
`Check.CornerChecks covers 720, 900, 1080, 1369, 1440 and 2160 pixel heights. It also uses the ten example item types with short headers and a long line across both corners. The native Skull Wrap test passed a click through the left legend. A saved Dire Bane capture had room for two 166 × 136 pixel panels and still matched the hover detector after compositing. These are fixture and capture checks. The earlier live results above predate this layout.
`
`
`## Gear guide checks, Dec 14
`
`Check.GuideChecks covers four Ice Shot profiles and ten example item types. Boots with 1% movement speed, 1 life and 1% fire resistance used to earn “Strong fit”. They now prompt a speed comparison. A bow with attack speed in the fourth property lost its comparison when the calculation read only the three-line summary. Market.PhysicalDps now checks the complete property list and rejects duplicate or malformed values.
`
`Check.GuidePickerChecks covers confirming, undoing, canceling and clearing a reference. The native guide-stage uses fictional boots and exits without writing a profile. The saved Dire Bane capture read 335 physical damage per second. The 290 comparison value came from an example bow. A busy background can suppress the inline strip. No live game test was performed for the guide change.
`
`## All-slot checks, Dec 14
`
`The original reference reader rejected the quiver fixture. Check.SlotChecks now covers every supported gear type with each of the four built-in profiles. It also exercises individual ring replacement, mixed damage types, duplicate lines, missing values and total defenses. The background suite passed 539 checks. BackgroundPickerChecks uses detached controls and verifies that the picker never creates a desktop window. It doesn't exercise window activation or visual alignment.
`
`Launch FrostLens.exe once with \`--check-hover\` and redirected standard output for a ten-minute local status trace. It reports foreground changes, slot types, row counts, visibility, eligibility, shared stat counts and stable rechecks. It doesn't save item names or screenshots. A duplicate launch with this flag exits without opening the picker.
`
`The 2560 × 1369 PoE 2 session showed stable overlays on gloves, body armour, a helmet, a quiver, boots and a belt. The overlay hid when the game lost focus. No shared comparison was recorded in that session. The numeric comparisons, including rings, were verified using fixtures.
