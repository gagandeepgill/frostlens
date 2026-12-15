# Shift and Shift + Alt comparisons

Part of the [FrostLens player guide](../../README.md#guides).

## Compare in detail with Shift + Alt

Hold **Shift + Alt** in either order over an item with two visible English tooltips. Keep both Alt and Shift checks enabled. FrostLens shows one comparison panel. Each build target gets a row with its effect when space allows. The game keeps its own advanced values and tier labels. FrostLens uses the actual rolls for the comparison. Release either key to clear the panel, then release both before checking again.

Pressing the second key cancels a pending single-key check. If the first check already ran, the second press starts one fresh comparison after at least 165 ms. Holding both keys never repeats the read. If the pair is unreadable, the game stays visible without a separate Alt panel.

Use the usual in-game price check click while holding both keys. FrostLens passes clicks through and never sends input. A sampled mouse press cancels the comparison, including one still being read. A click entirely between timer samples can pass through without clearing the panel. Releasing either key also clears it.

## Compare with Shift

Hover an identified spare and hold **Shift** while PoE 2 displays both tooltips. Start in one square until the cards appear. You can then move within a recognized item while holding Shift or Shift + Alt. A multi-cell item needs a clear selection highlight. In the stash, the highlight must be isolated and match the expected item size. Leaving the recognized area clears the comparison, even if you move back during recognition. Release and press again for another item. FrostLens puts a tag on each card and a short answer below them; Shift + Alt adds the build checklist and up to six shared numbers. Release Shift to dismiss the comparison. Press again over the next item. No import or clipboard is needed.

If a press ends without a panel, FrostLens says why for two seconds beside the card or the pointer. **Only one card showed. Press Shift again.** means the capture saw just the spare, so press again once both cards are up. **Release Shift, then press it over the item.** appears when you keep Shift held and move to another backpack square, or at least one cell across the stash or a shop: a held key never starts a new check. When both cards showed but no comparison could be built, a card that gave no item first gets one more look from the same capture, then the note gives the real reason: **Unidentified item: nothing to compare until it's identified.**, **Couldn't read the right card's item type.** (or left), **The two cards read as different items.**, **These two share no stats to compare.**, **Three cards showed. FrostLens compares two.** or **No room for the comparison here.** Shift with no item card in view stays silent, since Shift is also a play key. None of these notes takes another capture.

A click while Alt is held no longer throws away a read that has already taken its picture: the result stays up while Alt is held, but a worn item read that way is never saved (**Clicked during the read. Hold Alt again to save.**). A click before the picture still cancels the press.

The banner sits centered below the lower of the two tooltips, with a tag just above each card. If a card touches the top of the window the tags go under the cards; if the pointer sits where a tag would go, the tags step aside and the banner names the card in words (**Keep yours: the left card**). If space is tight, the table and then the small note go before the answer moves above or beside the pair.

If the worn item is missing rolls from a previous reading of the same item, both comparison modes ask **Read your worn item again** and name the slot to hold Alt on. The previous numbers help detect an incomplete read but never fill in missing rolls. A ring caption cannot identify a ring position, so neither ring gets overwritten. Check.PartialEquippedChecks covers the 30% versus 15% boots case, both tooltip orders, the manual left setting, both ring positions and a new pair.

Look for the green tag with a tick: it sits on the card to wear. FrostLens gives one of two answers and asks only when it has to (owner's call, 15 Dec 2026).

- **Swap to this** (green tag **SWAP TO THIS · BETTER**): the spare is proven better on the readable build priorities. For bows, the drawback line shows any range and accuracy cost.
- **Keep yours** (green tag **KEEP WEARING**, plus **· BETTER** when yours is proven better): anything else. A loss, a tie, an unclear roll, a requirement you may not meet or a build transition all keep what you wear, with one plain reason, for example *Not an upgrade: swapping loses 12% fire resist, 3 Dex.* Keeping costs nothing, so this never hides an upgrade.
- **Which one do you wear?** or **Read your worn item again** (amber, question mark): FrostLens has not seen your worn item, or could not read all of it. The tags just say **Left card** and **Right card**; the banner gives the one Alt step.

The other card's tag shows its first gain in green and first loss in red against the card to wear, for example **Spare · +78 evasion · −10% lightning resist**. The small line under the answer says how FrostLens knew which card is yours: the Equipped label, your Alt save, or **Taken as yours** from your usual side.

A green bow recommendation can include a gold Dexterity warning. This requires both a gain of at least 10% in displayed bow DPS and higher projectile skill levels. Dexterity must be the only lost attribute or resistance, with no Spirit loss. Check the amount in the warning against your spare Dexterity. If the swap disables a skill or item, keep your old bow until you can make up the difference. FrostLens cannot see your full character requirements.

For bows, the tag marks the bow to use. The reason and drawback describe that bow compared with the other one. If FrostLens cannot identify the equipped side, it asks instead of picking.

For Ice Shot, a bow can win despite up to 50% reduced projectile range and a loss of up to 50 points of accuracy rating. Shorter range means you may need to stand closer. The recommendation requires at least 10% more displayed bow DPS or a projectile skill level gain without lower DPS. Bow DPS here adds the displayed physical and elemental rates. A loss in either damage type, an extra arrow, a projectile level or another build priority still blocks the swap. When only the spare shows elemental DPS, KEEP can still appear if the worn bow’s physical DPS alone beats the spare’s combined damage by at least 10%, it has more arrows and projectile skill levels, and the other checks pass. This rule can’t recommend equipping a different bow. These are FrostLens rules of thumb. Your hit chance and total character damage aren't available from the two cards.

A faster quiver can cost you Accuracy or projectile skill levels. The banner shows those losses even when both items meet the same number of targets. If a number is unreadable, check the original item. A missing line in the image can still look like a missing stat.

**Check requirements before a swap.** Both modes show the candidate’s visible level and attribute requirements alongside the verdict. A higher unverified requirement blocks a green recommendation. For one comparison, right-click the snowflake and choose **Confirm totals for next comparison…**. Enter your level, Strength, Dexterity and Intelligence with the worn item equipped. FrostLens subtracts its readable flat bonuses, including all attributes, without counting bonuses from the new piece. Unclear scaling or pending gear can leave eligibility unknown. The next Shift or Shift + Alt read consumes the totals even if recognition fails. Check other gear and skill requirements separately.

**Changing builds.** Hybrid helmets and boots and Critical quivers and amulets can cost stats you still need for Early. Check the interim advice before swapping. A saved energy shield helmet and evasion chest can support Hybrid, but can’t confirm Ghost Dance. Once you’ve made the switch, check **I use Ghost Dance now** or **I use critical hits now** in the selected preset’s tray menu. Critical is optional. These checks apply for the session and reset when you replace the loadout or disable tracking. A trade-off can still need review after the switch.

The recommendation uses readable build stats on both cards. Each target can be gained or lost. Shared stats compare like rolls, including both endpoints of a damage range. Bow damage rates already include local scaling and speed. Mixed gains and losses can be a **Trade-off**. Different elements, overlapping rolls and unclear readings can prevent a pick. Custom keywords still get the checklist without an automatic recommendation.

**Gain** lists targets only the candidate meets. **Lose** lists targets only the equipped item meets. **Still need** lists targets neither meets, and **Both** lists targets they share. The checklist uses Alt’s rules for the active build and slot. Two elemental resistance rolls can meet one target. If both items meet that target, check the individual resistances before you swap.

A trade-off means you gain one priority and lose another. More targets can still come with weaker rolls. These counts cover the visible items alone. FrostLens cannot determine your character’s resistance caps or total damage. A target can appear without a numerical comparison, for example when only one item has movement speed. Check the tooltips if text is obscured or unclear.

