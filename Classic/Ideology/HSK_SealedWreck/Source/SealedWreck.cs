using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal.SealedWreck;

// Only the existing MysteriousTransmission IncidentDef uses this worker.
// No hidden cargo, quest, timer, carrier, new ThingDef or per-tick map scan.
public sealed class CargoIncident : IncidentWorker
{
    const int Delay = 700;

    // ThingMaker's initialization for these three non-stuff defs, with an
    // event-local flight type. Do not change any shared ThingDef.thingClass.
    static void Drop(SK.SkyfallerFlying flight, string defName, IntVec3 cell, Map map)
    {
        flight.def = ThingDef.Named(defName);
        flight.PostMake();
        flight.PostPostMake();
        GenSpawn.Spawn(flight, cell, map);
        flight.ticksToImpact += Delay;
    }

    static bool Clear(Map map, IntVec3 cell, int buffer)
    {
        if (!cell.InBounds(map) || cell.CloseToEdge(map, buffer + 1) ||
            !cell.Standable(map) || cell.Fogged(map) || cell.Roofed(map) ||
            cell.GetTerrain(map).HasTag("Water") || cell.GetEdifice(map) != null)
            return false;
        foreach (var c in GenRadial.RadialCellsAround(cell, buffer, true))
        {
            if (map.areaManager.Home[c] || c.Roofed(map) || c.GetFirstPawn(map) != null ||
                c.GetEdifice(map)?.Faction == Faction.OfPlayer) return false;
        }
        return true;
    }

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        if (parms.target is not Map map) return false;
        // Match the two cargo pods and scattered wreckage of SK's ShipCrash.
        // Never call ShipCrash itself: it generates dead crew and sometimes a ship.
        if (!CellFinderLoose.TryGetRandomCellWith(c => Clear(map, c, 8), map, 1000, out var first) ||
            !CellFinder.TryFindRandomCellNear(first, map, 10, c =>
                c.DistanceToSquared(first) >= 36 && Clear(map, c, 8), out var second, 250)) return false;

        var pods = new[] { first, second };
        int marked = Rand.Range(0, pods.Length);
        for (int i = 0; i < pods.Length; i++)
        {
            // Core_SK creates an empty transporter and fills it with the usual random loot.
            var flight = new CargoFlight();
            if (i == marked) Hidden.Mark(flight);
            Drop(flight, "DropPodFlying", pods[i], map);
        }

        int debris = Rand.RangeInclusive(8, 15);
        int meteors = Rand.RangeInclusive(2, 5);
        var used = new HashSet<IntVec3>(pods);
        for (int i = 0; i < debris + meteors; ++i)
        {
            if (!CellFinder.TryFindRandomCellNear(first, map, 15, c =>
                !used.Contains(c) && c.DistanceToSquared(first) > 25 &&
                c.DistanceToSquared(second) > 25 && Clear(map, c, 6), out var spot, 40)) continue;
            used.Add(spot);
            if (i < debris) Drop(new DebrisFlight(), "DebrisFlying", spot, map);
            else Drop(new MeteorFlight(), "MeteoriteFlying", spot, map);
        }

        Find.LetterStack.ReceiveLetter("LetterLabelCargoPodCrash".Translate(),
            "CargoPodCrash".Translate(), LetterDefOf.PositiveEvent, new TargetInfo(first, map));
        Find.TickManager.slower.SignalForceNormalSpeedShort();
        return true;
    }
}

// Only these transient objects skip the two Bomb explosions in SK.Impact.
// Leave the flight graphics, sounds, ticks and loot setup to the base classes.
public sealed class CargoFlight : SK.DropPodFlying
{
    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        // A new impactResultThing is created even on an in-flight reload.
        if (Hidden.Marked(this) && impactResultThing?.def.defName == "DropPodLanded")
            Hidden.Mark(impactResultThing);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Hidden.Expose(this);
    }

    protected override void Tick()
    {
        if (ticksToImpact > 1) base.Tick();
        else Landing.TouchDown(this);
    }
}

public sealed class DebrisFlight : SK.DebrisFlying
{
    protected override void Tick()
    {
        if (ticksToImpact > 1) base.Tick();
        else Landing.TouchDown(this);
    }
}

public sealed class MeteorFlight : SK.SkyfallerFlying
{
    protected override void Tick()
    {
        if (ticksToImpact > 1) base.Tick();
        else Landing.TouchDown(this);
    }
}

internal static class Landing
{
    internal static void TouchDown(SK.SkyfallerFlying flight)
    {
        var map = flight.Map;
        var result = flight.impactResultThing;
        var craterDef = ThingDef.Named("Crater");
        // A pawn can move under a pod or finish a wall during its flight.
        // Never displace a pawn, another building, plants or someone's items.
        foreach (var cell in GenRadial.RadialCellsAround(flight.Position, 8, true))
        {
            if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) || cell.Roofed(map) ||
                cell.GetTerrain(map).HasTag("Water") || cell.GetEdifice(map) != null ||
                cell.GetFirstPawn(map) != null || map.areaManager.Home[cell] ||
                GenSpawn.WouldWipeAnythingWith(cell, Rot4.North, craterDef, map, _ => true) ||
                (result != null && GenSpawn.WouldWipeAnythingWith(cell, flight.Rotation, result.def, map, _ => true)))
                continue;
            var loc = cell.ToVector3Shifted();
            FleckMaker.ThrowDustPuff(loc, map, 1.2f);
            FleckMaker.ThrowLightningGlow(loc, map, 1f);
            FleckMaker.ThrowSmoke(loc, map, 0.25f);
            var crater = (SK.Crater)ThingMaker.MakeThing(craterDef);
            crater.impactRadius = 2f * flight.Graphic.drawSize.x;
            GenSpawn.Spawn(crater, cell, map);
            if (result != null) GenSpawn.Spawn(result, cell, map, flight.Rotation);
            flight.Destroy();
            return;
        }
        // A completely obstructed impact area is a dud, never a forced wipe.
        result?.Destroy();
        flight.Destroy();
    }
}

[StaticConstructorOnStartup]
internal static class Hidden
{
    // Object identity, never map coordinates or a recycled thing ID. A cancelled
    // order cannot authorize a different order on the very same wreck.
    static readonly ConditionalWeakTable<Thing, object> sealedPods = new();
    static readonly ConditionalWeakTable<Designation, object> openings = new();

    static Hidden()
    {
        var rare = DefDatabase<IncidentDef>.GetNamed("MysteriousTransmission");
        if (rare.workerClass != typeof(CargoIncident)) return;
        // Tales and incident previews must use the active language's ordinary label.
        rare.label = DefDatabase<IncidentDef>.GetNamed("ResourcePodCrash").label;
        new Harmony("hsk.local.sealedwreck").PatchAll(typeof(Hidden).Assembly);
    }

    internal static bool Marked(Thing t) => t != null && sealedPods.TryGetValue(t, out _);
    internal static void Mark(Thing t) => sealedPods.GetOrCreateValue(t);
    internal static bool Manual(Designation d) => d != null && openings.TryGetValue(d, out _);
    internal static void Request(Designation d) => openings.GetOrCreateValue(d);
    internal static bool Consume(Thing t) => sealedPods.Remove(t);

    internal static void Expose(Thing pod)
    {
        bool value = Marked(pod);
        if (Scribe.mode == LoadSaveMode.LoadingVars || (Scribe.mode == LoadSaveMode.Saving && value))
        {
            Scribe_Values.Look(ref value, "hskSealedWreck", false);
            if (value) Mark(pod);
        }
    }
}

[HarmonyPatch(typeof(SK.DropPodLanded), nameof(SK.DropPodLanded.ExposeData))]
internal static class PersistPod
{
    static void Postfix(SK.DropPodLanded __instance)
    {
        if (__instance.def?.defName == "DropPodLanded") Hidden.Expose(__instance);
    }
}

[HarmonyPatch(typeof(SK.CompSealedCargo), nameof(SK.CompSealedCargo.DesignateForLooting))]
internal static class RememberOpening
{
    static void Postfix(SK.CompSealedCargo __instance, bool __runOriginal)
    {
        var pod = __instance.parent;
        if (!__runOriginal || !Hidden.Marked(pod) || !pod.Spawned || pod.Map != Find.CurrentMap) return;
        var order = pod.Map.designationManager.DesignationOn(pod, DesignationDefOf.Deconstruct);
        if (order != null) Hidden.Request(order);
    }
}

[HarmonyPatch(typeof(Designation), nameof(Designation.ExposeData))]
internal static class PersistOpening
{
    static void Postfix(Designation __instance)
    {
        if (__instance.def != DesignationDefOf.Deconstruct) return;
        bool value = Hidden.Manual(__instance);
        if (Scribe.mode == LoadSaveMode.LoadingVars || (Scribe.mode == LoadSaveMode.Saving && value))
        {
            Scribe_Values.Look(ref value, "hskOpenWreck", false);
            if (value) Hidden.Request(__instance);
        }
    }
}

[HarmonyPatch(typeof(JobDriver_Deconstruct), "FinishedRemoving")]
internal static class CompletedOpening
{
    internal sealed class Pending
    {
        internal Thing pod;
        internal Map map;
        internal IntVec3 cell;
    }

    static void Prefix(JobDriver_Deconstruct __instance, out Pending __state)
    {
        __state = null;
        var pod = __instance.job.targetA.Thing;
        if (pod is not SK.DropPodLanded || !Hidden.Marked(pod) || !pod.Spawned) return;
        var pawn = __instance.pawn;
        if (pawn?.CurJob != __instance.job || pawn.Map != pod.Map || !pawn.Spawned ||
            !Hidden.Manual(pod.Map.designationManager.DesignationOn(pod, DesignationDefOf.Deconstruct))) return;
        // Destroy removes the designation and detaches the building. Core_SK handles all loot.
        __state = new Pending { pod = pod, map = pod.Map, cell = pod.Position };
    }

    static void Postfix(Pending __state, bool __runOriginal)
    {
        if (!__runOriginal || __state == null || !__state.pod.Destroyed || !Hidden.Consume(__state.pod)) return;
        var map = __state.map;
        var cell = __state.cell;
        if (!cell.Standable(map) || cell.GetFirstPawn(map) != null)
            cell = CellFinder.RandomClosewalkCellNear(cell, map, 2, c => c.GetFirstPawn(map) == null);
        // Same kind, faction, generation and threat letter type as Core_SK's Ticker_MTcounter.
        var faction = Find.FactionManager.FirstFactionOfDef(DefDatabase<FactionDef>.GetNamed("Abomination"));
        var monster = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Abomination"), faction);
        GenSpawn.Spawn(monster, cell, map);
        Find.LetterStack.ReceiveLetter("TheThingLabel".Translate(),
            "HSK_SealedWreck_Opened".Translate(), LetterDefOf.NegativeEvent, monster);
    }
}
