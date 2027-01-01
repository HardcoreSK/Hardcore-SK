using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace RatkinProbe;

[StaticConstructorOnStartup]
public static class Probe {
    const string Allowed=@"G:\MyPrograms\HSK-Integration17\Ratkin31\lab\IdeologyData";
    internal static readonly string Root=GenFilePaths.SaveDataFolderPath;
    internal static string Tag;
    internal static string[] Names;
    internal static string Output;
    internal static string Mode;
    internal static bool Quick => Mode=="quick" || Mode=="quickblast";
    internal static bool Reload;
    static int frames;
    static bool boot;
    internal static void S(string msg) => File.AppendAllText(Path.Combine(Output,"proof.txt"),msg+"\n");
    internal static void Lines(string name,IEnumerable<string> lines)=>File.WriteAllLines(Path.Combine(Output,name+".txt"),lines);
    static Probe(){
        if(!string.Equals(Root.TrimEnd('\\'),Allowed,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(Root,"RatkinAudit.txt")))return;
        var cfg=File.ReadAllLines(Path.Combine(Root,"RatkinAudit.txt"));
        if(cfg.Length<3 || string.IsNullOrEmpty(cfg[0]) || cfg[0].Any(c=>!(char.IsLetterOrDigit(c)||c=='-'||c=='_')))return;
        Tag=cfg[0];Output=Path.Combine(Allowed,@"..\..",Tag);
        if(!Directory.Exists(Output)){Tag=null;return;}
        Mode=cfg[1].ToLowerInvariant();Reload=Mode=="reload" || Mode=="verify" || Mode=="cliniccheck";Names=cfg.Skip(2).ToArray();
        S("boot "+Tag+" "+string.Join(",",Names));
        var h=new Harmony("hsk.qa.ratkin31");
        if(Quick) h.Patch(AccessTools.Method(typeof(Root_Play),"SetupForQuickTestPlay"),prefix:new HarmonyMethod(typeof(Probe),nameof(Seed)),postfix:new HarmonyMethod(typeof(Probe),nameof(Size)),transpiler:new HarmonyMethod(typeof(Probe),nameof(Choose)));
        else h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
    }
    static ScenarioDef Bowl()=>DefDatabase<ScenarioDef>.GetNamed("HSKLS_SeventhBowl");
    static void Seed(){Rand.PushState(865433);}
    static void Size(){Find.GameInitData.mapSize=175;Rand.PopState();S("world "+Find.World.info.seedString+" tile "+Find.GameInitData.startingTile);}
    static IEnumerable<CodeInstruction> Choose(IEnumerable<CodeInstruction> original){
        var standard=AccessTools.Field(typeof(ScenarioDefOf),"Crashlanded");
        foreach(var instruction in original)yield return instruction.LoadsField(standard)?CodeInstruction.Call(typeof(Probe),nameof(Bowl)).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction):instruction;
    }
    static void GetDefs<T>() where T:Def,new() {
        Lines(typeof(T).Name,DefDatabase<T>.AllDefs.Select(d=>d.defName+"\t"+d.shortHash+"\t"+d.modContentPack?.PackageId+"\t"+d.label?.Replace('\n',' ').Replace('\r',' ')).OrderBy(s=>s,StringComparer.Ordinal));
    }
    static void Menu(){
        if(boot||LongEventHandler.ShouldWaitForEvent||++frames<8)return;
        boot=true;
        try{
            Summary();
            if(Mode=="menu"){S("DONE");return;} S("Start "+Names[0]);GameDataSaveLoader.LoadGame(Names[0]);
        }catch(Exception e){S("FAIL "+e);S("DONE failed");}
    }
    public static void Summary(){
            var mods=LoadedModManager.RunningModsListForReading;
            S("Menu "+mods.Count+" Biotech="+ModsConfig.BiotechActive+" Ideology="+ModsConfig.IdeologyActive);
            Lines("mods",mods.Select(m=>m.PackageId));
            GetDefs<GeneDef>();GetDefs<XenotypeDef>();GetDefs<PawnKindDef>();GetDefs<FactionDef>();GetDefs<ThingDef>();GetDefs<TerrainDef>();GetDefs<RecipeDef>();GetDefs<ResearchProjectDef>();GetDefs<HediffDef>();GetDefs<WorkGiverDef>();GetDefs<JobDef>();
            Lines("trees",DefDatabase<ThinkTreeDef>.AllDefs.SelectMany(d=>d.thinkRoot.ThisAndChildrenRecursive.Select(n=>d.defName+"\t"+n.UniqueSaveKey+"\t"+n.GetType().FullName)));
            Lines("bodies",DefDatabase<BodyDef>.AllDefs.SelectMany(d=>d.AllParts.Select((n,i)=>d.defName+"\t"+i+"\t"+n.def.defName+"\t"+n.untranslatedCustomLabel+"\t"+n.parent?.def.defName)));
            var lang=LanguageDatabase.activeLanguage;
            var errs=lang.loadErrors.Concat(lang.defInjections.SelectMany(p=>p.loadErrors)).ToList();
            S("lang "+lang.folderName+" "+errs.Count);
            foreach(var e in errs)S("TRANS "+e); if(errs.Count!=0)S("FAIL translation errors: "+errs.Count);
            Tests.Audit();
            Lines("patches",Harmony.GetAllPatchedMethods().SelectMany(m=>Harmony.GetPatchInfo(m).Owners.Where(o=>o.ToLowerInvariant().Contains("hsk")).Select(o=>o+" "+m.DeclaringType?.FullName+" "+m.Name)).OrderBy(v=>v,StringComparer.Ordinal));
    }
}
public sealed class Runner:GameComponent{
    public Runner(Game g){}
    int frames; bool done;
    internal static void S(string m)=>Probe.S(m);
    static string Items(IEnumerable<Thing> a)=>a==null?"-":string.Join(" ",a.OrderBy(k=>k.ThingID).Select(t=>t.ThingID+":"+t.stackCount+":"+t.Stuff?.defName));
    static string Filter(StorageSettings s)=>s==null?"-":s.Priority+":"+string.Join(",",s.filter.AllowedThingDefs.Select(d=>d.defName).OrderBy(n=>n,StringComparer.Ordinal));
    static string Position(IntVec3 c)=>c.x+","+c.z;
    public override void GameComponentUpdate(){
        if(done||Probe.Tag==null||Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||Find.CurrentMap==null)return;
        Find.TickManager.Pause();
        if(++frames<8)return;
        done=true;
        try {
            if(Probe.Quick)Probe.Summary();
            string tag="before";
            void Write(string k,IEnumerable<string> lines)=>Probe.Lines(tag+"-"+k,lines.OrderBy(x=>x,StringComparer.Ordinal));
            var things=Find.Maps.SelectMany(m=>m.listerThings.AllThings).ToArray();
            var pawns=Find.Maps.SelectMany(m=>m.mapPawns.AllPawnsSpawned).ToArray();
            var bills=things.OfType<IBillGiver>().Where(x=>x.BillStack!=null).SelectMany(x=>x.BillStack.Bills.Select(b=>(x as Thing)?.ThingID+" "+b.GetUniqueLoadID()+" "+b.recipe?.defName+" "+b.suspended+" "+string.Join(",",b.ingredientFilter?.AllowedThingDefs?.Select(d=>d.defName).OrderBy(n=>n,StringComparer.Ordinal)??Enumerable.Empty<string>()))).ToArray();
            var zones=Find.Maps.SelectMany(m=>m.zoneManager.AllZones).ToArray();
            S("MAP "+tag+" ticks="+Find.TickManager.TicksGame+" faction="+Faction.OfPlayer.Name+" maps="+Find.Maps.Count+" colonists="+Find.Maps.Sum(m=>m.mapPawns.FreeColonists.Count)+" pawns="+pawns.Length+" orders="+bills.Length+" zones="+zones.Length+" things="+things.Length);
            Write("bills",bills);
            Write("zones",zones.Select(z=>z.GetUniqueLoadID()+" "+z.GetType().Name+" "+z.label+" "+string.Join(" ",z.Cells.Select(Position).OrderBy(s=>s,StringComparer.Ordinal))+" "+(z is Zone_Stockpile zs?Filter(zs.GetStoreSettings()):"")));
            Write("groups",Find.Maps.SelectMany(map=>map.storageGroups.StorageGroupsForReading.Select(g=>g.loadID+" "+g.RenamableLabel+" "+string.Join(",",g.members.Cast<Thing>().Select(t=>t.thingIDNumber).OrderBy(i=>i))+" "+Filter(g.GetStoreSettings()))));
            Write("storage",things.OfType<Building_Storage>().Select(b=>b.ThingID+" "+b.def.defName+" "+Filter(b.GetStoreSettings())));
            Write("inventory",pawns.Select(p=>p.ThingID+" "+p.Name+" "+p.Faction?.def.defName+" "+Items(p.equipment?.AllEquipmentListForReading)+" / "+Items(p.apparel?.WornApparel)+" / "+Items(p.inventory?.innerContainer)));
            Write("health",pawns.Where(p=>p.health!=null).SelectMany(p=>p.health.hediffSet.hediffs.Select(h=>p.ThingID+" "+h.def.defName+" "+h.Part?.def.defName+" "+(h.Part==null?-1:p.RaceProps.body.AllParts.IndexOf(h.Part)))));
            Write("things",things.Select(t=>t.ThingID+" "+t.def.defName+" "+t.stackCount+" "+t.Stuff?.defName+" "+Position(t.Position)));
            Write("research",DefDatabase<ResearchProjectDef>.AllDefs.Where(d=>d.IsFinished).Select(d=>d.defName));
            Write("components",Current.Game.components.Select(c=>c.GetType().FullName).Concat(Find.Maps.SelectMany(m=>m.components.Select(c=>c.GetType().FullName))));
            void Check(bool f,string msg)=>S((f?"OK ":"FAIL ")+msg);
            var col=Find.Maps.SelectMany(m=>m.mapPawns.FreeColonists).ToList();
            var projects=DefDatabase<ResearchProjectDef>.AllDefs.Where(d=>d.IsFinished).Select(d=>d.defName);
            S("Scenario "+Current.Game.Scenario.name+" parts="+string.Join(",",Current.Game.Scenario.AllParts.Select(x=>x.GetType().FullName)));
            Check(col.Count>0,"colonists present");
            S("Research "+string.Join(",",projects));
            if(Probe.Quick){
                Check(col.Count==6&&Faction.OfPlayer.def.defName=="PlayerTribe","six founders");
                Check(pawns.Count(p=>p.Faction==Faction.OfPlayer&&p.def.defName=="Dromedary")==2,"camels");
            }
            if (Probe.Mode == "control" || Probe.Mode=="reload" && DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin")==null) Check(DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin")==null,"Ratkin absent");
            else if (Probe.Mode=="migrate" || Probe.Mode=="verify")
            {
                Check(DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin")!=null, "Ratkin present for migration");
                Write("colonists",col.Select(p=>p.ThingID+" "+p.Name+" "+p.def.defName+" "+p.RaceProps.body.defName+" "+p.genes?.Xenotype?.defName));
                Write("factions",Find.FactionManager.AllFactionsListForReading.Select(f=>f.loadID+" "+f.def.defName+" "+f.Name));
                if (Probe.Reload)
                {
                    var name=Probe.Names[0];
                    if(!name.StartsWith("Check_") || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                        throw new InvalidOperationException("Use Check_<tag> for verify");
                    foreach(var key in new[]{"colonists","research","health","inventory","bills","storage","zones","groups","factions"})
                    {
                        var file="before-"+key+".txt";
                        var saved=File.ReadAllLines(Path.Combine(Probe.Output,"..",name.Substring(6),file));
                        var loaded=File.ReadAllLines(Path.Combine(Probe.Output,file));
                        string msg=key+" rows="+saved.Length+" -> "+loaded.Length;
                        if(saved.SequenceEqual(loaded)) Check(true,"identical "+msg);
                        else
                        {
                            Probe.Lines("diff-"+key,saved.Except(loaded).Select(l=>"- "+l).Concat(loaded.Except(saved).Select(l=>"+ "+l)));
                            if (key=="research"||key=="colonists"||key=="factions") Check(false,"changed "+msg);
                            else S("REVIEW changes "+msg);
                        }
                    }
                }
            }
            else Tests.Run();
            if(!Probe.Reload){
               var save="Check_"+Probe.Tag;
               GameDataSaveLoader.SaveGame(save);
               S("Saved "+save);
            }
            S("DONE");
        }catch(Exception e){S("FAIL "+e);S("DONE failed");}
    }
}
