# Layout and guide checks, December 14, 2026

Dated check notes moved from the README. Newest first within each note.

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

