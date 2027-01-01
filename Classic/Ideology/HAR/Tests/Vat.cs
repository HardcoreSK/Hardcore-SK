using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RaceFleetProbe;

// Stand-alone lab fixture. Skip surgery RNG, hauling and elapsed gestation only.
internal static class Vat
{
    static Map Map => Find.CurrentMap;
    static readonly string[] kinds = { "Colonist", "NovaColonist", "DovaColonist", "Norbalperson",
        "OrassanColonist", "AsariColonist", "RatkinColonist", "RB_Colonist",
        "HalfOgre_Colonist", "FP_OGRE_Colonist", "Kurin_Colonist" };
    static T Get<T>(string id) where T:Def,new() => DefDatabase<T>.GetNamed(id);
    static void Check(bool ok, string detail) => Probe.S((ok ? "OK " : "FAIL ") + "VAT " + detail);
    static bool Free(IntVec3 c) => c.InBounds(Map) && c.Standable(Map) && c.GetFirstPawn(Map)==null &&
        c.GetEdifice(Map)==null && !c.Fogged(Map) && c.GetThingList(Map).Count==0;
    static Pawn Parent(int i, Gender sex, IntVec3 origin)
    {
        float age = i == 5 ? 80 : 26;
        var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(Get<PawnKindDef>(kinds[i]),
            Faction.OfPlayer, PawnGenerationContext.PlayerStarter, Map.Tile, forceGenerateNewPawn:true,
            canGeneratePawnRelations:false, allowPregnant:false, allowAddictions:false, fixedGender:sex,
            fixedBiologicalAge:age, fixedChronologicalAge:age, developmentalStages:DevelopmentalStage.Adult));
        GenSpawn.Spawn(p,GenRadial.RadialCellsAround(origin,35f,true).First(Free),Map);
        return p;
    }
    static string State(Pawn p) => string.Join("|",p.ThingID,p.def.defName,p.GetMother()?.ThingID,
        p.GetFather()?.ThingID,p.genes.Xenotype.defName,string.Join(",",p.genes.GenesListForReading.Select(g=>g.def.defName).OrderBy(n=>n)));
    static void Family(int i, Building_GrowthVat vat, List<string> ids)
    {
        var mom = Parent(i, Gender.Female, vat.Position);
        var dad = Parent(i==5 || i==7 || i==10 ? 0 : i, Gender.Male, vat.Position);
        var recipe = Get<RecipeDef>("ExtractOvum");
        var extract = (Recipe_ExtractOvum)recipe.Worker;
        var available = extract.AvailableReport(mom);
        Check(mom.def.AllRecipes.Contains(recipe) && available.Accepted, "ovum " + mom.ThingID + " " + available.Reason);
        // HSK narrows endogenes for four original species. Test the actual
        // whitelist instead of forcing the human marker into restricted parents.
        var marker = Get<GeneDef>(i switch {
            1=>"Ears_Nova", 2=>"Ears_Dova", 3=>"HardenedStomach", 4=>"Ears_Orassan", _=>"DarkVision"
        });
        foreach(var p in new[]{mom,dad})
        {
            if (i>=1 && i<=4)
                Check(!AlienRace.RaceRestrictionSettings.CanHaveGene(Get<GeneDef>("DarkVision"),p.def,false), "limited endogenes " + p.ThingID);
            else if (!p.genes.HasGene(marker)) p.genes.AddGene(marker,false);
            Check(p.genes.Endogenes.Any(g=>g.def==marker), "marker " + p.ThingID + " " + marker.defName);
        }
        AccessTools.Method(typeof(Recipe_ExtractOvum),"OnSurgerySuccess").Invoke(extract,new object[]{mom,null,dad,new List<Thing>(),null});
        var ovum = Map.listerThings.ThingsOfDef(ThingDefOf.HumanOvum).OfType<HumanOvum>().Single(o=>o.GetComp<CompHasPawnSources>().pawnSources.Contains(mom));
        var embryo = (HumanEmbryo)ovum.ProduceEmbryo(dad);
        ovum.Destroy();
        Check(embryo != null && embryo.Mother==mom && embryo.Father==dad && embryo.GeneSet.GenesListForReading.Contains(marker),
            "fertilization " + mom.ThingID + " / " + dad.ThingID);
        if(embryo==null) return;
        GenSpawn.Spawn(embryo,GenRadial.RadialCellsAround(vat.Position,35f,true).First(Free),Map);
        var implant = (AcceptanceReport)AccessTools.Method(typeof(HumanEmbryo),"CanImplantReport").Invoke(embryo,new object[]{mom});
        Check(implant.Accepted, "implant target " + mom.ThingID + " " + implant.Reason);
        vat.SelectEmbryo(embryo);
        embryo.DeSpawn();
        if(!vat.innerContainer.TryAdd(embryo)) throw new InvalidOperationException("container");
        vat.GetComp<CompPowerTrader>().PowerOn = true;
        AccessTools.Method(typeof(Building_GrowthVat),"TryGrowEmbryo").Invoke(vat,null);
        Check(vat.Working && vat.EmbryoGestationTicksRemaining == Building_GrowthVat.EmbryoGestationTicks, "gestation " + mom.ThingID);
        AccessTools.Field(typeof(Building_Enterable),"startTick").SetValue(vat,Find.TickManager.TicksGame);
        var before = Map.mapPawns.AllPawnsSpawned.ToList();
        Rand.PushState(137);
        try { AccessTools.Method(typeof(Building_GrowthVat),"Finish").Invoke(vat,null); }
        finally { Rand.PopState(); }
        var baby = Map.mapPawns.AllPawnsSpawned.Except(before).SingleOrDefault(p=>p.DevelopmentalStage.Baby());
        Check(!vat.Working && baby!=null && !baby.Dead && baby.def==mom.def && baby.GetMother()==mom &&
              baby.GetFather()==dad && baby.genes.HasGene(marker), "birth " + mom.ThingID + " " +
              (baby==null?"missing":State(baby)));
        if (baby!=null)
        {
            ids.Add(State(baby));
            baby.Drawer.renderer.EnsureGraphicsInitialized();
            var allowed = vat.CanAcceptPawn(baby);
            vat.SelectedPawn=baby;
            vat.TryAcceptPawn(baby);
            Check(allowed.Accepted && vat.innerContainer.Contains(baby) && baby.health.hediffSet.HasHediff(HediffDefOf.VatGrowing),
                "child admitted " + baby.ThingID + " " + allowed.Reason);
            AccessTools.Method(typeof(Building_GrowthVat),"Finish").Invoke(vat,null);
            // HediffComp_VatGrowing removes the effect on the next health tick.
            var growth = baby.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.VatGrowing);
            Check(baby.Spawned && !vat.innerContainer.Contains(baby) && (growth == null || growth.ShouldRemove),
                  "child released " + baby.ThingID);
        }
    }
    internal static void Run()
    {
        if(Probe.Reload)
        {
            var rows = File.ReadAllLines(Path.Combine(Probe.Output,"..",Probe.Names[0].Substring(6),"vat.txt"));
            var now = Map.mapPawns.AllPawnsSpawned.Where(p=>p.DevelopmentalStage.Baby()).Select(State).ToArray();
            Check(rows.Length == kinds.Length && rows.All(now.Contains), "reload " + rows.Length + " newborns");
            return;
        }
        var origin = Map.mapPawns.FreeColonistsSpawned.First().Position;
        var def = Get<ThingDef>("GrowthVat");
        var cell = GenRadial.RadialCellsAround(origin,40f,true).First(c=>
            GenAdj.OccupiedRect(c,Rot4.North,def.size).ExpandedBy(1).All(Free));
        var vat = (Building_GrowthVat)GenSpawn.Spawn(ThingMaker.MakeThing(def,GenStuff.DefaultStuffFor(def)),cell,Map);
        vat.SetFaction(Faction.OfPlayer);
        var ids = new List<string>();
        for(int i=0;i<kinds.Length;i++)
            try { Family(i,vat,ids); }
            catch(Exception e) { Probe.S("FAIL VAT " + kinds[i] + " " + e); }
        Probe.Lines("vat",ids);
        Check(ids.Count == kinds.Length, "total " + ids.Count);
    }
}
