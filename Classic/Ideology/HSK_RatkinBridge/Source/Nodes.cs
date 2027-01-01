using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NewRatkin.CombatExtended;

// 1.7 assigns job IDs in traversal order. The three prayer duties and the
// prisoner wheel insert nodes. Some old IDs still exist on other jobs with
// the same class. Match the entire old sequence before using any IDs.
[StaticConstructorOnStartup]
internal static class RatkinJobNodes
{
    private const string ProfileVersion = "1.7.5041 rev1065";
    private const string Race = "solaris.ratkinracemod";
    private const string Bridge = "hsk.local.ratkinbridge";
    private static readonly StringComparer Ids = StringComparer.OrdinalIgnoreCase;
    private static readonly string[] Prayer =
    {
        "Verse.AI.ThinkNode_Priority",
        "RimWorld.JobGiver_GotoTravelDestination",
        "NewRatkin.ThinkNode_ConditionalAtDutyRoom",
        "RimWorld.JobGiver_WanderInGatheringArea",
        "Verse.AI.ThinkNode_Priority",
        "NewRatkin.JobGiver_PrayDutySpectateRect",
        "Verse.AI.ThinkNode_Priority",
        "NewRatkin.JobGiver_GotoTravelInteractionCell",
        "NewRatkin.ThinkNode_ConditionalAtDutyInteractionCell",
        "NewRatkin.JobGiver_PrayerService"
    };
    private static readonly Dictionary<(string,int),int> Keys = new();
    private static readonly string[] Before;

    static RatkinJobNodes()
    {
        if (VersionControl.CurrentVersionStringWithRev != ProfileVersion) return;
        var mods = LoadedModManager.RunningModsListForReading;
        var bridge = mods.FirstOrDefault(m => Ids.Equals(m.PackageId, Bridge));
        if (bridge == null || !mods.Any(m => Ids.Equals(m.PackageId, Race))) return;
        var active = mods.Select(m => m.PackageId)
            .Where(id => !Ids.Equals(id, Race) && !Ids.Equals(id, Bridge)).ToArray();

        string path = Path.Combine(bridge.RootDir, "Data", "NodeKeys.tsv");
        try
        {
            Before = LoadKeys(path, active);
        }
        catch (Exception ex)
        {
            Keys.Clear();
            Log.Warning("[HSK Ratkin] Job migration disabled. " + ex.Message);
            return;
        }
        if (Before == null || Keys.Count == 0) return;
        var method = AccessTools.Method(typeof(ThinkTreeDef), nameof(ThinkTreeDef.TryGetThinkNodeWithSaveKey));
        var prefix = new HarmonyMethod(typeof(RatkinJobNodes), nameof(Remap))
        {
            after = new[] { "hsk.custom.jobs" }
        };
        new Harmony("hsk.ratkin.jobs").Patch(method, prefix: prefix);
        Log.Message($"[HSK Ratkin] Verified {Keys.Count} job key changes for {Before.Length} mods.");
    }

    private static void Remap(ThinkTreeDef __instance, ref int key)
    {
        if (key == -1 || Scribe.mode != LoadSaveMode.PostLoadInit ||
            ScribeMetaHeaderUtility.loadedGameVersion != ProfileVersion) return;
        var ids = ScribeMetaHeaderUtility.loadedModIdsList;
        if (ids == null || ids.Count != Before.Length || !ids.SequenceEqual(Before, Ids)) return;
        // A single lookup is intentional. A target key may itself be a legacy key.
        if (Keys.TryGetValue((__instance.defName, key), out int replacement)) key = replacement;
    }

    private static string[] LoadKeys(string path, string[] active)
    {
        string[] types = null;
        bool matched = false;
        foreach (string row in File.ReadLines(path))
        {
            var fields = row.Split('\t');
            if (fields[0] == "mods")
            {
                if (matched) break;
                matched = fields.Skip(1).SequenceEqual(active, Ids);
            }
            else if (fields[0] == "sameTrees")
            {
                // Only complete orders with an identical control export share a snapshot.
                matched |= fields.Skip(1).SequenceEqual(active, Ids);
            }
            else if (matched && fields[0] == "types")
                types = fields.Skip(1).ToArray();
            else if (matched)
            {
                var tree = DefDatabase<ThinkTreeDef>.GetNamedSilentFail(fields[0]);
                if (tree == null || types == null) throw new InvalidDataException(fields[0]);
                AddTree(tree, types, Convert.FromBase64String(fields[1]));
            }
        }
        return matched ? active : null;
    }

    private static void AddTree(ThinkTreeDef tree, string[] types, byte[] baseline)
    {
        var live = tree.thinkRoot.ThisAndChildrenRecursive.ToArray();
        if (live.Length * 6 == baseline.Length) return;
        var names = live.Select(node => node.GetType().FullName).ToArray();
        int offset = 0;
        var changed = new Dictionary<int,int>();
        for (int i = 0; i < live.Length; ++i)
        {
            if (names[i] == "NewRatkin.JobGiver_RunningWheelPrisoner") continue;
            if (names[i] == Prayer[0] && names.Skip(i).Take(Prayer.Length).SequenceEqual(Prayer))
            {
                i += Prayer.Length - 1;
                continue;
            }
            // Each snapshot row contains little-endian pairs (Int32 key, UInt16 type index).
            if (offset + 6 > baseline.Length ||
                names[i] != types[BitConverter.ToUInt16(baseline, offset + 4)])
                throw new InvalidDataException(tree.defName + " node " + i);
            int oldKey = BitConverter.ToInt32(baseline, offset);
            int key = live[i].UniqueSaveKey;
            if (oldKey != key) changed.Add(oldKey, key);
            offset += 6;
        }
        if (offset != baseline.Length) throw new InvalidDataException(tree.defName);
        foreach (var pair in changed) Keys.Add((tree.defName, pair.Key), pair.Value);
    }
}
