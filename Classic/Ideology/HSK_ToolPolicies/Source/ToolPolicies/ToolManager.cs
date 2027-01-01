using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Verse;

namespace HskToolPolicies;

[StaticConstructorOnStartup]
internal static class InstallToolPolicies
{
    static InstallToolPolicies()
    {
        var harmony = new Harmony("hsk.custom.toolpolicies");
        InventoryGuard.Install(harmony);
        ToolPlanner.Install(harmony);
    }
}

internal sealed class ToolPolicy : IExposable
{
    internal int id;
    public string name;
    public List<string> roles = new();

    public void ExposeData()
    {
        Scribe_Values.Look(ref id, "id");
        Scribe_Values.Look(ref name, "name");
        Scribe_Collections.Look(ref roles, "roles", LookMode.Value);
        roles ??= new();
    }
}

// Pawn and tool IDs are unique in the current game. No references to pawns or
// map objects are kept alive by an assignment, even during world transitions.
internal sealed class ToolAssignment : IExposable
{
    internal int pawnId, policyId;
    internal List<int> chosen = new();
    internal List<int> acquired = new();
    internal int nextScan;

    public void ExposeData()
    {
        Scribe_Values.Look(ref pawnId, "pawn");
        Scribe_Values.Look(ref policyId, "policy");
        Scribe_Collections.Look(ref chosen, "chosen", LookMode.Value);
        Scribe_Collections.Look(ref acquired, "acquired", LookMode.Value);
        chosen ??= new();
        acquired ??= new();
    }
}

public sealed class ToolManager : GameComponent
{
    internal static ToolManager Current => Verse.Current.Game?.GetComponent<ToolManager>();
    internal List<ToolPolicy> policies = new();
    private readonly Dictionary<int, ToolAssignment> assignments = new();
    private List<ToolAssignment> saved;
    public ToolManager(Game game) { }

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
            saved = assignments.Values.Where(x => x.policyId != 0 || x.acquired.Count != 0).ToList();
        Scribe_Collections.Look(ref policies, "toolPolicies", LookMode.Deep);
        Scribe_Collections.Look(ref saved, "toolAssignments", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            policies ??= new();
            assignments.Clear();
            if (saved != null)
                foreach (var a in saved)
                    assignments[a.pawnId] = a;
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit || Scribe.mode == LoadSaveMode.Saving)
            saved = null;
    }

    internal ToolAssignment State(Pawn pawn)
        => pawn != null && assignments.TryGetValue(pawn.thingIDNumber, out var a) ? a : null;

    internal ToolPolicy Get(Pawn pawn)
    {
        int id = State(pawn)?.policyId ?? 0;
        if (id > 0)
            foreach (var p in policies)
                if (p.id == id) return p;
        return null;
    }

    internal static bool Active(Pawn pawn)
        => Current?.Get(pawn)?.roles.Count > 0;

    internal static bool IsProtected(Pawn pawn, Thing thing)
        => thing != null && Current?.State(pawn)?.chosen.Contains(thing.thingIDNumber) == true;

    internal ToolPolicy Create(string name)
    {
        var policy = new ToolPolicy { id = policies.Count == 0 ? 1 : policies.Max(x => x.id) + 1, name = name };
        policies.Add(policy);
        return policy;
    }

    internal void Assign(Pawn pawn, ToolPolicy policy)
    {
        var a = State(pawn);
        if (a == null)
        {
            if (policy == null) return;
            assignments[pawn.thingIDNumber] = a = new ToolAssignment { pawnId = pawn.thingIDNumber };
        }
        a.policyId = policy?.id ?? 0;
        a.nextScan = 0;
        ToolPlanner.Refresh(pawn, a, policy);
    }

    internal void Changed(ToolPolicy policy)
    {
        foreach (var a in assignments.Values)
        {
            if (a.policyId != policy.id) continue;
            a.nextScan = 0;
            if (policy.roles.Count == 0) a.chosen.Clear();
        }
        foreach (var map in Find.Maps)
            foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
                if (Get(pawn) == policy) Assign(pawn, policy);
    }

    internal void Delete(ToolPolicy policy)
    {
        policies.Remove(policy);
        foreach (var a in assignments.Values)
        {
            if (a.policyId != policy.id) continue;
            a.policyId = 0;
            a.chosen.Clear();
            a.nextScan = 0;
        }
    }
}
