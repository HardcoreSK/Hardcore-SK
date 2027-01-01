using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace StyleLab;

[StaticConstructorOnStartup]
public static class Probe {
    const string Allowed=@"G:\MyPrograms\HSK-Integration17\Styles9\lab\IdeologyData";
    internal static readonly string Root=GenFilePaths.SaveDataFolderPath;
    internal static string Tag;
    internal static string[] Names;
    internal static string Output;
    internal static int Index;
    internal static bool Reload;
    static int frames;
    static bool boot;
    internal static void S(string msg) => File.AppendAllText(Path.Combine(Output,"proof.txt"),msg+"\n");
    internal static void Lines(string name,IEnumerable<string> lines)=>File.WriteAllLines(Path.Combine(Output,name+".txt"),lines);
    static Probe(){
        if(!string.Equals(Root.TrimEnd('\\'),Allowed,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(Root,"Audit.txt")))return;
        var cfg=File.ReadAllLines(Path.Combine(Root,"Audit.txt"));
        Tag=cfg[0];Output=Path.Combine(Allowed,@"..\..",Tag);
        if(!Directory.Exists(Output))return;
        Reload=cfg[1]=="reload";Names=cfg.Skip(2).ToArray();
        S("boot "+Tag+" "+string.Join(",",Names));
        var h=new Harmony("stylelab.check");
        if(!Reload) h.Patch(AccessTools.Method(typeof(Root_Play),"SetupForQuickTestPlay"),prefix:new HarmonyMethod(typeof(Probe),nameof(Seed)),postfix:new HarmonyMethod(typeof(Probe),nameof(Size)),transpiler:new HarmonyMethod(typeof(Probe),nameof(Choose)));
        else h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
    }
    static ScenarioDef Bowl()=>DefDatabase<ScenarioDef>.GetNamed("HSKLS_SeventhBowl");
    static void Seed(){Rand.PushState(865433);}
    static void Size(){Find.GameInitData.mapSize=175;Rand.PopState();S("world "+Find.World.info.seedString+" tile "+Find.GameInitData.startingTile);}
    static IEnumerable<CodeInstruction> Choose(IEnumerable<CodeInstruction> original){
        var standard=AccessTools.Field(typeof(ScenarioDefOf),"Crashlanded");
        foreach(var instruction in original)yield return instruction.LoadsField(standard)?CodeInstruction.Call(typeof(Probe),nameof(Bowl)).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction):instruction;
    }

    static void Menu(){
        if(boot||LongEventHandler.ShouldWaitForEvent||++frames<8)return;
        boot=true;
        try{GameDataSaveLoader.LoadGame(Names[0]);}catch(Exception e){S("FAIL "+e);S("DONE failed");}
    }
}
public sealed class Runner:GameComponent {
    public Runner(Game g){}
    int frames; bool done;
    static void S(string msg)=>Probe.S(msg);
    static Map map=>Find.CurrentMap;
    static readonly string[] sets={"Morbid","Totemic","Spikecore","Rustic","Techist"};
    static int[] cx={41,60,79,98,117,136,41,60,79,98};
    static string[] views={"Chairs","Dining","Lights","Altar","Art","Floors","Studio","Doors","Paint","Tiles"};
    static IntVec3 C(int group,int x=0,int z=0)=>new IntVec3(cx[group]+x,0,(group>=6?65:45)+z);
    void Place(int group,int x,int z,string name,string style,string stuff=null,int rot=0){
        var d=ThingDef.Named(name);
        var mat=!d.MadeFromStuff?null:stuff!=null?ThingDef.Named(stuff):GenStuff.DefaultStuffFor(d);
        var t=ThingMaker.MakeThing(d,mat);
        if(t.def.CanHaveFaction)t.SetFaction(Faction.OfPlayer);
        var s=style==null?null:DefDatabase<ThingStyleDef>.GetNamed(style);
        t.StyleDef=s;
        GenSpawn.Spawn(t,C(group,x,z),map,new Rot4(rot));
        if(group==8 && name=="DiningChair"){
            var b=(Building)t;
            b.ChangePaint(DefDatabase<ColorDef>.AllDefs.OrderBy(c=>c.color.r-c.color.g-c.color.b).First());
        }
        if(t.StyleDef!=s)t.StyleDef=s;
    }
    void Arrange(){
        foreach(var c in CellRect.FromLimits(30,36,146,54).Cells.Concat(CellRect.FromLimits(30,56,108,74).Cells)){
            foreach(var t in c.GetThingList(map).ToArray()) if(t is not Pawn && t.def.destroyable)t.Destroy();
            map.roofGrid.SetRoof(c,null);
            map.terrainGrid.SetTerrain(c,DefDatabase<TerrainDef>.GetNamed("Concrete"));
            if(c.Fogged(map))map.fogGrid.Unfog(c);
        }
        for(int i=0;i<4;i++){
            Place(0,2*i-3,2,"DiningChair",null,"Cloth",i);
            Place(0,2*i-3,0,"DiningChair","Totemic_DiningChair","Cloth",i);
            Place(0,2*i-3,-2,"DiningChair","Totemic_DiningChair","Leather_Bluefur",i);
        }
        for(int i=0;i<5;i++){
            var k=sets[i]+"_";
            Place(1,i*3-6,2,"Table1x2c",k+"Table1x2c","WoodPlank",0);
            Place(1,i*3-6,-2,"Table2x4c",k+"Table2x4c","WoodPlank",0);
            Place(2,i*3-6,3,"Column",k+"Column");
            Place(2,i*3-6,1,"StandingLamp",k+"StandingLamp");
            if(i<4)Place(2,i*3-6,-1,"TorchLamp",k+"TorchLamp");
        }
        Place(2,-6,-3,"Stool","Morbid_Stool","WoodPlank");
        Place(2,-3,-3,"Stool","Totemic_Stool","WoodPlank");
        Place(2,0,-3,"Shelf","Techist_Shelf","WoodPlank");
        Place(2,3,-3,"ShelfSmall","Techist_ShelfSmall","WoodPlank",1);
        Place(2,6,-3,"PlantPot","Techist_PlantPot");
        for(int i=0;i<2;i++){
            var k=sets[i]+"_";int z=2-4*i;
            Place(3,-6,z,"Altar_Small",k+"AltarSmall");
            Place(3,-3,z,"Altar_Medium",k+"AltarMedium",null,1);
            Place(3,0,z,"Altar_Large",k+"AltarLarge");
            Place(3,5,z,"Altar_Grand",k+"AltarGrand");
        }
        int j=0;
        foreach(var k in new[]{"Christian","Islamic","Hindu","Buddhist","Morbid","Totemic","Animalist"}){
            Place(4,(j%4)*4-6,2-(j/4)*4,"SculptureLarge",k+"_SculptureLarge");j++;
        }
        Place(4,6,-2,"Ideogram","Totemic_IdeogramA");
        j=0;
        foreach(var k in new[]{"MorbidSlab","TotemicSlab","SpikecoreFloorStar","RusticRug","AnimalistSlab"}){
            Place(5,(j%3)*5-5,2-(j/3)*4,k+"_Medium",null);j++;
        }
        Place(5,5,-2,"Ideogram","Christian_IdeogramB");
        j=0;
        foreach(var k in new[]{"Morbid","Totemic","Techist"}){
            Place(6,j*5-5,2,"RBPEaselPainting",k+"_EaselPainting",null,0);j++;
        }
        j=0;
        foreach(var k in new[]{"Morbid","Totemic","Techist","Animalist"}){
            Place(6,j*3-6,-2,"RBPPaintingModern",k+"_PaintingModern",null,2);j++;
        }
        Place(6,6,-2,"RBPPaintingClassical","Animalist_PaintingClassical",null,2);
        for(int k=0;k<4;k++){
            Place(7,k*4-6,2,"Autodoor","Techist_Autodoor",null,k);
            Place(7,k*4-6,0,"Shelf","Techist_Shelf",null,k);
            Place(7,k*4-6,-3,"ShelfSmall","Techist_ShelfSmall",null,k);
            Place(8,k*3-5,2,"DiningChair","Totemic_DiningChair","Cloth",k);
            Place(8,k*3-5,0,"Table1x2c",sets[k]+"_Table1x2c","Steel",1);
            Place(8,k*3-5,-3,"Table2x2c",sets[k]+"_Table2x2c","Steel",0);
        }
        Place(8,7,0,"Table1x2c","Techist_Table1x2c","Steel",1);
        Place(8,7,-3,"Table2x2c","Techist_Table2x2c","Steel",0);
        j=0;
        foreach(string floor in new[]{"Tile_MorbidMarble","Tile_SpikecoreMarble","Tile_TotemicMarble","Tile_Transhumanist","Carpet_MorbidBlue","Plates_Spikecore","Boards_Totemic","Carpet_TranshumanistBlue"}){
            for(int x=0;x<4;x++)for(int y=0;y<4;y++)map.terrainGrid.SetTerrain(C(9,-8+x+4*(j%4),1+y-4*(j/4)),DefDatabase<TerrainDef>.GetNamed(floor));
            j++;
        }
        for(int j2=0;j2<24&&GenLocalDate.HourOfDay(map)!=12;j2++)Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+2500);
        map.skyManager.SkyManagerUpdate(); S("hour "+GenLocalDate.HourOfDay(map)+" glow "+map.skyManager.CurSkyGlow);
        map.mapDrawer.RegenerateEverythingNow();
    }
    void Audit(){
        var defs=DefDatabase<ThingStyleDef>.AllDefsListForReading;
        var cats=DefDatabase<StyleCategoryDef>.AllDefsListForReading;
        S($"styles={defs.Count} categories={cats.Count} mods={LoadedModManager.RunningModsListForReading.Count}");
        var lines=new List<string>();
        var graphics=new List<string>();
        void TestGraphic(string id,Graphic graphic){
            int n=graphic is Graphic_Random rand?rand.SubGraphicsCount:1;
            for(int i=0;i<n;i++){
                var a=graphic is Graphic_Random variant?variant.SubGraphicAtIndex(i):graphic;
                for(int r=0;r<4;r++){
                    var mat=a.MatAt(new Rot4(r));
                    if(mat==null||mat.mainTexture==null||mat.mainTexture==BaseContent.BadTex)S("FAIL texture "+id+" "+i+" "+r);
                    graphics.Add(string.Join("\t",id,n,i,r,mat.mainTexture?.name,mat.shader?.name,a.drawSize));
                }
            }
        }
        foreach(string id in new[]{"MorbidSlab","TotemicSlab","SpikecoreFloorStar","RusticRug","AnimalistSlab"})
            foreach(string k in new[]{"_Medium","_Broad"})TestGraphic(id+k,ThingDef.Named(id+k).graphicData.Graphic);
        var terrain=DefDatabase<TerrainDef>.AllDefs.Where(d=>d.dominantStyleCategory!=null);
        Probe.Lines("terrain",terrain.Select(d=>string.Join("\t",d.defName,d.dominantStyleCategory.defName,d.texturePath,d.color)));
        foreach(var cat in cats) foreach(var pair in cat.thingDefStyles){
            var t=pair.ThingDef;var s=pair.StyleDef;var g=s.graphicData;
            lines.Add(string.Join("\t",cat.defName,t.defName,t.label,t.size,t.graphicData?.texPath,s.defName,s.modContentPack.PackageId,g?.texPath,g?.graphicClass?.Name,g?.shaderType?.defName,g?.drawSize,s.uiIconPath));
            if(t.category!=ThingCategory.Building||g==null)continue;
            TestGraphic(s.defName,g.Graphic);
            for(int i=0;i<4;i++){
                var m=g.Graphic.MatAt(new Rot4(i));
                if(m?.mainTexture==null||m.mainTexture==BaseContent.BadTex)S("FAIL texture "+s.defName+"/"+i);
            }
        }
        Probe.Lines("inventory",lines);Probe.Lines("graphics",graphics);S("graphics "+graphics.Count+" floors "+terrain.Count());
        foreach(var t in map.listerThings.AllThings.Where(t=>t is Building&&t.Position.z>=40&&t.Position.z<=70&&t.Position.x>=32&&t.Position.x<=145&&(t.Position.z<=50||t.Position.x<89)&&!t.def.building.isNaturalRock)){
            var mat=t.Graphic.MatAt(t.Rotation,t);
            S($"obj {t.Position} {t.def.defName} {t.StyleDef?.defName} {t.Stuff?.defName} {t.Rotation.AsInt} {mat.mainTexture?.name} {mat.shader?.name} {t.DrawColor}");
        }
    }
    void Frame(int n){
        float low=11,high=55;
        for(int i=0;i<12;i++){
            float zoom=(low+high)/2;Find.CameraDriver.SetRootPosAndSize(C(n).ToVector3Shifted(),zoom);
            if(Find.Camera.orthographicSize<(n==0?3.05f:5.35f))low=zoom;else high=zoom;
        }
    }
    public override void GameComponentUpdate(){
        if(done||Probe.Tag==null||Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||map==null)return;
        Find.TickManager.Pause();
        if(++frames<12)return;
        try{
            if(frames==12){
                S($"scenario={Current.Game.Scenario.name} colonists={map.mapPawns.FreeColonists.Count} tick={Find.TickManager.TicksGame} faction={Faction.OfPlayer.def.defName}");
                if(!Probe.Reload)Arrange();
                Audit();
                if(!Probe.Reload){GameDataSaveLoader.SaveGame("Check_Bowl");S("saved");}
                Find.ScreenshotModeHandler.Active=true;
            }
            int n=(frames-12)/32;
            if(n>=views.Length){done=true;S("DONE");return;}
            if((frames-12)%32==0||(frames-12)%32==10)Frame(n);
            if((frames-12)%32==20){S("shot "+views[n]+" "+Find.Camera.orthographicSize);ScreenshotTaker.TakeNonSteamShot(Probe.Tag+views[n]);}
        }catch(Exception e){done=true;S("FAIL "+e);S("DONE failed");}
    }
}
