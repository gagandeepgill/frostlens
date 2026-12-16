"""Evaluate verified item evidence against one linked XML revision."""
import base64
from collections import Counter
import hashlib
import json
import math
import os
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parent
EXILE = ROOT / "ExileLens-26968f47dadf71fa1e5055be8459dc069c9a4d22"
POB = ROOT / "PathOfBuilding-PoE2-0.26.0"
UNVERIFIED = "PoB unavailable · No verified saved pair"
# card-plain (plain Shift): why the character could not judge, for the banner.
PLAIN_WORN = "PoB plain · worn item not in saved character"
PLAIN_SPARE = "PoB plain · spare not proven"
PLAIN_NEEDS = "PoB plain · attributes too low for the spare"


def key(line):
    return " ".join(line.lower().split())


QUALITY = "+20% to maximum quality"
RANGE = "50% reduced projectile range"
RUNE = "{enchant}{rune}"
BONDED = "bonded: "
# Source tags PoB 2's character import writes in front of a modifier. They say
# where the modifier came from; the text after them is the row the card prints,
# and it is still compared exactly. Any other tag refuses.
SOURCE_TAGS = ("{fractured}", "{desecrated}", "{crafted}")


def untagged(line):
    """The modifier text after its source tags (each at most once), or None when another tag stays."""
    used = set()
    while (tag := next((t for t in SOURCE_TAGS if line.startswith(t)), None)) and tag not in used:
        used.add(tag)
        line = line.removeprefix(tag)
    return None if "{" in line else line


def card_rows(mods, rows):
    """Every saved modifier but a Bonded rune line is a card row, and the card has nothing extra.

    Bonded rune lines do nothing for a build that cannot use them (checked
    after loading). The card may show them or not, but never twice or with
    another number.
    """
    extra = Counter(rows)
    extra.subtract(line for line in mods if not line.startswith(BONDED))
    if any(n < 0 for n in extra.values()):
        return False
    extra.subtract(line for line in mods if line.startswith(BONDED))
    return all(n <= 0 for n in extra.values())


def greatbow(raw, visible):
    """Require actual quality, damage and speed in addition to every saved roll."""
    lines = [key(line) for line in raw.splitlines() if line.strip()]
    seen = [key(line) for line in visible]
    if (len(seen) < 8 or lines[:3] != ["rarity: rare", *seen[:2]] or seen[1] != "greatbow"
            or not re.fullmatch("[a-z]+ [a-z]+", seen[0])):
        return None
    quality = re.fullmatch(r"quality: ([1-9]|[1-3][0-9]|40)", seen[2])
    damage = re.fullmatch(r"physical damage: ([1-9][0-9]{0,3})[-–]([1-9][0-9]{0,3})", seen[3])
    speed = re.fullmatch(r"attacks per second: ([0-4][.][0-9]{1,2})", seen[4])
    if not quality or not damage or not speed:
        return None
    header = []
    for index, line in enumerate(lines[3:], 3):
        count = re.fullmatch(r"implicits: ([2-9])", line)
        if count:
            break
        if not re.fullmatch(r"(item level|levelreq): [0-9]+|quality: [0-9]+|sockets: [s ]+|rune: [a-z' ]+"
                            r"|unique id: [0-9a-f]+", line):
            return None
        header.append(line)
    else:
        return None
    if [x for x in header if x.startswith("quality:")] != [seen[2]]:
        return None
    mods = lines[index+1:]
    implicit = mods[:int(count[1])]
    if ([x for x in implicit if not x.startswith("{enchant}{rune}")] != [QUALITY, RANGE]
            or len(mods) <= len(implicit) or mods.count(QUALITY) != 1 or mods.count(RANGE) != 1):
        return None
    rolls = [x.removeprefix(RUNE) if x.startswith(RUNE) else untagged(x) for x in mods]
    if None in rolls or not card_rows(rolls, seen[5:]):
        return None
    return dict(quality=int(quality[1]), low=int(damage[1]), high=int(damage[2]), speed=float(speed[1]))


def verify_bow(engine, raw, visible):
    parsed = engine.parse_item(raw)
    item = parsed.get("item") or {}
    if (not parsed.get("parse_ok") or not item.get("identified") or item.get("unparsed_mod_lines") != 0
            or item.get("type") != "Bow" or key(item["base_name"]) != key(visible[1])):
        return False
    if key(visible[1]) != "greatbow":
        return True
    proof = greatbow(raw, visible)
    if not proof or item.get("quality") != proof["quality"]:
        return False
    rows = engine._call("describe_item", {"item_raw": raw})
    # PoB may substitute a different rune for a legacy rune name. Never
    # accept that substitution just because the new modifier also parses.
    if [key(r["line"]) for r in rows["implicit"]] != [QUALITY, RANGE]:
        return False
    # Bonded lines aside on both sides: greatbow() already held the card's
    # Bonded rows to the saved ones, and observed() refuses a build that can use them.
    actual = [key(row["line"]) for group in ("rune", "implicit", "explicit", "enchant")
              for row in rows[group] if not key(row["line"]).startswith(BONDED)]
    return sorted(actual) == sorted(x for x in map(key, visible[5:]) if not x.startswith(BONDED))


def observed(row, visible, proof):
    if (row.get("invalid") or key(row.get("base", "")) != key(visible[1])
            or key(row.get("name", "")).split(",")[0] != key(visible[0])):
        return False
    if proof is None:
        return row.get("reach") == 1
    # The game and pinned engine round halfway attack rates differently.
    return (row.get("reach") == 0.5 and not row.get("bonded")
            and all(row.get(k) == proof[k] for k in ("quality", "low", "high"))
            and abs(row["speed"] - proof["speed"]) <= 0.01001)


def bow_swap(engine, slot, raw, worn_raw, worn, candidate, card=None):
    """card: a proven card-v2 bow, already checked against PoB by card_matches."""
    pairs = ((worn_raw, worn),) if card else ((worn_raw, worn), (raw, candidate))
    if slot != "Weapon 1" or not all(verify_bow(engine, text, seen) for text, seen in pairs):
        return None
    before = engine.get_equipment()
    host = engine._session.host
    host._dostring("frostBegin()", "begin range check")
    try:
        result = engine.evaluate_candidate(slot, raw, context="MAP")
    finally:
        host._dostring("return frostEnd()", "finish range check")
        try:
            trace = json.loads(host.lua.lua_tolstring(host.state, -1, None))
        finally:
            host.lua.lua_settop(host.state, 0)
    if not result["restore"]["pass"] or engine.get_equipment() != before or trace[0] != trace[-1]:
        engine.invalidate_build()
        return None
    if card:
        proof = (dict(quality=card["quality"], low=card["low"], high=card["high"], speed=card["speed"] / 100)
                 if key(candidate[1]) == "greatbow" else None)
    else:
        proof = greatbow(raw, candidate)
    if (not observed(trace[0], worn, greatbow(worn_raw, worn)) or
            not any(observed(row, candidate, proof) for row in trace[1:-1])):
        return None
    return result


# Header lines PoB writes in front of the modifiers of a saved item. A rune
# name is only a header: its effect lines are checked against the card, and
# after loading, against PoB's own rebuild of that rune (saved_runes_kept).
HEADER = re.compile(r"(item level|levelreq|implicits|charm slots|spirit|armour|evasion|energy shield|ward"
                    r"|quality): *[0-9]+|sockets: [s ]+|rune: [a-z' ]+|unique id: [0-9a-f]+")


def has_runes(raw):
    """A rune effect line or a named rune in a socket."""
    return any(key(line).startswith(RUNE) or re.fullmatch(r"rune: (?!none$).+", key(line))
               for line in raw.splitlines())


def matches(raw, visible):
    """The saved text is the item on the card: same name, base, quality and every modifier."""
    lines = [key(line) for line in raw.splitlines() if line.strip()]
    seen = [key(line) for line in visible]
    if len(seen) >= 2 and seen[1] == "greatbow":
        return greatbow(raw, visible) is not None
    if len(seen) < 4 or lines[:3] != ["rarity: rare", *seen[:2]]:
        return False
    # The reader puts the printed quality, when it read one, right after the base.
    printed = re.fullmatch(r"quality: \+([1-9]|[12][0-9]|30)%", seen[2])
    rows = seen[3:] if printed else seen[2:]
    saved = 0
    mods = []
    for line in lines[3:]:
        quality = re.fullmatch(r"quality: *([0-9]+)", line)
        if quality:
            saved = int(quality[1])
        elif HEADER.fullmatch(line):
            continue
        elif line.startswith(RUNE) and "{" not in line.removeprefix(RUNE):
            # A filled rune's effect.
            mods.append(line.removeprefix(RUNE))
        elif untagged(line) is None:
            # Any tag but a source tag (mutated, custom, range, enchant, ...) refuses.
            return False
        else:
            mods.append(untagged(line))
    if saved != (int(printed[1]) if printed else 0):
        return False
    return card_rows(mods, rows)


def saved_runes_kept(engine, raw):
    """PoB rebuilds rune effects from the rune names. It must give back the saved lines unchanged."""
    if not has_runes(raw):
        return True
    rows = engine._call("describe_item", {"item_raw": raw})
    # A source tag is fine on a saved modifier (PoB 2's import writes them), never on a rebuilt rune effect.
    if rows.get("corrupted") or any(row.get(flag) for group in ("rune", "implicit", "explicit", "enchant")
                                    for row in rows.get(group, [])
                                    for flag in ("mutated", "custom") + (("fractured", "desecrated", "crafted")
                                                                        if group in ("rune", "enchant") else ())):
        return False
    actual = [key(row["line"]) for group in ("rune", "implicit", "explicit", "enchant")
              for row in rows.get(group, []) if not key(row["line"]).startswith(BONDED)]
    lines = [key(x) for x in raw.splitlines() if x.strip()]
    start = next((i + 1 for i, line in enumerate(lines) if line.startswith("implicits: ")), None)
    if start is None:
        return False
    saved = [line.removeprefix(RUNE) if line.startswith(RUNE) else untagged(line) for line in lines[start:]]
    if None in saved:
        return False
    return sorted(actual) == sorted(x for x in saved if not x.startswith(BONDED))


def bonded_usable(engine):
    """Whether the loaded build can use Bonded rune modifiers."""
    return lua(engine, "return frostBonded()", "bonded check") is not False


# These bases have one unconditional resistance implicit and no sockets.
# The reader separately validates the advanced roll ranges and card coverage.
RINGS = {
    "ruby ring": ("fire", 20, 30, 8),
    "sapphire ring": ("cold", 20, 30, 12),
    "topaz ring": ("lightning", 20, 30, 16),
    "amethyst ring": ("chaos", 7, 13, 20),
}
PREFIX = {
    "to maximum life", "to maximum mana", "to accuracy rating", "to evasion rating",
    "% increased lightning damage", "% increased fire damage", "% increased cold damage",
    "% increased chaos damage",
}
SUFFIX = {
    "% to fire resistance", "% to cold resistance", "% to lightning resistance",
    "% to chaos resistance", "% to all elemental resistances", "% increased mana regeneration rate",
    "% increased cast speed", "to dexterity", "to strength", "to intelligence", "to all attributes",
}


def new_ring(candidate, proof, root):
    if not proof or len(proof) != 2 or proof[0] != "ring-v1" or len(candidate) != 9:
        return None
    name, base, implicit, *explicit = map(key, candidate)
    if base not in RINGS or not re.fullmatch(r"[a-z]+ [a-z]+", name):
        return None
    element, low, high, minimum = RINGS[base]
    level = proof[1]
    build = root.find("Build")
    if (not re.fullmatch(r"[1-9]\d?|100", level) or build is None
            or not minimum <= int(level) <= int(build.get("level", "0"))):
        return None
    roll = re.fullmatch(r"\+(\d+)% to " + element + " resistance", implicit)
    if not roll or not low <= int(roll[1]) <= high:
        return None
    kinds = set()
    for line in explicit:
        mod = re.fullmatch(r"(\+?)[1-9]\d{0,2}(%?) ([a-z ]+)", line)
        if not mod or bool(mod[1]) != mod[3].startswith("to "):
            return None
        kinds.add((mod[2] + " " + mod[3]).strip())
    if (len(kinds & PREFIX) != 3 or len(kinds & SUFFIX) != 3
            or "% to " + element + " resistance" in kinds):
        return None
    # Use the actual roll text. The full original modifiers must parse and
    # match the engine's temporary equipment after the swap.
    return "\n".join(["Rarity: RARE", *candidate[:2], "LevelReq: " + level,
                      "Implicits: 1", *candidate[2:]])


# card-v1: a named rare proven row by row from one Shift + Alt capture.
# The reader proves every roll against rolls.tsv. The worker proves the base,
# implicits, requirements, quality and defences against the pinned PoB.
CARD_SLOTS = {"rings": "Ring", "amulets": "Amulet", "belts": "Belt", "helmets": "Helmet",
              "body armours": "Body Armour", "gloves": "Gloves", "boots": "Boots"}
# card-v2 (step 2, PR C): five more fixed fields after the card-v1 ones.
WEAPON_SLOTS = {"bows": "Bow", "quivers": "Quiver"}
# The only engine slot simulated for each. A bow in the second weapon set refuses.
WEAPON_ENGINE_SLOT = {"Bow": "Weapon 1", "Quiver": "Weapon 2"}
ARMOUR = {"Helmet", "Body Armour", "Gloves", "Boots"}
PAIRS = re.compile(r"[1-9]\d{0,3}-[1-9]\d{0,3}(?:,[1-9]\d{0,3}-[1-9]\d{0,3}){0,2}")
REASONS = {"unsupported item", "card not fully read", *(f"{n} row{'s' if n > 1 else ''} not proven"
                                                        for n in range(1, 10))}
MODIFIER = re.compile(r"(\+?)([1-9]\d{0,2})(%?) ([a-z ]+)")
# "Adds 19 to 35 Physical Damage" with tag "17-25/28-41:t" (step 2, PR B).
TWO = re.compile(r"adds ([1-9]\d{0,3}) to ([1-9]\d{0,3}) ([a-z ]+)")
TWO_TAG = re.compile(r"([1-9]\d{0,3})-([1-9]\d{0,3})/([1-9]\d{0,3})-([1-9]\d{0,3}):t")


def pob_side(low, high):
    """PoB's text for one side of a two-number modifier."""
    return str(low) if low == high else f"({low}-{high})"


def card_proof(candidate, proof, root):
    """Check the card-v1 or card-v2 fields that need no engine. Return the parsed proof."""
    version = proof[0] if isinstance(proof, list) and proof else None
    size, tags_max, slots = {"card-v1": (10, 8, CARD_SLOTS), "card-v2": (16, 10, WEAPON_SLOTS)}.get(version, (0, 0, {}))
    if version == "card-plain" and len(proof) > 1:
        # Same fixed fields as card-v1 (card-v2 for a bow or quiver), then one
        # "p" per modifier row: up to three implicits and six explicits.
        size, tags_max, slots = (16 if proof[1] in WEAPON_SLOTS else 10), 9, {**CARD_SLOTS, **WEAPON_SLOTS}
    if (not size or not size + 1 <= len(proof) <= size + tags_max
            or not all(isinstance(x, str) for x in proof) or len(candidate) != len(proof) - size + 2):
        return None
    _, slot, level, *numbers = proof[:10]
    weapon = proof[10:size]
    tags = proof[size:]
    kind = slots.get(slot)
    name, base = map(key, candidate[:2])
    build = root.find("Build")
    if (not kind or not re.fullmatch(r"[1-9]\d?|100", level) or build is None
            or not re.fullmatch(r"[a-z]+ [a-z]+", name) or not re.fullmatch(r"[a-z]+(?: [a-z]+){0,3}", base)
            or not int(level) <= int(build.get("level", "0"))
            or not all(re.fullmatch(r"0|[1-9]\d{0,4}", x) for x in numbers)):
        return None
    strength, dexterity, intelligence, quality, armour, evasion, shield = map(int, numbers)
    if (max(strength, dexterity, intelligence) > 999 or quality > (40 if kind == "Bow" else 20)
            or (kind not in ARMOUR | {"Bow", "Quiver"} and (quality, armour, evasion, shield) != (0, 0, 0, 0))
            or (kind in WEAPON_SLOTS.values() and (armour, evasion, shield) != (0, 0, 0))):
        return None
    numbers = dict(low=0, high=0, elemental=[], chaos="0", crit=0, speed=0)
    if weapon:
        low, high, elemental, chaos, crit, speed = weapon
        if (not all(re.fullmatch(r"0|[1-9]\d{0,3}", x) for x in (low, high, crit, speed))
                or not (elemental == "0" or PAIRS.fullmatch(elemental))
                or not (chaos == "0" or re.fullmatch(r"[1-9]\d{0,3}-[1-9]\d{0,3}", chaos))):
            return None
        numbers = dict(low=int(low), high=int(high), crit=int(crit), speed=int(speed), chaos=chaos,
                       elemental=[] if elemental == "0" else sorted(elemental.split(",")))
        if kind == "Bow" and not (0 < numbers["low"] <= numbers["high"] and numbers["crit"] and 0 < numbers["speed"] < 500
                                  and all(int(a) <= int(b) for a, b in (x.split("-") for x in
                                                                        numbers["elemental"] + [chaos][:chaos != "0"]))):
            return None
        if kind == "Quiver" and (numbers["low"], numbers["high"], numbers["elemental"], numbers["chaos"],
                                 numbers["crit"], numbers["speed"]) != (0, 0, [], "0", 0, 0):
            return None
    rows, labels, claimed, proven = [], set(), 0, False
    for line, tag in zip(candidate[2:], tags):
        if version == "card-plain":
            two, mod = TWO.fullmatch(key(line)), MODIFIER.fullmatch(key(line))
            if tag != "p" or not (two or mod) or (mod and bool(mod[1]) != mod[4].startswith("to ")):
                return None
            label = "adds to " + two[3] if two else mod[3] + " " + mod[4]
            if label in labels:
                return None
            labels.add(label)
            rows.append(dict(line=line, plain=True))
            continue
        if tag == "=":
            # A fixed base implicit (card-v2 only), before any claimed or tiered row.
            if not weapon or proven or claimed or "{" in line or not re.fullmatch(r"[a-z0-9 +%]+", key(line)):
                return None
            rows.append(dict(line=line, tier=False, fixed=True))
            continue
        two, pair = TWO.fullmatch(key(line)), TWO_TAG.fullmatch(tag)
        if two or pair:
            if not two or not pair:
                return None
            a, b = int(two[1]), int(two[2])
            a1, a2, b1, b2 = map(int, pair.groups())
            if not (a1 <= a <= a2 and b1 <= b <= b2 and a1 <= b1 and a2 <= b2) or (a1, b1) == (a2, b2):
                return None
            label = "adds to " + two[3]
            if label in labels:
                return None
            labels.add(label)
            proven = True
            rows.append(dict(line=line, tier=True, two=f"adds {pob_side(a1, a2)} to {pob_side(b1, b2)} {two[3]}"))
            continue
        mod = MODIFIER.fullmatch(key(line))
        span = re.fullmatch(r"([1-9]\d{0,2})-([1-9]\d{0,2}):([t?])", tag)
        if not mod or not span or bool(mod[1]) != mod[4].startswith("to "):
            return None
        low, high, value = int(span[1]), int(span[2]), int(mod[2])
        if not low <= value <= high < 1000:
            return None
        # A row that matches no roll tier can only be the one leading implicit.
        # Bases with two or more implicit lines stay refused in step 1.
        if span[3] == "t":
            proven = True
        elif proven or claimed:
            return None
        else:
            claimed += 1
        label = mod[3] + " " + mod[4]
        if label in labels:
            return None
        labels.add(label)
        rows.append(dict(line=line, low=low, high=high, tier=span[3] == "t"))
    if not proven and version != "card-plain":
        return None
    return dict(plain=version == "card-plain", kind=kind, level=int(level), str=strength, dex=dexterity, int=intelligence,
                quality=quality, armour=armour, evasion=evasion, shield=shield, rows=rows, **numbers)


def card_raw(engine, candidate, card):
    """Split implicits by the pinned base and build the item from the card rows only."""
    base = engine._call("get_base_implicits", {"base_name": candidate[1]})
    lines = [key(line) for line in base["lines"]]
    count = len(lines)
    rows = card["rows"]
    # At most one implicit proven by its range. Fixed implicits (card-v2) are
    # proven by exact equality with the base and nothing else.
    if (sum(not row.get("fixed") for row in rows[:count]) > 1 or len(rows) - count not in range(1, 7)
            or not all(row["tier"] for row in rows[count:])):
        return None
    for line, row in zip(lines, rows):
        if "two" in row:
            return None
        if row.get("fixed"):
            if line != key(row["line"]):
                return None
            continue
        shown = re.sub(r"[1-9]\d{0,2}", f"({row['low']}-{row['high']})", key(row["line"]), count=1)
        if line != shown:
            return None
    if card["kind"] == "Bow" and card["quality"] > 20 and QUALITY not in lines:
        return None
    card["implicits"] = count
    # Always write the quality: PoB assumes a default quality for weapons otherwise.
    quality = ["Quality: " + str(card["quality"])] if card["kind"] in ARMOUR | {"Bow", "Quiver"} else []
    return "\n".join(["Rarity: RARE", *candidate[:2], *quality, "LevelReq: " + str(card["level"]),
                      "Implicits: " + str(count), *candidate[2:]])


def plain_fits(template, line):
    """A base implicit as PoB writes it ("+(20-30)% to cold resistance") against
    the printed row: same text, every number inside its own range."""
    parts = re.split(r"\((\d+)-(\d+)\)", template)
    pattern = "".join(re.escape(p) if i % 3 == 0 else ("([1-9]\\d{0,3})" if i % 3 == 1 else "")
                      for i, p in enumerate(parts))
    found = re.fullmatch(pattern, line)
    if not found:
        return False
    bounds = [(int(parts[i]), int(parts[i + 1])) for i in range(1, len(parts), 3)]
    return all(low <= int(v) <= high for v, (low, high) in zip(found.groups(), bounds))


def rollable(engine, base, line):
    """How many tiers that roll on this base have this text and hold its numbers."""
    if not re.fullmatch(r"[a-z]+(?: [a-z]+){0,3}", key(base)) or not re.fullmatch(r"[a-z0-9 +%']+", line):
        return None
    return lua(engine, "return frostRollable([==[" + base + "]==], [==[" + line + "]==])", "plain row lookup")


def plain_raw(engine, candidate, card):
    """card-plain: implicits from the pinned base, every other row a tier PoB can roll there."""
    base = engine._call("get_base_implicits", {"base_name": candidate[1]})
    lines = [key(line) for line in base["lines"]]
    count = len(lines)
    rows = card["rows"]
    if len(rows) - count not in range(1, 7):
        return None
    if not all(plain_fits(line, key(row["line"])) for line, row in zip(lines, rows)):
        return None
    for row in rows[count:]:
        found = rollable(engine, candidate[1], key(row["line"]))
        if not isinstance(found, int) or found < 1:
            return None
    if card["kind"] == "Bow" and card["quality"] > 20 and QUALITY not in lines:
        return None
    card["implicits"] = count
    quality = ["Quality: " + str(card["quality"])] if card["kind"] in ARMOUR | {"Bow", "Quiver"} else []
    return "\n".join(["Rarity: RARE", *candidate[:2], *quality, "LevelReq: " + str(card["level"]),
                      "Implicits: " + str(count), *candidate[2:]])


def lua(engine, code, label):
    """Run one of the pob_range.lua functions and decode its JSON answer."""
    host = engine._session.host
    host._dostring(code, label)
    try:
        return json.loads(host.lua.lua_tolstring(host.state, -1, None))
    finally:
        host.lua.lua_settop(host.state, 0)


def computed(engine, raw):
    """PoB's own quality and local defences for the item built from the card."""
    if not re.fullmatch(r"[A-Za-z0-9 +%:'\n-]+", raw):
        return None
    return lua(engine, "return frostCard([==[" + raw + "]==])", "card defences")


def affixes(engine, base, line):
    """How many of PoB's item modifiers have this exact text and can roll on the base."""
    if not re.fullmatch(r"[a-z]+(?: [a-z]+){0,3}", key(base)) or not re.fullmatch(r"[a-z0-9 ()-]+", line):
        return None
    return lua(engine, "return frostAffix([==[" + base + "]==], [==[" + line + "]==])", "modifier lookup")


def card_matches(engine, raw, candidate, card, item):
    if (item.get("type") != card["kind"] or item.get("rarity") != "RARE" or item.get("corrupted")
            or key(item.get("base_name", "")) != key(candidate[1]) or item.get("level_req") != card["level"]
            or any(item.get("req_" + stat) != card[stat] for stat in ("str", "dex", "int"))
            or (item.get("quality") or 0) != card["quality"]):
        return False
    rows = engine._call("describe_item", {"item_raw": raw})
    count = card["implicits"]
    if (rows.get("corrupted") or rows.get("rune") or rows.get("enchant")
            or [key(r["line"]) for r in rows.get("implicit", [])] != [key(x) for x in candidate[2:2 + count]]
            or [key(r["line"]) for r in rows.get("explicit", [])] != [key(x) for x in candidate[2 + count:]]):
        return False
    # A two-number row: PoB's own modifier data must hold exactly one modifier
    # with these four endpoints that can roll on this base.
    for row in card["rows"]:
        if "two" in row and affixes(engine, candidate[1], row["two"]) != 1:
            return False
    seen = computed(engine, raw)
    if not seen or seen.get("ward") != 0 or not all(seen.get(field) == card[name] for field, name in (
            ("quality", "quality"), ("armour", "armour"), ("evasion", "evasion"), ("energy_shield", "shield"))):
        return False
    if card["kind"] not in WEAPON_ENGINE_SLOT:
        return True
    # card-v2: PoB's own weapon numbers for the item built from the card.
    pairs = sorted(f"{seen.get(e + '_min')}-{seen.get(e + '_max')}" for e in ("fire", "cold", "lightning")
                   if seen.get(e + "_max"))
    speed = seen.get("speed")
    return (seen.get("physical_min") == card["low"] and seen.get("physical_max") == card["high"]
            and (f"{seen.get('chaos_min')}-{seen.get('chaos_max')}" if seen.get("chaos_max") else "0") == card["chaos"]
            and pairs == card["elemental"]
            and isinstance(seen.get("crit"), (int, float)) and round(seen["crit"] * 100) == card["crit"]
            and isinstance(speed, (int, float)) and abs(speed - card["speed"] / 100) <= 0.01001)


def attributes_met(result, card):
    """The saved character, with the candidate worn, meets the card's own attributes."""
    metrics = result["candidate"].get("metrics") or {}
    for name, need in (("Str", card["str"]), ("Dex", card["dex"]), ("Int", card["int"])):
        have = metrics.get(name)
        if need and not (isinstance(have, (int, float)) and math.isfinite(have) and have >= need):
            return False
    return True


def refusal(proof):
    """The reader's reason a new item had no proof, from a fixed list."""
    if isinstance(proof, list) and proof[:1] in (["card-plain"], ["card-plain-none"]):
        return PLAIN_SPARE
    if (isinstance(proof, list) and len(proof) == 2 and proof[0] == "card-none"
            and proof[1] in REASONS):
        return f"PoB unavailable · {proof[1]} · Save it in PoB to compare"
    return UNVERIFIED


def plain_rows(seen, proof):
    """A card-plain item's rows without the printed quality row, which must equal the proof's."""
    if len(seen) > 2:
        printed = re.fullmatch(r"quality: \+([1-9]|[1-3][0-9]|40)%", key(seen[2]))
        if printed:
            return [*seen[:2], *seen[3:]] if printed[1] == str(proof[6]) else None
    return seen


def plain_proof(seen, proof, root):
    """The parsed card-plain proof of a card, or None."""
    if not (isinstance(proof, list) and len(proof) > 6 and proof[0] == "card-plain"):
        return None, None
    rows = plain_rows(seen, proof)
    return (rows, card_proof(rows, proof, root)) if rows else (None, None)


def evaluate(engine, path, worn, candidate, proof=None, worn_proof=None, *, expected=None):
    if path.suffix.lower() != ".xml" or path.stat().st_size > 16_777_216:
        return UNVERIFIED
    # Check the exact same bytes before and after loading the engine.
    data = path.read_bytes()
    if (expected is not None and data != expected) or b"<!DOCTYPE" in data.upper():
        return UNVERIFIED
    root = ET.fromstring(data)
    items = [x.text.strip() for x in root.findall("./Items/Item") if x.text]
    # Plain Shift names why the character could not judge; Shift + Alt keeps its line.
    plain = isinstance(proof, list) and proof[:1] in (["card-plain"], ["card-plain-none"])
    spare = PLAIN_SPARE if plain else UNVERIFIED
    options = [raw for raw in items if matches(raw, candidate)]
    found = sum(matches(raw, worn) for raw in items)
    # Plain Shift after a gear change: the worn item isn't in the save. Gear
    # comes from FrostLens's own read instead (owner's fallback B): the worn
    # card of this same capture, proven like a new spare. PoB then wears it
    # first and compares the spare against it. Never a misread of a saved item.
    worn_rows, worn_card = None, None
    if found == 0 and plain:
        worn_rows, worn_card = plain_proof(worn, worn_proof, root)
        if (not worn_card or worn_card["kind"] == "Ring"
                or any(key(worn[0]) in map(key, text.splitlines()[:3]) for text in items)):
            return PLAIN_WORN
    elif found != 1:
        return PLAIN_WORN if plain else UNVERIFIED
    if len(options) > 1:
        return spare
    fresh = not options
    card = None
    if fresh:
        # Do not reinterpret a partial read of an existing item as a new drop.
        if any(key(candidate[0]) in map(key, text.splitlines()[:3]) for text in items):
            return spare
        if plain:
            rows, card = plain_proof(candidate, proof, root)
        else:
            rows, card = candidate, card_proof(candidate, proof, root)
        raw = card is None and new_ring(candidate, proof, root)
        if card is None and not raw:
            return refusal(proof)
    else:
        raw = options[0]
    engine.load_build(path, context="MAP")
    if engine.loaded_source.data != data:
        return UNVERIFIED
    # Saved items with filled runes (the Greatbow keeps its own check in verify_bow).
    saved = [text for text, seen in ((next((t for t in items if matches(t, worn)), None), worn),
                                     (None if fresh else raw, candidate))
             if text and key(seen[1]) != "greatbow" and has_runes(text)]
    if saved and (bonded_usable(engine) or not all(saved_runes_kept(engine, text) for text in saved)):
        return UNVERIFIED
    if fresh and card:
        raw = plain_raw(engine, rows, card) if card["plain"] else card_raw(engine, candidate, card)
        if not raw:
            return spare
    elif fresh:
        # Check the pinned engine's own base data before trusting a single implicit.
        element, low, high, _ = RINGS[key(candidate[1])]
        base = engine._call("get_base_implicits", {"base_name": candidate[1]})
        if [key(line) for line in base["lines"]] != [f"+({low}-{high})% to {element} resistance"]:
            return UNVERIFIED
    parsed = engine.parse_item(raw)
    item = parsed.get("item") or {}
    if not parsed.get("parse_ok") or not item.get("identified") or item.get("unparsed_mod_lines") != 0:
        return spare
    if fresh and card and not card_matches(engine, raw, rows, card, item):
        return spare
    worn_raw = None
    if worn_card:
        worn_raw = plain_raw(engine, worn_rows, worn_card)
        worn_parsed = engine.parse_item(worn_raw) if worn_raw else {}
        worn_item = worn_parsed.get("item") or {}
        if (not worn_raw or not worn_parsed.get("parse_ok") or not worn_item.get("identified")
                or worn_item.get("unparsed_mod_lines") != 0 or item.get("type") != worn_card["kind"]
                or not card_matches(engine, worn_raw, worn_rows, worn_card, worn_item)):
            return PLAIN_WORN
    if fresh and not card and (item.get("type") != "Ring" or item.get("rarity") != "RARE"
                  or key(item.get("base_name", "")) != key(candidate[1])
                  or item.get("level_req") != int(proof[1])
                  or any(item.get("req_" + stat) != 0 for stat in ("str", "dex", "int"))):
        return UNVERIFIED
    if worn_card:
        # The one slot of that kind (rings, with two slots, refused above).
        slots = [WEAPON_ENGINE_SLOT.get(worn_card["kind"], worn_card["kind"])]
        if slots[0] not in parsed["compatible_slots"]:
            return PLAIN_WORN
    else:
        slots = [x["slot"] for x in engine.get_equipment()["equipment"]
                 if x.get("equipped") and x["slot"] in parsed["compatible_slots"]
                 and matches(x.get("raw") or "", worn)]
    if not worn_card and plain and len(slots) != 1:
        # Saved somewhere in the file, but not what the character wears.
        return PLAIN_WORN
    if len(slots) != 1 or (card and WEAPON_ENGINE_SLOT.get(card["kind"], slots[0]) != slots[0]):
        return UNVERIFIED
    range_check = "greatbow" in (key(worn[1]), key(candidate[1]))
    if range_check and worn_card:
        # The Greatbow range check needs the worn bow as saved.
        return PLAIN_WORN
    base = None
    if worn_card:
        # The character wearing the worn card's item: the baseline for the spare.
        base = engine.evaluate_candidate(slots[0], worn_raw, context="MAP")
        kept = base["candidate"]
        if (not base["restore"]["pass"] or base["slot"] != slots[0] or base["context"] != "MAP"
                or not kept["item_present"] or kept["primary_skill_changed"]):
            engine.invalidate_build()
            return PLAIN_WORN
    if range_check:
        worn_raw = next(text for text in items if matches(text, worn))
        result = bow_swap(engine, slots[0], raw, worn_raw, worn, candidate, card if fresh else None)
        if not result:
            return UNVERIFIED
    else:
        result = engine.evaluate_candidate(slots[0], raw, context="MAP")
    if not result["restore"]["pass"]:
        engine.invalidate_build()
        return UNVERIFIED
    after = result["candidate"]
    if (result["slot"] != slots[0] or result["context"] != "MAP"
            or not after["item_present"] or after["primary_skill_changed"] or path.read_bytes() != data):
        return UNVERIFIED
    if fresh and card and not attributes_met(result, card):
        return PLAIN_NEEDS if plain else UNVERIFIED
    label = after["primary_skill"].get("display_label") or ""
    if not re.fullmatch(r"[a-zA-Z0-9 '-]{1,24}", label):
        return UNVERIFIED
    delta = result["delta"]
    dps = delta["offense"]["primary_dps"]
    a, b = dps["current"], dps["candidate"]
    ehp = delta["defense"]["ehp"]
    c, d = ehp["current"], ehp["candidate"]
    if base:
        # Against the worn card's item, not the save's.
        a, c = base["delta"]["offense"]["primary_dps"]["candidate"], base["delta"]["defense"]["ehp"]["candidate"]
    if not all(isinstance(x, (int, float)) and math.isfinite(x) and x >= 0 for x in (a, b, c, d)) or not a or not c:
        return UNVERIFIED
    if range_check:
        label += " (in range)"
    if fresh:
        label = "new item · " + label
    if worn_card:
        label = "worn card · " + label
    return f"PoB map · {label} DPS {(b-a)/a:+.1%} · EHP {(d-c)/c:+.1%}"


def create_engine():
    sys.path.insert(0, str(EXILE / "src"))
    os.environ["POB2_PATH"] = str(POB)
    os.environ["GIT_CEILING_DIRECTORIES"] = str(ROOT)
    from exilelens.engine import Engine
    engine = Engine()
    engine.start()
    engine._session.host._dostring((ROOT / "pob_range.lua").read_text(encoding="utf-8"), "Greatbow range")
    tidy(engine)
    return engine


def tidy(engine):
    """Free the Lua garbage now. PoB's Launch.lua sets collectgarbage("setpause", 400),
    so on its own the engine only cleans up at 4x its last live size: each compare
    leaves about 70 MB, and the worker climbs from about 400 MB to about 1 GB.
    One full collect is about 0.2-0.4 s; serve runs it after the reply is sent."""
    host = engine._session.host
    host._dostring('collectgarbage("collect")', "tidy")
    host.lua.lua_settop(host.state, 0)


CHANGED = "PoB build changed · Relink XML"
MISSING = "PoB unavailable · Local engine missing"


class Session:
    """One local engine for one explicitly linked XML revision."""
    def __init__(self, engine):
        self.engine = engine
        self.identity = None
        self.results = {}

    def check(self, request, revision):
        name, _, rows = request.partition("\n")
        path = Path(name.rstrip("\r"))
        if path.suffix.lower() != ".xml" or path.stat().st_size > 16_777_216:
            return UNVERIFIED
        data = path.read_bytes()
        digest = base64.b64encode(hashlib.sha256(data).digest()).decode("ascii")
        if digest != revision or (self.identity and self.identity != (path, revision)):
            return CHANGED
        if self.identity is None:
            if b"<!DOCTYPE" in data.upper():
                return UNVERIFIED
            ET.fromstring(data)
            self.identity = (path, revision)
        if not rows:
            self.engine.load_build(path, context="MAP")
            return "ready" if self.engine.loaded_source.data == data and path.read_bytes() == data else CHANGED

        # Include both items in order and all proof fields. Never cache
        # incomplete reads, failed restores, or results from a changed file.
        token = hashlib.sha256(rows.encode("utf-8")).digest()
        if token in self.results:
            return self.results[token]
        answer = evaluate(self.engine, path, *json.loads(rows), expected=data)
        if path.read_bytes() != data:
            return CHANGED
        if answer.startswith("PoB map · "):
            if len(self.results) >= 16:
                self.results.pop(next(iter(self.results)))
            self.results[token] = answer
        return answer


def serve():
    # stdout is also used by the embedded engine. Frame each reply with
    # the caller's nonce, and keep the XML path out of process arguments.
    with create_engine() as engine:
        session = Session(engine)
        for index, raw in enumerate(sys.stdin.buffer):
            # A .NET Framework console host whose code page is UTF-8 (the
            # GitHub Windows runner) writes a byte order mark before its
            # first request. Accept it there only.
            if index == 0:
                raw = raw.removeprefix(b"\xef\xbb\xbf")
            tag, revision, payload = raw.decode("ascii").split()
            if len(payload) > 87384 or not re.fullmatch("[0-9a-f]{32}", tag):
                return
            try:
                answer = session.check(base64.b64decode(payload, validate=True).decode(), revision)
            except Exception:
                # A failed engine call may leave the previous swap active.
                print("\nFROST_REPLY", tag, json.dumps(UNVERIFIED), flush=True)
                return
            print("\nFROST_REPLY", tag, json.dumps(answer), flush=True)
            if answer == CHANGED:
                return
            # After the reply, so the card never waits for it. A press that
            # arrives during the collect waits for it to finish.
            tidy(engine)


def main():
    if not (EXILE / "src").is_dir() or not POB.is_dir():
        return MISSING
    path, rows = sys.stdin.buffer.read(65536).decode("utf-8").split("\n", 1)
    return evaluate(create_engine(), Path(path.rstrip()), *json.loads(rows))


if __name__ == "__main__":
    if sys.argv[1:] == ["--session"]:
        serve()
    else:
        try:
            message = main()
        except Exception:
            message = UNVERIFIED
        print("FROST_RESULT " + json.dumps(message), flush=True)
