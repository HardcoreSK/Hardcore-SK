using System;
using System.Collections.Generic;

namespace HskLocal;

// Keep this independent of ModsConfig.*Active: those flags refer to the current
// running game, while the editor is selecting the *next* game.
internal static class DlcRules
{
    public static HashSet<string> Blocked(IEnumerable<string> activeIds)
    {
        var active = new HashSet<string>(activeIds, StringComparer.OrdinalIgnoreCase);
        bool royalty = active.Contains("ludeon.rimworld.royalty");
        bool ideology = active.Contains("ludeon.rimworld.ideology");
        bool biotech = active.Contains("ludeon.rimworld.biotech");
        bool anomaly = active.Contains("ludeon.rimworld.anomaly");
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!royalty)
            blocked.Add("hsk.local.royaltystyles");
        if (!ideology)
            blocked.UnionWith(new[] {
                "dimonsever000.ideologyvirtues", "hmc.pacas.evenmorecontent",
                "hsk.local.ideostyles", "hsk.local.ideologybalance",
                "tk421storm.psychologyresurrected"
            });
        if (!biotech)
            blocked.UnionWith(new[] {
                "hsk.local.cribs", "hsk.local.childapparel", "hsk.local.biotechstyles"
            });
        if (!anomaly)
            blocked.UnionWith(new[] { "hsk.local.anomalybalance", "hsk.local.anomalystyles" });

        // The local HAR pack integrates these races together: shared ammo,
        // Kurin plants, Anty recipes and the Kiiro assembly dispatcher.
        // HAR itself and Simple Ogre Race are independent of this bundle.
        if (!royalty || !ideology || !biotech || !anomaly)
            blocked.UnionWith(new[] {
                "solaris.ratkinracemod", "runnelatki.rabbieracemod", "roo.antyracemod",
                "seioch.kurin.har", "ancot.ancotlibrary", "ancot.kiirorace",
                "fartresh.ancot.kiirorace", "hsk.local.rabbiebridge", "hsk.local.harraces",
                "hsk.local.fieldkit", "hsk.local.ratkinbridge"
            });
        return blocked;
    }
}
