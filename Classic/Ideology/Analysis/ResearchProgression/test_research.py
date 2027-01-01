"""Регрессии на малых графах. Тестам не нужен клиент игры."""
import unittest

from model import BOWL, EMPTY, Rule, Science, alternatives, individual, production, reach
from workshops import inventory, totals


def project(cost=1, parents="", hidden="", bench="A", alt="", facilities=""):
    return dict(cost=str(cost), prereqs=parents, hidden=hidden, bench=bench, alternatives=alt, facilities=facilities)


def station(tech="", links="", cost=""):
    return dict(tech=tech, links=links, category="Building", actualCost=cost, actualStuff="0",
                buildingPrereqs="", blueprint="test", isBlueprint="False", sourceCats="", components="")


def recipe(users="A", tech="X", product="part"):
    return dict(users=users, tech=tech, products=product + "=1", surgery="False")


class ResearchTests(unittest.TestCase):
    def test_shared_predecessor_and_hidden(self):
        sc = Science(dict(A=project(7), B=project(11, "A"), C=project(13, "A"),
                          D=project(17, "B", "C")), {"A": station()})
        self.assertEqual(sc.total(sc.best(sc.paths["D"])), 48)
        self.assertEqual(sc.paths["D"], (frozenset("ABCD"),))

    def test_grant_does_not_charge_missing_parents_or_hardware(self):
        sc = Science(dict(X=project(10, "Y", bench="B"), Y=project(), Z=project(5, "X")),
                     {"A": station(), "B": station("Y")}, {"X"})
        self.assertEqual(sc.paths["Z"], (frozenset("Z"),))
        self.assertNotIn("Y", sc.paths["X"][0])

    def test_alternative_bench_needs_all_links(self):
        p = dict(X=project(3, alt="B", facilities="F,G"), L=project(11), P=project(5))
        b = dict(A=station(links="F"), B=station("L", "F,G"), F=station("P"), G=station())
        sc = Science(p, b)
        self.assertEqual(sc.benches["X"], {"B"})
        self.assertEqual(sc.total(sc.best(sc.paths["X"])), 19)
        b["B"]["links"] = "G"
        self.assertNotIn("X", Science(p, b).paths)

    def test_cheapest_individual_branch_may_be_more_expensive_together(self):
        p = dict(X=project(1, bench="B", alt="C"), Y=project(10), Z=project(12), P=project(1, "X,Z"))
        sc = Science(p, dict(A=station(), B=station("Y"), C=station("Z")))
        self.assertEqual(sc.best(sc.paths["X"]), {"X", "Y"})
        self.assertEqual(sc.best(sc.paths["P"]), {"P", "X", "Z"})

    def test_equipment_cycle(self):
        p = dict(X=project(3, facilities="F"), Y=project(5, "X"))
        b = dict(A=station(links="F"), F=station("Y"))
        sc = Science(p, b)
        self.assertFalse(sc.paths)
        self.assertFalse(any(k.startswith("P/") for k in reach(production(sc, {}, {}, {}), set())))
        self.assertIn("X", Science(p, b, {"Y"}).paths)

    def test_recipe_two_stations(self):
        sc = Science(dict(X=project(9), Y=project(7)), dict(A=station(), B=station("Y"), C=station("X")))
        pair = sc.workshop(recipe("B,C"))
        self.assertEqual((pair["choice"], pair["delta"], pair["gap"]), ("C", 0, False))
        self.assertEqual(sc.workshop(recipe("B"))["delta"], 7)
        self.assertEqual(totals(inventory(sc, {"a": recipe("B"), "b": recipe("B,C")})), (2, 1, 1))

    def test_no_first_copy_from_disassembly(self):
        sc = Science(dict(X=project()), {"A": station()})
        rules = production(sc, {"reuse": recipe()}, {"reuse": [{"possible": "part"}]}, {})
        self.assertNotIn("M/part", reach(rules, set()))
        self.assertIn("R/reuse", reach(rules, {"M/part"}))

    def test_disabled_branch_or_unknown_reference(self):
        sc = Science(dict(X=project(), Y=project(1, "X"), Z=project(1, "lost")), {"A": station()}, disabled={"X"})
        self.assertEqual(set(sc.paths), set())
        self.assertEqual(sc.missing, {("Z", "lost")})
        self.assertNotIn("M/part", reach(production(sc, {"make": recipe()}, {}, {}), set()))

    def test_cycle_through_material_and_table(self):
        sc = Science(dict(X=project()), {"A": station(cost="part=2")})
        rules = production(sc, {"make": recipe()}, {}, {})
        self.assertIn("X", sc.paths)
        self.assertNotIn("P/X", reach(rules, set()))
        self.assertIn("P/X", reach(rules, {"M/part"}))

    def test_interchangeable_materials_and_multiple_requirements(self):
        rules = [Rule("M/glass", "печь", alternatives("M/", ["batch", "shards"]) + individual("B/", ["oven"]))]
        self.assertIn("M/glass", reach(rules, {"B/oven", "M/shards"}))
        self.assertNotIn("M/glass", reach(rules, {"M/batch", "M/shards"}))

    def test_infinite_and_gifts(self):
        p = {k: project(100) for k in BOWL}
        p["ResearchInfinite"] = project(50000000000, "Craft_0")
        sc = Science(p, {"A": station()}, BOWL)
        self.assertEqual(sc.total(sc.paths["ResearchInfinite"][0]), 0)
        self.assertEqual(sc.paths["Craft_0"], (EMPTY,))


if __name__ == "__main__":
    unittest.main()
