"""Run python -I -B tests/greatbow.py after both builds and setup-pob.sh."""
from pathlib import Path
import tempfile
import unittest
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "bin"))
import pob_swap as swap

GREAT = """Rarity: RARE
Winter Branch
Greatbow
Item Level: 67
Quality: 40
LevelReq: 58
Sockets: S S
Implicits: 4
{enchant}{rune}Bow Attacks fire an additional Arrow
{enchant}{rune}18% increased Physical Damage
+20% to Maximum Quality
50% reduced Projectile Range
39% increased Physical Damage
86% increased Physical Damage
Adds 19 to 35 Physical Damage
+131 to Accuracy Rating
+3 to Level of all Projectile Skills
15% increased Attack Speed
15% increased Light Radius"""
# The same bow as PoB 2's character import saves it (issue 106): a Unique ID
# line and source tags on some modifiers. Made-up ID, public fixture values.
SAVED = (GREAT.replace("Greatbow\n", "Greatbow\nUnique ID: " + "0f1e2d3c4b5a6978" * 4 + "\n")
         .replace("\n+131 to Accuracy", "\n{crafted}+131 to Accuracy")
         .replace("\n+3 to Level", "\n{fractured}+3 to Level")
         .replace("\n15% increased Attack Speed", "\n{desecrated}15% increased Attack Speed"))
# The owner's worn Greatbow shape (issue 111): PoB 2's import also saves each
# rune's Bonded line. These are the pinned PoB's Bonded lines of the two runes
# above (Countess Seske's Rune of Archery, Greater Iron Rune).
BOND = ["Bonded: 20% increased Projectile Speed", "Bonded: 20% increased effect of Fully Broken Armour"]
BONDED = (SAVED.replace("Implicits: 4", "Implicits: 6")
          .replace("\n+20% to Maximum Quality", "".join("\n{enchant}{rune}" + x for x in BOND) + "\n+20% to Maximum Quality"))
OTHER = """Rarity: RARE
River Branch
Adherent Bow
Item Level: 68
Implicits: 0
100% increased Physical Damage
Adds 10 to 20 Physical Damage
10% increased Attack Speed"""
G = ["Winter Branch", "Greatbow", "Quality: 40", "Physical Damage: 177-350", "Attacks per Second: 1.27",
     *[line.removeprefix("{enchant}{rune}") for line in GREAT.splitlines()[8:]]]
O = ["River Branch", "Adherent Bow", *OTHER.splitlines()[5:]]


def fixture(path, reverse=False, great=GREAT):
    tree = ET.parse(swap.EXILE / "fixtures/builds/public_corpus/core04_bow_quiver.xml")
    items = tree.find("Items")
    items.remove(items.find("Item[@id='19']"))
    for ident, raw in zip(("19", "101"), (great, OTHER) if reverse else (OTHER, great)):
        ET.SubElement(items, "Item", id=ident).text = raw
    tree.write(path, encoding="utf-8")


class Greatbow(unittest.TestCase):
    def test_incomplete(self):
        self.assertTrue(swap.matches(GREAT, G))
        for i in range(len(G)):
            self.assertFalse(swap.matches(GREAT, G[:i]+G[i+1:]))
        for line in ("+20% to Maximum Quality", "50% reduced Projectile Range"):
            missing = GREAT.replace(line+chr(10), "").replace("Implicits: 4", "Implicits: 3")
            self.assertFalse(swap.matches(missing, [x for x in G if x != line]))
        self.assertFalse(swap.matches(GREAT, G+G[-1:]))
        self.assertFalse(swap.matches(GREAT, [G[0], "Bows", *G[2:]]))
        self.assertFalse(swap.matches(GREAT.replace("Quality: 40", "Quality: 41"), [*G[:2], "Quality: 41", *G[3:]]))

    def test_pob_import_lines(self):
        self.assertNotEqual(SAVED.count("{"), GREAT.count("{"))
        self.assertTrue(swap.matches(SAVED, G))
        for i in range(5, len(G)):
            self.assertFalse(swap.matches(SAVED, G[:i]+G[i+1:]), G[i])
        self.assertFalse(swap.matches(SAVED, [x.replace("+131", "+132") for x in G]))
        for old, new in [("{crafted}", "{mutated}"), ("{crafted}", "{custom}"), ("{crafted}", "{range:0.5}"),
                         ("{crafted}", "{crafted}{crafted}"), ("{fractured}", "{enchant}"),
                         ("Unique ID: 0f1e", "Unique ID: zz1e"), ("Unique ID: ", "Unique Key: "),
                         ("Unique ID: ", "Corrupted\nUnique ID: ")]:
            changed = SAVED.replace(old, new, 1)
            self.assertNotEqual(changed, SAVED)
            self.assertFalse(swap.matches(changed, G), new)

    def test_bonded_lines_optional(self):
        """Issue 111: the card may show a saved Bonded rune line or not, never twice or with another number."""
        self.assertEqual(BONDED.count("{enchant}{rune}Bonded: "), 2)
        for rows in (G, [*G, BOND[0]], [*G, BOND[1]], [*G, *BOND], [*G[:6], BOND[1], *G[6:], BOND[0]]):
            self.assertTrue(swap.matches(BONDED, rows), rows[-1])
        for rows in ([*G, *BOND, BOND[0]], [*G, BOND[0].replace("20%", "21%")],
                     [*G, "Bonded: 20% increased Attack Speed"], [*G[:-1], *BOND]):
            self.assertFalse(swap.matches(BONDED, rows), rows[-1])
        # A Bonded row the save does not have is never optional.
        self.assertFalse(swap.matches(SAVED, [*G, BOND[0]]))

    def test_real_swap_and_restore(self):
        with swap.create_engine() as engine, tempfile.TemporaryDirectory() as tmp:
            for reverse in (False, True):
                path = Path(tmp)/"bow.xml"
                fixture(path, reverse)
                data = path.read_bytes()
                engine.load_build(path, context="MAP")
                before = engine.get_equipment()
                base = engine._call("get_base_implicits", {"base_name": "Greatbow"})
                self.assertEqual(list(map(swap.key, base["lines"])), [swap.QUALITY, swap.RANGE])
                self.assertTrue(swap.verify_bow(engine, GREAT, G))
                self.assertFalse(swap.verify_bow(engine, GREAT.replace("15% increased Light Radius",
                    "15% increased Unrecognised Modifier"), [*G[:-1], "15% increased Unrecognised Modifier"]))
                worn, spare = (G, O) if reverse else (O, G)
                answer = swap.evaluate(engine, path, worn, spare)
                print("worn", worn[1], answer)
                self.assertIn("Ice Shot (in range) DPS "+("-" if reverse else "+"), answer)
                self.assertEqual(engine.get_equipment(), before)
                self.assertEqual(path.read_bytes(), data)
                self.assertEqual(swap.evaluate(engine, path, worn, spare[:-1]), swap.UNVERIFIED)
                wrong = [x.replace("177-350", "177-351") for x in G]
                a, b = (wrong, O) if reverse else (O, wrong)
                self.assertEqual(swap.evaluate(engine, path, a, b), swap.UNVERIFIED)
                self.assertEqual(engine.get_equipment(), before)
                self.assertEqual(path.read_bytes(), data)


    def test_real_pob_import_save(self):
        """Issue 106: the worn Greatbow as PoB 2's import saves it gets PoB numbers."""
        with swap.create_engine() as engine, tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp)/"bow.xml"
            fixture(path, True, SAVED)
            data = path.read_bytes()
            engine.load_build(path, context="MAP")
            before = engine.get_equipment()
            self.assertTrue(swap.verify_bow(engine, SAVED, G))
            answer = swap.evaluate(engine, path, G, O)
            print("worn saved Greatbow", answer)
            self.assertIn("PoB map · Ice Shot (in range) DPS -", answer)
            self.assertEqual(swap.evaluate(engine, path, [x.replace("+131", "+132") for x in G], O), swap.UNVERIFIED)
            self.assertEqual(engine.get_equipment(), before)
            self.assertEqual(path.read_bytes(), data)

    def test_real_bonded_save(self):
        """Issue 111: the worn Greatbow with Bonded rune lines gets PoB numbers, card with or without them."""
        with swap.create_engine() as engine, tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp)/"bow.xml"
            fixture(path, True, BONDED)
            data = path.read_bytes()
            engine.load_build(path, context="MAP")
            before = engine.get_equipment()
            for rows in (G, [*G, *BOND], [*G, BOND[1]]):
                self.assertTrue(swap.verify_bow(engine, BONDED, rows), len(rows))
                answer = swap.evaluate(engine, path, rows, O)
                print("worn Bonded Greatbow", len(rows) - len(G), "Bonded rows", answer)
                self.assertIn("PoB map · Ice Shot (in range) DPS -", answer)
            self.assertFalse(swap.verify_bow(engine, BONDED, [*G, BOND[0].replace("20%", "21%")]))
            self.assertEqual(swap.evaluate(engine, path, [*G, *BOND, BOND[0]], O), swap.UNVERIFIED)
            self.assertEqual(engine.get_equipment(), before)
            self.assertEqual(path.read_bytes(), data)


if __name__ == "__main__":
    unittest.main()
