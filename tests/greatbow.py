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


def fixture(path, reverse=False):
    tree = ET.parse(swap.EXILE / "fixtures/builds/public_corpus/core04_bow_quiver.xml")
    items = tree.find("Items")
    items.remove(items.find("Item[@id='19']"))
    for ident, raw in zip(("19", "101"), (GREAT, OTHER) if reverse else (OTHER, GREAT)):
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


if __name__ == "__main__":
    unittest.main()
