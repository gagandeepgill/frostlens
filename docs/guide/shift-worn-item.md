# Finding the worn item in a Shift comparison

Part of the [FrostLens player guide](../../README.md#guides).

**Hold Shift over the spare item.** The item you wear can appear on either side as the tooltips move. If the banner asks **Which one do you wear?**, the tags say **Left card** and **Right card** and FrostLens picks neither.

1. Release Shift. In the equipment slots above your backpack, hover the item you wear and hold **Alt**. Look for **Saved** on the card; the tray shows `Gear saved: n of 10`. A **Partial** result cannot confirm which side is equipped.
2. Release Alt. Move to the spare in your backpack or stash and hold **Shift**. The small line under the answer says **Yours is the left card (saved with Alt)** or the right one. Repeat after a swap.

If Shift has already seen an Alt inspection but cannot match the item, it asks again and its small line says why. An unchanged Equipped caption preserves an earlier Alt match. A changed item needs a new inspection.

For named bows, advanced Alt can show two separate flat Accuracy bonuses where Shift shows one total. FrostLens matches +74 and +57 to +131 when both rows are distinct, aligned and on an exact bow base. Equal repeats, overlapping lines, percentages mixed with flat rolls and partial matches cannot confirm the item. Check.BowIdentityChecks covers both column orders and both comparison modes.

This needs both Alt and equipped tracking. Alt does not need an I first: the open inventory heading, or three other worn icons FrostLens remembers, is enough proof. When a quiver covers the Inventory title, Alt can check the dim title and retry unclear advanced rolls from the same image. A repeated physical damage roll on the spare can leave the total uncertain even after the worn quiver matches. Then Shift says **Keep yours** and why: the swap is unproven, or the spare may need a higher level or more attributes. The spare's tag shows its first gain in green and first loss in red. It is not a total damage estimate.

An English “Equipped” or “Currently equipped” label takes priority. If both labels are absent, FrostLens can use the last confirmed Alt inspection for that slot on this preset. The item name, base and all stored comparison numbers must match one side exactly, with at least two numbers. Rings, matching names on both sides, changed icons and incomplete matches cannot establish a side automatically. Items saved manually, imported or tracked only through Shift cannot establish a side this way. An Alt match never overwrites your references.

Without a caption or an Alt save for the slot, FrostLens uses your usual layout: in the backpack the worn item is the **left** card, in the stash or a shop it is the **right** card. Look for **taken as yours** on the tag and **Taken as yours** in the small line. It skips rings, custom builds and the rest of the screen, and never saves an item. It does not guess when the slot has an Alt save that matches neither card, a failed or partial Alt, or a recheck: those keep their warning. A readable caption or exact Alt match takes priority. If your tooltips switch sides, right-click the snowflake and untick **Guess the worn Shift card from where the item is**; it is ticked again at the next start.

The columns follow the tooltips on screen. Once the equipped side is known, the other column shows the change. For example, 20% to 30% shows +10%, a gain of ten percentage points. Ranges keep both endpoints. Otherwise compare **Left only** and **Right only**. When space is tight, the verdict and reason take priority over the checklist and shared rows. If even the banner cannot fit outside the tooltips and cursor, it stays hidden. The panel skips unknown values, mixed slots, ambiguous pairs and layouts with no space.

