"""Single-use, local ExileLens worker. Only the final marked line is UI data."""
from pathlib import Path
import json
import math
import os
import sys

ROOT = Path(__file__).resolve().parent
EXILE = ROOT / "ExileLens-26968f47dadf71fa1e5055be8459dc069c9a4d22"
POB = ROOT / "PathOfBuilding-PoE2-0.26.0"


def evaluate(engine, build, context, slot, raw):
    if context not in ("MAP", "BOSS") or not build.is_file() or build.suffix.lower() != ".xml":
        return "Select a saved PoB 2 XML build."
    if build.stat().st_size > 16_777_216 or not 1 <= len(raw) <= 8192:
        return "Build or item exceeds the size limit."
    engine.load_build(build, context=context)
    parsed = engine.parse_item(raw)
    item = parsed.get("item") or {}
    if (not parsed.get("parse_ok") or not item.get("identified")
            or item.get("unparsed_mod_lines") != 0 or slot not in parsed["compatible_slots"]):
        return "Check the slot and paste a complete, identified item with readable modifiers."
    equipped = next((x for x in engine.get_equipment()["equipment"]
                     if x["slot"] == slot and x.get("equipped")), None)
    if not equipped:
        return "This slot has no equipped baseline in the saved build."
    result = engine.evaluate_candidate(slot, raw, context=context)
    candidate = result["candidate"]
    if (result["slot"] != slot or result["context"] != context or not result["restore"]["pass"]
            or not candidate["item_present"] or candidate["primary_skill_changed"]):
        return "Could not verify the swap and main skill. No comparison shown."
    skill = candidate["primary_skill"].get("display_label") or "Main skill"
    rows = [f"{context}   /   {slot}   /   {skill}", f"Replacing {equipped['name']}",""]
    delta = result["delta"]
    defense = delta["defense"]

    def row(label, pair, unit=""):
        a, b = pair.get("current"), pair.get("candidate")
        if all(isinstance(n, (float, int)) and math.isfinite(n) for n in (a, b)):
            change = f"{(b-a)/a:+.2%}" if label == "Primary DPS" and a > 0 else f"{b-a:+,.1f}{unit}"
            rows.append(f"{label:<14} {a:>11,.1f}{unit}  →  {b:>11,.1f}{unit}   {change}")

    row("Primary DPS", delta["offense"]["primary_dps"])
    for name in ("life", "energy_shield", "ehp"):
        row("EHP" if name == "ehp" else name.replace("_", " ").title(), defense[name])
    for name, pair in defense["resists"].items():
        row(name.title() + " res", pair, "%")
    return "\n".join(rows) if len(rows) > 3 else "No comparable metrics."


def main():
    if not (EXILE / "src").is_dir() or not POB.is_dir():
        return "Run bash setup-pob.sh in FrostLens to install the local PoB engine."
    sys.path.insert(0, str(EXILE / "src"))
    os.environ["POB2_PATH"] = str(POB)
    # The extracted release is inside FrostLens. Stop Git discovery at bin.
    os.environ["GIT_CEILING_DIRECTORIES"] = str(ROOT)
    from exilelens.engine import Engine
    build, context, slot, raw = sys.stdin.buffer.read(65536).decode("utf-8").split("\n", 3)
    return evaluate(Engine(), Path(build), context, slot, raw)


if __name__ == "__main__":
    try:
        message = main()
    except Exception as exc:
        message = f"PoB could not compare this build and item ({type(exc).__name__})."
    print("FROST_RESULT " + json.dumps(message), flush=True)
