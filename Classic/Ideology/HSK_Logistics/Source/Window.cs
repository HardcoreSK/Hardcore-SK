using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HSK.Logistics;

[HarmonyPatch]
static class StorageCommand
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(Building_Storage),nameof(Building_Storage.GetGizmos));
        yield return AccessTools.Method(typeof(Zone_Stockpile),nameof(Zone_Stockpile.GetGizmos));
    }

    static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, ISlotGroupParent __instance)
    {
        foreach (var gizmo in __result) yield return gizmo;
        if (__instance is Building b && b.Faction != Faction.OfPlayer) yield break;
        yield return new Command_Action {
            defaultLabel = "HSKL_Title".Translate(), defaultDesc = "HSKL_Assist".Translate(),
            icon = ThingDef.Named("JDSwheelbarrow").uiIcon,
            action = () => Find.WindowStack.Add(new SupplyWindow(__instance))
        };
    }
}

public sealed class SupplyWindow : Window
{
    readonly Map map;
    readonly LogisticsMap model;
    readonly ISlotGroupParent selected;
    ISlotGroupParent dest, source;
    Supply editing;
    ThingDef item;
    int low = 5, goal = 20;
    string lowText, goalText, query = "";
    bool all;
    enum Page { Overview, Edit, PickSource, PickItem }
    Page page;
    Vector2 scroll;
    static readonly Color Muted = new(.69f,.8f,.9f);
    static readonly Color Ok = new(.52f,.89f,.73f);
    static readonly Color Warn = new(1f,.77f,.46f);
    sealed record Choice(string Name, string Details, ISlotGroupParent Store, ThingDef Item);
    readonly List<Choice> choices = new();
    List<Choice> matches;
    public override Vector2 InitialSize => new(Math.Min(UI.screenWidth-18,880),Math.Min(UI.screenHeight-18,590));

    public SupplyWindow(ISlotGroupParent destination)
    {
        map=destination.Map;
        selected=destination;
        model=map.GetComponent<LogisticsMap>();
        forcePause=absorbInputAroundWindow=doCloseX=closeOnClickedOutside=true;
    }

    static string T(string key) => ("HSKL_"+key).Translate();
    static string Name(ISlotGroupParent s) => s == null ? T("Missing") :
        $"{SlotGroup.GetGroupLabel(s.GetSlotGroup())}   ({s.Position.x}, {s.Position.z})";
    static string Qty(int n) => "HSKL_Num".Translate(n);
    static void Label(Rect rect,string text,Color? tint=null)
    {
        var old = GUI.color;
        if (tint.HasValue) GUI.color = tint.Value;
        Widgets.Label(rect,text.Truncate(rect.width));
        GUI.color=old;
        TooltipHandler.TipRegion(rect,text);
    }

    void Change(Page next)
    {
        query="";
        scroll=Vector2.zero;
        page=next;
        GUI.FocusControl(null);
    }
    void Edit(Supply route = null)
    {
        editing=route;
        dest=route==null ? selected : model.FindStore(route.To);
        source=route==null ? null : model.FindStore(route.From);
        item=route?.Def;
        low=route?.Low ?? 5;
        goal=route?.Goal ?? 20;
        lowText=low.ToString();
        goalText=goal.ToString();
        Change(Page.Edit);
    }
    IEnumerable<ThingDef> Compatible(ISlotGroupParent s)
    {
        if (!LogisticsMap.Usable(s) || !LogisticsMap.Usable(dest)) yield break;
        var a=s.GetStoreSettings().filter;
        var b=dest.GetStoreSettings().filter;
        foreach (var d in (a.AllowedDefCount < b.AllowedDefCount ? a : b).AllowedThingDefs)
            if (LogisticsMap.Allows(s,d) && LogisticsMap.Allows(dest,d) &&
                model.CanLink(LogisticsMap.Id(s),LogisticsMap.Id(dest),d.defName,editing)) yield return d;
    }
    void SelectSource()
    {
        choices.Clear();
        foreach (var sg in map.haulDestinationManager.AllGroupsListForReading
            .OrderBy(x=>x.parent.Position.DistanceToSquared(dest.Position)))
        {
            var s=sg.parent;
            if (s==dest || s is not (Zone_Stockpile or Building_Storage) || !Compatible(s).Any()) continue;
            int distance=(int)Math.Round(dest.Position.DistanceTo(s.Position));
            string kind=s is Building b ? b.LabelCap.ToString() : sg.GroupingLabel;
            choices.Add(new Choice(Name(s),kind+"   ·   "+"HSKL_Away".Translate(distance),s,null));
        }
        matches=choices;
        Change(Page.PickSource);
    }
    void SelectItem()
    {
        choices.Clear();
        var counts=source.GetSlotGroup().HeldThings.GroupBy(t=>t.def).ToDictionary(g=>g.Key,g=>g.Sum(t=>t.stackCount));
        foreach (var d in Compatible(source).OrderByDescending(d=>counts.ContainsKey(d)).ThenBy(d=>d.label))
            choices.Add(new Choice(d.LabelCap,Qty(counts.GetValueOrDefault(d)),null,d));
        matches=choices;
        Change(Page.PickItem);
    }
    public override void DoWindowContents(Rect rect)
    {
        var font=Text.Font;
        var anchor=Text.Anchor;
        try
        {
            Text.Font=GameFont.Medium;
            Text.Anchor=TextAnchor.MiddleLeft;
            float w=rect.width, h=rect.height;
            Label(new Rect(0,0,w-215,37),page switch {
                Page.Overview=>T("Title"),Page.Edit=>T("Supply"),Page.PickSource=>T("From"),_=>T("Item") });
            Text.Font=GameFont.Small;
            bool list=page==Page.Overview;
            if (Widgets.ButtonText(new Rect(w-197,1,160,32),list?T("Analytics"):T("Back")))
            {
                if (list) { Close(); Analytics.Open(map); return; }
                Change(page==Page.Edit ? Page.Overview : Page.Edit);
            }
            Widgets.DrawLineHorizontal(0,45,w);
            if (page==Page.Overview) Overview(w,h);
            else if (page==Page.Edit) Editor(w,h);
            else Picker(w,h);
        }
        finally { Text.Font=font; Text.Anchor=anchor; }
    }

    void Overview(float w,float h)
    {
        Label(new Rect(0,51,w-186,31),Name(selected));
        bool usable=LogisticsMap.Usable(selected);
        bool profile=selected is Building b && StorageProfiles.HasProfile(b.def);
        Label(new Rect(0,82,w-186,25),!usable?T("Separate"):profile?T("Special"):T("Ordinary"),!usable?Warn:Muted);
        if (usable && Widgets.ButtonText(new Rect(w-181,57,181,40),T("New"))) { Edit(); return; }
        float half=Mathf.Floor((w-6)/2);
        var here=new Rect(0,116,half,32);
        var every=new Rect(half+6,116,half,32);
        Widgets.DrawBoxSolid(all?every:here,new Color(.14f,.42f,.43f));
        if (Widgets.ButtonText(here,T("Here"),all) && all) { all=false; scroll=default; }
        if (Widgets.ButtonText(every,T("Map"),!all) && !all) { all=true; scroll=default; }
        int id=LogisticsMap.Id(selected);
        var rows=model.Routes.Where(r=>all || r.From==id || r.To==id).ToList();
        if (rows.Count==0)
        {
            Text.Anchor=TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(15,159,w-30,h-170),T("Empty"));
            return;
        }
        Rect outer=new(0,158,w,h-160);
        const float row=80;
        Rect view=new(0,0,w-18,rows.Count*row);
        Widgets.BeginScrollView(outer,ref scroll,view);
        try
        {
            for(int i=0;i<rows.Count;i++)
            {
                float y=i*row, x=view.width-247;
                if(y+row<scroll.y || y>scroll.y+outer.height) continue;
                var r=rows[i];
                var s=model.FindStore(r.From);
                var d=model.FindStore(r.To);
                var def=r.Def;
                bool active=LogisticsMap.Allows(s,def) && LogisticsMap.Allows(d,def);
                int have=LogisticsMap.Stock(d,def);
                string status=!active?T("Invalid"):r.Paused?T("Paused"):
                    have>=r.Goal?T("Ready"):have<=r.Low || r.Filling?
                    (LogisticsMap.Stock(s,def)==0?T("Dry"):T("Demand")):T("Standby");
                if(i%2==0)Widgets.DrawLightHighlight(new Rect(0,y,view.width,row-3));
                Label(new Rect(8,y+1,x-10,25),(def?.LabelCap.ToString()??r.Item)+"    "+have+" / "+r.Goal+"    ·    "+status,
                    !active||r.Paused?Warn:Ok);
                Label(new Rect(8,y+25,x-12,25),Name(s)+"  →  "+Name(d));
                Label(new Rect(8,y+49,x-12,25),"HSKL_Rule".Translate(r.Low,r.Goal),Muted);
                if(d!=null && Widgets.ButtonText(new Rect(x,y+21,88,34),T("Edit"))) { Edit(r); return; }
                if(Widgets.ButtonText(new Rect(x+92,y+21,101,34),r.Paused?T("Resume"):T("Pause"))) r.Paused=!r.Paused;
                var remove=new Rect(x+198,y+21,45,34);
                TooltipHandler.TipRegion(remove,T("Remove"));
                if(Widgets.ButtonText(remove,"×"))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(T("Confirm"),()=>model.Remove(r)));
            }
        }
        finally { Widgets.EndScrollView(); }
    }

    void Editor(float w,float h)
    {
        float left= Math.Min(w*.32f,215f);
        Label(new Rect(0,58,left,36),T("To"),Muted);
        Label(new Rect(left,58,w-left,36),Name(dest));
        Label(new Rect(0,101,left,38),T("From"),Muted);
        if(Widgets.ButtonText(new Rect(left,101,w-left,38),(source==null?T("Choose"):Name(source)).Truncate(w-left-22)))
        { SelectSource(); return; }
        Label(new Rect(0,150,left,38),T("Item"),Muted);
        if(source!=null && Widgets.ButtonText(new Rect(left,150,w-left,38),
            (item?.LabelCap.ToString()??T("Choose")).Truncate(w-left-22))) { SelectItem(); return; }
        if (source==null) Label(new Rect(left,150,w-left,38),T("First"),Muted);
        Label(new Rect(0,205,left-6,34),T("Low"));
        Widgets.TextFieldNumeric(new Rect(left,205,100,34),ref low,ref lowText,0,99998);
        Label(new Rect(0,249,left-6,34),T("Goal"));
        Widgets.TextFieldNumeric(new Rect(left,249,100,34),ref goal,ref goalText,1,99999);
        if (item!=null)
        {
            Label(new Rect(left+115,205,w-left-120,34),T("From")+"   "+Qty(LogisticsMap.Stock(source,item)),Muted);
            Label(new Rect(left+115,249,w-left-120,34),T("To")+"   "+Qty(LogisticsMap.Stock(dest,item)),Muted);
        }
        bool numbers=int.TryParse(lowText,out int a)&&int.TryParse(goalText,out int b)&&a==low&&b==goal&&a>=0&&a<b;
        bool valid=numbers && LogisticsMap.Allows(source,item) && LogisticsMap.Allows(dest,item) &&
            model.CanLink(LogisticsMap.Id(source),LogisticsMap.Id(dest),item.defName,editing);
        var tip=new Rect(0,294,w,Math.Max(53,h-348));
        Widgets.Label(tip,!numbers?T("Numbers"):item!=null && !valid?T("Invalid"):T("Explain"));
        if (valid && Widgets.ButtonText(new Rect(w-185,h-40,185,39),T("Save")) &&
            model.Set(source,dest,item,low,goal,editing)) Change(Page.Overview);
    }

    void Picker(float w,float h)
    {
        Label(new Rect(0,55,90,35),T("Search"));
        string next=Widgets.TextField(new Rect(93,56,w-178,33),query);
        if(next!=query)
        {
            query=next;
            string term=query.Trim();
            matches=choices.Where(c=>c.Name.Contains(term,StringComparison.CurrentCultureIgnoreCase) ||
                c.Details.Contains(term,StringComparison.CurrentCultureIgnoreCase) ||
                c.Item?.defName.Contains(term,StringComparison.OrdinalIgnoreCase)==true).ToList();
            scroll=default;
        }
        Label(new Rect(w-75,55,75,35),matches.Count.ToString(),Muted);
        if(matches.Count==0) { Widgets.Label(new Rect(0,104,w,85),T("NoMatch")); return; }
        Rect outer=new(0,101,w,h-102), view=new(0,0,w-18,matches.Count*42);
        Widgets.BeginScrollView(outer,ref scroll,view);
        try
        {
            for(int i=Math.Max(0,(int)scroll.y/42); i<matches.Count && i*42<scroll.y+outer.height;i++)
            {
                var c=matches[i];
                float y=i*42;
                var line=new Rect(0,y,view.width,41);
                if(i%2==0)Widgets.DrawLightHighlight(line);
                Widgets.DrawHighlightIfMouseover(line);
                float mid=page==Page.PickSource?view.width*.57f:view.width*.78f;
                Label(new Rect(8,y,mid-16,40),c.Name);
                Label(new Rect(mid,y,view.width-mid-6,40),c.Details,Muted);
                if(!Widgets.ButtonInvisible(line)) continue;
                if(c.Store!=null) { source=c.Store; item=null; SelectItem(); }
                else { item=c.Item; Change(Page.Edit); }
                return;
            }
        }
        finally { Widgets.EndScrollView(); }
    }
}
