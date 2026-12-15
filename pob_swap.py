"""Evaluate verified item evidence against one linked XML revision."""
import base64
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


def evaluate(engine, path, worn, candidate, proof=None, *, expected=None):
    if path.suffix.lower() != ".xml" or path.stat().st_size > 16_777_216:
        return UNVERIFIED
    # Check the exact same bytes before and after loading the engine.
    data = path.read_bytes()
    if (expected is not None and data != expected) or b"<!DOCTYPE" in data.upper():
        return UNVERIFIED
    root = ET.fromstring(data)
    items = [x.text.strip() for x in root.findall("./Items/Item") if x.text]
    options = [raw for raw in items if matches(raw, candidate)]
    if len(options) > 1 or sum(matches(raw, worn) for raw in items) != 1:
        return UNVERIFIED
    fresh = not options
    if fresh:
        # Do not reinterpret a partial read of an existing item as a new drop.
        if any(key(candidate[0]) in map(key, text.splitlines()[:3]) for text in items):
            return UNVERIFIED
        raw = new_ring(candidate, proof, root)
        if not raw:
            return UNVERIFIED
    else:
        raw = options[0]
    engine.load_build(path, context="MAP")
    if engine.loaded_source.data != data:
        return UNVERIFIED
    if fresh:
        # Check the pinned engine's own base data before trusting a single implicit.
        element, low, high, _ = RINGS[key(candidate[1])]
        base = engine._call("get_base_implicits", {"base_name": candidate[1]})
        if [key(line) for line in base["lines"]] != [f"+({low}-{high})% to {element} resistance"]:
            return UNVERIFIED
    parsed = engine.parse_item(raw)
    item = parsed.get("item") or {}
    if not parsed.get("parse_ok") or not item.get("identified") or item.get("unparsed_mod_lines") != 0:
        return UNVERIFIED
    if fresh and (item.get("type") != "Ring" or item.get("rarity") != "RARE"
                  or key(item.get("base_name", "")) != key(candidate[1])
                  or item.get("level_req") != int(proof[1])
                  or any(item.get("req_" + stat) != 0 for stat in ("str", "dex", "int"))):
        return UNVERIFIED
    slots = [x["slot"] for x in engine.get_equipment()["equipment"]
             if x.get("equipped") and x["slot"] in parsed["compatible_slots"]
             and matches(x.get("raw") or "", worn)]
    if len(slots) != 1:
        return UNVERIFIED
    result = engine.evaluate_candidate(slots[0], raw, context="MAP")
    if not result["restore"]["pass"]:
        engine.invalidate_build()
        return UNVERIFIED
    after = result["candidate"]
    if (result["slot"] != slots[0] or result["context"] != "MAP"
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


def create_engine():
    sys.path.insert(0, str(EXILE / "src"))
    os.environ["POB2_PATH"] = str(POB)
    os.environ["GIT_CEILING_DIRECTORIES"] = str(ROOT)
    from exilelens.engine import Engine
    return Engine()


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
        for raw in sys.stdin.buffer:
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
