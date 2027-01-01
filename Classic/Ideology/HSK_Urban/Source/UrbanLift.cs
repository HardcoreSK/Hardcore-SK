using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

// MapEntrance.GetOtherMap() creates a floor and must never be used to inspect one.
// Work only on player-built large lifts. Adventure exits and combat damage keep
// their AUR behavior. No map caches, saved state or recurring scans.
[StaticConstructorOnStartup]
internal static class UrbanLift
{
    private static readonly ThingDef Lift = DefDatabase<ThingDef>.GetNamed("AM_Entrance_LargeElevator");
    private static readonly FieldInfo FloorField = AccessTools.Field(Lift.thingClass, "customMap");

    static UrbanLift()
    {
        var fill = AccessTools.TypeByName("AncientMarket_Libraray.CompFillPortal");
        var h = new Harmony("hsk.custom.urban.lift");
        h.Patch(AccessTools.Method(Lift.thingClass, nameof(Thing.GetGizmos)),
            postfix: new HarmonyMethod(typeof(UrbanLift), nameof(Controls)));
        h.Patch(AccessTools.Method(typeof(Building), nameof(Building.DeconstructibleBy)),
            postfix: new HarmonyMethod(typeof(UrbanLift), nameof(CheckRemoval)));
        h.Patch(AccessTools.Method(fill, nameof(ThingComp.CompGetGizmosExtra)),
            postfix: new HarmonyMethod(typeof(UrbanLift), nameof(FillCommands)));
        h.Patch(AccessTools.Method(fill, "Fill"),
            prefix: new HarmonyMethod(typeof(UrbanLift), nameof(CheckFill)));
    }

    private static Map Existing(Thing t) =>
        t.def == Lift && FloorField.GetValue(t) is Map m && !m.Disposed ? m : null;

    // Include carried colonists, animals, prisoners and Vehicle Framework pawns.
    private static bool Occupied(Map m)
    {
        if (m == null || m.Disposed) return false;
        foreach (var p in m.mapPawns.AllPawns)
            if (p.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer) return true;
        foreach (var child in m.ChildPocketMaps)
            if (Occupied(child)) return true;
        return false;
    }

    // The vanilla deconstruction job also checks this predicate during work.
    private static void CheckRemoval(Building __instance, ref AcceptanceReport __result)
    {
        if (__instance.def == Lift && __result.Accepted && Occupied(Existing(__instance)))
            __result = "HSK_UrbanEvacuate".Translate();
    }

    private static bool CheckFill(ThingComp __instance, ref bool ___planFill)
    {
        if (!Occupied(Existing(__instance.parent))) return true;
        ___planFill = false;
        Messages.Message("HSK_UrbanEvacuate".Translate(), __instance.parent, MessageTypeDefOf.RejectInput, false);
        return false;
    }

    private static IEnumerable<Gizmo> FillCommands(IEnumerable<Gizmo> __result, ThingComp __instance, bool ___planFill)
    {
        if (__instance.parent.def != Lift) return __result;
        return Localize(__result, __instance.parent, ___planFill);
    }

    private static IEnumerable<Gizmo> Localize(IEnumerable<Gizmo> commands, Thing parent, bool cancel)
    {
        foreach (var item in commands)
        {
            if (item is Command_Action cmd)
            {
                cmd.defaultLabel = (cancel ? "HSK_UrbanCancel" : "HSK_UrbanFill").Translate();
                cmd.defaultDesc = (cancel ? "HSK_UrbanCancelDesc" : "HSK_UrbanLoss").Translate();
                if (!cancel)
                {
                    var toggle = cmd.action;
                    cmd.action = () =>
                    {
                        if (Occupied(Existing(parent)))
                            Messages.Message("HSK_UrbanEvacuate".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        else
                            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("HSK_UrbanLoss".Translate(),
                                () => { if (parent.Spawned && !Occupied(Existing(parent))) toggle(); }, true));
                    };
                }
            }
            yield return item;
        }
    }

    private static IEnumerable<Gizmo> Controls(IEnumerable<Gizmo> __result, Thing __instance) =>
        __instance.def == Lift ? AppendReport(__result, __instance) : __result;

    private static IEnumerable<Gizmo> AppendReport(IEnumerable<Gizmo> commands, Thing entrance)
    {
        foreach (var item in commands) yield return item;
        yield return new Command_Action {
            defaultLabel = "HSK_UrbanInspect".Translate(),
            defaultDesc = "HSK_UrbanInspectDesc".Translate(),
            icon = TexButton.Info,
            action = () => Find.WindowStack.Add(new Dialog_MessageBox(Report(entrance),
                title: "HSK_UrbanInspect".Translate()))
        };
    }

    internal static string Report(Thing entrance)
    {
        var m = Existing(entrance);
        var text = new StringBuilder();
        if (m == null) text.AppendLine("HSK_UrbanUnopened".Translate());
        else
        {
            int allies = 0, threats = 0, fires = 0;
            foreach (var p in m.mapPawns.AllPawnsSpawned)
            {
                if (p.Faction == Faction.OfPlayer || p.HostFaction == Faction.OfPlayer) allies++;
                else if (p.HostileTo(Faction.OfPlayer) && !p.Downed && !p.Fogged()) threats++;
            }
            foreach (var fire in m.listerThings.ThingsOfDef(ThingDefOf.Fire))
                if (!fire.Fogged()) fires++;
            text.AppendLine("HSK_UrbanOccupants".Translate(allies, threats, fires));
            foreach (var t in m.listerThings.AllThings)
                if (t is PocketMapExit)
                {
                    text.AppendLine("HSK_UrbanTemp".Translate(t.AmbientTemperature.ToStringTemperature()));
                    break;
                }
            int networks = 0;
            foreach (var net in m.powerNetManager.AllNetsListForReading)
            {
                if (net.powerComps.Count == 0 && net.batteryComps.Count == 0) continue;
                float watts = 0;
                foreach (var p in net.powerComps) if (p.PowerOn) watts += p.PowerOutput;
                text.AppendLine("HSK_UrbanPower".Translate(++networks, (int)watts, (int)net.CurrentStoredEnergy()));
            }
            if (networks == 0) text.AppendLine("HSK_UrbanNoGrid".Translate());
        }
        text.AppendLine().AppendLine("HSK_UrbanAdvice".Translate());
        return text.AppendLine().Append("HSK_UrbanLoss".Translate()).ToString();
    }
}
