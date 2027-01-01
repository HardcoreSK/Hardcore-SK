using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchBiotechQA;

public sealed partial class Probe
{
    Pawn worker;
    Dictionary<ResearchProjectDef,float> progress;
    readonly Dictionary<string,Building> tables = new();
    readonly HashSet<IntVec3> used = new();
    static bool Has(string id) => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id) != null;
    Dictionary<ResearchProjectDef,float> knowledge;
    void Set(string id, bool done = true)
    {
        var p = Project(id);
        (p.baseCost > 0 ? progress : knowledge)[p] = done ? p.Cost : 0;
    }
    void Prepare(string id)
    {
        progress.Clear();
        knowledge?.Clear();
        var seen = new HashSet<ResearchProjectDef>();
        void Visit(ResearchProjectDef p)
        {
            if (p == null || !seen.Add(p)) return;
            foreach (var a in p.prerequisites ?? new List<ResearchProjectDef>()) Visit(a);
            foreach (var a in p.hiddenPrerequisites ?? new List<ResearchProjectDef>()) Visit(a);
            Set(p.defName);
        }
        Visit(Project(id));
        Set(id,false);
    }

    Building Spawn(string name, IntVec3? anchor = null)
    {
        if (tables.TryGetValue(name, out var existing)) return existing;
        var def = Thing(name);
        var center = anchor ?? worker.Position;
        var spot = GenRadial.RadialCellsAround(center, 42f, true).First(c =>
            GenAdj.OccupiedRect(c, Rot4.North, def.size).ExpandedBy(1).All(z =>
                z.InBounds(Map) && !z.Fogged(Map) && z.Standable(Map) && z.GetEdifice(Map) == null &&
                z.GetFirstPawn(Map) == null && !used.Contains(z)));
        foreach (var cell in GenAdj.OccupiedRect(spot, Rot4.North, def.size)) used.Add(cell);
        var item = (Building)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        item.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(item, spot, Map, Rot4.North);
        if (item.TryGetComp<CompPowerTrader>() is { } power) power.PowerOn = true;
        tables.Add(name, item);
        return item;
    }

    List<Thing> Inputs(Bill bill, Thing provided = null)
    {
        var r = bill.recipe;
        var items = new List<Thing>();
        foreach (var slot in r.ingredients)
        {
            if (provided != null && slot.IsFixedIngredient && slot.FixedIngredient == provided.def)
            {
                if (slot.CountRequiredOfFor(provided.def,r) != provided.stackCount)
                    throw new InvalidOperationException(r.defName + " количество " + provided.def.defName);
                items.Add(provided);
                provided = null;
                continue;
            }
            var def = slot.filter.AllowedThingDefs
                .Where(x => !x.MadeFromStuff && (slot.IsFixedIngredient || bill.ingredientFilter.Allows(x)))
                .OrderBy(x => x.defName == "Steel" ? 0 : 1).ThenBy(x => x.defName, StringComparer.Ordinal).FirstOrDefault()
                ?? throw new InvalidOperationException(r.defName + " фильтр " + Ids(slot.filter.AllowedThingDefs));
            var item = ThingMaker.MakeThing(def);
            item.stackCount = slot.CountRequiredOfFor(def,r);
            items.Add(item);
        }
        if (provided != null) throw new InvalidOperationException("Не востребован " + provided.def.defName);
        return items;
    }

    readonly SortedSet<string> pendingBills = new(StringComparer.Ordinal);

    Thing Produce(string id, string station)
    {
        var r = Recipe(id);
        var table = (Building_WorkTable)Spawn(station);
        var bill = (Bill_Production)r.MakeNewBill();
        table.BillStack.AddBill(bill);
        foreach (var p in Gates(r)) Set(p.defName);
        bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
        bill.repeatCount = 3;
        bool test = r.AvailableNow && bill.ShouldDoNow() && table.def.AllRecipes.Contains(r) && bill.PawnAllowedToStartAnew(worker)
                    && r.PawnSatisfiesSkillRequirements(worker);
        foreach (var p in Gates(r))
        {
            Set(p.defName,false);
            test &= !bill.recipe.AvailableNow;
            if (bill.ShouldDoNow()) pendingBills.Add(id);
            Set(p.defName);
            test &= bill.ShouldDoNow() && !bill.suspended && bill.repeatCount == 3 &&
                    bill.repeatMode == BillRepeatModeDefOf.RepeatCount;
        }
        var input = Inputs(bill);
        var product = GenRecipe.MakeRecipeProducts(r, worker, input, input.FirstOrDefault(), table).Single();
        Check(test && r.AvailableNow && product.def == r.ProducedThingDef && product.stackCount == r.products[0].count,
            id + " @ " + station + " " + Ids(Gates(r)) + " -> " + product.def.defName + " x" + product.stackCount);
        table.BillStack.Delete(bill);
        return product;
    }

    void Prosthetics()
    {
        progress.Clear();
        foreach (var part in new[] { "ArtificialNose","SimpleProstheticHand","SimpleProstheticArm",
                                      "SimpleProstheticFoot","SimpleProstheticLeg","GlassEye" })
        {
            string id = part == "GlassEye" ? "Make_GlassEye" : "Create" + part;
            var gate = part == "GlassEye" ? "Prosthetics" : "Prosthesis_install_C2";
            Set(gate,false);
            foreach (var station in new[] { "TablePrimitiveProsthetic","TableBasicProsthetic" }) Produce(id,station);
            Check(!Recipe("Install" + part).AvailableNow && Recipe(id).AvailableNow, part + " изготовление отдельно");
            Set(gate);
            Check(Recipe("Install" + part).AvailableNow, part + " установка " + gate);
        }
        foreach (var part in new[] { "ArtificialPelvis","CochlearImplant","SimpleProstheticHeart","EyePatch","ClothTail" })
        {
            var r = Recipe("Create"+part);
            Check(!Thing("TablePrimitiveProsthetic").AllRecipes.Contains(r), part + " только старший стол");
            Produce(r.defName,"TableBasicProsthetic");
        }
        Prepare("Prosthesis_making_E5");
        Set("Prosthesis_making_E1",false);
        Check(!Project("Prosthesis_making_E5").PrerequisitesCompleted,"E5 закрыт без E1");
        Set("Prosthesis_making_E1");
        Check(Project("Prosthesis_making_E5").PrerequisitesCompleted,"E5 открыт после E1");
        foreach (var r in Thing("UpgradingStation").AllRecipes.Where(r => Gates(r).Contains(Project("Prosthesis_making_E5"))))
            Produce(r.defName, "UpgradingStation");
    }

    void Medicines()
    {
        foreach (var name in new[] { "MakeHerbmedicine","MakeHerbmedicineMix" })
        {
            var r = Recipe(name);
            foreach (var station in new[] { "TablePrimitiveProsthetic","DrugLab","meditable" }) Produce(name, station);
            Check(r.ingredients.All(i => !i.filter.Allows(Thing("MedicineUltratech"))), name + " фильтр");
        }
        foreach (var id in new[] { "MakeBandagekitcrude","MakeBandagekitcrudeBulk" }) Produce(id, "CraftingSpot");
        Produce("MakeAntidoteSafe","meditable");
        Produce("MakeHerbMedicine","ButcherSpot");
        Produce("makemedicine","meditable");
        Produce("makeadvmedicine","meditable");
        foreach (var id in new[] { "MakeBandageKit","MakeBandageKitBulk" }) Produce(id, "HandTailoringBench");
        if (ModsConfig.IsActive("hmc.pacas.evenmorecontent")) Produce("Make_PEMC_Tool_Medbag","meditable");
        if (Has("Kiiro_MixedMedicineHerbal"))
        {
            foreach (var id in new[] { "Make_Kiiro_MixMedicineHerbal","Make_Kiiro_MixMedicineHerbalBulk" })
                foreach (var station in new[] { "DrugLab","PlantProcessingTable" }) Produce(id,station);
            foreach (var tail in new[] { "ArtificialTail","BionicTail" })
            {
                var r = Recipe("Kiiro_Install"+tail);
                Check(Thing("Kiiro_Race").AllRecipes.Count(x => x == r) == 1 &&
                    r.ingredients.Count(i => i.filter.Allows(Thing("MedicineIndustrial")) && i.GetBaseCount()==2) == 1,
                    "кииро " + tail + " одна операция и одна пара лекарств");
            }
        }
    }

    void CrossIndustry()
    {
        foreach (var name in new[] { "Apparel_ArmorHelmetMechCommander","Apparel_ArmorHelmetMechlordHelmet",
            "Apparel_IntegratorHeadset","Apparel_MechlordSuit" }) Produce("Make_" + name,"HyperTailoringBench");
        foreach (var name in new[] { "ControlSublink","ControlSublinkHigh","RemoteRepairer","MechFormfeeder",
            "RemoteShielder","RepairProbe" }) Produce("Make_" + name,"TableSynthetics");
        if (Has("AntyMachining"))
            foreach (var part in new[] { "Arm","Leg" }) Produce("Make_AT_ExoProsthetic" + part,"AntyCopyTableMachining");
        if (ModsConfig.AnomalyActive)
            foreach (var r in Thing("SerumCentrifuge").AllRecipes) Produce(r.defName,"SerumCentrifuge");
    }

    void OtherRoutes()
    {
        foreach (var id in new[] {"MakeTincture","MakeTinctureBulk","MakeTinctureHealroot","MakeAntidoteSimple"})
            Produce(id,"TableButcher");
        foreach (var id in new[] { "Make_Penoxycyline","Make_PenoxycylineBulk",
            "Kiiro_Make_Penoxycyline","Kiiro_Make_BulkPenoxycyline","Make_Antypheromone_Charge_Fix",
            "Make_Antypheromone_Charge_FixBulk","Make_Antypheromone_Shooting","Make_Antypheromone_ShootingBulk",
            "Make_Antypheromone_Suicide","Make_Antypheromone_SuicideBulk" })
            if (DefDatabase<RecipeDef>.GetNamedSilentFail(id) != null) Produce(id,"DrugLab");
        foreach (var name in new[] {"meditable","TableBasicProsthetic"}) Produce("Make_lifesupport",name);
        if (ModsConfig.IsActive("hmc.pacas.evenmorecontent")) Produce("Make_PEMC_Tool_Scalpel","ElectricSmithy");
        if (ModsConfig.AnomalyActive)
            foreach (var name in new[] {"AdrenalHeart","CorrosiveHeart","MetalbloodHeart","RevenantVertebrae",
                "GhoulPlating","GhoulBarbs","SK_GhoulClaw"})
                Produce("Make_"+name,"BioferriteShaper");
    }

    void RaceProstheses()
    {
        foreach (var id in new[] { "OBionicTail","RK_Thing_BionicTail","RB_BionicTail","Kurin_BionicTail",
            "Kurin_BionicEar","Kurin_MechanitorEar","KurinTailBlade","Kiiro_BionicTail" })
            if (DefDatabase<RecipeDef>.GetNamedSilentFail("Make_"+id) != null) Produce("Make_"+id,"TableBionics");
        foreach (var id in new[] {"Make_CyberneticTail","Make_CONN_Lionheart","Make_CONN_FlashLight"})
            if (DefDatabase<RecipeDef>.GetNamedSilentFail(id) != null) Produce(id,"UpgradingStation");
        if (Has("Kiiro_MixedMedicineHerbal")) Produce("Make_Kiiro_ArtificialTail","TablePrimitiveProsthetic");
        if (Has("Kurin_Mechtech"))
        {
            Produce("Make_Kurin_FakeTail","Kurin_Tailoring_Bench");
            Produce("Make_Kurin_OnSkin_Mechanic_Clothing","HyperTailoringBench");
        }
        if (Has("AntyMachining")) Produce("Make_AT_Reinforcedexoskeleton_Thing","AntyCopyTableMachining");
    }

    partial void Advanced();
    partial void Test(string mode)
    {
        progress = (Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress")
            .GetValue(Find.ResearchManager);
        knowledge = (Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"anomalyKnowledge")
            .GetValue(Find.ResearchManager);
        if (mode == "reload") { Advanced(); return; }
        // При быстром старте первые поселенцы могут ещё находиться в капсулах.
        var center = GenRadial.RadialCellsAround(Map.Center,70,true).First(c =>
            c.InBounds(Map) && c.Standable(Map) && !c.Fogged(Map) && c.GetEdifice(Map) == null);
        for (int i=0; i<20; i++)
        {
            var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            var spot = GenRadial.RadialCellsAround(center,18,true).First(c =>
                c.InBounds(Map) && c.Standable(Map) && !c.Fogged(Map) && c.GetEdifice(Map) == null && c.GetFirstPawn(Map) == null);
            GenSpawn.Spawn(pawn,spot,Map);
            if (pawn.def != ThingDefOf.Human) continue;
            if (pawn.Downed || pawn.health.hediffSet.GetMissingPartsCommonAncestors().Any()) continue;
            if (Patient == null) { Patient = pawn; continue; }
            if (new[] {SkillDefOf.Crafting,SkillDefOf.Medicine,SkillDefOf.Intellectual}.Any(s => pawn.skills.GetSkill(s).TotallyDisabled)) continue;
            worker = pawn;
            break;
        }
        if (worker == null) throw new InvalidOperationException("Не найден испытатель");
        foreach (var skill in worker.skills.skills) skill.Level = 20;
        Check(Has("BasicAnatomy") == (mode != "without"), "профиль More Injuries " + mode);
        // Сохраняем до выпуска вещей. Письмо о шедевре иначе ссылается на тестовый
        // предмет, который не размещён на карте и не попадает в сохранение.
        if (mode == "candidate") Run("ИИ", () => AI(false));
        Run("Протезы",Prosthetics);
        Run("Лекарства",Medicines);
        Run("Прочие способы изготовления",OtherRoutes);
        Run("Расовые протезы",RaceProstheses);
        if (ModsConfig.BiotechActive) Run("Механитор и другие отрасли",CrossIndustry);
        if (mode != "without") Advanced();
        if (pendingBills.Count > 0) Record("SYSTEMS ShouldDoNow " + string.Join(",",pendingBills));
        if (System.IO.File.Exists(System.IO.Path.Combine(folder,"require-bill-gates.txt")))
            Check(pendingBills.Count == 0,"ранее созданные заказы ждут исследования");
    }
}
