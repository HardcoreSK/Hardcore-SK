using System;
using System.IO;
using Verse.AI;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Verse;

namespace HskLocal;

// The compressor uses 16-bit IDs for terrain and compressible objects. Vanilla sorts
// all names together. A newly added "Bullet_9AP" would otherwise take SolidOreTin's ID.
public sealed class Integration : Mod
{
    public Integration(ModContentPack content) : base(content)
    {
        DlcLanguage.Install();
        if (ModsConfig.IsActive("kebabebak.hsk.kebab.limits"))
            HaulGuard.Install();
        if (ModsConfig.IsActive("sonsalt.hsk.tacticalai") &&
            ModsConfig.IsActive("carbineaction.ancienturbanruins.hsk"))
        {
            folder = content.RootDir;
            RetiredFaction.Install(folder);
            if (ModsConfig.BiotechActive && ModsConfig.IdeologyActive)
                Biotech.Install(folder);
            new Harmony("hsk.custom.jobs").Patch(
                AccessTools.Method(typeof(ThinkTreeDef), "TryGetThinkNodeWithSaveKey"),
                prefix:new HarmonyMethod(typeof(Integration), nameof(MigrateJob)));
        }
        new Harmony("hsk.custom.saveids").Patch(
            AccessTools.Method(typeof(ShortHashGiver), "GiveAllShortHashes"),
            postfix:new HarmonyMethod(typeof(Integration), nameof(ReserveExisting)));
    }

    // 1.7 job keys are global and order-dependent. Two new sets of duties
    // move old keys, occasionally onto another job. Only migrate the known
    // original load order, only on loading, and verify both key and type.
    private static string folder;
    private static List<string> lastHeader;
    private static bool legacy;
    private static Dictionary<(string,int),(int,string)> jobs;
    private static void MigrateJob(ThinkTreeDef __instance, ref int key)
    {
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        var ids = ScribeMetaHeaderUtility.loadedModIdsList;
        if (ids == null) return;
        if (!ReferenceEquals(ids, lastHeader))
        {
            lastHeader = ids;
            legacy = ids.Where(x => x != "local.check.hski").SequenceEqual(
                File.ReadAllLines(Path.Combine(folder, "Source", "PreviousMods.txt")),
                StringComparer.OrdinalIgnoreCase);
            Biotech.CheckHeader(ids);
        }
        if (Biotech.MigrateJob(__instance,ref key)) return;
        if (!legacy)
        {
            RetiredFaction.Remap(__instance,ids,ref key);
            return;
        }
        if (jobs == null)
        {
            jobs = new Dictionary<(string,int),(int,string)>();
            foreach (string row in File.ReadLines(Path.Combine(folder, "Source", "JobKeys.tsv")))
            {
                string[] fields = row.Split('\t');
                jobs.Add((fields[0],int.Parse(fields[1])),(int.Parse(fields[2]),fields[3]));
            }
        }
        if (jobs.TryGetValue((__instance.defName,key),out var target))
        {
            int mapped=target.Item1;
            RetiredFaction.Remap(__instance,ids,ref mapped);
            if (__instance.thinkRoot.ThisAndChildrenRecursive.Any(n =>
                n.UniqueSaveKey == mapped && n.GetType().FullName == target.Item2))
                key = mapped;
        }
        else RetiredFaction.Remap(__instance,ids,ref key);
    }

    private static void ReserveExisting()
    {
        Reserve<ThingDef>();
        Reserve<TerrainDef>();
    }

    private static int Group(Def def)
    {
        // Defer all additional defs, including CE and generated blueprints.
        if (Biotech.IsNew(def)) return 4;
        string id = def.modContentPack?.PackageId?.ToLowerInvariant();
        if (id == "sonsalt.hsk.tacticalai") return 1;
        if (id == "vanillaexpanded.outposts" || id == "sonsalt.hsk.outposts") return 2;
        if (id == "carbineaction.ancienturbanruins.hsk" ||
            (id == "orion.hospitality" && def.defName == "AM_AncientBedGuest")) return 3;
        return 0;
    }

    private static void Reserve<T>() where T : Def, new()
    {
        List<T> defs = DefDatabase<T>.AllDefs.ToList();
        if (!defs.Any(d => Group(d) != 0)) return;
        // Match Verse's stable ordering and collision resolution inside each group.
        defs.SortBy(d => d.defName);
        var used = new HashSet<ushort>();
        var next = new List<KeyValuePair<T,ushort>>(defs.Count);
        foreach (var def in defs.OrderBy(d => Group(d)))
        {
            ushort id = unchecked((ushort)(GenText.StableStringHash(def.defName) % 65535));
            while (id == 0 || !used.Add(id)) id = unchecked((ushort)(id+1));
            next.Add(new KeyValuePair<T,ushort>(def,id));
        }
        var index = (Dictionary<ushort,T>)AccessTools.Field(typeof(DefDatabase<T>), "defsByShortHash").GetValue(null);
        int changed = next.Count(k => k.Key.shortHash != k.Value);
        if (changed == 0) return;
        foreach (var pair in next) pair.Key.shortHash = pair.Value;
        index.Clear();
        DefDatabase<T>.InitializeShortHashDictionary();
        Log.Message($"[HSK integration] {typeof(T).Name}: {changed} IDs assigned in compatibility order.");
    }
}
