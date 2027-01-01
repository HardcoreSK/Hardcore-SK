"""Compatibility of the HAR insertion point with research progression and rollback."""
from importlib.util import module_from_spec, spec_from_file_location
from pathlib import Path
import unittest


spec = spec_from_file_location("har_verify", Path(__file__).parent / "Ideology/HAR/verify.py")
har = module_from_spec(spec)
spec.loader.exec_module(har)


class ResearchOrderTests(unittest.TestCase):
    def test_before_and_after_update(self):
        balance = "hsk.local.componentbalance"
        research = "hsk.local.researchprogression"
        logistics = "hsk.logistics"
        for modules in ([], [balance], [balance, research]):
            order = ["hsk.local.ogrebridge", *modules, logistics, "hsk.local.ratkinbridge"]
            with self.subTest(order=order):
                position = har.group_anchor(order, logistics)
                self.assertEqual(order.index(position), 1)

    def test_misplaced_research(self):
        balance = "hsk.local.componentbalance"
        research = "hsk.local.researchprogression"
        logistics = "hsk.logistics"
        for order in ([research, logistics], [research, balance, logistics],
                      [balance, logistics, research], [balance, research, "other", logistics],
                      [balance, "other", research, logistics], [balance, research]):
            with self.subTest(order=order), self.assertRaises(ValueError):
                har.group_anchor(order, logistics)


if __name__ == "__main__":
    unittest.main()
