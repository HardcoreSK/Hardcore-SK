using System;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using RimWorld;
using RimWorld.Planet;
using SurvivalToolsLite;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace HskToolPolicies;

internal static class ToolPlanner
{
    internal static bool Eligible(Pawn pawn) =>
        pawn.Spawned && pawn.IsColonistPlayerControlled && !pawn.Drafted && !pawn.Downed &&
        !pawn.InMentalState && !pawn.IsFormingCaravan() && pawn.GetLord() == null &&
        pawn.inventory != null && pawn.health?.hediffSet.InLabor(false) != true &&
        SurvivalToolUtility.CanUseSurvivalTools(pawn);

    // Pick Up And Haul stores temporary cargo in the same container as gear.
    // Leave those items to its own unloading job, including during assignment.
    private static readonly Type CargoType = AccessTools.TypeByName("PickUpAndHaul.CompHauledToInventory");
    private static readonly System.Reflection.MethodInfo CargoSet =
        CargoType == null ? null : AccessTools.Method(CargoType, "GetHashSet");

    private static HashSet<Thing> Cargo(Pawn pawn)
    {
        if (CargoSet == null) return null;
        foreach (var comp in pawn.AllComps)
            if (CargoType.IsInstanceOfType(comp))
                return CargoSet.Invoke(comp, null) as HashSet<Thing>;
        return null;
    }

    private sealed class Need
    {
        internal readonly string role;
        internal Thing best;
        internal float score;
        internal Need(string role) { this.role = role; }
    }

    // One item can win several roles. Prefer the current winner on equal scores.
    private static List<Need> Evaluate(Pawn pawn, ToolAssignment state, ToolPolicy policy)
    {
        var needs = new List<Need>();
        if (policy != null && pawn.inventory != null)
        {
            var cargo = Cargo(pawn);
            foreach (string role in policy.roles)
            {
                if (!ToolCatalog.Roles.Contains(role)) continue;
                var need = new Need(role) { score = ToolCatalog.Score(pawn, pawn.equipment?.Primary, role) };
                foreach (var t in pawn.inventory.innerContainer)
                {
                    if (t is not SurvivalTool || cargo?.Contains(t) == true) continue;
                    float score = ToolCatalog.Score(pawn, t, role);
                    if (score > need.score || (need.best != null && score == need.score &&
                        state.chosen.Contains(t.thingIDNumber) && !state.chosen.Contains(need.best.thingIDNumber)))
                    {
                        need.score = score;
                        need.best = t;
                    }
                }
                needs.Add(need);
            }
        }
        state.chosen.Clear();
        foreach (var n in needs)
            if (n.best != null && !state.chosen.Contains(n.best.thingIDNumber))
                state.chosen.Add(n.best.thingIDNumber);
        if (pawn.inventory != null && state.acquired.Count > 0)
            state.acquired.RemoveAll(id => !pawn.inventory.innerContainer.Any(t => t.thingIDNumber == id));
        return needs;
    }

    internal static void Refresh(Pawn pawn, ToolAssignment state, ToolPolicy policy)
        => Evaluate(pawn, state, policy);

    // Explicit orders and CE slots remain authoritative, even if an item was
    // initially picked up by this policy. Never remove equipment or manual cargo.
    private static bool RetainedByCE(Pawn pawn, Thing t, Thing replacement)
    {
        if (Utility_HoldTracker.HoldTrackerIsHeld(pawn, t)) return true;
        var loadout = Utility_Loadouts.GetLoadout(pawn);
        if (loadout == null) return false;
        int wanted = 0;
        foreach (var slot in loadout.GetSlotsFor(pawn))
            if (slot.count > 0 && (slot.thingDef == t.def || slot.genericDef?.lambda?.Invoke(t.def) == true))
                wanted += slot.count;
        if (wanted == 0) return false;
        int count = pawn.inventory.innerContainer.TotalStackCountOfDef(t.def);
        if (replacement?.def == t.def) count++;
        return count <= wanted;
    }

    private static List<Thing> Surplus(Pawn pawn, ToolAssignment state, List<Need> needs, Thing candidate = null)
    {
        var result = new List<Thing>();
        foreach (var t in pawn.inventory.innerContainer)
        {
            if (!state.acquired.Contains(t.thingIDNumber) &&
                (candidate == null || !state.chosen.Contains(t.thingIDNumber))) continue;
            bool needed = false;
            foreach (var n in needs)
                if (n.best == t && (candidate == null || ToolCatalog.Score(pawn, candidate, n.role) <= n.score))
                {
                    needed = true;
                    break;
                }
            if (!needed && !RetainedByCE(pawn, t, candidate)) result.Add(t);
        }
        return result;
    }

    private static bool Capacity(Pawn pawn, Thing t, List<Thing> outgoing)
    {
        if (!SurvivalToolUtility.CanCarryAnyMoreSurvivalTools(pawn, -outgoing.Count)) return false;
        var inv = pawn.TryGetComp<CompInventory>();
        if (inv == null) return false;
        if (inv.CanFitInInventory(t, out int count) && count > 0) return true;
        if (outgoing.Count == 0) return false;
        float weight = inv.capacityWeight - inv.currentWeight, bulk = inv.capacityBulk - inv.currentBulk;
        foreach (var old in outgoing)
        {
            weight += old.GetStatValue(StatDefOf.Mass);
            bulk += old.GetStatValue(CE_StatDefOf.Bulk);
        }
        return weight >= t.GetStatValue(StatDefOf.Mass) && bulk >= t.GetStatValue(CE_StatDefOf.Bulk);
    }

    private static bool Available(Pawn pawn, Thing t)
        => t is SurvivalTool && t.Spawned && t.Map == pawn.Map && t.stackCount == 1 &&
           !t.IsForbidden(pawn) && !t.Position.IsForbidden(pawn) && !t.IsBurning() &&
           (!CompBiocodable.IsBiocoded(t) || CompBiocodable.IsBiocodedFor(t, pawn)) && !Utility_Loadouts.IsItemQuestLocked(pawn, t);

    internal static Job FindJob(Pawn pawn, ToolAssignment state)
    {
        state.nextScan = GenTicks.TicksGame + 1200 + pawn.thingIDNumber % 300;
        var needs = Evaluate(pawn, state, ToolManager.Current.Get(pawn));
        if (Surplus(pawn, state, needs).Count > 0)
            return JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("HSK_ReleaseTools"));

        foreach (var n in needs)
        {
            Thing choice = null;
            float best = n.score;
            int distance = int.MaxValue;
            foreach (var def in ToolCatalog.Candidates(n.role))
            {
                foreach (var t in pawn.Map.listerThings.ThingsOfDef(def))
                {
                    if (!Available(pawn, t)) continue;
                    float score = ToolCatalog.Score(pawn, t, n.role);
                    int dist = pawn.Position.DistanceToSquared(t.Position);
                    if (score <= n.score || score < best || (score == best && dist >= distance)) continue;
                    if (!Capacity(pawn, t, Surplus(pawn, state, needs, t))) continue;
                    if (!pawn.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.None)) continue;
                    choice = t;
                    best = score;
                    distance = dist;
                }
            }
            if (choice != null)
            {
                var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("HSK_CollectTool"), choice);
                job.count = 1;
                return job;
            }
        }
        return null;
    }

    internal static void Complete(Pawn pawn, Thing target)
    {
        var manager = ToolManager.Current;
        var state = manager.State(pawn);
        if (state == null || !Eligible(pawn)) return;
        var needs = Evaluate(pawn, state, manager.Get(pawn));
        var bag = pawn.inventory.innerContainer;
        var inv = pawn.TryGetComp<CompInventory>();
        var origin = target?.Position ?? IntVec3.Invalid;
        if (target != null)
        {
            if (!Available(pawn, target) || !needs.Any(n => ToolCatalog.Score(pawn, target, n.role) > n.score))
                return;
            var outgoing = Surplus(pawn, state, needs, target);
            if (!Capacity(pawn, target, outgoing) || !bag.CanAcceptAnyOf(target, false)) return;

            // Insert first, then retire only tools that have lost every assigned
            // role. Failed or interrupted walks never drop the previous tool.
            var cell = target.Position;
            var item = target.SplitOff(1);
            if (!bag.TryAdd(item, false))
            {
                if (!GenPlace.TryPlaceThing(item, cell, pawn.Map, ThingPlaceMode.Near))
                    GenSpawn.Spawn(item, cell, pawn.Map);
                return;
            }
            // A previously assigned starting tool can also be exchanged. Do not
            // discard it merely because its owner cleared a policy.
            foreach (var old in outgoing)
                if (!state.acquired.Contains(old.thingIDNumber)) state.acquired.Add(old.thingIDNumber);
            state.acquired.Add(item.thingIDNumber);
            needs = Evaluate(pawn, state, manager.Get(pawn));
        }
        bool success = true;
        foreach (var t in Surplus(pawn, state, needs))
            if (bag.TryDrop(t, pawn.Position, pawn.Map, ThingPlaceMode.Near, out _))
                state.acquired.Remove(t.thingIDNumber);
            else
                success = false;
        inv?.UpdateInventory();
        if (success) state.nextScan = 0;
        else if (target != null && bag.Contains(target) && inv != null &&
            (inv.currentWeight > inv.capacityWeight || inv.currentBulk > inv.capacityBulk))
        {
            // The outgoing item could not be placed. Restore the new item to
            // the map instead of keeping a load that exceeds CE capacity.
            if (bag.TryDrop(target, origin, pawn.Map, ThingPlaceMode.Near, out _))
            {
                Refresh(pawn, state, manager.Get(pawn));
                inv.UpdateInventory();
            }
        }
    }
    // Reuse the ordinary work node. Adding a child to a shared think tree
    // renumbers saved job keys for colonists and animals in existing colonies.
    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(JobGiver_Work), nameof(JobGiver_Work.TryIssueJobPackage)),
            prefix: new HarmonyMethod(typeof(ToolPlanner), nameof(BeforeWork)) { priority = Priority.Last });
    }

    private static bool BeforeWork(JobGiver_Work __instance, Pawn __0, bool ___emergency, ref ThinkResult __result)
    {
        if (___emergency || __0?.inventory == null) return true;
        var state = ToolManager.Current?.State(__0);
        if (state == null || state.nextScan > GenTicks.TicksGame ||
            (state.policyId == 0 && state.acquired.Count == 0) || !Eligible(__0)) return true;
        var time = __0.timetable?.CurrentAssignment ?? TimeAssignmentDefOf.Anything;
        if (time != TimeAssignmentDefOf.Work && time != TimeAssignmentDefOf.Anything) return true;
        var job = FindJob(__0, state);
        if (job == null) return true;
        __result = new ThinkResult(job, __instance);
        return false;
    }
}

public sealed class JobDriver_CollectTool : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed)
        => pawn.Reserve(job.targetA, job, 1, 1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => !ToolManager.Active(pawn) || !ToolPlanner.Eligible(pawn));
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
        yield return Toils_General.Do(() => ToolPlanner.Complete(pawn, job.targetA.Thing));
    }
}

public sealed class JobDriver_ReleaseTools : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
    protected override IEnumerable<Toil> MakeNewToils()
    {
        yield return Toils_General.Do(() => ToolPlanner.Complete(pawn, null));
    }
}
