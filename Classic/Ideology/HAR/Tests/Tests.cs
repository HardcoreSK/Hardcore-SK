using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CombatExtended;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RaceFleetProbe;

internal static class Tests
{
    static Map Map => Find.CurrentMap;
    static List<Race> roster = new List<Race>();
    static void Check(bool ok,string detail) => Probe.S((ok ? "OK " : "FAIL ") + detail);
    static void Try(string test, Action a)
    {
        try { a(); } catch (Exception e) { Probe.S("FAIL " + test + " " + e); }
    }
    static string Row(params object[] fields) => string.Join("\t",fields.Select(x=>x?.ToString()?.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ')));
    static string Names<T>(IEnumerable<T> defs) where T:Def =>
        string.Join(",", defs.Select(d=>d?.defName ?? "null").OrderBy(v=>v, StringComparer.Ordinal));
    static T Get<T>(string n) where T:Def,new() => n==null ? null :
        DefDatabase<T>.GetNamedSilentFail(n) ?? throw new InvalidOperationException("No " + typeof(T).Name + " " + n);
    static Thing Make(ThingDef d) => ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
    static string[] Prior(string key)
    {
        var name=Probe.Names[0];
        if(!name.StartsWith("Check_") || name.Length<=6 || name.Skip(6).Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_')))
            throw new InvalidOperationException("Use Check_<tag> for reload");
        return File.ReadAllLines(Path.Combine(Probe.Output,"..",name.Substring(6),key+".txt"));
    }
    sealed class Race
    {
        internal ThingDef race,gun,outfit;
        internal FactionDef faction;
        internal PawnKindDef kind,combat;
        internal int adult,child;
        internal bool required;
    }
    static void Read(string line,string[] mods)
    {
        var cols=line.Split('|','\t').Select(v=>v.Trim()).ToArray();
        if(cols.Length<2||cols.Length>9||cols[1]==""||cols[1]=="-")throw new InvalidDataException(line);
        string Field(int n)=>n>=cols.Length||cols[n]==""||cols[n]=="-"?null:cols[n];
        Check(mods.Contains(cols[0],StringComparer.OrdinalIgnoreCase),cols[0]+" active");
        var d=Get<ThingDef>(cols[1]);
        if(d.race?.Humanlike!=true || roster.Any(r=>r.race==d))throw new InvalidDataException("Invalid or duplicate race "+d);
        var kind=Get<PawnKindDef>(Field(2))??DefDatabase<PawnKindDef>.AllDefs.Where(k=>k.race==d)
            .OrderByDescending(k=>k.defName.IndexOf("Colonist",StringComparison.OrdinalIgnoreCase)>=0).First();
        var r=new Race{race=d,kind=kind,faction=Get<FactionDef>(Field(3)?.TrimStart('!')),required=Field(3)?.StartsWith("!")==true,
            gun=Get<ThingDef>(Field(4)),child=int.Parse(Field(5)??"0"),outfit=Get<ThingDef>(Field(6)),
            combat=Get<PawnKindDef>(Field(7)),adult=int.Parse(Field(8)??"26")};
        if(kind.race!=d||r.combat!=null&&r.combat.race!=d||r.child<0||r.adult<=r.child)throw new InvalidDataException(line);
        Check(true,Row("configured",d.defName,d.label,kind.defName,r.faction?.defName,r.gun?.defName,r.combat?.defName));
        roster.Add(r);
    }
    internal static void Audit()
    {
        roster.Clear();
        var mods=LoadedModManager.RunningModsListForReading.Select(m=>m.PackageId).ToArray();
        var order=XDocument.Load(Path.Combine(Probe.Output,"ModsConfig.xml")).Root.Element("activeMods").Elements("li").Select(l=>l.Value.Trim()).ToArray();
        Check(mods.SequenceEqual(order,StringComparer.OrdinalIgnoreCase),"active order loaded="+mods.Length+" configured="+order.Length);
        Check(mods.Distinct(StringComparer.OrdinalIgnoreCase).Count()==mods.Length,"unique package IDs");
        foreach (var id in new[]{"ancot.ancotlibrary","ancot.kiirorace"})
        {
            var pack=LoadedModManager.RunningModsListForReading.Single(m=>m.PackageId==id);
            var dlls=pack.assemblies.loadedAssemblies.Select(a=>a.Location).ToArray();
            var prefix=Path.Combine(pack.RootDir,"1.7","Assemblies")+Path.DirectorySeparatorChar;
            Check(dlls.Length==(id=="ancot.kiirorace"?1:2) && dlls.All(path=>path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)),
                  "1.7 " + id + " " + string.Join(",",dlls));
        }
        Check(ModsConfig.BiotechActive && ModsConfig.IdeologyActive && mods.Contains("ceteam.combatextended",StringComparer.OrdinalIgnoreCase)
            && mods.Contains("erdelf.humanoidalienraces",StringComparer.OrdinalIgnoreCase),"Biotech Ideology CE HAR");
        if(Probe.Reload)Check(mods.SequenceEqual(Prior("mods"),StringComparer.OrdinalIgnoreCase),"order preserved on reload");
        var kinds=DefDatabase<PawnKindDef>.AllDefs.ToLookup(k=>k.race);
        var factions=DefDatabase<FactionDef>.AllDefs.ToArray();
        Probe.Lines("races",DefDatabase<ThingDef>.AllDefs.Where(d=>d.race?.Humanlike==true).Select(d=>
            Row(d.modContentPack?.PackageId,d.defName,d.label,d.race.body?.defName,Names(kinds[d]),Names(factions.Where(f=>f.basicMemberKind?.race==d)))));
        Probe.Lines("factions",factions.Select(f=>Row(f.modContentPack?.PackageId,f.defName,f.basicMemberKind?.defName,
            f.basicMemberKind?.race?.defName,f.pawnGroupMakers==null?"-":Names(f.pawnGroupMakers.Select(m=>m.kindDef).Distinct()))));
        var file=Path.Combine(Probe.Output,"roster.txt");
        if(File.Exists(file))
        {
            string[] lines=File.ReadAllLines(file);
            foreach(var line in lines.Where(l=>!string.IsNullOrWhiteSpace(l)&&!l.TrimStart().StartsWith("#")))
                Try("roster "+line,()=>Read(line,mods));
            Check(roster.Count>0,"configured races="+roster.Count);
            if(Probe.Mode=="reload")Check(Prior("roster").SequenceEqual(lines),"unchanged roster");
        }
    }

    static void Dress(Pawn p,ThingDef special,bool child)
    {
        if(special==null && p.apparel.WornApparel.Count!=0)return;
        var choices=special!=null?new[]{special.defName}:child?new[]{"Apparel_KidTribal","Apparel_KidParka"}:new[]{"Apparel_TribalA","Apparel_BasicShirt","Apparel_Pants"};
        foreach(var n in choices)
        {
            var d=DefDatabase<ThingDef>.GetNamedSilentFail(n);
            if(d==null||p.apparel.WornApparel.Any(w=>w.def==d))continue;
            var a=(Apparel)Make(d);
            var allowed=EquipmentUtility.CanEquip(a,p)&&ApparelUtility.HasPartsToWear(p,d);
            Probe.S("DRESS "+p.ThingID+" "+n+" allowed="+allowed+" label="+d.label);
            if(allowed&&(special!=null||p.apparel.CanWearWithoutDroppingAnything(d)))p.apparel.Wear(a);
        }
        if(special!=null) Check(p.apparel.WornApparel.Any(a=>a.def==special),p.ThingID+" dressed in "+special.defName);
    }
    static void Weapon(Pawn p,ThingDef expected)
    {
        var w=p.equipment?.Primary;
        var ammo=w?.TryGetComp<CompAmmoUser>();
        var verb=w?.TryGetComp<CompEquippable>()?.PrimaryVerb;
        Probe.S(Row("GEAR",p.ThingID,p.def.defName,p.kindDef.defName,w?.def.defName,verb?.GetType().Name,ammo?.CurrentAmmo?.defName,ammo?.CurMagCount,Names(p.apparel.WornApparel.Select(a=>a.def))));
        if(expected!=null)Check(w?.def==expected,p.ThingID+" equipped "+expected.defName);
        if(w?.def.IsRangedWeapon==true)
        {
            if(expected!=null||w.def.modContentPack==p.def.modContentPack)
                Check(verb is Verb_LaunchProjectileCE,p.ThingID+" CE on "+w.def.defName);
            else if(!(verb is Verb_LaunchProjectileCE))Probe.S("REVIEW ranged weapon "+w.def.defName+" "+verb?.GetType().Name);
            if(expected!=null && ammo?.HasMagazine==true && ammo.CurAmmoSet!=null)
                Check(ammo.CurrentAmmo!=null&&ammo.CurMagCount>0,p.ThingID+" magazine loaded");
        }
    }
    static Pawn Spawn(Race r,bool child)
    {
        int age=child?r.child:r.adult;
        var origin=Map.mapPawns.FreeColonistsSpawned.First().Position;
        var cell=GenRadial.RadialCellsAround(origin,30f,true).First(c=>c.InBounds(Map)&&c.Standable(Map)&&c.GetFirstPawn(Map)==null&&c.GetEdifice(Map)==null);
        var req=new PawnGenerationRequest(r.kind,Faction.OfPlayer,PawnGenerationContext.PlayerStarter,Map.Tile,
            forceGenerateNewPawn:true,canGeneratePawnRelations:false,allowPregnant:false,
            mustBeCapableOfViolence:!child&&r.gun!=null,fixedBiologicalAge:age,fixedChronologicalAge:age,
            developmentalStages:child?DevelopmentalStage.Child:DevelopmentalStage.Adult,forceNoGear:child);
        var p=PawnGenerator.GeneratePawn(req);
        if(p==null||p.def!=r.race||p.Faction!=Faction.OfPlayer)throw new InvalidOperationException("unexpected pawn "+p?.def);
        GenSpawn.Spawn(p,cell,Map);
        Check(p.ageTracker.AgeBiologicalYears==age && !p.Dead && !p.Downed && (child?p.DevelopmentalStage.Child():p.DevelopmentalStage.Adult()),
            p.ThingID+" age="+age+" actual="+p.ageTracker.AgeBiologicalYears+" body="+p.RaceProps.body.defName+" label="+p.def.label+" original apparel="+Names(p.apparel.WornApparel.Select(a=>a.def)));
        Dress(p,child?null:r.outfit,child);
        if(!child&&r.gun!=null)
        {
            var w=(ThingWithComps)Make(r.gun);
            if(!EquipmentUtility.CanEquip(w,p))throw new InvalidOperationException("cannot equip "+w.def.defName);
            p.equipment.DestroyAllEquipment();
            p.equipment.AddEquipment(w);
            var ammo=w.TryGetComp<CompAmmoUser>();
            var bullet=ammo?.CurAmmoSet?.ammoTypes?.FirstOrDefault();
            if(bullet!=null)ammo.ResetAmmoCount(bullet.ammo);
            p.TryGetComp<CompInventory>()?.UpdateInventory();
        }
        return p;
    }

    static void Group(Race r)
    {
        var f=r.faction==null?null:Find.FactionManager.FirstFactionOfDef(r.faction);
        if(r.faction!=null)
        {
            if(f!=null||r.required)Check(f!=null,"world faction "+r.faction.defName+" leader="+f?.leader?.kindDef.defName);
            else Probe.S("SKIP world faction absent "+r.faction.defName);
        }
        if(Probe.Reload)return;
        var pawns=new List<Pawn>();
        try
        {
            if(f!=null&&f.def.pawnGroupMakers?.Any(m=>m.kindDef==PawnGroupKindDefOf.Combat)==true)
            {
                var parms=new PawnGroupMakerParms{groupKind=PawnGroupKindDefOf.Combat,faction=f,tile=Map.Tile,
                    points=1800f,ideo=f.ideos?.PrimaryIdeo,raidStrategy=RaidStrategyDefOf.ImmediateAttack};
                pawns.AddRange(PawnGroupMakerUtility.GeneratePawns(parms));
                Check(pawns.Any(p=>p.def==r.race),"native combat group "+f.def.defName+" "+r.race.defName+"="+pawns.Count(p=>p.def==r.race)+" / "+pawns.Count);
            }
            else Probe.S("SKIP no native combat group "+r.race.defName);
            if(r.combat!=null)
            {
                int count=pawns.Count;
                for(int i=0;i<2;++i)
                    pawns.Add(PawnGenerator.GeneratePawn(new PawnGenerationRequest(r.combat,f??Faction.OfPlayer,
                        tile:Map.Tile,forceGenerateNewPawn:true,canGeneratePawnRelations:false,allowPregnant:false)));
                Check(pawns.Skip(count).All(p=>p?.def==r.race&&!p.Dead),"two synthetic "+r.combat.defName);
            }
            foreach(var p in pawns.Where(p=>p?.def==r.race))
            {
                Weapon(p,null);
                var w=p.equipment?.Primary;
                var ammo=w?.TryGetComp<CompAmmoUser>();
                if(ammo?.CurAmmoSet?.ammoTypes==null || !ammo.UseAmmo) continue;
                int spare=p.inventory.innerContainer.Where(t=>ammo.CurAmmoSet.ammoTypes.Any(a=>a.ammo==t.def)).Sum(t=>t.stackCount);
                var inv=p.TryGetComp<CompInventory>();
                inv?.UpdateInventory();
                Probe.S(Row("AIAMMO",p.ThingID,p.kindDef.defName,w.def.defName,ammo.CurMagCount,spare,
                    inv?.currentWeight,inv?.capacityWeight,inv?.currentBulk,inv?.capacityBulk,
                    string.Join(",",p.inventory.innerContainer.Select(i=>i.def.defName+":"+i.stackCount))));
                Check(ammo.CurMagCount+spare>0,p.ThingID+" AI has compatible ammunition");
            }
        }
        finally
        {
            foreach(var p in pawns.Where(p=>p!=null&&!p.Spawned&&!p.IsWorldPawn()))
                Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.Decide);
        }
    }

    static string State(Pawn p)
    {
        var w=p.equipment?.Primary;
        var ammo=w?.TryGetComp<CompAmmoUser>();
        return Row(p.ThingID,p.def.defName,p.kindDef.defName,p.Name,p.ageTracker.AgeBiologicalYears,
            p.DevelopmentalStage,p.gender,p.story?.bodyType?.defName,p.RaceProps.body?.defName,p.genes?.Xenotype?.defName,
            p.genes==null?"-":Names(p.genes.GenesListForReading.Select(g=>g.def)),Names(p.apparel.WornApparel.Select(a=>a.def)),
            w?.def.defName,ammo?.CurrentAmmo?.defName,ammo?.CurMagCount,
            string.Join(",",p.health.hediffSet.hediffs.Select(h=>h.def.defName+"/"+h.Part?.def.defName)
                .Where(e=>e!="Enlighten_Dark/"&&e!="Enlighten_Bright/").OrderBy(v=>v,StringComparer.Ordinal)));
    }
    static void Compare(string name,IEnumerable<string> rows)
    {
        var current=rows.OrderBy(s=>s,StringComparer.Ordinal).ToArray();
        Probe.Lines(name,current);
        if(!Probe.Reload)return;
        var saved=Prior(name);
        Check(current.SequenceEqual(saved),name+" identical "+saved.Length+" -> "+current.Length);
        if(!current.SequenceEqual(saved))Probe.Lines("diff-"+name,saved.Except(current).Select(v=>"- "+v).Concat(current.Except(saved).Select(v=>"+ "+v)));
    }
    internal static void Run()
    {
        if(roster.Count==0)throw new InvalidDataException("No valid race in roster");
        if(File.ReadLines(Path.Combine(Probe.Output,"roster.txt")).First()=="# vat")
        {
            Vat.Run();
            return;
        }
        var ids=Probe.Reload?Prior("ids").ToList():new List<string>();
        Compare("world-factions",Find.FactionManager.AllFactionsListForReading.Select(f=>Row(f.loadID,f.def.defName,f.Name)));
        foreach(var r in roster)
        {
            if(!Probe.Reload)
            {
                Try("adult "+r.race.defName,()=>ids.Add(Spawn(r,false).ThingID));
                if(r.child>0)Try("child "+r.race.defName,()=>ids.Add(Spawn(r,true).ThingID));
            }
            Try("group "+r.race.defName,()=>Group(r));
        }
        var all=Find.Maps.SelectMany(m=>m.mapPawns.FreeColonists).ToArray();
        var fleet=all.Where(p=>ids.Contains(p.ThingID)).ToArray();
        Compare("ids",fleet.Select(p=>p.ThingID));
        Compare("founders",all.Where(p=>!ids.Contains(p.ThingID)).Select(State));
        Compare("fleet",fleet.Select(State));
        foreach(var r in roster)
        {
            var ps=fleet.Where(p=>p.def==r.race).ToArray();
            Check(ps.Count(p=>p.DevelopmentalStage.Adult())==1 && ps.Count(p=>p.DevelopmentalStage.Child())==(r.child>0?1:0),r.race.defName+" adults and children="+ps.Length);
            foreach(var p in ps) Try("inspect "+p.ThingID,()=>{
                p.Drawer.renderer.EnsureGraphicsInitialized();
                var genes=p.genes?.GenesListForReading;
                Check(genes!=null&&genes.All(g=>g?.def!=null)&&genes.Distinct().Count()==genes.Count,
                    p.ThingID+" gene tracker count="+genes?.Count+" xenotype="+p.genes?.Xenotype?.defName);
                if(genes!=null&&genes.Select(g=>g.def).Distinct().Count()!=genes.Count)Probe.S("REVIEW repeated gene defs "+p.ThingID);
                Check(p.Spawned&&!p.Dead&&p.apparel.WornApparel.Count>0&&p.apparel.WornApparel.All(a=>ApparelUtility.HasPartsToWear(p,a.def)),p.ThingID+" spawned and dressed");
                Weapon(p,p.DevelopmentalStage.Adult()?r.gun:null);
            });
        }
        Try("culture",()=>Culture.Run(fleet));
        RabbieBlastTest.Run();
    }
}
