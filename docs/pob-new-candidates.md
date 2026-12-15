# PoB numbers for new drops (card-v1)

Issue [#34](https://github.com/gagandeepgill/frostlens/issues/34), step 1. A named rare that is not saved in the linked PoB XML can get a PoB line in Shift + Alt when its whole card is proven from the one capture. Anything less keeps the refusal. No paste, no second screen read, no input, nothing new on a timer.

## What step 1 covers

Rings, amulets, belts, helmets, body armour, gloves and boots. One to six explicit modifiers, each a single value with its advanced range. At most one implicit. Quality and printed Armour, Evasion Rating and Energy Shield on armour.

Still refused: bows, quivers, two-value rows ("Adds 10 to 20"), hybrid and other modifiers missing from `rolls.tsv`, sockets and rune rows on the new item, corrupted, magic and unique items, bases with two or more implicit lines (most belts, through their charm slot line), penalty rows.

## The five gates

| Gate | Where | What fails it |
| --- | --- | --- |
| 1. Whole card | `PobSwap.Covered` | Card touches the frame edge, title not rare colour, text pixels between or under the rows that were read, row count differs from the grammar's |
| 2. Every row named | `Model.VerifyCandidate` | A row that is not the name, exact base, class caption, Quality, a defence, Item Level, the requirement or a modifier with its range |
| 3. Every roll in range | `Model.VerifyCandidate` | Value outside the printed range, or the range is not exactly one `rolls.tsv` tier for that base at that item level. Only the first modifier may lack a tier: it is the claimed implicit |
| 4. PoB agrees with the card | `pob_swap.card_raw`, `card_matches`, `frostCard` in `pob_range.lua` | Implicit count or range differs from PoB's base; PoB's type, base, level, Str, Dex, Int, quality, armour, evasion or energy shield differs from the card; PoB re-reads any row differently or finds runes, enchants or corruption |
| 5. Swap and restore | `pob_swap.evaluate` | Not exactly one worn match, level above the saved character, the character short of the card's Str, Dex or Int with the item worn, restore failed, XML bytes changed |

The item text sent to PoB is built from the card rows only, always with `Quality: N` on armour (PoB otherwise assumes 20). No number comes from the save.

## The worn item

`pob_swap.matches` finds the equipped item in the XML. The saved text may carry the header lines PoB writes for armour (`Quality`, `Armour`, `Evasion`, `Energy Shield`, `Ward`, `Sockets`, `Rune: <name>`, `Charm Slots`, `Spirit`, `Unique ID`, `Item Level`, `LevelReq`, `Implicits`). The saved quality must equal the quality printed on the card (the reader sends it as `Quality: +N%` after the base; none printed means 0), and every saved modifier must be a card row with nothing extra. Any other header or `{…}` tag (`{crafted}`, `{fractured}`, `{desecrated}`, `{mutated}`, unknown) refuses. The Greatbow keeps its own rules.

Filled runes (step 2, PR A). A saved line `{enchant}{rune}<effect>` is the rune's effect: the tag is removed and the effect must be a card row like any other modifier. A saved `Bonded: …` rune line may be on the card or not, but the card may not show it twice or with another number. After the build loads, for every saved item with a named rune or a rune line (`saved_runes_kept`):

- PoB rebuilds the rune effects from the rune names. `describe_item` on the saved text must give back exactly the saved rune, implicit and explicit lines, `Bonded:` lines aside. A substituted legacy rune, a missing or extra effect, or a crafted, fractured, desecrated, mutated or custom row refuses.
- `frostBonded()` in `pob_range.lua` must report that the build cannot use Bonded modifiers (no `CanUseBonded` or `SocketedIdolsUseBondedModifiers` flag). Otherwise the item refuses, because its Bonded lines were left out of the comparison.

The reader keeps a rune row with no roll range (for example `+50 to maximum Mana`) as an ordinary stat, so it reaches the worker; `Check.exe gear-lab integration` checks that. If a real card printed the row differently, the worn item would not match and the line refuses.

## The request

`PobSwap.Request` sends `[worn rows, candidate rows, proof]`. The card-v1 proof is:

```
["card-v1", slot, level, str, dex, int, quality, armour, evasion, energy_shield, tag, ...]
```

One tag per modifier row, in card order: `lo-hi:t` when the range is exactly one tier, `lo-hi:?` for the claimed implicit. A missing number is `0`. A new item the reader could not prove sends `["card-none", reason]`, and the PoB line reads `PoB unavailable · <reason> · Save it in PoB to compare`. The reason comes from a fixed list: `unsupported item`, `card not fully read`, `N row(s) not proven`. A proven new item reads `PoB map · new item · <skill> DPS … · EHP …`.

`ring-v1` requests from older builds still work in the worker.

## Rows with two numbers (step 2, PR B)

A row such as `Adds 6(5-6) to 10(9-11) Cold Damage to Attacks` is proven in two places:

- Reader (`Model.TwoNumberTag`): each number inside its own printed range, low range not above the high one, and exactly one `rolls.tsv` tier for the base at the item level whose stored low equals the sum of the two low ends and whose stored high equals the sum of the two high ends. `rolls.tsv` keeps only those sums (pinned Exile-UI has no inner endpoints), so it is unchanged. A side whose range is one number may print without one (PoB's `Adds 1 to (4-6)`); such tiers are stored with one range in the table. Tag: `a1-a2/b1-b2:t`. A two-number row is never the claimed implicit.
- Worker (`pob_swap.affixes`, `frostAffix` in `pob_range.lua`): PoB's own item modifiers must hold exactly one prefix or suffix whose text is `Adds (a1-a2) to (b1-b2) <label>` and whose weights let it roll on that base. None, two, or an unknown base refuses.

The ordinary checklist roll match (`MatchRoll`) is unchanged. Limits: checked on generated frames only; that the game prints a range after each of the two numbers is an assumption, and another layout refuses. A digit misread inside the same range passes unless a printed property catches it.

## Known limits

- With 1 to 6 modifiers a dropped row is caught by gate 1 (leftover pixels) and gate 4 only, not by a count of six.
- A digit misread inside the same roll range passes unless it changes quality or a defence.
- Checked on generated frames and mocked engine replies. No real Shift + Alt card has been run through this path, and real tooltips may place Item Level or the class caption differently. A wrong guess refuses; it does not invent.
- Worn items with filled runes are checked against generated cards and real PoB 0.26.0 rune data only. That the game prints a rune effect as a plain row, with no tag or range, is an assumption; a different layout refuses. A new candidate with runes still refuses (step 3).

## Checks

- `python -B tests/new_candidate.py`: worker refusals and the exact item text (`CardTest`), ring-v1 unchanged (`RingTest`), saved worn quality (`WornTest`) and filled runes (`RuneTest`). Runs in the cloud.
- `bash build.sh test`, `GearLabChecks.NewCandidate`: one generated card per slot accepted, then each OCR-dropped row, extra row, out-of-range roll, penalty row, non-rare title, clipped card and stray pixels rejected, and the request carries the proof or the reason. Runs on the owner's PC.
- `./bin/Check.exe gear-lab integration`: real PoB 0.26.0, new ring absent from the XML, one row dropped gets none, worn gloves with quality, worn helmet with a Perfect Mind Rune against a fresh helmet card through `frostCard` (wrong energy shield or a missing rune row gets none), XML hash unchanged. Runs on the owner's PC.
