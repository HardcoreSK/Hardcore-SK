using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Vehicles;
using HarmonyLib;

namespace ResearchJoint;
public static partial class Probe
{
    static Map Map => Find.CurrentMap;

    static Pawn worker;
    static readonly Dictionary<string, Thing> benches = new();
    static readonly Dictionary<ThingDef, Queue<Thing>> parts = new();
    static readonly HashSet<string> made = new();
    static IntVec3 Spot(int radius = 3) => GenRadial.RadialCellsAround(Map.Center, Map.Size.x / 2 - 6, true).First(p => CellRect.CenteredOn(p, radius).Cells.All(c => c.Standable(Map) && c.GetEdifice(Map) == null && c.GetFirstPawn(Map) == null && !c.GetTerrain(Map).IsWater));
    static void Check(bool ok, string text) => S((ok ? "OK " : "FAIL ") + text);
    static void Case(string name, Action test)
    {
        try
        {
            test();
        }
        catch (Exception e)
        {
            S("FAIL " + name + " " + e);
        }
    }

    static void Finish(params string[] ids)
    {
        foreach (var id in ids)
        {
            var p = Project(id) ?? throw new InvalidOperationException(id);
            if (!p.IsFinished)
                Find.ResearchManager.FinishProject(p, false, null, false);
            if (!p.IsFinished)
                throw new Exception("Research " + id);
        }
    }

    static Thing Make(ThingDef d) => ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
    static Thing Fixture(string id, IntVec3? pos = null)
    {
        if (benches.TryGetValue(id, out var cached) && cached.Spawned)
            return cached;
        Thing t = Make(ThingDef.Named(id));
        if (t.def.CanHaveFaction)
            t.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(t, pos ?? Spot(), Map, Rot4.North);
        var power = t.TryGetComp<CompPowerTrader>();
        if (power != null)
            power.PowerOn = true;
        benches[id] = t;
        return t;
    }

    static Thing Supply(ThingDef d, int count)
    {
        if (parts.TryGetValue(d, out var list) && list.Count >= count)
        {
            var result = list.Dequeue();
            for (int i = 1; i < count; i++)
            {
                var item = list.Dequeue();
                if (!result.TryAbsorbStack(item, false))
                    throw new Exception("stack " + d);
            }

            return result;
        }

        if (d.defName.StartsWith("VVE_") || d.defName.StartsWith("HSKV_"))
            throw new Exception("Нет изготовленного компонента " + d + " x" + count);
        var t = Make(d);
        t.stackCount = count;
        return t;
    }

    static RecipeDef Get(string name) => DefDatabase<RecipeDef>.GetNamed("HSKV_Make_" + name);
    static void Craft(string name, string table, int count = 1)
    {
        var r = Get(name);
        var station = Fixture(table);
        var bill = new Bill_Production(r);
        bool ready = station.def.AllRecipes.Contains(r) && r.AvailableNow && r.AvailableOnNow(station, null) && r.PawnSatisfiesSkillRequirements(worker) && station.def.IsResearchFinished;
        Check(ready, "допуск " + name + " на " + table + " знание=" + r.AvailableNow + " станок=" + station.def.IsResearchFinished);
        if (!ready)
            return;
        var giver = (IBillGiver)station;
        giver.BillStack.AddBill(bill);
        for (int i = 0; i < count; i++)
        {
            var items = new List<Thing>();
            foreach (var input in r.ingredients)
            {
                var choices = input.filter.AllowedThingDefs.Where(d => r.fixedIngredientFilter.Allows(d) && bill.ingredientFilter.Allows(d));
                var d = input.IsFixedIngredient ? input.FixedIngredient : choices.OrderByDescending(x => x.defName == "Steel").ThenBy(x => x.defName).First();
                var number = input.CountRequiredOfFor(d, r, bill);
                if (number <= 0)
                    throw new Exception(name + " " + d + " " + number);
                items.Add(Supply(d, number));
            }

            var output = GenRecipe.MakeRecipeProducts(r, worker, items, items.First(), giver).ToList();
            var product = output.Single(x => x.def == r.products.Single().thingDef);
            if (product.stackCount != r.products.Single().count)
                throw new Exception("product " + name);
            if (!parts.TryGetValue(product.def, out var queue))
                parts[product.def] = queue = new();
            queue.Enqueue(product);
            made.Add(name);
            if (i == 0)
                S(Row("изготовление", r.defName, string.Join(",", items.Select(x => x.def.defName + "=" + x.stackCount)), product.def.defName, product.stackCount, count));
        }

        giver.BillStack.Delete(bill);
    }

    static void Construct(string name)
    {
        var def = ThingDef.Named(name);
        var pos = Spot(5);
        var frame = (Frame)ThingMaker.MakeThing(def.frameDef, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        frame.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(frame, pos, Map, Rot4.North);
        if (!def.IsResearchFinished)
            throw new Exception("Недоступно " + name);
        var cost = frame.TotalMaterialCost().ToList();
        if (name == "VVE_Bulldog_Blueprint")
        {
            var heavy = cost.Single(c => c.thingDef.defName == "HSKV_Armor_Heavy");
            var light = cost.Single(c => c.thingDef.defName == "HSKV_Armor_Light");
            Check(heavy.count == 6 && light.count == 4, "броня 6+4");
            foreach (var part in cost.Where(c => c.thingDef.defName.StartsWith("HSKV_") || c.thingDef.defName.StartsWith("VVE_")))
                if (!parts.TryGetValue(part.thingDef, out var queue) || queue.Count < part.count)
                    throw new Exception("Нет изготовленной детали " + part.thingDef);
        }

        foreach (var req in cost)
        {
            var t = Supply(req.thingDef, req.count);
            if (!frame.GetDirectlyHeldThings().TryAdd(t))
                throw new Exception("frame " + req.thingDef);
        }

        if (cost.Count == 0 || cost.Any(c => frame.ThingCountNeeded(c.thingDef) != 0))
            throw new Exception("Ресурсы " + name);
        frame.CompleteConstruction(worker);
        bool built = def is VehicleBuildDef v ? Map.mapPawns.AllPawnsSpawned.OfType<VehiclePawn>().Any(p => p.def == v.thingToSpawn) : Map.listerThings.ThingsOfDef(def).Any(t => t.Spawned);
        Check(built, name + " " + string.Join(",", cost.Select(c => c.thingDef.defName + "=" + c.count)));
    }

    static partial void RunTrials()
    {
        // В одной серии есть и механика, и медицина, и готовка. Случайная
        // биография не должна исключить часть проб до проверки рецепта.
        for (int attempt = 1; ; attempt++)
        {
            worker = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            if (worker.skills.skills.All(sk => !sk.TotallyDisabled))
                break;
            if (attempt >= 100)
                throw new Exception("Нет мастера без запрещённых работ");
        }
        GenSpawn.Spawn(worker, Spot(), Map);
        foreach (var sk in worker.skills.skills)
            sk.Level = 20;
        S("Мастер " + string.Join(", ", worker.skills.skills.Select(sk => sk.def.defName + "=" + sk.Level)));
        DebugSettings.godMode = false;
        Case("Проверка прямых требований", CheckWorkshops);
        Case("моторизация", () =>
        {
            var tech = Project("VVE_BasicVehicles");
            Finish("Research_table_B1");
            Finish(tech.prerequisites.Select(x => x.defName).ToArray());
            var changed = LoadedModManager.RunningModsListForReading.Any(m => m.PackageId.Equals("hsk.local.researchprogression", StringComparison.OrdinalIgnoreCase));
            Check(tech.CanStartNow != changed, "моторизация без стола, доступ=" + tech.CanStartNow);
            var bench = (Building_ResearchBench)Fixture("SimpleResearchBench");
            Check(tech.CanBeResearchedAt(bench, false) && tech.CanStartNow, "моторизация на простом столе");
            Finish(tech.defName);
            Check(!Project("Machining").IsFinished && !Project("VVE_CombatVehicles").IsFinished, "мирная ветка");
            Check(!Get("VVE_CarBattery").AvailableNow, "аккумулятор до электросетей");
            Finish("Batteries");
            foreach (var r in DefDatabase<RecipeDef>.AllDefs.Where(d => d.defName.StartsWith("HSKV_Make_VVE_")).ToArray())
            {
                string key = r.defName.Substring("HSKV_Make_".Length);
                Case(key, () => Craft(key, "VVE_GarageBench", key switch
                {
                    "VVE_CarWiring" => 6,
                    "VVE_CarAlternator" or "VVE_CarTransmission" or "VVE_CarExhaust" => 2,
                    "VVE_CarSuspension" or "VVE_CarWheel" => 12,
                    "VVE_CarBattery" => 3,
                    _ => 1
                }));
            }

            Check(made.Count(k => k.StartsWith("VVE_")) == 10, "десять деталей");
            Craft("Engine_Diesel", "VVE_GarageBench");
            bench.DeSpawn();
        });
        Case("наука", () =>
        {
            Finish("Research_table_C2", "MultiAnalyzer", "Research_table_D2");
            var anchor = Spot(7);
            var high = (Building_ResearchBench)Fixture("HiTechResearchBench", anchor);
            var terminal = Fixture("LabTerminal", anchor + new IntVec3(0, 0, 4));
            var multi = Fixture("MultiAnalyzer", anchor + new IntVec3(4, 0, 0));
            var lab = Fixture("LabStation", anchor + new IntVec3(-4, 0, 0));
            S("приборы " + string.Join(",", high.TryGetComp<CompAffectedByFacilities>().LinkedFacilitiesListForReading.Select(t => t.def.defName)));
            foreach (var id in "VVE_BasicVehicles VVE_ComplexVehicles VVE_AerialVehicles VVE_CombatVehicles HSKV_Ships HSKV_Trucks HSKV_VehicleArmor HSKV_VehicleWeapons HSKV_ArmoredVehicles2 HSKV_CompositeArmor HSKV_TankGuns AM_RecyclingAssembly HSKV_Aviation2 HSKV_OrbitalPods HSKV_OrbitalAssault HSKV_MainBattleTank ShipBasics".Split(' '))
            {
                var p = Project(id);
                Check(p.CanBeResearchedAt(high, false), "старший стол " + id);
            }

            lab.DeSpawn();
            foreach (var id in "HSKV_OrbitalPods HSKV_OrbitalAssault ShipBasics Stargate_F1".Split(' '))
                Check(!Project(id).CanBeResearchedAt(high, false), "нет станции " + id);
            Fixture("LabStation", anchor + new IntVec3(-4, 0, 0));
            high.DeSpawn();
            foreach (var id in "HSKV_Aviation2 HSKV_OrbitalPods HSKV_OrbitalAssault HSKV_MainBattleTank ShipBasics".Split(' '))
                Check(!Project(id).PlayerHasAnyAppropriateResearchBench, "демонтаж стола " + id);
            Fixture("HiTechResearchBench", anchor);
        });
        Case("авиация", () =>
        {
            foreach (var id in "HSKV_Aviation2 HSKV_OrbitalPods HSKV_OrbitalAssault".Split(' '))
            {
                var p = Project(id);
                Finish(p.prerequisites.Select(x => x.defName).ToArray());
                Check(p.CanStartNow, "доступ " + id);
                Finish(id);
            }

            Craft("EngineControl_Advanced", "TableElectronics");
            Craft("Engine_Turbine", "AdvToolBench");
            Craft("Engine_Impulse", "AdvToolBench");
        });
        Case("корабль", () =>
        {
            foreach (var id in "ShipBasics ShipCryptosleep ShipReactor ShipEngine ShipComputerCore ShipSensorCluster Stargate_F1".Split(' '))
            {
                var p = Project(id);
                if (id == "ShipBasics")
                    Finish(p.prerequisites.Select(x => x.defName).ToArray());
                Check(p.CanStartNow, "исследование " + id);
                Finish(id);
                if (id != "Stargate_F1" && id != "ShipSensorCluster")
                    Check(!Project("Stargate_F1").PrerequisitesCompleted, "врата закрыты после " + id);
            }

            Check(!Project("HSKV_MainBattleTank").IsFinished, "врата без танка");
            foreach (var id in "Ship_Beam Ship_CryptosleepCasket Ship_Reactor Ship_Engine Ship_ComputerCore Ship_SensorCluster Stargate".Split(' '))
                Case(id, () => Construct(id));
        });
        Case("танк", () =>
        {
            Finish("HSKV_MainBattleTank", "HSKV_CompositeArmor", "HSKV_TankGuns", "Telecommunications_C1", "Metals_C3");
            Craft("Chassis_Tracked", "VVE_GarageBench", 2);
            Craft("Armor_Heavy", "EAF", 6);
            Craft("Armor_Light", "ElectricSmithy", 4);
            Craft("FireControl", "TableElectronics");
            Craft("Electronics_Onboard", "TableElectronics");
            Craft("EngineControl_Advanced", "TableElectronics");
            Craft("Mount_TankGun", "HeavyArmsBench");
            Construct("VVE_Bulldog_Blueprint");
        });
    }
}
