"""Offscreen rejection checks. Real PoB runs in Check.exe gear-lab integration."""
from pathlib import Path
import base64
import hashlib
import json
import os
import sys
import tempfile
import unittest
import unittest.mock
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


class CardSetup(unittest.TestCase):
    """A new Laced Boots card against plain worn boots, with a mocked engine."""
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "build.xml"
        self.worn = ["Old Stride", "Laced Boots", "+90 to maximum Life", "+30% to Fire Resistance"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.candidate = ["Gale Stride", "Laced Boots", "+110 to maximum Life",
                          "+38% to Cold Resistance", "+150 to Evasion Rating"]
        self.proof = ["card-v1", "boots", "65", "0", "17", "0", "20", "0", "310", "0",
                      "100-119:t", "36-40:t", "147-176:t"]
        self.engine = Mock()
        self.save("")
        self.implicits = []
        self.described = dict(implicit=[], explicit=None, rune=[], enchant=[], corrupted=False)
        self.engine._call.side_effect = self.call
        self.item = dict(type="Boots", rarity="RARE", base_name="Laced Boots", level_req=65, quality=20,
                         req_str=0, req_dex=17, req_int=0, identified=True, unparsed_mod_lines=0)
        self.engine.parse_item.return_value = dict(parse_ok=True, item=self.item, compatible_slots=["Boots"])
        self.equipped = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        self.engine.get_equipment.return_value = dict(equipment=self.equipped)
        self.metrics = dict(Str=50, Dex=80, Int=40, ReqDex=17)
        self.result = dict(slot="Boots", context="MAP", restore={"pass": True},
                           candidate=dict(item_present=True, primary_skill_changed=False, metrics=self.metrics,
                                          primary_skill={"display_label": "Ice Shot"}),
                           delta=dict(offense={"primary_dps": dict(current=100, candidate=100)},
                                      defense={"ehp": dict(current=50, candidate=55)}))
        self.engine.evaluate_candidate.return_value = self.result
        self.seen = dict(quality=20, armour=0, evasion=310, energy_shield=0, ward=0)
        computed = unittest.mock.patch.object(swap, "computed", lambda engine, raw: dict(self.seen))
        computed.start()
        self.addCleanup(computed.stop)

    def call(self, method, params):
        if method == "get_base_implicits":
            return {"lines": self.implicits}
        if method == "describe_item":
            count = len(self.implicits)
            rows = self.candidate[2:]
            explicit = self.described["explicit"]
            return dict(self.described, implicit=[{"line": x} for x in rows[:count]],
                        explicit=[{"line": x} for x in (rows[count:] if explicit is None else explicit)])
        raise AssertionError(method)

    def save(self, extra, level="85"):
        data = ('<PathOfBuilding2><Build level="' + level + '"/><Items><Item>' + self.worn_text +
                '</Item>' + extra + '</Items></PathOfBuilding2>').encode()
        self.path.write_bytes(data)
        self.engine.loaded_source.data = data

    def evaluate(self):
        return swap.evaluate(self.engine, self.path, self.worn, self.candidate, self.proof)

    def refused(self, message=None):
        self.assertEqual(self.evaluate(), swap.UNVERIFIED, message)


class CardTest(CardSetup):
    """card-v1: any supported rare proven from one Shift + Alt capture."""

    def test_complete_armour_card(self):
        self.assertEqual(self.evaluate(), "PoB map · new item · Ice Shot DPS +0.0% · EHP +10.0%")
        slot, raw = self.engine.evaluate_candidate.call_args.args
        self.assertEqual(slot, "Boots")
        self.assertEqual(raw.splitlines(), ["Rarity: RARE", "Gale Stride", "Laced Boots", "Quality: 20",
                                            "LevelReq: 65", "Implicits: 0", *self.candidate[2:]])

    def test_jewellery_implicit_comes_from_pob_base(self):
        self.worn = ["Old Charm", "Jade Amulet", "+8 to Dexterity", "+90 to maximum Life"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.save("")
        self.equipped[:] = [dict(slot="Amulet", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Amulet"
        self.engine.parse_item.return_value["compatible_slots"] = ["Amulet"]
        self.item.update(type="Amulet", base_name="Jade Amulet", quality=None, req_dex=0)
        self.seen.update(quality=0, evasion=0)
        self.implicits = ["+(7-10) to Dexterity"]
        self.candidate = ["Grim Charm", "Jade Amulet", "+9 to Dexterity", "+110 to maximum Life"]
        self.proof = ["card-v1", "amulets", "65", "0", "0", "0", "0", "0", "0", "0", "7-10:?", "100-119:t"]
        self.assertIn("new item · Ice Shot DPS", self.evaluate())
        raw = self.engine.evaluate_candidate.call_args.args[1]
        self.assertEqual(raw.splitlines(), ["Rarity: RARE", "Grim Charm", "Jade Amulet", "LevelReq: 65",
                                            "Implicits: 1", "+9 to Dexterity", "+110 to maximum Life"])
        for lines in ([], ["+(7-11) to Dexterity"], ["+(7-10) to Strength"],
                      ["+(7-10) to Dexterity", "+(5-8)% to Cold Resistance"]):
            self.implicits = lines
            self.refused(lines)
        self.implicits = ["+(7-10) to Dexterity"]
        self.proof[6] = "20"
        self.refused("quality on jewellery")
        self.proof[6] = "0"
        self.proof[11] = "100-119:?"
        self.refused("a second unproven row")
        self.proof[11] = "100-119:t"
        self.candidate.insert(3, "+38% to Cold Resistance")
        self.proof.insert(11, "36-40:t")
        self.implicits = ["+(7-10) to Dexterity", "+(36-40)% to Cold Resistance"]
        self.refused("bases with two implicit lines stay refused")

    def test_printed_numbers_must_equal_pob(self):
        for field, value in [("evasion", 311), ("armour", 5), ("energy_shield", 4), ("quality", 0), ("ward", 3)]:
            old = self.seen[field]
            self.seen[field] = value
            self.refused(field)
            self.seen[field] = old
        for field, value in [("req_dex", 18), ("req_str", 1), ("level_req", 66), ("quality", 10),
                             ("type", "Gloves"), ("rarity", "MAGIC"), ("base_name", "Bound Boots"),
                             ("corrupted", True), ("unparsed_mod_lines", 1), ("identified", False)]:
            old = self.item.get(field)
            self.item[field] = value
            self.refused(field)
            self.item[field] = old
        self.assertIn("new item", self.evaluate())
        for field, value in [("rune", [{"line": "+10% to Cold Resistance"}]), ("corrupted", True),
                             ("explicit", ["+110 to maximum Life", "+38% to Cold Resistance"])]:
            old = self.described[field]
            self.described[field] = value
            self.refused(field)
            self.described[field] = old
        self.engine.evaluate_candidate.reset_mock()
        self.implicits = ["+(20-30)% to Cold Resistance"]
        self.refused("implicit count from the PoB base")
        self.engine.evaluate_candidate.assert_not_called()

    def test_card_rows_and_fields(self):
        original, proof = self.candidate, self.proof
        for i, bad in [(0, "Gale"), (1, "Laced Boots 2"), (2, "110 to maximum Life"), (2, "+120 to maximum Life"),
                       (3, "+110 to maximum Life"), (4, "Sockets: S"), (4, "-150 to Evasion Rating"),
                       (3, "+38% (36-40) to Cold Resistance")]:
            self.candidate = original.copy()
            self.candidate[i] = bad
            self.refused(bad)
        self.candidate = original
        for i, bad in [(1, "bows"), (1, "quivers"), (2, "86"), (2, "0"), (4, "17 Dex"), (6, "21"),
                       (8, "-5"), (11, "36-40"), (12, "36-40:t"), (12, "147-176:x")]:
            self.proof = proof.copy()
            self.proof[i] = bad
            self.refused(bad)
        for self.proof in (None, proof[:-1], proof + ["1-2:t"], ["ring-v1", "65"], ["card-v1"]):
            self.refused(self.proof)
        self.proof = proof
        self.candidate = original[:2]
        self.proof = proof[:10]
        self.refused("no modifier")
        self.engine.load_build.assert_not_called()
        self.candidate, self.proof = original, proof.copy()
        self.proof[10] = "100-119:?"
        self.refused("an unproven roll claimed as an implicit the base does not have")
        self.engine.evaluate_candidate.assert_not_called()

    def test_seven_explicit_rows_are_refused(self):
        self.candidate += ["+30% to Fire Resistance", "+30% to Lightning Resistance",
                           "+20 to Dexterity", "+20 to Strength"]
        self.proof += ["26-30:t", "26-30:t", "18-21:t", "18-21:t"]
        self.refused()

    def test_level_and_attributes_after_swap(self):
        self.save("", level="64")
        self.refused("level above the saved character")
        self.engine.load_build.assert_not_called()
        self.save("")
        self.metrics["Dex"] = 16
        self.refused("attributes after the swap")
        del self.metrics["Dex"]
        self.refused("an unmeasured attribute the card needs")
        self.metrics.update(Dex=17, Str=0, Int=None)
        self.assertIn("new item", self.evaluate(), "attributes the card does not need are not checked")

    def test_saved_name_and_restore(self):
        self.save("<Item>Rarity: RARE\nGale Stride\nBound Boots</Item>")
        self.refused("name already in the XML")
        self.engine.load_build.assert_not_called()
        self.save("")
        self.result["restore"]["pass"] = False
        self.refused("restore")
        self.engine.invalidate_build.assert_called_once()

    def test_reader_reason_for_a_new_item(self):
        self.proof = ["card-none", "1 row not proven"]
        self.assertEqual(self.evaluate(), "PoB unavailable · 1 row not proven · Save it in PoB to compare")
        self.proof = ["card-none", "card not fully read"]
        self.assertIn("card not fully read", self.evaluate())
        for self.proof in (["card-none", "anything"], ["card-none", "10 rows not proven"], ["card-none"]):
            self.refused(self.proof)
        self.engine.load_build.assert_not_called()
        self.save("<Item>" + "\n".join(["Rarity: RARE", *self.candidate]) + "</Item>")
        self.proof = ["card-none", "1 row not proven"]
        self.assertIn("PoB map · Ice Shot DPS", self.evaluate())


class WornTest(CardTest):
    """Saved worn armour as PoB writes it: quality, defence and socket lines."""
    def setUp(self):
        super().setUp()
        self.worn_text = "\n".join(["Rarity: RARE", "Old Stride", "Laced Boots", "Unique ID: 3f2a9c",
                                    "Evasion: 310", "Quality: 20", "Sockets: S S", "Rune: None", "Rune: None",
                                    "LevelReq: 65", "Implicits: 0", "+90 to maximum Life", "+30% to Fire Resistance"])
        self.worn = ["Old Stride", "Laced Boots", "Quality: +20%", "+90 to maximum Life", "+30% to Fire Resistance"]
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]

    def test_quality_must_equal_the_printed_row(self):
        self.assertIn("new item", self.evaluate())
        for printed in ("Quality: +19%", None):
            self.worn = ["Old Stride", "Laced Boots", *([printed] if printed else []),
                         "+90 to maximum Life", "+30% to Fire Resistance"]
            self.refused(printed)

    def test_every_saved_modifier_and_nothing_else(self):
        for rows in (["+90 to maximum Life"], ["+90 to maximum Life", "+30% to Fire Resistance", "+10 to Dexterity"],
                     ["+91 to maximum Life", "+30% to Fire Resistance"]):
            self.worn = ["Old Stride", "Laced Boots", "Quality: +20%", *rows]
            self.refused(rows)

    def test_other_tags_and_unknown_headers_still_refuse(self):
        for old, new in [("Implicits: 0", "Implicits: 1\n{crafted}+30% to Cold Resistance"),
                         ("Implicits: 0", "Implicits: 1\n{enchant}+30% to Cold Resistance"),
                         ("Implicits: 0", "Implicits: 1\n{enchant}{rune}{fractured}+30% to Cold Resistance"),
                         ("Unique ID: 3f2a9c", "Corrupted"), ("Unique ID: 3f2a9c", "Catalyst: Life")]:
            text = self.worn_text.replace(old, new)
            self.assertNotEqual(text, self.worn_text)
            self.assertFalse(swap.matches(text, self.worn), new)
        self.assertTrue(swap.matches(self.worn_text, self.worn))
        # The row itself is on the card: only the tag can refuse it.
        for tag in ("{mutated}", "{custom}", "{range:0.5}", "{tags:life}", "{crafted}{crafted}",
                    "{fractured}{mutated}", "{enchant}", "{variant:1}"):
            text = self.worn_text.replace("\n+90 to maximum Life", "\n" + tag + "+90 to maximum Life")
            self.assertFalse(swap.matches(text, self.worn), tag)

    def test_import_source_tags_match_the_card_row(self):
        """PoB 2's character import tags fractured, desecrated and crafted modifiers (issue 106)."""
        for life, fire in (("{fractured}", "{desecrated}"), ("{crafted}", ""), ("{crafted}{fractured}", "")):
            text = (self.worn_text.replace("\n+90 to", "\n" + life + "+90 to")
                    .replace("\n+30% to Fire", "\n" + fire + "+30% to Fire"))
            self.assertTrue(swap.matches(text, self.worn), (life, fire))
            self.assertFalse(swap.matches(text, [*self.worn[:3], "+91 to maximum Life", self.worn[4]]), life)
            self.assertFalse(swap.matches(text, self.worn[:4]), "a tagged row still has to be on the card")
            self.assertFalse(swap.matches(text, [*self.worn, "+10 to Dexterity"]), "and nothing extra")
        self.worn_text = self.worn_text.replace("\n+90 to", "\n{fractured}+90 to")
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        self.assertIn("new item", self.evaluate())

    def test_saved_pair_with_quality(self):
        saved = self.worn_text.replace("Old Stride", "Gale Stride").replace("+90 to", "+110 to")
        self.save("<Item>" + saved + "</Item>")
        candidate = ["Gale Stride", "Laced Boots", "Quality: +20%", "+110 to maximum Life", "+30% to Fire Resistance"]
        self.assertIn("PoB map · Ice Shot DPS", swap.evaluate(self.engine, self.path, self.worn, candidate, None))
        candidate[2] = "Quality: +10%"
        self.assertEqual(swap.evaluate(self.engine, self.path, self.worn, candidate, None), swap.UNVERIFIED)


class RuneTest(CardTest):
    """Saved worn armour with filled runes, as PoB writes it (core04 fixture shape)."""
    def setUp(self):
        super().setUp()
        self.worn_text = "\n".join([
            "Rarity: RARE", "Old Stride", "Laced Boots", "Evasion: 310", "Quality: 20", "Sockets: S S",
            "Rune: Perfect Mind Rune", "Rune: Perfect Mind Rune", "LevelReq: 65", "Implicits: 3",
            "{enchant}{rune}Bonded: +40 to maximum Life", "{enchant}{rune}+100 to maximum Mana",
            "{enchant}{rune}Bonded: +40 to maximum Mana", "+90 to maximum Life", "+30% to Fire Resistance"])
        self.worn = ["Old Stride", "Laced Boots", "Quality: +20%", "+100 to maximum Mana",
                     "+90 to maximum Life", "+30% to Fire Resistance"]
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        # PoB's own rebuild of the saved rune names.
        self.rebuilt = dict(rune=[{"line": "Bonded: +40 to maximum Life"}, {"line": "+100 to maximum Mana"},
                                  {"line": "Bonded: +40 to maximum Mana"}],
                            implicit=[], explicit=[{"line": "+90 to maximum Life"},
                                                   {"line": "+30% to Fire Resistance"}], enchant=[])
        self.bonded = False
        self.worn_calls = 0
        bonded = unittest.mock.patch.object(swap, "lua", lambda engine, code, label: self.bonded)
        bonded.start()
        self.addCleanup(bonded.stop)

    def call(self, method, params):
        if method == "describe_item" and params["item_raw"] == self.worn_text:
            self.worn_calls += 1
            return self.rebuilt
        return super().call(method, params)

    def test_one_and_two_rune_lines_match(self):
        self.assertIn("new item", self.evaluate())
        self.assertEqual(self.worn_calls, 1)
        two = self.worn_text.replace("{enchant}{rune}Bonded: +40 to maximum Mana",
                                     "{enchant}{rune}+12% to Cold Resistance")
        self.assertTrue(swap.matches(two, [*self.worn, "+12% to Cold Resistance"]))
        one = self.worn_text.replace("Rune: Perfect Mind Rune\nRune: Perfect Mind Rune",
                                     "Rune: Perfect Mind Rune\nRune: None")
        self.assertTrue(swap.matches(one, self.worn))

    def test_bonded_lines_are_optional_on_the_card(self):
        for rows in (["Bonded: +40 to maximum Life"], ["Bonded: +40 to maximum Life", "Bonded: +40 to maximum Mana"]):
            self.assertTrue(swap.matches(self.worn_text, [*self.worn, *rows]), rows)
        self.assertFalse(swap.matches(self.worn_text, [*self.worn, "Bonded: +41 to maximum Life"]))
        self.assertFalse(swap.matches(self.worn_text, [*self.worn, "Bonded: +40 to maximum Life",
                                                         "Bonded: +40 to maximum Life"]))

    def test_card_must_show_every_rune_effect_and_nothing_else(self):
        base = self.worn
        for rows in (base[:3] + base[4:], base + ["+10 to Dexterity"], base[:3] + ["+101 to maximum Mana"] + base[4:],
                     base[:2] + base[3:]):
            self.worn = rows
            self.refused(rows)
        self.engine.load_build.assert_not_called()

    def test_pob_must_give_the_saved_rune_lines_back(self):
        for rows in ([{"line": "+50 to maximum Mana"}], [{"line": "+100 to maximum Mana"}, {"line": "+5% to Cold Resistance"}],
                     [{"line": "+100 to maximum Mana", "crafted": True}]):
            old = self.rebuilt["rune"]
            self.rebuilt["rune"] = rows
            self.refused(rows)
            self.rebuilt["rune"] = old
        self.engine.evaluate_candidate.assert_not_called()

    def test_named_rune_without_effect_lines_is_checked_in_pob(self):
        self.worn_text = self.worn_text.replace("{enchant}{rune}+100 to maximum Mana\n", "")
        self.worn = [x for x in self.worn if x != "+100 to maximum Mana"]
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        self.assertTrue(swap.matches(self.worn_text, self.worn), "text alone cannot see the missing effect")
        self.refused("PoB rebuilds the rune and finds +100 to maximum Mana")
        self.rebuilt["rune"] = [r for r in self.rebuilt["rune"] if r["line"].startswith("Bonded")]
        self.assertIn("new item", self.evaluate())

    def test_build_that_uses_bonded_modifiers_refuses(self):
        for self.bonded in (True, None, "yes"):
            self.refused(self.bonded)
        self.engine.evaluate_candidate.assert_not_called()

    def test_items_without_runes_skip_the_rune_check(self):
        self.worn_text = self.worn_text.replace("Rune: Perfect Mind Rune", "Rune: None")
        self.worn_text = "\n".join(x for x in self.worn_text.splitlines() if "{" not in x)
        self.worn = [x for x in self.worn if x != "+100 to maximum Mana"]
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        self.bonded = True
        self.assertIn("new item", self.evaluate())
        self.assertEqual(self.worn_calls, 0)

    def test_tagged_modifiers_beside_runes(self):
        """A runed item from PoB 2's import: tagged saved modifiers pass, a tagged rebuilt rune never does."""
        self.worn_text = self.worn_text.replace("\n+90 to", "\n{desecrated}+90 to")
        self.save("")
        self.equipped[:] = [dict(slot="Boots", raw=self.worn_text, equipped=True)]
        self.rebuilt["explicit"][0]["desecrated"] = True
        self.assertIn("new item", self.evaluate())
        self.rebuilt["explicit"][0]["mutated"] = True
        self.refused("mutated still refuses")
        del self.rebuilt["explicit"][0]["mutated"]
        self.rebuilt["rune"][1]["fractured"] = True
        self.refused("a rune effect PoB rebuilds as fractured is not the saved rune")

    def test_saved_pair_with_runes(self):
        saved = self.worn_text.replace("Old Stride", "Gale Stride").replace("+90 to", "+110 to")
        self.save("<Item>" + saved + "</Item>")
        candidate = ["Gale Stride", *self.worn[1:3], "+100 to maximum Mana", "+110 to maximum Life",
                     "+30% to Fire Resistance"]
        rebuilt = dict(self.rebuilt, explicit=[{"line": "+110 to maximum Life"}, {"line": "+30% to Fire Resistance"}])
        answers = {self.worn_text: self.rebuilt, saved: rebuilt}
        self.engine._call.side_effect = lambda method, params: answers[params["item_raw"]]
        self.assertIn("PoB map · Ice Shot DPS", swap.evaluate(self.engine, self.path, self.worn, candidate, None))
        answers[saved] = dict(rebuilt, rune=[{"line": "+50 to maximum Mana"}])
        self.assertEqual(swap.evaluate(self.engine, self.path, self.worn, candidate, None), swap.UNVERIFIED)


class TwoNumberTest(CardSetup):
    """card-v1 rows with two numbers: "Adds 19 to 35 ..." (step 2, PR B)."""
    def setUp(self):
        super().setUp()
        self.worn = ["Old Grip", "Suede Bracers", "+90 to maximum Life", "+30% to Fire Resistance"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.save("")
        self.equipped[:] = [dict(slot="Gloves", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Gloves"
        self.engine.parse_item.return_value["compatible_slots"] = ["Gloves"]
        self.item.update(type="Gloves", base_name="Suede Bracers", quality=0, req_dex=50, level_req=60)
        self.seen.update(quality=0, evasion=150)
        self.metrics["Dex"] = 80
        self.candidate = ["Rift Grip", "Suede Bracers", "Adds 6 to 10 Cold damage to Attacks",
                          "+500 to Accuracy Rating"]
        self.proof = ["card-v1", "gloves", "60", "0", "50", "0", "0", "0", "150", "0", "5-6/9-11:t", "451-550:t"]
        self.lookups = []
        self.found = 1
        lookup = unittest.mock.patch.object(swap, "affixes", self.affixes)
        lookup.start()
        self.addCleanup(lookup.stop)

    def affixes(self, engine, base, line):
        self.lookups.append((base, line))
        return self.found

    def test_complete_armour_card(self):
        self.assertEqual(self.evaluate(), "PoB map · new item · Ice Shot DPS +0.0% · EHP +10.0%")
        self.assertEqual(self.lookups, [("Suede Bracers", "adds (5-6) to (9-11) cold damage to attacks")])
        raw = self.engine.evaluate_candidate.call_args.args[1]
        self.assertIn("Adds 6 to 10 Cold damage to Attacks", raw.splitlines())

    def test_fixed_side_is_written_like_pob(self):
        self.candidate[2] = "Adds 1 to 5 Lightning damage to Attacks"
        self.proof[10] = "1-1/4-6:t"
        self.assertIn("new item", self.evaluate())
        self.assertEqual(self.lookups[-1][1], "adds 1 to (4-6) lightning damage to attacks")

    def test_pob_must_hold_exactly_one_modifier(self):
        for self.found in (0, 2, -1, None):
            self.refused(self.found)
        self.engine.evaluate_candidate.assert_not_called()

    def test_each_number_inside_its_own_range(self):
        original = self.proof[10]
        for tag in ("9-11/5-6:t", "5-12/9-11:t", "5-6/9-11:?", "5-6/9-11", "5-5/9-9:t", "6-5/9-11:t", "5-6:t", "5-6/9-11/1-2:t",
                    "0-6/9-11:t", "5-6/9-19:x"):
            self.proof[10] = tag
            self.refused(tag)
        self.proof[10] = original
        for line in ("Adds 7 to 10 Cold damage to Attacks", "Adds 6 to 12 Cold damage to Attacks",
                     "Adds 6 to Cold damage to Attacks", "Adds 6 to 10", "+6 to 10 Cold damage to Attacks"):
            self.candidate[2] = line
            self.refused(line)
        self.engine.load_build.assert_not_called()

    def test_single_value_tag_cannot_prove_a_two_number_row(self):
        self.proof[10] = "14-17:t"
        self.refused()

    def test_two_number_row_is_never_the_implicit(self):
        self.implicits = ["Adds (5-6) to (9-11) Cold damage to Attacks"]
        self.refused()

    def test_same_row_twice(self):
        self.candidate.insert(3, "Adds 6 to 10 Cold damage to Attacks")
        self.proof.insert(11, "5-6/9-11:t")
        self.refused()


class BowTest(CardSetup):
    """card-v2: a new rare bow in weapon set 1, proven by PoB's own weapon numbers (step 2, PR C)."""
    def setUp(self):
        super().setUp()
        self.worn = ["Old Branch", "Adherent Bow", "100% increased Physical Damage", "10% increased Attack Speed"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.save("")
        self.equipped[:] = [dict(slot="Weapon 1", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Weapon 1"
        self.engine.parse_item.side_effect = self.parse
        self.item.update(type="Bow", base_name="Adherent Bow", quality=20, req_dex=0, level_req=65)
        self.candidate = ["River Branch", "Adherent Bow", "Adds 6 to 10 Cold damage to Attacks",
                          "+150 to Accuracy Rating"]
        self.proof = ["card-v2", "bows", "65", "0", "0", "0", "20", "0", "0", "0",
                      "88", "161", "6-10", "0", "500", "132", "5-6/9-11:t", "141-165:t"]
        self.seen = dict(quality=20, armour=0, evasion=0, energy_shield=0, ward=0, physical_min=88, physical_max=161,
                         fire_min=0, fire_max=0, cold_min=6, cold_max=10, lightning_min=0, lightning_max=0,
                         chaos_min=0, chaos_max=0, crit=5, speed=1.32)
        lookup = unittest.mock.patch.object(swap, "affixes", lambda engine, base, line: 1)
        lookup.start()
        self.addCleanup(lookup.stop)

    def parse(self, raw):
        return dict(parse_ok=True, item=self.item, compatible_slots=["Weapon 1", "Weapon 1 Swap"])

    def test_complete_bow_card(self):
        self.assertEqual(self.evaluate(), "PoB map · new item · Ice Shot DPS +0.0% · EHP +10.0%")
        slot, raw = self.engine.evaluate_candidate.call_args.args
        self.assertEqual(slot, "Weapon 1")
        self.assertEqual(raw.splitlines(), ["Rarity: RARE", "River Branch", "Adherent Bow", "Quality: 20",
                                            "LevelReq: 65", "Implicits: 0", *self.candidate[2:]])

    def test_weapon_numbers_must_equal_pob(self):
        for field, value in [("physical_min", 87), ("physical_max", 162), ("cold_min", 7), ("fire_max", 3),
                             ("chaos_max", 4), ("crit", 5.01), ("speed", 1.34), ("quality", 0), ("crit", None)]:
            old = self.seen[field]
            self.seen[field] = value
            self.refused(field)
            self.seen[field] = old
        self.seen["speed"] = 1.325
        self.assertIn("new item", self.evaluate(), "attack rate within 0.01, as observed() allows")

    def test_printed_chaos_damage(self):
        self.proof[13] = "14-32"
        self.refused("PoB computes no chaos damage")
        self.seen.update(chaos_min=14, chaos_max=32)
        self.assertIn("new item", self.evaluate())
        self.seen["chaos_max"] = 33
        self.refused("chaos damage differs")

    def test_elemental_pairs_in_any_element(self):
        self.seen.update(cold_min=0, cold_max=0, fire_min=6, fire_max=10)
        self.assertIn("new item", self.evaluate(), "the row text names the element; the property only lists pairs")
        self.seen.update(lightning_min=1, lightning_max=20)
        self.refused("an extra pair")

    def test_proof_fields(self):
        original = self.proof
        for i, bad in [(0, "card-v1"), (1, "rings"), (6, "41"), (7, "5"), (10, "0"), (10, "162"), (12, "6-10,"),
                       (12, "10-6"), (13, "-"), (13, "9-3"), (14, "0"), (15, "0"), (15, "500"), (16, "=")]:
            self.proof = original.copy()
            self.proof[i] = bad
            self.refused(bad)
        self.proof = original[:-1]
        self.refused("one tag short")
        self.proof = original
        self.proof[6] = "21"
        self.seen["quality"] = 21
        self.refused("quality above 20 without the maximum quality implicit")

    def test_second_weapon_set_and_other_slots_refuse(self):
        self.equipped[:] = [dict(slot="Weapon 1 Swap", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Weapon 1 Swap"
        self.refused("bow in the second weapon set")
        self.engine.evaluate_candidate.assert_not_called()


class QuiverTest(BowTest):
    """card-v2 quiver: no printed property, so the roll table and PoB's modifier data are the proof."""
    def setUp(self):
        super().setUp()
        self.worn = ["Old Sheath", "Broadhead Quiver", "+90 to maximum Life", "+30% to Fire Resistance"]
        self.worn_text = "\n".join(["Rarity: RARE", *self.worn])
        self.save("")
        self.equipped[:] = [dict(slot="Weapon 2", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Weapon 2"
        self.item.update(type="Quiver", base_name="Broadhead Quiver", quality=0)
        self.candidate = ["Grim Sheath", "Broadhead Quiver", "Adds 6 to 10 Cold damage to Attacks", "+110 to maximum Life"]
        self.proof = ["card-v2", "quivers", "65", "0", "0", "0", "0", "0", "0", "0",
                      "0", "0", "0", "0", "0", "0", "5-6/9-11:t", "100-119:t"]
        # pob_range.lua reports zeros for a base without weapon data.
        self.seen = dict(quality=0, armour=0, evasion=0, energy_shield=0, ward=0, physical_min=0, physical_max=0,
                         fire_min=0, fire_max=0, cold_min=0, cold_max=0, lightning_min=0, lightning_max=0,
                         chaos_min=0, chaos_max=0, crit=0, speed=0)

    def parse(self, raw):
        return dict(parse_ok=True, item=self.item, compatible_slots=["Weapon 2", "Weapon 2 Swap"])

    def test_complete_bow_card(self):
        self.assertIn("new item", self.evaluate())
        slot, raw = self.engine.evaluate_candidate.call_args.args
        self.assertEqual(slot, "Weapon 2")
        self.assertIn("Quality: 0", raw.splitlines())

    def test_weapon_numbers_must_equal_pob(self):
        for field, value in [("physical_max", 5), ("crit", 5), ("speed", 1.2), ("cold_max", 3), ("speed", None)]:
            old = self.seen[field]
            self.seen[field] = value
            self.refused(field)
            self.seen[field] = old

    def test_elemental_pairs_in_any_element(self):
        for i, bad in [(10, "1"), (11, "1"), (12, "1-2"), (13, "1-2"), (14, "5"), (15, "100"), (6, "5")]:
            self.proof[i], old = bad, self.proof[i]
            if i != 6:
                self.refused(bad)
            self.proof[i] = old

    def test_proof_fields(self):
        self.proof[1] = "bows"
        self.refused()

    def test_printed_chaos_damage(self):
        self.proof[13] = "14-32"
        self.seen.update(chaos_min=14, chaos_max=32)
        self.refused("a quiver has no damage property")

    def test_second_weapon_set_and_other_slots_refuse(self):
        self.equipped[:] = [dict(slot="Weapon 2 Swap", raw=self.worn_text, equipped=True)]
        self.result["slot"] = "Weapon 2 Swap"
        self.refused("quiver in the second weapon set")


class NewGreatbowTest(BowTest):
    """A new Greatbow card: fixed implicits by equality, the range penalty kept, and the reach check."""
    def setUp(self):
        super().setUp()
        self.item.update(quality=40)
        self.implicits = ["+20% to Maximum Quality", "50% reduced Projectile Range"]
        self.candidate = ["Winter Branch", "Greatbow", "+20% to Maximum Quality", "50% reduced Projectile Range",
                          "Adds 6 to 10 Cold damage to Attacks", "+150 to Accuracy Rating"]
        self.proof = ["card-v2", "bows", "65", "0", "0", "0", "40", "0", "0", "0",
                      "177", "350", "6-10", "0", "500", "127", "=", "=", "5-6/9-11:t", "141-165:t"]
        self.seen.update(quality=40, physical_min=177, physical_max=350, speed=1.27)
        self.trace = [dict(base="Adherent Bow", name="Old Branch, Adherent Bow", reach=1),
                      dict(base="Greatbow", name="Winter Branch, Greatbow", reach=0.5, quality=40, low=177, high=350,
                           speed=1.27, bonded=False),
                      dict(base="Adherent Bow", name="Old Branch, Adherent Bow", reach=1)]
        self.engine._session.host.lua.lua_tolstring.side_effect = lambda *a: json.dumps(self.trace)

    def parse(self, raw):
        bow = "Greatbow" if "Winter Branch" in raw else "Adherent Bow"
        return dict(parse_ok=True, item=dict(self.item, base_name=bow), compatible_slots=["Weapon 1", "Weapon 1 Swap"])

    def call(self, method, params):
        if method == "describe_item" and "Winter Branch" not in params["item_raw"]:
            raise AssertionError("verify_bow is not called for the worn non-Greatbow")
        return super().call(method, params)

    def test_complete_bow_card(self):
        self.assertEqual(self.evaluate(), "PoB map · new item · Ice Shot (in range) DPS +0.0% · EHP +10.0%")
        raw = self.engine.evaluate_candidate.call_args.args[1]
        self.assertEqual(raw.splitlines()[3:6], ["Quality: 40", "LevelReq: 65", "Implicits: 2"])
        self.assertIn("50% reduced Projectile Range", raw.splitlines())

    def test_reach_and_fixed_implicits(self):
        self.trace[1]["reach"] = 1
        self.refused("the range penalty must apply")
        self.trace[1]["reach"] = 0.5
        self.trace[1]["low"] = 176
        self.refused("trace damage must equal the card")
        self.trace[1]["low"] = 177
        for lines in (["+20% to Maximum Quality"], ["+20% to Maximum Quality", "40% reduced Projectile Range"], []):
            self.implicits = lines
            self.refused(lines)
        self.implicits = ["+20% to Maximum Quality", "50% reduced Projectile Range"]
        self.candidate[3] = "+150 to Accuracy Rating"
        self.candidate[5] = "50% reduced Projectile Range"
        self.proof[17], self.proof[19] = "141-165:t", "="
        self.refused("a fixed row after a tiered row")

    def test_elemental_pairs_in_any_element(self):
        self.proof[6] = "41"
        self.refused("quality above 40")

    def test_weapon_numbers_must_equal_pob(self):
        for field, value in [("physical_min", 176), ("speed", 1.29), ("quality", 20)]:
            old = self.seen[field]
            self.seen[field] = value
            self.refused(field)
            self.seen[field] = old
        self.seen["speed"] = 1.275
        self.assertIn("(in range)", self.evaluate(), "attack rate within 0.01, as observed() allows")

    def test_proof_fields(self):
        self.candidate.remove("50% reduced Projectile Range")
        self.proof.remove("=")
        self.refused("the range penalty row cannot be dropped")


class PlainTest(CardSetup):
    """card-plain: plain Shift judged by the linked character (no ranges on the card)."""
    def setUp(self):
        super().setUp()
        self.proof = ["card-plain", "boots", "65", "0", "17", "0", "20", "0", "310", "0", "p", "p", "p"]
        # FrostLens sends the printed quality row of a plain card (PobSwap.Evidence).
        self.candidate.insert(2, "Quality: +20%")
        self.tiers = {"+110 to maximum life": 1, "+38% to cold resistance": 1, "+150 to evasion rating": 2}
        lookup = unittest.mock.patch.object(swap, "rollable", lambda engine, base, line: self.tiers.get(line, 0))
        lookup.start()
        self.addCleanup(lookup.stop)

    def call(self, method, params):
        if method == "describe_item":
            # PoB describes the item it was given: implicits, then explicits.
            lines = params["item_raw"].splitlines()
            start = next(i + 1 for i, x in enumerate(lines) if x.startswith("Implicits: "))
            count = int(lines[start - 1].split(": ")[1])
            return dict(self.described, implicit=[{"line": x} for x in lines[start:start + count]],
                        explicit=[{"line": x} for x in lines[start + count:]])
        return super().call(method, params)

    def test_complete_plain_card(self):
        self.assertEqual(self.evaluate(), "PoB map · new item · Ice Shot DPS +0.0% · EHP +10.0%")
        raw = self.engine.evaluate_candidate.call_args.args[1]
        self.assertEqual(raw.splitlines(), ["Rarity: RARE", "Gale Stride", "Laced Boots", "Quality: 20",
                                            "LevelReq: 65", "Implicits: 0", *self.candidate[3:]])

    def test_printed_quality_must_equal_the_proof(self):
        self.candidate[2] = "Quality: +19%"
        self.assertEqual(self.evaluate(), swap.PLAIN_SPARE)

    def test_a_row_no_tier_holds_is_the_spare(self):
        self.tiers["+150 to evasion rating"] = 0
        self.assertEqual(self.evaluate(), swap.PLAIN_SPARE)
        self.engine.evaluate_candidate.assert_not_called()

    def test_worn_not_saved_names_the_worn_item(self):
        self.worn[2] = "+91 to maximum Life"
        self.assertEqual(self.evaluate(), swap.PLAIN_WORN)

    def test_saved_but_not_worn_names_the_worn_item(self):
        self.equipped[0]["equipped"] = False
        self.assertEqual(self.evaluate(), swap.PLAIN_WORN)

    def test_no_proof_names_the_spare(self):
        self.proof = ["card-plain-none", "card not fully read"]
        self.assertEqual(self.evaluate(), swap.PLAIN_SPARE)

    def test_implicit_from_pob_base_with_its_number_inside(self):
        self.implicits = ["+(7-10) to Dexterity"]
        self.candidate = ["Gale Stride", "Laced Boots", "+9 to Dexterity", "+110 to maximum Life"]
        self.proof = self.proof[:10] + ["p", "p"]
        self.assertIn("new item · Ice Shot DPS", self.evaluate())
        self.assertIn("Implicits: 1", self.engine.evaluate_candidate.call_args.args[1])
        for row in ("+11 to Dexterity", "+9 to Strength", "+9 to dexterity extra"):
            self.candidate[2] = row
            self.assertEqual(self.evaluate(), swap.PLAIN_SPARE, row)

    def test_fields_and_tags(self):
        good = list(self.proof)
        for self.proof in (good[:-1], good + ["p"], good[:10] + ["p", "p", "100-119:t"],
                           ["card-plain", "boots", "99"] + good[3:], ["card-plain", "flasks"] + good[2:]):
            self.assertEqual(self.evaluate(), swap.PLAIN_SPARE, self.proof)
        self.proof = good
        self.seen["evasion"] = 311
        self.assertEqual(self.evaluate(), swap.PLAIN_SPARE, "printed evasion must equal PoB's")

    def test_level_and_attributes(self):
        self.save("", level="60")
        self.assertEqual(self.evaluate(), swap.PLAIN_SPARE)
        self.save("")
        self.metrics["Dex"] = 10
        self.assertEqual(self.evaluate(), swap.PLAIN_NEEDS)

    def test_saved_spare_with_quality_matches_its_copy(self):
        saved = "\n".join(["Rarity: RARE", "Gale Stride", "Laced Boots", "Quality: 20", *self.candidate[3:]])
        self.save("<Item>" + saved + "</Item>")
        self.tiers.clear()
        self.assertEqual(self.evaluate(), "PoB map · Ice Shot DPS +0.0% · EHP +10.0%")
        self.assertEqual(self.engine.evaluate_candidate.call_args.args[1], saved)

    def worn_card(self):
        """The worn boots changed since the save: their own plain card goes along."""
        self.worn = ["New Stride", "Laced Boots", "Quality: +20%", "+100 to maximum Life", "+30% to Cold Resistance"]
        self.worn_proof = ["card-plain", "boots", "65", "0", "17", "0", "20", "0", "310", "0", "p", "p"]
        self.tiers.update({"+100 to maximum life": 1, "+30% to cold resistance": 1})
        base = dict(self.result, delta=dict(offense={"primary_dps": dict(current=100, candidate=90)},
                                            defense={"ehp": dict(current=50, candidate=50)}))
        self.engine.evaluate_candidate.side_effect = [base, self.result]

    def evaluate_worn(self):
        return swap.evaluate(self.engine, self.path, self.worn, self.candidate, self.proof, self.worn_proof)

    def test_worn_card_stands_in_for_the_save(self):
        self.worn_card()
        self.assertEqual(self.evaluate_worn(), "PoB map · worn card · new item · Ice Shot DPS +11.1% · EHP +10.0%")
        first, second = self.engine.evaluate_candidate.call_args_list
        self.assertEqual(first.args[0], "Boots")
        self.assertEqual(first.args[1].splitlines(), ["Rarity: RARE", "New Stride", "Laced Boots", "Quality: 20",
                                                      "LevelReq: 65", "Implicits: 0", *self.worn[3:]])
        self.assertIn("Gale Stride", second.args[1])

    def test_worn_card_refusals(self):
        self.worn_card()
        for change in ("no proof", "row", "saved name", "ring", "quality"):
            self.engine.evaluate_candidate.side_effect = None
            worn, proof = list(self.worn), list(self.worn_proof)
            if change == "no proof":
                self.worn_proof = ["card-plain-none", "card not fully read"]
            elif change == "row":
                self.tiers["+30% to cold resistance"] = 0
            elif change == "saved name":
                self.worn[0] = "Old Stride"
            elif change == "ring":
                self.worn_proof[1] = "rings"
            elif change == "quality":
                self.worn[2] = "Quality: +19%"
            self.assertEqual(self.evaluate_worn(), swap.PLAIN_WORN, change)
            self.engine.evaluate_candidate.assert_not_called()
            self.worn, self.worn_proof = worn, proof
            self.tiers["+30% to cold resistance"] = 1

    def test_shift_alt_keeps_its_own_line(self):
        self.proof = ["card-none", "card not fully read"]
        self.worn[2] = "+91 to maximum Life"
        self.assertEqual(self.evaluate(), swap.UNVERIFIED)


if __name__ == "__main__":
    unittest.main()
