using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Verse;

namespace HskRaces;

// The HSK compressor assigned groups 0-4 and Ratkin owns group 5. Append
// new packages only. Generated recipes/blueprints can belong to another mod.
public sealed class RaceBridge : Mod
{
    internal static string DataPath;
    private static readonly HashSet<string> Packages = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Generated = new(StringComparer.Ordinal);

    public RaceBridge(ModContentPack content) : base(content)
    {
        DataPath = Path.Combine(content.RootDir, "Data");
        Packages.UnionWith(File.ReadLines(Path.Combine(DataPath, "Packages.txt")));
        var generated = Path.Combine(DataPath, "Generated.txt");
        if (File.Exists(generated)) Generated.UnionWith(File.ReadLines(generated));
        var group = AccessTools.Method("HskLocal.Integration:Group", new[] { typeof(Def) });
        if (group == null) throw new InvalidOperationException("HSK 1.7 integration required");
        var harmony = new Harmony("hsk.local.harraces");
        Production.Install(harmony);
        harmony.Patch(group,
            postfix: new HarmonyMethod(typeof(RaceBridge), nameof(Reserve)));
        harmony.Patch(AccessTools.Method(typeof(ShortHashGiver), "GiveAllShortHashes"),
            postfix: new HarmonyMethod(typeof(RaceBridge), nameof(ReserveGuestCrib))
            {
                after = new[] { "hsk.custom.saveids" }
            });
    }

    private static void Reserve(Def __0, ref int __result)
    {
        if ((__0 is ThingDef || __0 is TerrainDef) &&
            (Packages.Contains(__0.modContentPack?.PackageId) || Generated.Contains(__0.defName)))
            __result = 6;
    }

    // Hospitality creates the guest crib after GiveAllShortHashes. Keep its old
    // slot free between the HSK pass and Hospitality's call to GiveShortHash.
    private static void ReserveGuestCrib()
    {
        const ushort guestId = 12894;
        if (!ModsConfig.IsActive("orion.hospitality") ||
            !ModsConfig.IsActive("hsk.local.cribs")) return;
        var blueprint = DefDatabase<ThingDef>.GetNamedSilentFail("Blueprint_LSK_RB_Printer");
        if (blueprint?.shortHash != guestId || !Packages.Contains(blueprint.modContentPack?.PackageId) ||
            DefDatabase<ThingDef>.GetNamedSilentFail("HSK_Crib_CryoGuest") != null) return;
        var index = (Dictionary<ushort, ThingDef>)AccessTools.Field(typeof(DefDatabase<ThingDef>),
            "defsByShortHash").GetValue(null);
        var used = ((Dictionary<Type, HashSet<ushort>>)AccessTools.Field(typeof(ShortHashGiver),
            "takenHashesPerDeftype").GetValue(null))[typeof(ThingDef)];
        if (!index.TryGetValue(guestId, out var owner) || owner != blueprint) return;
        ushort next = guestId + 1;
        while (next != guestId && (next == 0 || used.Contains(next) || index.ContainsKey(next)))
            next = unchecked((ushort)(next + 1));
        if (next == guestId) throw new InvalidOperationException("No available ThingDef IDs");
        index.Remove(guestId);
        used.Remove(guestId);
        blueprint.shortHash = next;
        index.Add(next, blueprint);
        used.Add(next);
    }
}
