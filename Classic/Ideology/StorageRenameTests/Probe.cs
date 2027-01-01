using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskStorageRenameLab;

[StaticConstructorOnStartup]
public static class Probe
{
    static readonly string root = GenFilePaths.SaveDataFolderPath;
    internal static bool enabled, clicking;
    static int frames;
    internal static readonly Rect Button = new(84,84,30,30);
    internal static void S(string line) => File.AppendAllText(Path.Combine(root,"proof.txt"),line+"\n");

    static Probe()
    {
        if(!root.StartsWith(@"G:\MyPrograms\HSK-Integration17\RenameLab\",StringComparison.OrdinalIgnoreCase) ||
           !File.Exists(Path.Combine(root,"probe.txt"))) return;
        enabled=true;
        S("boot storage rename");
        var h=new Harmony("local.rename.lab");
        h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        h.Patch(AccessTools.Method(typeof(Widgets),"ButtonImage",new[]{typeof(Rect),typeof(Texture2D),typeof(bool),typeof(string)}),
            prefix:new HarmonyMethod(typeof(Probe),nameof(Click)));
    }

    static void Menu()
    {
        if(LongEventHandler.ShouldWaitForEvent || ++frames!=12)return;
        GameDataSaveLoader.LoadGame("Benchmark");
    }

    static bool Click(Rect __0,Texture2D __1,ref bool __result)
    {
        if(!clicking || !__0.Equals(Button) || __1!=TexButton.Rename)return true;
        clicking=false;
        __result=true;
        return false;
    }
}

public sealed class Trial : GameComponent
{
    public Trial(Game game) {}
    int frames;
    bool done, save;
    static bool reloading;
    static int standaloneId, linkedId;
    static string groupState, soloFilter;
    Map map;
    static void S(string msg) => Probe.S(msg);
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception(detail);
        S("OK "+detail);
    }
    static string Filter(StorageSettings s) => s.Priority+" "+string.Join(",",s.filter.AllowedThingDefs.Select(d=>d.defName).OrderBy(n=>n));
    string Groups() => string.Join("|",map.storageGroups.StorageGroupsForReading.OrderBy(g=>g.loadID).Select(g=>
        g.loadID+"/"+g.RenamableLabel+"/"+string.Join(",",g.members.Cast<Thing>().Select(t=>t.thingIDNumber).OrderBy(i=>i))+"/"+Filter(g.GetStoreSettings())));
    static void Select(Building_Storage b)
    {
        Find.Selector.ClearSelection();
        Find.Selector.Select(b,false);
    }
    static void Labels(Building_Storage b,string expected)
    {
        var title=InspectPaneUtility.AdjustedLabelFor(new List<object>{b},new Rect(0,0,600,35));
        var slot=SlotGroup.GetGroupLabel(b.GetSlotGroup());
        var logistics=(string)AccessTools.Method("HSK.Logistics.SupplyWindow:Name").Invoke(null,new object[]{b});
        Check(title.Contains(expected) && slot==expected && b.GetSlotGroup().GetName()==expected &&
            logistics.StartsWith(expected+"   ("),$"{b.ThingID} header={title} bills={slot} logistics={logistics} expected={expected}");
    }
    static void ClickRename(Building_Storage b,bool group)
    {
        Probe.clicking=true;
        try
        {
            if(group)RenameUIUtility.DrawRenameButton(Probe.Button,(IRenameable)b.storageGroup);
            else RenameUIUtility.DrawRenameButton(Probe.Button,(IStorageGroupMember)b);
            Check(!Probe.clicking,"native rename clicked "+(group?"group":"single"));
        }
        finally { Probe.clicking=false; }
    }
    static void Accept(string value)
    {
        var w=Find.WindowStack.Windows.LastOrDefault(x=>x.GetType().FullName=="HskLocal.StorageName");
        Check(w!=null,"personal dialog for "+value+" windows="+string.Join(",",Find.WindowStack.Windows.Select(x=>x.GetType().Name)));
        AccessTools.Field(w.GetType(),"value").SetValue(w,value);
        w.OnAcceptKeyPressed();
    }
    static Command_Action Command(Building_Storage b,string key) =>
        b.GetGizmos().OfType<Command_Action>().FirstOrDefault(c=>c.defaultLabel==key.Translate());

    const string NewAmmoName="Запас у станка";
    void Ammo(Building_Storage box,string expected)
    {
        var group=box.storageGroup;
        Check(group!=null && group.loadID==9 && group.MemberCount==1 && group.RenamableLabel=="Для боеприпасов",
            "legacy StorageGroup_9 unchanged, box "+box.ThingID);
        Labels(box,expected);
        var comp=box.AllComps.Single(c=>c.GetType().FullName=="RenameEverything.CompRenamable");
        var compName=(string)AccessTools.Property(comp.GetType(),"Name").GetValue(comp);
        Check(compName==expected,"Rename Everything Name="+compName);
        foreach(var recipe in new[]{"MakePowder","MakeSulfur"})
        {
            var bill=map.listerBuildings.allBuildingsColonist.OfType<IBillGiver>()
                .Where(g=>g.BillStack!=null).SelectMany(g=>g.BillStack.Bills.OfType<Bill_Production>())
                .Single(x=>x.recipe.defName==recipe);
            Check(bill.GetIncludeSlotGroup()==group && (recipe=="MakeSulfur"?
                bill.GetSlotGroup()==group && bill.GetStoreMode()==BillStoreModeDefOf.SpecificStockpile:
                bill.GetSlotGroup()==null && bill.GetStoreMode()==BillStoreModeDefOf.DropOnFloor),
                recipe+" original count and output bindings retained");
        }
    }

    void Run()
    {
        var all=map.listerBuildings.allBuildingsColonist.OfType<Building_Storage>().ToList();
        var legacy=all.Where(b=>b.storageGroup?.MemberCount==1).ToList();
        S("GROUPS "+map.storageGroups.StorageGroupsForReading.Count+" singletons="+legacy.Count);
        var ammo=all.Single(b=>b.ThingID=="JDS_Wooden_Crate1042160");
        foreach(var b in legacy.Where(b=>b!=ammo))Labels(b,b.storageGroup.RenamableLabel);
        Ammo(ammo,reloading?NewAmmoName:"Для боеприпасов");
        if(reloading)
        {
            var one=all.Single(b=>b.thingIDNumber==standaloneId);
            var two=all.Single(b=>b.thingIDNumber==linkedId);
            Labels(one,"Доски 42");
            Labels(two,"Кирпичи 17");
            Check(one.storageGroup==null && Filter(one.GetStoreSettings())==soloFilter,"independent box settings survived reload");
            Check(Groups()==groupState,"all group names, member IDs, filters and priorities survived reload");
            S("DONE renamed and reloaded");
            return;
        }
        groupState=Groups();
        Select(ammo);
        ClickRename(ammo,true);
        Accept("");
        Labels(ammo,"Для боеприпасов");
        ClickRename(ammo,true);
        Accept(NewAmmoName);
        Ammo(ammo,NewAmmoName);
        Find.Selector.ClearSelection();
        var pos=map.AllCells.First(c=>c.Standable(map)&&!c.Fogged(map)&&map.zoneManager.ZoneAt(c)==null &&
            !c.GetThingList(map).Any(t=>t is Building || t is Pawn || t is Frame || t is Blueprint || t is Plant || t.def.category==ThingCategory.Item));
        var def=ThingDef.Named("JDS_Wooden_Crate_B");
        var solo=(Building_Storage)ThingMaker.MakeThing(def,GenStuff.DefaultStuffFor(def));
        solo.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(solo,pos,map);
        standaloneId=solo.thingIDNumber;
        var settings=solo.GetStoreSettings();
        settings.Priority=StoragePriority.Important;
        settings.filter.SetDisallowAll();
        settings.filter.SetAllow(ThingDef.Named("WoodPlank"),true);
        soloFilter=Filter(settings);
        Select(solo);
        var defaultLabel=SlotGroup.GetGroupLabel(solo.GetSlotGroup());
        var button=Command(solo,"HSKBS_Rename");
        Check(button!=null,"rename gizmo on ASF");
        button.action();
        Accept("Контроль");
        Labels(solo,"Контроль");
        var comp=solo.AllComps.Single(c=>c.GetType().FullName=="RenameEverything.CompRenamable");
        var previous=solo.Label;
        var options=(IEnumerable<FloatMenuOption>)AccessTools.Method("RenameEverything.RenameUtility:RenameThingButtonFloatMenuOptions").Invoke(null,new object[]{comp});
        options.First().action();
        var renameDialog=Find.WindowStack.Windows.Single(x=>x.GetType().FullName=="RenameEverything.Dialog_RenameThings");
        AccessTools.Method(renameDialog.GetType(),"OnRenamed").Invoke(renameDialog,new object[]{"Дрова"});
        renameDialog.Close(false);
        Labels(solo,"Дрова");
        Check(solo.Label.Contains("Дрова"),"ASF raw label updates from "+previous+" to "+solo.Label);
        ((IRenameable)comp).RenamableLabel="Известняк";
        Labels(solo,"Известняк");
        AccessTools.Property(comp.GetType(),"Named").SetValue(comp,false);
        Check(SlotGroup.GetGroupLabel(solo.GetSlotGroup())==defaultLabel,"Rename Everything reset");
        ((IRenameable)comp).RenamableLabel="Лён";
        ClickRename(solo,false);
        Accept("");
        Check(SlotGroup.GetGroupLabel(solo.GetSlotGroup())==defaultLabel,"empty resets personal label");
        ClickRename(solo,false);
        Accept("Доски 42");
        Labels(solo,"Доски 42");
        var protectedName=(Func<Building_Storage,string>)AccessTools.Field(AccessTools.TypeByName("HSK.Logistics.Consolidation"),"PersonalName").GetValue(null);
        Check(protectedName(solo)=="Доски 42","named box protected from automatic stack consolidation");
        Check(solo.storageGroup==null && solo.GetStoreSettings()==settings && Filter(settings)==soloFilter && Groups()==groupState,"solo rename never creates group or changes filters");
        var linked=all.First(b=>b.def==def && b.storageGroup?.MemberCount>1);
        linkedId=linked.thingIDNumber;
        var group=linked.storageGroup;
        var peer=group.members.OfType<Building_Storage>().First(b=>b!=linked);
        var peerName=SlotGroup.GetGroupLabel(peer.GetSlotGroup());
        Select(linked);
        ClickRename(linked,true);
        Accept("Кирпичи 17");
        Labels(linked,"Кирпичи 17");
        Check(linked.storageGroup==group && Groups()==groupState && SlotGroup.GetGroupLabel(peer.GetSlotGroup())==peerName,"group and peer unchanged");
        var groupCommand=Command(linked,"HSKBS_RenameGroup");
        Check(groupCommand!=null,"separate rename group command");
        groupCommand.action();
        var groupWindow=Find.WindowStack.WindowOfType<Dialog_RenameBuildingStorage>();
        Check(groupWindow!=null,"group command opens vanilla group editor");
        groupWindow.Close(false);
        Find.Selector.Select(peer,false);
        Check(Find.Selector.NumSelected>1,"multiple group members selected");
        ClickRename(linked,true);
        groupWindow=Find.WindowStack.WindowOfType<Dialog_RenameBuildingStorage>();
        Check(groupWindow!=null,"multiselect keeps vanilla group rename");
        groupWindow.Close(false);
        Find.Selector.ClearSelection();
        save=true;
    }

    public override void GameComponentUpdate()
    {
        if(!Probe.enabled || Current.ProgramState!=ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap==null)return;
        Find.TickManager.Pause();
        frames++;
        if(!save)return;
        save=false;
        try
        {
            reloading=true;
            GameDataSaveLoader.SaveGame("After");
            GameDataSaveLoader.LoadGame("After");
        }
        catch(Exception ex){S("FAIL "+ex);S("DONE failure");}
    }
    public override void GameComponentOnGUI()
    {
        if(!Probe.enabled || done || frames<12 || Event.current?.type!=EventType.Repaint || LongEventHandler.ShouldWaitForEvent)return;
        done=true;
        map=Find.CurrentMap;
        try { Run(); }
        catch(Exception ex){S("FAIL "+ex);S("DONE failure");}
    }
}
