using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class BillStorage
{
    private sealed class Name { public string Value; }
    private static readonly ConditionalWeakTable<Building_Storage,Name> Names = new();
    private static readonly Type RenameComp = AccessTools.TypeByName("RenameEverything.CompRenamable");
    private static readonly PropertyInfo CompName = RenameComp?.GetProperty("Name");
    private static readonly FieldInfo CachedLabel = AccessTools.TypeByName("AdaptiveStorage.ThingClass")
        ?.GetField("_cachedLabel", BindingFlags.NonPublic|BindingFlags.Instance);

    static BillStorage()
    {
        var h = new Harmony("hsk.custom.billstorage");
        h.Patch(AccessTools.Method(typeof(Dialog_BillConfig),nameof(Dialog_BillConfig.DoWindowContents)),
            transpiler:new HarmonyMethod(typeof(BillStorage),nameof(Buttons)) { priority=Priority.Last });
        void After(Type t, string original, string method) => h.Patch(AccessTools.DeclaredMethod(t,original),
            postfix:new HarmonyMethod(typeof(BillStorage),method));
        After(typeof(Building_Storage),nameof(Building_Storage.ExposeData),nameof(Expose));
        After(typeof(Building_Storage),nameof(Building_Storage.GetGizmos),nameof(RenameButton));
        After(typeof(InspectPaneUtility),nameof(InspectPaneUtility.AdjustedLabelFor),nameof(Title));
        After(typeof(SlotGroup),nameof(SlotGroup.GetGroupLabel),nameof(Label));
        After(typeof(SlotGroup),nameof(SlotGroup.GetName),nameof(SlotName));
        foreach (var target in new[]{typeof(IStorageGroupMember), typeof(IRenameable)})
            h.Patch(AccessTools.Method(typeof(RenameUIUtility),nameof(RenameUIUtility.DrawRenameButton),
                new[]{typeof(Rect),target}),prefix:new HarmonyMethod(typeof(BillStorage),nameof(Pencil)));
        if (CompName?.PropertyType == typeof(string))
            foreach (var property in new[]{"Name","Named","RenamableLabel"})
                if (RenameComp.GetProperty(property)?.SetMethod is MethodInfo setter)
                    h.Patch(setter,postfix:new HarmonyMethod(typeof(BillStorage),nameof(CompChanged)));
        After(typeof(HaulAIUtility),nameof(HaulAIUtility.HaulToCellStorageJob),nameof(OnlyFinishedBatch));
    }

    // FinishRecipeAndStartStoringProduct puts the product in the worker's hands
    // before creating the haul job. Otherwise this job can collect unrelated stock
    // along the way and move it into a specifically assigned output bin.
    private static void OnlyFinishedBatch(Pawn __0, Thing __1, Job __result)
    {
        var current=__0?.CurJob;
        if (__result==null || current?.def!=JobDefOf.DoBill || current.bill is not Bill_Production bill ||
            bill.GetStoreMode()!=BillStoreModeDefOf.SpecificStockpile || bill.GetSlotGroup()==null ||
            __1==null || __0.carryTracker?.CarriedThing!=__1) return;
        __result.haulOpportunisticDuplicates=false;
    }

    // Consume only clicks on the two buttons whose vanilla handlers enumerate storage.
    // Keep the original layout, clipboard, bill counters and all other menu handlers.
    private static IEnumerable<CodeInstruction> Buttons(IEnumerable<CodeInstruction> source)
    {
        var code = source.ToList();
        var fill = AccessTools.Method(typeof(Dialog_BillConfig),"FillOutputDropdownOptions");
        var bill = AccessTools.Field(typeof(Dialog_BillConfig),"bill");
        var targets = new List<int>();
        for (int i=0; i<code.Count; i++)
        {
            if (!code[i].Calls(fill)) continue;
            for (int j=i-1; j>=0; j--)
            {
                if (code[j].operand is not MethodInfo m || m.DeclaringType!=typeof(Listing_Standard)
                    || m.Name!="ButtonText" || m.ReturnType!=typeof(bool)) continue;
                if (code[j+1].opcode==OpCodes.Brfalse || code[j+1].opcode==OpCodes.Brfalse_S)
                    targets.Add(j);
                break;
            }
        }
        if (bill==null || targets.Count!=2 || targets[0]>=targets[1] ||
            !code.Take(targets[0]).Any(x=>x.LoadsConstant("IncludeFromAll")) ||
            !code.Skip(targets[0]).Take(targets[1]-targets[0]).Any(x=>x.operand is MethodInfo m && m.Name=="GetStoreMode" && typeof(Bill).IsAssignableFrom(m.DeclaringType)))
        {
            Log.Warning("[HSK Bill Storage] Bill buttons changed. Keeping original menus.");
            return code;
        }
        for (int n=1; n>=0; n--)
            code.InsertRange(targets[n]+1,new[] {
                new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld,bill),
                new CodeInstruction(n==0?OpCodes.Ldc_I4_1:OpCodes.Ldc_I4_0),
                CodeInstruction.Call(typeof(BillStorage),nameof(Open)) });
        Log.Message("[HSK Bill Storage] Both bill selectors active.");
        return code;
    }

    internal static bool Open(bool pressed, Bill_Production bill, bool counting)
    {
        if (!pressed || bill?.billStack?.billGiver?.Map == null) return pressed;
        Find.WindowStack.Add(new StoragePicker(bill,counting));
        return false;
    }

    private static void Expose(Building_Storage __instance)
    {
        if (Scribe.mode!=LoadSaveMode.Saving && Scribe.mode!=LoadSaveMode.LoadingVars) return;
        string label=Alias(__instance);
        Scribe_Values.Look(ref label,"hskStorageAlias");
        if (Scribe.mode==LoadSaveMode.LoadingVars)
        {
            // Legacy saves may contain only Rename Everything's <name>.
            var comp=Component(__instance);
            if (string.IsNullOrEmpty(label))
                Remember(__instance,comp==null ? null : CompName.GetValue(comp) as string);
            else SetAlias(__instance,label);
        }
    }

    internal static string Alias(Building_Storage storage) =>
        Names.TryGetValue(storage,out var entry) ? entry.Value : null;

    private static ThingComp Component(Building_Storage b) => CompName==null ? null :
        b.AllComps?.FirstOrDefault(c=>RenameComp.IsInstanceOfType(c));

    private static void Remember(Building_Storage storage,string value)
    {
        value=value?.Trim();
        if (string.IsNullOrEmpty(value)) Names.Remove(storage);
        else Names.GetOrCreateValue(storage).Value=value;
        // ASF normally updates its cached item label only when HP changes.
        if (CachedLabel?.DeclaringType.IsInstanceOfType(storage)==true) CachedLabel.SetValue(storage,null);
    }

    private static void CompChanged(ThingComp __instance)
    {
        if (__instance.parent is Building_Storage b && b is not IRenameable)
            Remember(b,CompName.GetValue(__instance) as string);
    }

    internal static void SetAlias(Building_Storage storage,string value)
    {
        value=value?.Trim();
        var comp=Component(storage);
        if (comp!=null && CompName.CanWrite) CompName.SetValue(comp,value??string.Empty);
        Remember(storage,value);
    }

    // A name previously entered with the vanilla pencil may exist only on
    // a singleton group. Never dissolve that group: bills refer to its ID.
    internal static string DisplayName(Building_Storage b) => Alias(b) ??
        (b.storageGroup?.MemberCount==1 ? b.storageGroup.RenamableLabel : null);

    private static void Title(List<object> selected,Rect rect,ref string __result)
    {
        if (selected.Count!=1 || selected[0] is not Building_Storage b || DisplayName(b) is not string title) return;
        using (new TextBlock(GameFont.Medium)) __result=title.Truncate(Math.Max(1f,rect.width));
    }

    private static void Label(ISlotGroup __0, ref string __result)
    {
        if (__0 is SlotGroup {parent:Building_Storage b} && DisplayName(b) is string name) __result=name;
    }

    private static void SlotName(SlotGroup __instance,ref string __result)
    {
        if (__instance.parent is Building_Storage b && DisplayName(b) is string name) __result=name;
    }

    // The stock pencil creates a new StorageGroup when the box is independent,
    // and edits the entire group when one linked box is selected.
    private static bool Pencil(Rect __0,object __1)
    {
        if (Find.Selector.NumSelected!=1 || Find.Selector.SingleSelectedThing is not Building_Storage b ||
            b is IRenameable || b.Faction!=Faction.OfPlayer || !b.Spawned ||
            (!ReferenceEquals(__1,b) && !(__1 is StorageGroup group && group==b.storageGroup))) return true;
        TooltipHandler.TipRegionByKey(__0,"HSKBS_Rename");
        if (Widgets.ButtonImage(__0,TexButton.Rename))
            Find.WindowStack.Add(new StorageName(b,null));
        return false;
    }

    private static IEnumerable<Gizmo> RenameButton(IEnumerable<Gizmo> __result, Building_Storage __instance)
    {
        foreach (var gizmo in __result) yield return gizmo;
        if (__instance is IRenameable || __instance.Faction!=Faction.OfPlayer || Find.Selector.NumSelected>1) yield break;
        yield return new Command_Action {
            defaultLabel="HSKBS_Rename".Translate(), defaultDesc="HSKBS_NameHint".Translate(),
            icon=TexButton.Rename, action=()=>Find.WindowStack.Add(new StorageName(__instance,null))
        };
        if (__instance.storageGroup is StorageGroup group)
            yield return new Command_Action {
                defaultLabel="HSKBS_RenameGroup".Translate(),
                defaultDesc="HSKBS_GroupHint".Translate(group.RenamableLabel),
                icon=TexButton.Rename, action=()=>Find.WindowStack.Add(new Dialog_RenameBuildingStorage(group))
            };
    }

    internal static bool Accepts(Bill_Production bill,ISlotGroup group,bool counting)
    {
        var recipe=bill.recipe;
        var settings=group.Settings;
        if (settings?.filter==null || !recipe.WorkerCounter.CanPossiblyStore(bill,group)) return false;
        // The hauling toil routes the first product. For recipes with no fixed result
        // the recipe-specific worker is the only authoritative compatibility check.
        var product=recipe.products?.FirstOrDefault()?.thingDef;
        if (product==null) return true;
        if (!settings.AllowedToAccept(product)) return false;
        if (group is SlotGroup sg && sg.parent.GetParentStoreSettings() is StorageSettings fixedSettings &&
            !fixedSettings.AllowedToAccept(product)) return false;
        if (product.useHitPoints)
        {
            var hp=settings.filter.AllowedHitPointsPercents;
            if (counting ? hp.max<bill.hpRange.min || hp.min>bill.hpRange.max : hp.max<1f) return false;
        }
        if (counting && product.HasComp(typeof(CompQuality)))
        {
            var q=settings.filter.AllowedQualityLevels;
            if (q.max<bill.qualityRange.min || q.min>bill.qualityRange.max) return false;
        }
        return true;
    }

    internal static List<ISlotGroup> Choices(Bill_Production bill,bool counting)
    {
        var result=new List<ISlotGroup>();
        var seen=new HashSet<StorageGroup>();
        foreach(var slot in bill.Map.haulDestinationManager.AllGroupsListForReading)
        {
            if (slot.parent is not ILoadReferenceable || slot.CellsList.Count==0 ||
                slot.parent.Map!=bill.Map || slot.parent is Thing thing && thing.Faction!=null && thing.Faction!=Faction.OfPlayer ||
                !counting && !slot.parent.HaulDestinationEnabled || !Accepts(bill,slot,counting)) continue;
            if (slot.StorageGroup is StorageGroup group && seen.Add(group) && Accepts(bill,group,counting))
                result.Add(group);
            result.Add(slot);
        }
        return result;
    }

    internal static void Select(Bill_Production bill,bool counting, ISlotGroup slot)
    {
        if (counting) bill.SetIncludeGroup(slot);
        else bill.SetStoreMode(BillStoreModeDefOf.SpecificStockpile,slot);
    }
}

internal sealed class StorageName : Window
{
    private readonly Building_Storage building;
    private readonly Action changed;
    private string value;
    private bool focus=true;
    public override Vector2 InitialSize=>new Vector2(430,206);
    public StorageName(Building_Storage b,Action changed)
    {
        building=b;
        this.changed=changed;
        value=BillStorage.DisplayName(b)??"";
        forcePause=true;
        absorbInputAroundWindow=true;
        doCloseX=true;
    }
    public override void DoWindowContents(Rect rect)
    {
        Widgets.Label(new Rect(0,0,rect.width-36,28),building.def.LabelCap);
        GUI.SetNextControlName("HSKBSAlias");
        value=Widgets.TextField(new Rect(0,36,rect.width,32),value,48);
        if (focus) { GUI.FocusControl("HSKBSAlias"); focus=false; }
        var hint=building.storageGroup?.MemberCount==1 ? "HSKBS_SingletonHint" : "HSKBS_NameHint";
        Widgets.Label(new Rect(0,74,rect.width,52),hint.Translate());
        if (Widgets.ButtonText(new Rect(0,133,rect.width*.46f,32),"HSKBS_Reset".Translate())) Save(null);
        if (Widgets.ButtonText(new Rect(rect.width*.54f,133,rect.width*.46f,32),"Accept".Translate())) Save(value);
    }
    public override void OnAcceptKeyPressed() => Save(value);
    private void Save(string label)
    {
        if (!building.Destroyed)
        {
            BillStorage.SetAlias(building,label?.Replace("<","").Replace(">","").Replace("\n"," ").Replace("\r"," "));
            changed?.Invoke();
        }
        Close();
    }
}

internal sealed class StoragePicker : Window
{
    private sealed class Row
    {
        public ISlotGroup Slot;
        public string Name,Details,Keywords;
        public Building_Storage Rename;
    }

    private readonly Bill_Production bill;
    private readonly bool counting;
    private readonly List<Row> rows=new();
    private readonly List<Row> visible=new();
    private readonly List<BillStoreModeDef> modes=new();
    private string query="";
    private bool focus=true;
    private Vector2 scroll;
    private const float RowHeight=50f;
    public override Vector2 InitialSize=>new Vector2(Math.Min(UI.screenWidth-20,680),Math.Min(UI.screenHeight-20,660));

    internal StoragePicker(Bill_Production bill,bool counting)
    {
        this.bill=bill;
        this.counting=counting;
        forcePause=true;
        absorbInputAroundWindow=true;
        closeOnClickedOutside=true;
        doCloseX=true;
        if (!counting) modes.AddRange(DefDatabase<BillStoreModeDef>.AllDefs.Where(d=>d!=BillStoreModeDefOf.SpecificStockpile).OrderBy(d=>d.listOrder));
        Refresh();
    }

    private void Refresh()
    {
        rows.Clear();
        foreach(var slot in BillStorage.Choices(bill,counting))
        {
            string label=SlotGroup.GetGroupLabel(slot);
            string details;
            Building_Storage rename=null;
            if (slot is StorageGroup group)
                details="HSKBS_Group".Translate(group.MemberCount);
            else
            {
                var sg=(SlotGroup)slot;
                var cell=sg.parent.Position;
                var b=sg.parent as Building_Storage;
                string type=b==null ? sg.GroupingLabel : BillStorage.Alias(b)==null ? b.LabelCap.ToString() : b.def.LabelCap.ToString();
                if (b!=null && b is not IRenameable && b.Faction==Faction.OfPlayer) rename=b;
                details=$"{type}   ·   {cell.x}, {cell.z}";
                if(sg.StorageGroup!=null) details+="   ·   "+sg.StorageGroup.RenamableLabel;
            }
            rows.Add(new Row {Slot=slot,Name=label,Details=details,Keywords=label+" "+details,Rename=rename});
        }
        rows.Sort((a,b)=>string.Compare(a.Name,b.Name,StringComparison.CurrentCultureIgnoreCase));
        Filter();
    }

    private void Filter()
    {
        visible.Clear();
        string needle=query.Trim();
        foreach(var row in rows)
            if (needle.Length==0 || row.Keywords.IndexOf(needle,StringComparison.CurrentCultureIgnoreCase)>=0)
                visible.Add(row);
        scroll=Vector2.zero;
    }

    private ISlotGroup Selected => counting?bill.GetIncludeSlotGroup():bill.GetSlotGroup();

    public override void DoWindowContents(Rect rect)
    {
        var oldFont=Text.Font;
        var color=GUI.color;
        try
        {
            float w=rect.width;
            Text.Font=GameFont.Medium;
            Widgets.Label(new Rect(0,0,w-36,34),(counting?"HSKBS_Count":"HSKBS_Deliver").Translate());
            Text.Font=GameFont.Small;
            Widgets.Label(new Rect(0,38,w-100,26),bill.LabelCap.ToString().Truncate(w-104));
            Widgets.Label(new Rect(w-85,38,85,26),$"{visible.Count} / {rows.Count}");
            GUI.SetNextControlName("HSKBSFind");
            string next=Widgets.TextField(new Rect(0,69,w-40,32),query);
            if(focus){GUI.FocusControl("HSKBSFind");focus=false;}
            if(Widgets.ButtonText(new Rect(w-34,69,34,32),"×")){next="";focus=true;}
            if(next!=query){query=next;Filter();}
            if(query.Length==0)
            {
                GUI.color=Color.gray;
                Widgets.Label(new Rect(10,73,w-56,26),"HSKBS_Search".Translate());
                GUI.color=color;
            }
            if(counting)
            {
                if(Widgets.ButtonText(new Rect(0,111,w,32),"IncludeFromAll".Translate()))
                {bill.SetIncludeGroup(null);Close();return;}
            }
            else
            {
                float width=(w+6)/Math.Max(1,modes.Count);
                for(int i=0;i<modes.Count;i++)
                    if(Widgets.ButtonText(new Rect(i*width,111,width-6,32),modes[i].LabelCap))
                    {bill.SetStoreMode(modes[i]);Close();return;}
            }
            var outer=new Rect(0,154,w,rect.height-154);
            if(visible.Count==0){ Widgets.Label(outer,"HSKBS_Empty".Translate());return; }
            var view=new Rect(0,0,w-18,visible.Count*RowHeight);
            Widgets.BeginScrollView(outer,ref scroll,view);
            try
            {
                int first=Math.Max(0,(int)(scroll.y/RowHeight));
                for(int i=first;i<visible.Count && i*RowHeight<scroll.y+outer.height;i++)
                {
                    Row row=visible[i];
                    var line=new Rect(0,i*RowHeight,view.width,RowHeight-2);
                    if(row.Slot==Selected) Widgets.DrawBoxSolid(line,new Color(.16f,.34f,.39f));
                    else if((i&1)==0) Widgets.DrawLightHighlight(line);
                    var button=line;
                    if(row.Rename!=null)
                    {
                        button.width-=40;
                        var edit=new Rect(line.xMax-34,line.y+11,26,26);
                        TooltipHandler.TipRegion(edit,"HSKBS_Rename".Translate());
                        if(Widgets.ButtonImage(edit,TexButton.Rename))
                            Find.WindowStack.Add(new StorageName(row.Rename,Refresh));
                    }
                    Widgets.DrawHighlightIfMouseover(button);
                    Widgets.Label(new Rect(10,line.y+2,button.width-14,24),row.Name.Truncate(button.width-16));
                    Text.Font=GameFont.Tiny;
                    GUI.color=new Color(.73f,.81f,.86f);
                    Widgets.Label(new Rect(10,line.y+25,button.width-14,22),row.Details.Truncate(button.width-16));
                    GUI.color=color;
                    Text.Font=GameFont.Small;
                    if(!Widgets.ButtonInvisible(button)) continue;
                    if(!BillStorage.Choices(bill,counting).Contains(row.Slot)) { Refresh();return; }
                    BillStorage.Select(bill,counting,row.Slot);
                    Close();
                    return;
                }
            }
            finally {Widgets.EndScrollView();}
        }
        finally {Text.Font=oldFont;GUI.color=color;}
    }
}
