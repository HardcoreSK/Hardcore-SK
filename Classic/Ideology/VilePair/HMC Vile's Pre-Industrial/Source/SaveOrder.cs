using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace HskVile;

// Assign new IDs only after the existing Classic/Ideology/Biotech layers.
// No replacement of Verse's hash database, save data or the shared HSK DLL.
public sealed class SaveOrder : Mod
{
    static HashSet<string> added;
    public SaveOrder(ModContentPack mod) : base(mod)
    {
        if (!ModsConfig.IsActive("hsk.custom.integration17")) return;
        var integration = AccessTools.TypeByName("HskLocal.Integration");
        var group = integration == null ? null : AccessTools.Method(integration, "Group", new[] { typeof(Def) });
        if (group == null || group.ReturnType != typeof(int))
        {
            Log.Error("[Vile HSK] Cannot extend the local save-ID order. Check HSKLoadOrder.dll before loading an older save.");
            return;
        }
        added = new HashSet<string>(File.ReadLines(Path.Combine(mod.RootDir, "Source", "NewThings.txt")), StringComparer.Ordinal);
        new Harmony("hsk.vile.saveorder").Patch(group, postfix: new HarmonyMethod(typeof(SaveOrder),nameof(Defer)));
        Log.Message($"[Vile HSK] Save compatibility order active ({added.Count} new definitions).");
    }

    static void Defer(Def __0, ref int __result)
    {
        if (__result == 0 && __0 is ThingDef && added.Contains(__0.defName)) __result = 5;
    }
}
