"""Offscreen rejection checks. Real PoB runs in Check.exe gear-lab integration."""
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import Mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import pob_swap as swap


class RingTest(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "build.xml"
        self.worn = ["Old Loop", "Sapphire Ring", "+26% to Cold Resistance", "+90 to maximum Life"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.candidate = [
            "Winter Loop", "Sapphire Ring", "+30% to Cold Resistance", "+110 to maximum Life",
            "+179 to maximum Mana", "30% increased Lightning Damage", "+45% to Fire Resistance",
            "69% increased Mana Regeneration Rate", "+27% to Chaos Resistance",
        ]
        self.proof = ["ring-v1", "65"]
        self.engine = Mock()
        self.save("")
        self.engine._call.return_value = {"lines": ["+(20-30)% to Cold Resistance"]}
        self.item = dict(type="Ring", rarity="RARE", base_name="Sapphire Ring", level_req=65,
                         req_str=0, req_dex=0, req_int=0, identified=True, unparsed_mod_lines=0)
        self.engine.parse_item.return_value = dict(parse_ok=True, item=self.item,
                                                   compatible_slots=["Ring 1", "Ring 2"])
        self.equipped = [dict(slot="Ring 2", raw=self.worn_text, equipped=True)]
        self.engine.get_equipment.return_value = dict(equipment=self.equipped)
        self.result = dict(slot="Ring 2", context="MAP", restore={"pass": True},
                           candidate=dict(item_present=True, primary_skill_changed=False,
                                          primary_skill={"display_label": "Spark"}),
                           delta=dict(offense={"primary_dps": dict(current=100, candidate=110)},
                                      defense={"ehp": dict(current=50, candidate=40)}))
        self.engine.evaluate_candidate.return_value = self.result

    def save(self, extra):
        data = ('<PathOfBuilding2><Build level="85"/><Items><Item>' + self.worn_text +
                '</Item>' + extra + '</Items></PathOfBuilding2>').encode()
        self.path.write_bytes(data)
        self.engine.loaded_source.data = data

    def evaluate(self):
        return swap.evaluate(self.engine, self.path, self.worn, self.candidate, self.proof)

    def test_exact_slot_and_text(self):
        self.assertIn("DPS +10.0% · EHP -20.0%", self.evaluate())
        slot, raw = self.engine.evaluate_candidate.call_args.args
        self.assertEqual(slot, "Ring 2")
        self.assertEqual(raw.splitlines(), ["Rarity: RARE", *self.candidate[:2],
                                            "LevelReq: 65", "Implicits: 1", *self.candidate[2:]])

    def test_missing_or_ambiguous_input(self):
        original = self.candidate
        for i, bad in [(1, "Ring"), (1, "Greatbow"), (2, "+30% to Fire Resistance"),
                       (3, "-110 to maximum Life"), (4, original[3]), (5, "Sockets: S"),
                       (6, "Quality: +20%"), (7, "Unknown"), (8, "+1 to Level of all Skills")]:
            self.candidate = original.copy()
            self.candidate[i] = bad
            self.assertEqual(self.evaluate(), swap.UNVERIFIED, bad)
        self.candidate = original
        for self.proof in (None, ["ring-v1", "86"], ["ring-v1", "1"], ["ring-v1", "65 Dex"]):
            self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine.load_build.assert_not_called()

    def test_existing_name_cannot_fall_back_to_new(self):
        self.save("<Item>Rarity: RARE\nWinter Loop\nRuby Ring</Item>")
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine.load_build.assert_not_called()

    def test_import_and_slot_guards(self):
        for field, value in [("unparsed_mod_lines", 1), ("req_int", 20), ("level_req", 75),
                             ("identified", False), ("base_name", "Ruby Ring")]:
            old = self.item[field]
            self.item[field] = value
            self.assertEqual(self.evaluate(), swap.UNVERIFIED)
            self.item[field] = old
        self.equipped.append(dict(slot="Ring 1", raw=self.worn_text, equipped=True))
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.equipped.clear()
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine._call.return_value = {"lines": []}
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine.loaded_source.data = b"changed"
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine.evaluate_candidate.assert_not_called()

    def test_duplicate_and_invalid_build(self):
        self.save("<Item>" + self.worn_text + "</Item>")
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.path.write_bytes(b"<!DOCTYPE build><build/>")
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.path = self.path.with_suffix(".json")
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        self.engine.load_build.assert_not_called()

    def test_saved_pair_and_invalid_results(self):
        self.save("<Item>" + chr(10).join(["Rarity: RARE", *self.candidate]) + "</Item>")
        self.proof = None
        self.assertIn("DPS +10.0%", self.evaluate())
        self.engine._call.assert_not_called()
        skill = self.result["candidate"]["primary_skill"]
        skill["display_label"] = "Spark"
        self.result["delta"]["offense"]["primary_dps"]["current"] = 0
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)
        skill["display_label"] = ""
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)

    def test_failed_restoration_or_wrong_skill(self):
        for target, field, value in [(self.result["restore"], "pass", False),
                                     (self.result["candidate"], "primary_skill_changed", True),
                                     (self.result["candidate"], "item_present", False),
                                     (self.result, "slot", "Ring 1")]:
            old = target[field]
            target[field] = value
            self.assertEqual(self.evaluate(), swap.UNVERIFIED)
            target[field] = old


if __name__ == "__main__":
    unittest.main()
