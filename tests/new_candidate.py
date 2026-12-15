"""Offscreen rejection checks. Real PoB runs in Check.exe gear-lab integration."""
from pathlib import Path
import base64
import hashlib
import json
import os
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

    def test_repeat_is_exact_and_revision_bound(self):
        live = swap.Session(self.engine)
        data = self.path.read_bytes()
        revision = base64.b64encode(hashlib.sha256(data).digest()).decode()
        payload = str(self.path) + "\n"

        def run():
            return live.check(payload + json.dumps([self.worn, self.candidate, self.proof]), revision)

        self.assertEqual(live.check(str(self.path), revision), "ready")
        first = run()
        self.assertIn("DPS +10.0%", first)
        self.assertEqual(first, run())
        self.assertEqual(self.engine.evaluate_candidate.call_count, 1)
        self.proof[0] = "missing"
        self.assertEqual(run(), swap.UNVERIFIED)
        self.proof[0] = "ring-v1"
        self.candidate[3] = "+111 to maximum Life"
        self.assertEqual(run(), first)
        self.assertEqual(self.engine.evaluate_candidate.call_count, 2)
        self.worn[0] = "Wrong Loop"
        self.assertEqual(run(), swap.UNVERIFIED)
        self.worn[0] = "Old Loop"
        stat = self.path.stat()
        self.path.write_bytes(data.replace(b"Old Loop", b"New Loop"))
        os.utime(self.path, ns=(stat.st_atime_ns, stat.st_mtime_ns))
        self.assertEqual(run(), swap.CHANGED)
        self.assertEqual(self.engine.evaluate_candidate.call_count, 2)

    def test_session_never_remembers_failures_or_other_builds(self):
        live = swap.Session(self.engine)
        revision = base64.b64encode(hashlib.sha256(self.path.read_bytes()).digest()).decode()
        request = str(self.path) + "\n" + json.dumps([self.worn, self.candidate, self.proof])
        self.result["restore"]["pass"] = False
        self.assertEqual(live.check(request, revision), swap.UNVERIFIED)
        self.engine.invalidate_build.assert_called_once()
        self.assertFalse(live.results)
        self.result["restore"]["pass"] = True
        self.assertIn("DPS +10.0%", live.check(request, revision))
        self.assertEqual(self.engine.evaluate_candidate.call_count, 2)
        other = self.path.with_name("other.xml")
        other.write_bytes(self.path.read_bytes())
        self.assertEqual(live.check(str(other), revision), swap.CHANGED)
        for value in range(100, 120):
            live.check(request.replace("+110 to", "+" + str(value) + " to"), revision)
        self.assertEqual(len(live.results), 16)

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
