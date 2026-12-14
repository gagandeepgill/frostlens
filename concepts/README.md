# Should I equip this?

The current overlay counts build priorities. A bow with small rolls can match just as many priorities as the one already equipped. A player deciding whether to swap needs to see the change.

## Try it

Run `bash concepts/build.sh` from the repository root, then open `bin/FrostLens-Preview.exe`. This is a separate Windows preview. It works without a game, reads no desktop pixels, and has no access to the live overlay's saved profiles. Use Tab to move between controls, Space to switch views and the arrow keys to change the two menus.

Start with **On hover**. Dire Bane uses the visible figures from the Greatbow example. Ash Branch is made up for comparison. The sample assumes the other relevant stats are equal. The player’s actual equipped gear is unknown.

![On hover. Physical damage per second rises from 290 to 335 while skill levels and arrow count stay the same.](previews/hover.png)

Choose **Viper Arc** under Item to check, leave Ash Branch equipped and open **Side by side**. You get more damage and give up an arrow. The table shows why the bigger number alone can't settle the choice.

![Side by side. The bow gains 75 physical damage per second and loses one arrow.](previews/compare.png)

Choose **North Stride** and open **Explain stats**. The preview switches to a pair of boots. Losing 20 points of fire resistance deserves attention even though movement speed and life improve. The numbers here are the contributions from the items. Only the character panel can tell you if you still meet your target.

![Explain stats. Boots give more life and movement speed, with less fire resistance.](previews/explain.png)

**Summary** keeps the item visible next to the numbers. Try [a weaker bow](previews/keep.png) or [no equipped item](previews/first-use.png).

![Summary beside the Dire Bane tooltip.](previews/quick.png)

## Design and evidence

Checked December 14, 2026.

* [Fubgun’s Ice Shot guide](https://mobalytics.gg/poe-2/builds/ice-shot-deadeye) values weapon damage, including elemental damage. It prioritizes movement speed, life and resistances on boots. The example bows deal only physical damage. The mock averages the displayed damage range and multiplies by attacks per second, then compares the rounded results. That gives 335 for Dire Bane and 290 for the example equipped bow.
* [Path of Building for PoE 2](https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2) models skills and other character and enemy effects. [ExileLens](https://github.com/arewoz/ExileLens) uses a saved build as its comparison point. The mock labels the equipped item and limits the claim to the shown stats. It cannot predict total Ice Shot damage.
* [Resistance mechanics](https://www.poe2wiki.net/wiki/Resistance) explain why the target here is the usual 75% and why a player can lose resistance on an item while staying capped. The actual maximum can differ.
* [W3C guidance on color](https://www.w3.org/WAI/WCAG22/Understanding/use-of-color.html) supports keeping the verdict, numbers and signs readable without relying on tint. A gain shows a plus sign, a loss shows a minus sign and an unchanged value says Same.

## Recommendation

Put the compact answer over the item title. Keep the details in the picker so the player can stop and read them. Keep the market estimate separate from the equip decision. Expensive gear can be poor for the current build.

For a real comparison, the player could hover their equipped item once and confirm it in the picker. Remember it by build, weapon set and slot, with distinct left and right rings. Show its name and let the player replace or clear it. Never assume the last item hovered is equipped. If a comparison is missing, stale or unreadable, ask for a fresh reference. Verify stat requirements, resistance totals, Spirit, elemental damage and build-specific modifiers before making a recommendation on live gear. These are design proposals. The current preview operates on fixed examples.

## Validation

The test renderer exercises six sample items against seven possible references in four views. It checks missing and incompatible references, verdicts for the starter examples, identical items, gains with no hidden losses among the three tracked stats, saved selections by slot, and text height. The images are native renders of sample data. They contain no game screenshots.
