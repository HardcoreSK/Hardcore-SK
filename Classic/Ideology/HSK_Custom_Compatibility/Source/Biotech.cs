using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLocal;

// Keep the full helmet rule used by the Classic HAR addon. Use the same
// visibility check as headgear so bare portraits still show the ears.
public sealed class OrassanEarWorker : PawnRenderNodeWorker
{
    public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
    {
        if (!base.CanDrawNow(node,parms)) return false;
        if (parms.pawn.def.defName != "Alien_Orassan" ||
            !PawnRenderNodeWorker_Apparel_Head.HeadgearVisible(parms)) return true;
        var apparel = parms.pawn.apparel?.WornApparel;
        if (apparel != null)
            foreach (var item in apparel)
                if (item.def.apparel.bodyPartGroups.Contains(BodyPartGroupDefOf.FullHead)) return false;
        return true;
    }
}

// Reference tables are specific to the installed 1.7 Ideology profile.
internal static class Biotech
{
    private static HashSet<string> newDefs;
    private static string[] previousMods;
    private static string keysFile;
    private static bool oldSave;
    private static Dictionary<(string,int),(int,string)> keys;

    internal static void Install(string folder)
    {
        var source = Path.Combine(folder,"Source");
        newDefs = new HashSet<string>(File.ReadLines(Path.Combine(source,"BiotechNew.txt")), StringComparer.Ordinal);
        previousMods = File.ReadAllLines(Path.Combine(source,"PreBiotechMods.txt"));
        keysFile = Path.Combine(source,"BiotechKeys.tsv");
        var harmony = new Harmony("hsk.custom.biotech");
        harmony.Patch(AccessTools.Method(typeof(DynamicPawnRenderNodeSetup_Genes),"GetDynamicNodes"),
            postfix:new HarmonyMethod(typeof(Biotech),nameof(LegacyEars)));
        harmony.Patch(AccessTools.Method("SK.Patch_ScribeLoader_TailboneSaveMigration:ShouldMigrate"),
            postfix:new HarmonyMethod(typeof(Biotech),nameof(BodyParts)));
    }

    internal static bool IsNew(Def def) => newDefs?.Contains(def.defName) == true;

    private static bool IsPrevious(IEnumerable<string> ids) => previousMods != null &&
        ids.Where(x => x != "local.check.hski").SequenceEqual(previousMods, StringComparer.OrdinalIgnoreCase);

    internal static void CheckHeader(List<string> ids) => oldSave = IsPrevious(ids);

    internal static bool MigrateJob(ThinkTreeDef tree, ref int key)
    {
        if (!oldSave) return false;
        if (keys == null)
        {
            keys = new Dictionary<(string,int),(int,string)>();
            foreach (var row in File.ReadLines(keysFile))
            {
                var f = row.Split('\t');
                keys.Add((f[0],int.Parse(f[1])),(int.Parse(f[2]),f[3]));
            }
        }
        if (keys.TryGetValue((tree.defName,key),out var target) &&
            tree.thinkRoot.ThisAndChildrenRecursive.Any(n =>
                n.UniqueSaveKey == target.Item1 && n.GetType().FullName == target.Item2))
            key = target.Item1;
        return true;
    }

    // Old Orassans have an empty gene tracker. Reuse the gene's draw nodes only:
    // no new heritable traits, capacity or beauty bonuses. Never duplicate a gene.
    private static void LegacyEars(Pawn pawn, PawnRenderTree tree,
        ref IEnumerable<(PawnRenderNode,PawnRenderNode)> __result)
    {
        if (pawn.def.defName != "Alien_Orassan" || pawn.genes?.GenesListForReading.Count != 0) return;
        var ears = DefDatabase<GeneDef>.GetNamedSilentFail("Ears_Orassan");
        if (ears?.RenderNodeProperties == null) return;
        __result = WithEars(__result,pawn,tree,ears);
    }

    private static IEnumerable<(PawnRenderNode,PawnRenderNode)> WithEars(
        IEnumerable<(PawnRenderNode,PawnRenderNode)> original,Pawn pawn,PawnRenderTree tree,GeneDef ears)
    {
        foreach (var node in original) yield return node;
        foreach (var props in ears.RenderNodeProperties)
            if (tree.ShouldAddNodeToTree(props))
                yield return (new PawnRenderNode_AttachmentHead(pawn,props,tree),null);
    }

    // Extend the built-in HSK migration decision beyond its date cutoff for this
    // exact profile. Keep the existing layout checks and single in-memory pass.
    private static void BodyParts(string filePath, XmlNode root, ref bool __result)
    {
        if (root?.Name != "savegame" || root["game"] == null ||
            !string.Equals(Path.GetExtension(filePath),".rws",StringComparison.OrdinalIgnoreCase)) return;
        var ids = root.SelectNodes("meta/modIds/li").Cast<XmlNode>().Select(n=>n.InnerText).ToArray();
        if (ids.Contains("ludeon.rimworld.biotech",StringComparer.OrdinalIgnoreCase))
            __result = false;
        else if (IsPrevious(ids))
            __result = true;
    }
}
