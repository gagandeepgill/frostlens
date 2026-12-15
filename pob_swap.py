"""One comparison against a user-linked XML. Never turn OCR into synthetic gear."""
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


def key(line):
    return " ".join(line.lower().split())


def matches(raw, visible):
    lines = [key(line) for line in raw.splitlines() if line.strip()]
    seen = [key(line) for line in visible]
    if len(seen) < 4 or seen[1] == "greatbow" or lines[:3] != ["rarity: rare", *seen[:2]]:
        return False
    mods = []
    for line in lines[3:]:
        if re.fullmatch(r"(item level|levelreq|implicits): *[0-9]+", line):
            continue
        mods.append(line)
    return sorted(mods) == sorted(seen[2:])


def evaluate(engine, path, worn, candidate):
    if path.suffix.lower() != ".xml" or path.stat().st_size > 16_777_216:
        return UNVERIFIED
    # Check the exact same bytes before and after loading the engine.
    data = path.read_bytes()
    if b"<!DOCTYPE" in data.upper():
        return UNVERIFIED
    items = [x.text.strip() for x in ET.fromstring(data).findall("./Items/Item") if x.text]
    options = [raw for raw in items if matches(raw, candidate)]
    if len(options) != 1 or sum(matches(raw, worn) for raw in items) != 1:
        return UNVERIFIED
    raw = options[0]
    engine.load_build(path, context="MAP")
    if engine.loaded_source.data != data:
        return UNVERIFIED
    parsed = engine.parse_item(raw)
    item = parsed.get("item") or {}
    if not parsed.get("parse_ok") or not item.get("identified") or item.get("unparsed_mod_lines") != 0:
        return UNVERIFIED
    slots = [x["slot"] for x in engine.get_equipment()["equipment"]
             if x.get("equipped") and x["slot"] in parsed["compatible_slots"]
             and matches(x.get("raw") or "", worn)]
    if len(slots) != 1:
        return UNVERIFIED
    result = engine.evaluate_candidate(slots[0], raw, context="MAP")
    after = result["candidate"]
    if (result["slot"] != slots[0] or result["context"] != "MAP" or not result["restore"]["pass"]
            or not after["item_present"] or after["primary_skill_changed"] or path.read_bytes() != data):
        return UNVERIFIED
    label = after["primary_skill"].get("display_label") or ""
    if not re.fullmatch(r"[a-zA-Z0-9 '-]{1,24}", label):
        return UNVERIFIED
    delta = result["delta"]
    dps = delta["offense"]["primary_dps"]
    a, b = dps["current"], dps["candidate"]
    ehp = delta["defense"]["ehp"]
    c, d = ehp["current"], ehp["candidate"]
    if not all(isinstance(x, (int, float)) and math.isfinite(x) and x >= 0 for x in (a, b, c, d)) or not a or not c:
        return UNVERIFIED
    return f"PoB map · {label} DPS {(b-a)/a:+.1%} · EHP {(d-c)/c:+.1%}"


def main():
    if not (EXILE / "src").is_dir() or not POB.is_dir():
        return "PoB unavailable · Local engine missing"
    sys.path.insert(0, str(EXILE / "src"))
    os.environ["POB2_PATH"] = str(POB)
    os.environ["GIT_CEILING_DIRECTORIES"] = str(ROOT)
    from exilelens.engine import Engine
    path, rows = sys.stdin.buffer.read(65536).decode("utf-8").split("\n", 1)
    return evaluate(Engine(), Path(path.rstrip()), *json.loads(rows))


if __name__ == "__main__":
    try:
        message = main()
    except Exception:
        message = UNVERIFIED
    print("FROST_RESULT " + json.dumps(message), flush=True)
