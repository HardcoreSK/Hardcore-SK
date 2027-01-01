using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchBiotechQA;

public sealed partial class Probe
{
    Pawn Patient;

    void Operation(string id, string part, string project)
    {
        var patient = Patient;
        var body = patient.health.hediffSet.GetNotMissingParts().First(p => p.def.defName == part);
        var recipe = Recipe(id);
        var problem = patient.health.AddHediff(recipe.removesHediff,body);
        try
        {
            Prepare(project);
            bool Offered() => recipe.AvailableOnNow(patient,body) &&
                recipe.Worker.GetPartsToApplyOn(patient,recipe).Contains(body) &&
                recipe.PawnSatisfiesSkillRequirements(worker);
            bool before = Offered() && !recipe.AvailableNow;
            Set(project);
            Check(before && Offered() && recipe.AvailableNow && patient.def.AllRecipes.Contains(recipe),
                id + " " + problem.def.defName + " " + part + " врач " + worker.skills.GetSkill(SkillDefOf.Medicine).Level
                + " " + project + " доступ до/после " + !before + "/" + recipe.AvailableNow);
        }
        finally { patient.health.RemoveHediff(problem); }
    }

    void Methods()
    {
        var helper = AccessTools.TypeByName("MoreInjuries.Things.MedicalDeviceHelper");
        var find = AccessTools.Method(helper,"FindMedicalDevice",
            new[] {typeof(Pawn),typeof(Pawn),typeof(ThingDef),typeof(Func<Pawn,int>),typeof(bool)});
        foreach (var id in new[] {"Bandage","Splint","Tourniquet"})
        {
            var device = ThingMaker.MakeThing(Thing(id));
            worker.inventory.innerContainer.TryAdd(device);
            bool Found() => find.Invoke(null,new object[]{worker,Patient,device.def,null,true}) != null;
            progress.Clear();
            Set("Craft_0");
            bool craft = Found();
            Set("BasicAnatomy");
            bool anatomy = Found();
            Set("BasicFirstAid");
            Check(!craft && anatomy == (id != "Tourniquet") && Found(), id + " ремесло/анатомия/помощь " + craft + "/" + anatomy + "/" + Found());
        }
        foreach (var pair in new[] { ("DoctorPerformCpr","Cpr"),("DoctorUseBloodBag","BasicFirstAid"),
            ("DoctorUseSalineBag","EmergencyMedicine"),("DoctorUseDefibrillator","EmergencyMedicine") })
        {
            var giver = DefDatabase<WorkGiverDef>.GetNamed(pair.Item1).Worker;
            Prepare(pair.Item2);
            var locked = giver.ShouldSkip(worker,true);
            Set(pair.Item2);
            Check(locked && !giver.ShouldSkip(worker,true), pair.Item1 + " " + pair.Item2);
        }
    }

    void MoreInjuries()
    {
        foreach (var p in DefDatabase<ResearchProjectDef>.AllDefs.Where(d => d.modContentPack?.PackageId == "th3fr3d.extendedinjuries"))
        {
            Prepare(p.defName);
            bool available = p.PrerequisitesCompleted && !Project("Fabrication").IsFinished;
            foreach (var a in p.prerequisites ?? new List<ResearchProjectDef>())
            {
                Set(a.defName,false);
                available &= !p.PrerequisitesCompleted;
                Set(a.defName);
            }
            Check(available,p.defName + " " + Ids(p.prerequisites));
        }
        foreach (var id in new[] {"Make_Bandage","Make_BandageFive","Make_TourniquetBulk","Make_SplintBulk"})
            Produce(id,"CraftingSpot");
        foreach (var id in new[] {"Make_Defibrillator","Make_SuctionDevice","Make_Thoracoscope"})
            Produce(id,"TableMachining");
        foreach (var id in new[] {"Make_HemostatFive","Make_SalineBag","Make_SalineBagFive"})
            Produce(id,"DrugLab");
        foreach (var drug in new[] {"Morphine","Chloroform","Epinephrine","Ketamine"})
            foreach (var size in new[] {"","Bulk"}) Produce("Make_"+drug+size,"DrugLab");
        foreach (var op in new[] { ("SplintFracture","BasicAnatomy"),("ExtractWholeBloodBag","BasicFirstAid"),
                ("RemoveHemorrhagicStroke_Tribal","BasicAnatomy"),("RepairFracture","EmergencyMedicine"),
                ("TreatBrainDamage","CellularRegeneration"),("TreatParalysis","CellularRegeneration") })
        {
            Prepare(op.Item2);
            foreach (var gate in Gates(Recipe(op.Item1)).Where(x => x.defName != op.Item2)) Set(gate.defName);
            bool closed = !Recipe(op.Item1).AvailableNow;
            Set(op.Item2);
            Check(closed && Recipe(op.Item1).AvailableNow, op.Item1 + " " + op.Item2);
        }
    }
}
