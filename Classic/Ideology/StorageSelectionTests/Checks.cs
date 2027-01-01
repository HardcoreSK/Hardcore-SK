using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

// LabProbe helper for the private storage test install only.
namespace FaithStorageLab;

public partial class Runner
{
    int step;
    void Advance() {}
    static object Prop(object t, string name) => AccessTools.Property(t.GetType(), name).GetValue(t);
    static readonly List<Matrix4x4> corners = new();
    static bool capturing;
    static bool Mesh(Matrix4x4 __1)
    {
        if (!capturing) return true;
        corners.Add(__1);
        return false;
    }

    static void Capture(Action draw)
    {
        corners.Clear();
        capturing=true;
        try { draw(); }
        finally { capturing=false; }
    }

    static readonly string[] profiles={"SK_PalletASF","PalletSmallASF","PalletRackASF","SK_BigShelfASF","SK_VeryBigShelfASF","ShelfASF","TextileRackASF","BinRackASF"};
    static bool Near(float a, float b) => Math.Abs(a-b)<0.002f;
    static bool Center(Vector3 v, float x, float z) => Near(v.x,x)&&Near(v.z,z);
    static float Distance(Vector3 v,IntVec3 c) => Math.Max(Math.Abs(v.x-c.x-.5f),Math.Abs(v.z-c.z-.5f));
    static Vector3 Average() => new Vector3(corners.Average(c=>c.m03),0,corners.Average(c=>c.m23));
    static readonly Dictionary<Thing,(float x,float z,float size)> expected = new();

    static void Layout(Building_Storage box, List<Thing> items)
    {
        foreach(var cell in items.GroupBy(t=>t.Position))
        {
            var groups=cell.GroupBy(t=>(t.def,t.Stuff)).OrderByDescending(g=>g.Sum(t=>t.stackCount))
                .ThenBy(g=>g.Key.def.index).ThenBy(g=>g.Key.Stuff?.index??-1).ToList();
            var visible=groups.Take(4).OrderBy(g=>g.Key.def.index).ThenBy(g=>g.Key.Stuff?.index??-1).ToList();
            foreach(var group in groups)
            {
                int i=visible.IndexOf(group),n=visible.Count;
                float x=cell.Key.x+.5f,z=cell.Key.z+.5f;
                if(i>=0 && n>1 && !(i==2 && n==3)) x+=i%2==0?-.225f:.225f;
                if(i>=0 && n>2) z+=i<2?.225f:-.225f;
                foreach(var t in group) expected[t]=(x,z,i>=0&&n>1?.40f:.76f);
            }
        }
    }

    partial void RunChecks(Map map)
    {
        bool before=Start.Mode=="audit";
        var h=new Harmony("lab.selectionbrackets");
        var method=AccessTools.Method(typeof(Graphics),"DrawMesh",new[]{typeof(Mesh),typeof(Matrix4x4),typeof(Material),typeof(int)});
        h.Patch(method,prefix:new HarmonyMethod(typeof(Runner),nameof(Mesh)));
        int n=0,groups=0,boxes=0,moved=0,wrongSize=0,wrongCenter=0,wrongOffset=0,meshMismatch=0,overflow=0,rotated=0;
        int worstStacks=0;
        float maxPos=0, maxCorners=0;
        List<Thing> biggest=new(), mixed=new(), rocks=new(), many=new();
        Building_Storage rockBox=null;
        foreach(var slot in map.haulDestinationManager.AllGroupsListForReading)
        {
            if(slot.parent is not Building_Storage box || AccessTools.Property(box.GetType(),"Renderer")==null)continue;
            var renderer=Prop(box,"Renderer");
            var def=(Def)Prop(renderer,"CurrentGraphicVariation");
            string profile=def?.defName;
            if(box.def.defName=="JDS_11ResourcesCrate")
            {
                var testLayer=new SectionLayer_ThingsGeneral(box.Map.mapDrawer.SectionAt(box.Position));
                try{box.Print(testLayer);}finally{testLayer.Dispose();}
                rockBox=box;
                rocks=slot.HeldThings.ToList();
                float high=0f;
                foreach(var rock in rocks)
                {
                    SelectionDrawer.SelectTimes[rock]=Time.realtimeSinceStartup-1f;
                    Capture(()=>SelectionDrawer.DrawSelectionBracketFor(rock,BaseContent.BadMat));
                    if(corners.Count!=4)throw new Exception("missing single rock outline");
                    high=Math.Max(high,Distance(Average(),rock.Position));
                    high=Math.Max(high,Distance(rock.DrawPos,rock.Position));
                }
                S($"CRATE at={box.Position} stacks={rocks.Count} maxDisplacement={high} types={string.Join(",",rocks.Select(t=>t.def.defName).Distinct())}");
                Check(before?high>1f:high<.001f,"rock stack offsets compared");
            }
            if(profile==null||!(bool)Prop(renderer,"ShowContainedItems")||(!profile.StartsWith("HSKLocal_JDS_")&&!profiles.Contains(profile)))continue;
            var layer=new SectionLayer_ThingsGeneral(box.Map.mapDrawer.SectionAt(box.Position));
            try {
                box.Print(layer);
                var prints=((IEnumerable)Prop(renderer,"Printables")).Cast<object>().Where(p=>p.GetType().Name=="OptimizedPrintData")
                    .Where(p=>Prop(p,"Thing") is Thing t&&t.def.category==ThingCategory.Item&&t.Spawned&&t.def.size==IntVec2.One
                    &&(bool)AccessTools.Method(box.GetType(),"ContainsAndAllows").Invoke(box,new object[]{t})).ToList();
                var items=prints.Select(p=>(Thing)Prop(p,"Thing")).ToList();
                if(items.Count==0)continue;
                Layout(box,items);
                boxes++;
                if(box.Rotation!=Rot4.North)rotated++;
                var centers=new List<Vector3>();
                foreach(var mesh in layer.subMeshes)
                    for(int i=0;i+3<mesh.verts.Count;i+=4)
                        centers.Add((mesh.verts[i]+mesh.verts[i+1]+mesh.verts[i+2]+mesh.verts[i+3])*.25f);
                foreach(var g in items.GroupBy(t=>(t.Position,t.def,t.Stuff)))
                {
                    if(g.Count()>worstStacks){worstStacks=g.Count();biggest=g.ToList();}
                    groups++;
                }
                foreach(var cell in items.GroupBy(t=>t.Position))
                {
                    int kinds=cell.Select(t=>(t.def,t.Stuff)).Distinct().Count();
                    if(kinds>4)overflow++;
                    if(kinds>4&&cell.Count()>many.Count)many=cell.ToList();
                    if(kinds==4&&cell.Count()>mixed.Count)mixed=cell.ToList();
                }
                foreach(var p in prints)
                {
                    var t=(Thing)Prop(p,"Thing");
                    var (x,z,size)=expected[t];
                    var pos=t.DrawPos;
                    var off=box.DrawPos+(Vector3)Prop(p,"DrawOffset");
                    n++;
                    if(!Center(pos,x,z))moved++;
                    if(!Center(off,x,z))wrongOffset++;
                    if((size<.7f||items.Where(k=>k.Position==t.Position).Select(k=>(k.def,k.Stuff)).Distinct().Count()<=4)
                        &&!centers.Any(c=>Center(c,x,z)))meshMismatch++;
                    maxPos=Math.Max(maxPos,Distance(pos,t.Position));
                    SelectionDrawer.SelectTimes[t]=Time.realtimeSinceStartup-1f;
                    Capture(()=>SelectionDrawer.DrawSelectionBracketFor(t,BaseContent.BadMat));
                    if(corners.Count!=4)throw new Exception("expected four bracket corners, got "+corners.Count);
                    var center=Average();
                    if(!Center(center,x,z))wrongCenter++;
                    if(!Near(Math.Abs(corners[0].m00),size))wrongSize++;
                    maxCorners=Math.Max(maxCorners,Distance(center,t.Position));
                    if(n<=3||Distance(center,t.Position)>1f&&n<80)
                        S($"SAMPLE {t.ThingID} cell={t.Position} pos={pos} offset={off} bracket={center} size={corners[0].m00} expected={x},{z}");
                }
            } finally {layer.Dispose();}
        }
        S($"SUMMARY boxes={boxes} rotated={rotated} stacks={n} groups={groups} overflow={overflow} moved={moved} offset={wrongOffset} center={wrongCenter} size={wrongSize} mesh={meshMismatch} maxPos={maxPos} maxFrame={maxCorners}");
        Check(n>30&&boxes>5&&worstStacks>=4,"real stockpile sample");
        Check(meshMismatch==0,"mesh matches icon layout");
        if(before)Check(wrongCenter>0,"old selection displacement reproduced");
        else{
            Check(moved==0&&wrongOffset==0,"every item and ASF visual offset aligned");
            Check(wrongCenter==0&&wrongSize==0,"all bracket centers and sizes match");
        }
        void Select(List<Thing> things,string name,int wanted)
        {
            Find.Selector.ClearSelection();
            foreach(var t in things)Find.Selector.Select(t,false,false);
            var positions=things.Select(t=>t.Position).ToArray();
            int amount=things.Sum(t=>t.stackCount);
            foreach(var t in things)SelectionDrawer.SelectTimes[t]=Time.realtimeSinceStartup-1f;
            Capture(SelectionDrawer.DrawSelectionOverlays);
            S($"GROUP {name} item={things[0].def.defName} at={things[0].Position} stacks={things.Count} frames={corners.Count/4} selected={Find.Selector.SelectedObjects.Count} amount={amount}");
            if(!before)Check(corners.Count==wanted*4,"distinct frames "+name);
            Check(things.All(t=>Find.Selector.IsSelected(t))&&things.Sum(t=>t.stackCount)==amount&&things.Select(t=>t.Position).SequenceEqual(positions),"selection and physical stacks intact "+name);
            Find.Selector.ClearSelection();
        }
        Select(biggest,"same",1);
        if(mixed.Count>0)Select(mixed,"mixed",4);
        if(many.Count>0)Select(many,"overflow",5);
        Check(rockBox!=null&&rocks.Count>1,"crate from save");
        Select(rocks,"rocks",1);
        if(!before)
        {
            var old=rocks.Last();
            var initial=old.Position;
            old.DeSpawn();
            var floor=map.AllCells.First(c=>!c.Fogged(map)&&c.Standable(map)&&c.GetThingList(map).Count==0&&c.GetSlotGroup(map)==null);
            GenSpawn.Spawn(old,floor,map);
            Capture(()=>SelectionDrawer.DrawSelectionBracketFor(old,BaseContent.BadMat));
            Check(corners.Count==4&&Distance(Average(),floor)<.001f&&Near(corners[0].m00,1),"normal selection after unloading");
            old.DeSpawn();
            GenSpawn.Spawn(old,initial,map);
            var testLayer=new SectionLayer_ThingsGeneral(map.mapDrawer.SectionAt(initial));
            try{rockBox.Print(testLayer);}finally{testLayer.Dispose();}
            Capture(()=>SelectionDrawer.DrawSelectionBracketFor(old,BaseContent.BadMat));
            Check(corners.Count==4&&Distance(Average(),initial)<.001f&&Distance(old.DrawPos,initial)<.001f,"reinserted rock anchored");
        }
        var pawn=map.mapPawns.FreeColonistsSpawned.First();
        SelectionDrawer.SelectTimes[pawn]=Time.realtimeSinceStartup-1f;
        Capture(()=>SelectionDrawer.DrawSelectionBracketFor(pawn));
        Check(corners.Count==4&&Center(Average(),pawn.DrawPos.x,pawn.DrawPos.z),"vanilla pawn selection");
        h.UnpatchAll("lab.selectionbrackets");
    }
}
