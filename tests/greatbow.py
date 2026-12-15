"""Run python -I -B tests/greatbow.py after bash setup-pob.sh and bash build.sh test.

#32 tracks support for the full Greatbow. The controls below only exercise the
parser. Never simulate a bow with an implicit removed to get a result.
PoB 0.26.0 marks maximum quality as display only in ModParser.lua. The
quality line parsing cleanly doesn't establish its effect on damage.
"""
import os
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bin"))
import pob_swap as swap

sys.path.insert(0, str(swap.EXILE / "src"))
os.environ["POB2_PATH"] = str(swap.POB)
os.environ["GIT_CEILING_DIRECTORIES"] = str(swap.ROOT)
from exilelens.engine import Engine

QUALITY = "+20% to Maximum Quality"
RANGE = "50% reduced Projectile Range"
EXPLICIT = ["150% increased Physical Damage", "Adds 20 to 40 Physical Damage",
            "15% increased Attack Speed"]


class Greatbow(unittest.TestCase):
    def test_range_is_unparsed(self):
        fixture = swap.EXILE / "fixtures/builds/public_corpus/core04_bow_quiver.xml"
        with Engine() as engine:
            engine.load_build(fixture, context="MAP")
            before = engine.get_equipment()
            self.assertTrue(any(row.get("equipped") and "Warmonger Bow" in (row.get("raw") or "")
                                for row in before["equipment"]))
            base = engine._call("get_base_implicits", {"base_name": "Greatbow"})
            self.assertEqual(base["lines"], [QUALITY, RANGE])
            for mods, expected in [([QUALITY, RANGE], 1), ([QUALITY], 0), ([RANGE], 1), ([], 0)]:
                with self.subTest(implicits=mods):
                    visible = ["Winter Branch", "Greatbow", *mods, *EXPLICIT]
                    raw = "\n".join(["Rarity: RARE", *visible[:2], "Item Level: 82",
                                     f"Implicits: {len(mods)}", *mods, *EXPLICIT])
                    self.assertFalse(swap.matches(raw, visible))
                    if not mods:
                        ordinary = raw.replace("Greatbow", "Snakewood Shortbow")
                        self.assertTrue(swap.matches(ordinary, [visible[0], "Snakewood Shortbow", *EXPLICIT]))
                    parsed = engine.parse_item(raw)
                    self.assertTrue(parsed["parse_ok"])
                    item = parsed["item"]
                    self.assertTrue(item["identified"])
                    self.assertEqual(item["base_name"], "Greatbow")
                    rows = engine._call("describe_item", {"item_raw": raw})
                    self.assertEqual([r["line"] for r in rows["implicit"]], mods)
                    self.assertEqual([r["line"] for r in rows["explicit"]], EXPLICIT)
                    # A different count needs review and a complete swap/restore
                    # check before enabling Greatbow scores or character deltas.
                    self.assertEqual(item["unparsed_mod_lines"], expected)
            self.assertEqual(engine.get_equipment(), before)


if __name__ == "__main__":
    unittest.main()
