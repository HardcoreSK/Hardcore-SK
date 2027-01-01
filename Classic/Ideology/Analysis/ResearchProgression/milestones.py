"""Базовые очки без множителей. Прогноз §9 рассчитывается только в памяти."""
from model import BOWL, Science, split
from registry import join, save

SHIP = ("ShipComputerCore", "ShipSensorCluster", "ShipReactor", "ShipEngine", "ShipCryptosleep")
PARTS = ("HSKV_MainBattleTank", "HSKV_TankGuns", "HSKV_CompositeArmor", "Telecommunications_C1")
POINTS = {
    "Electricity": (2600, 4200),
    "Research_table_C1": (6000, 7600),
    "Machining": (10550, 9500),
    "VVE_BasicVehicles": (20000, 20400),
    "Research_table_C2": (19600, 21200),
    "BasicMechtech": (32450, 24900),
    "Neurosurgery": (30600, 37500),
    "Archogenetics": (41300, 41100),
    "UltraMechtech": (65750, 58800),
    "Mechs_E2": (73750, 70800),
    "ShipBasics": (49200, 49600),
    "Stargate_F1": (67200, 67600),
    "HSKV_MainBattleTank": (70250, 71650),
}


def forecast(control):
    p = {k: v.copy() for k, v in control.p.items()}

    def change(k, add, remove=""):
        if k in p:
            p[k]["prereqs"] = join((split(p[k]["prereqs"]) - split(remove)) | (split(add) & p.keys()))

    change("Electricity", "SteamEngineTech")
    change("Armor_IronAge", "Metallurgy_B2", "Craft_B1")
    change("GunPowderTech", "Stonecutting")
    change("Muskets_B2", "Metallurgy_B2", "Bow_B2")
    change("Grenade_launchers_C1", "Grenade_C1")
    change("BasicAnatomy", "Medicine_A1")
    change("BasicFirstAid", "Medicine_A2")
    change("EmergencyMedicine", "Clinical_B1")
    change("Neurosurgery", "VitalsMonitor", "Fabrication")
    change("Prosthesis_making_E5", "Prosthesis_making_E1")
    change("BasicMechtech", "Metals_C1", "Machining,SolarPanels")
    change("Archogenetics", "Research_table_D2", "Fabrication")
    change("UltraMechtech", "Research_table_D2,Components_E1", "Fabrication,Components_D3")
    change("Mechs_E2", "Mechs_E1")
    change("HSKV_VehicleWeapons", "Range_C2")
    change("HSKV_TankGuns", "Mortars")
    for k, x in p.items():
        if k == "HSKV_Aviation2":
            x.update(bench="HiTechResearchBench", alternatives="")
        elif k.startswith(("VVE_", "HSKV_")) or k == "AM_RecyclingAssembly":
            if not x["bench"]:
                x.update(bench="SimpleResearchBench", alternatives="SimpleResearchBench,HiTechResearchBench")
    return Science(p, control.b, BOWL)


def checkpoints(out, control, current, candidate):
    forecast_sc = forecast(control)
    rows = []
    points = {k: ((k,), *values) for k, values in POINTS.items()}
    for k in SHIP:
        points[k] = ((k,), None, None)
    points["пять систем"] = (SHIP, None, None)
    points["танк и три узла"] = (PARTS, None, 87150)
    for k, (keys, before, proposal) in points.items():
        science = (control.sc, forecast_sc, current.sc)
        paths = [sc.best(sc.joint(keys)) for sc in science]
        costs = [sc.total(path) if path is not None else None for sc, path in zip(science, paths)]
        target = 1 if candidate else 0
        reference = paths[target] or frozenset()
        path = paths[2] or frozenset()
        repriced = [f"{i}={science[target].price[i]}→{current.sc.price[i]}" for i in reference & path
                    if science[target].price[i] != current.sc.price[i]]
        expected = proposal if candidate else before
        delta = costs[2] - expected if costs[2] is not None and expected is not None else None
        rows.append([k, join(keys), before, proposal, *costs, delta, join(path - reference), join(reference - path),
                     join(repriced), join(path), join((paths[1] or set()) - (paths[0] or set())),
                     join((paths[0] or set()) - (paths[1] or set()))])
    save(out, "milestones", "id projects before proposal control modeled current delta added removed repriced "
         "route modeledAdded modeledRemoved", rows)
    return rows, len(forecast_sc.paths)
