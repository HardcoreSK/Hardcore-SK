// Optional part of the isolated LogisticsLab probe. Excluded from the menu mod.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ArchitectSense;
using HarmonyLib;
using HSK.Logistics;
using RimWorld;
using Verse;

namespace HskLogisticsLab;

public partial class Trial
{
    void ProjectMenus()
    {
        if (Probe.mode != "menu" || !Probe.root.Contains(@"\HSK-Integration17\LogisticsLab\"))
            throw new Exception("Test menu in isolated lab only.");
        var show = AccessTools.Method(typeof(Designator_SubCategory), "ShowOptions");
        var owners = Harmony.GetPatchInfo(show)?.Owners;
        if (owners == null || !owners.Contains("hsk.logistics"))
            throw new Exception("Storage menu patch missing.");
        var expected = DefDatabase<FamilyDef>.AllDefsListForReading;
        var categories = DefDatabase<DesignationCategoryDef>.GetNamed("ASFstorage").AllResolvedDesignators
            .OfType<Designator_SubCategory>().Where(c => expected.Any(g=>g.category == c.def.defName)).ToList();
        bool before = DebugSettings.godMode;
        try
        {
            foreach (bool all in new[]{false,true})
            {
                DebugSettings.godMode=all;
                int total=0, reduced=0, families=0, variants=0;
                foreach(var category in categories)
                {
                    var untouched=category.SubDesignators.ToArray();
                    var input=category.ValidSubDesignators;
                    var orig=input.ToArray();
                    var output=Menu.Compact(input,category);
                    var expanded=new List<Designator_SubCategoryItem>();
                    total+=orig.Length;
                    reduced+=output.Count;
                    foreach(var item in output)
                    {
                        if(item is not Variants series){expanded.Add(item);continue;}
                        var opts=series.Options();
                        if(opts.Count!=series.Members.Count || opts.Any(o=>o.Disabled))
                            throw new Exception("Invalid choices in "+series.Label);
                        expanded.AddRange(series.Members);
                        ++families;
                        variants+=series.Members.Count;
                        S("OPTIONS "+series.Label+" "+string.Join("|",opts.Select(o=>o.Label)));
                        var partial=orig.Where(d=>d!=series.Members[0]).ToList();
                        if(Menu.Compact(partial,category).OfType<Variants>()
                            .Any(v=>v.Members.Any(d=>series.Members.Contains(d))))
                            throw new Exception("Partial series should remain ungrouped.");
                    }
                    if(!input.SequenceEqual(orig)||!untouched.SequenceEqual(category.SubDesignators)
                        || expanded.Count!=orig.Length || !expanded.ToHashSet().SetEquals(orig))
                        throw new Exception("Lost or substituted entry "+category.def.defName);
                    S($"FOLD {category.def.defName} all={all} {orig.Length}->{output.Count} full={untouched.Length}");
                    if(input.Count==0)continue;
                    // Exercise the real transpiler, not just its pure projection.
                    show.Invoke(category,null);
                    var win=Find.WindowStack.Windows.Last(w=>w.GetType().FullName=="ArchitectSense.FloatMenu_SubCategory");
                    try
                    {
                        var rows=(IList)AccessTools.Field(win.GetType(),"_options").GetValue(win);
                        if(rows.Count!=output.Count)throw new Exception("Menu row count "+category.def.defName);
                        for(int i=0;i<rows.Count;i++)
                        {
                            object row=rows[i];
                            var button=(Designator_SubCategoryItem)AccessTools.Field(row.GetType(),"gizmo").GetValue(row);
                            if(button.PlacingDef!=output[i].PlacingDef || button.Label!=output[i].Label)
                                throw new Exception("Menu mismatch "+category.def.defName);
                        }
                    }
                    finally{ Find.WindowStack.TryRemove(win,false); }
                }
                S($"FOLDTOTAL all={all} groups={categories.Count} rows={total}->{reduced} families={families} variants={variants}");
                if(all && (families!=9||variants!=25||total-reduced!=16||categories.Count!=7))
                    throw new Exception("Missing full-menu families");
            }
        }
        finally{DebugSettings.godMode=before;}
        CheckStorageProfiles();
    }

    void CheckStorageProfiles()
    {
        ThingDef Storage(string id, int capacity, string tech)
        {
            var d = ThingDef.Named(id);
            if (d.building.maxItemsInCell != capacity ||
                !d.researchPrerequisites.Any(p => p.defName == tech))
                throw new Exception("Capacity or prerequisites differ for " + id);
            return d;
        }
        var wood = Storage("JDS_1ResourcesCrate", 10, "Storage_B4");
        var seed = Storage("HSKLab_SeedBox", 16, "Storage_B3");
        var cart = Storage("JDSwheelbarrow", 8, "Storage_B2");
        var skip = Storage("SK_DeepStorage_Skip", 12, "Storage_C2");
        var ordinary = Storage("JDS_Wooden_Crate_B", 10, "Storage_B3");
        Storage("IndustrialChest", 10, "Storage_C4");
        Storage("ClutterLockerA", 12, "Storage_C4");
        var defaults = skip.building.defaultStorageSettings.filter.AllowedThingDefs.ToHashSet();
        var stone = new[]{"StoneChunks","StoneBlocks"}.SelectMany(id =>
            DefDatabase<ThingCategoryDef>.GetNamed(id).DescendantThingDefs).ToHashSet();
        var raw = ThingDef.Named("RawPotatoes");
        if (!defaults.SetEquals(stone) || defaults.Contains(raw) ||
            !skip.building.fixedStorageSettings.filter.Allows(raw) ||
            !skip.building.fixedStorageSettings.filter.Allows(ThingDef.Named("ChunkSlagSteel")))
            throw new Exception("New skip defaults must be stone-only without restricting the fixed filter");
        var profiles = DefDatabase<ThingDef>.AllDefsListForReading.Where(StorageProfiles.HasProfile).ToList();
        if (profiles.Count != 58 || StorageProfiles.HasProfile(ordinary) || StorageProfiles.HasProfile(skip) ||
            !StorageProfiles.IsSpecialized(cart, ThingDef.Named("ChunkGranite")) ||
            !StorageProfiles.IsSpecialized(wood, ThingDef.Named("IronWoodLogHMC")) ||
            !StorageProfiles.IsSpecialized(seed, ThingDef.Named("Seed_Potato")) ||
            StorageProfiles.IsSpecialized(seed, raw) || StorageProfiles.IsSpecialized(seed, ThingDef.Named("Hay")))
            throw new Exception("Wrong storage specialization");
        S($"PROFILES {profiles.Count} fixed roles, 7 tech/capacity checks, ironwood accepted, skip defaults {defaults.Count} stone types, mixed allowed");
    }
}
