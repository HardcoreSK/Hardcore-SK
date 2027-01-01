using RimWorld;
using Verse;

namespace HskRaces;

// The base worker checks the pawn's own ideology before consulting the map.
public sealed class SharedCradle : ThoughtWorker_Precept
{
    protected override ThoughtState ShouldHaveThought(Pawn p)
    {
        if (!p.Spawned || !p.DevelopmentalStage.Adult() || !p.IsFreeColonist ||
            p.IsQuestLodger() || p.IsSlave || p.Dead)
            return false;

        foreach (var resident in p.Map.mapPawns.FreeColonistsSpawned)
        {
            // Babies being carried to feed are held in the parent's inventory
            // and temporarily absent from FreeColonistsSpawned.
            if (Qualifies(p, resident) ||
                (resident.carryTracker?.CarriedThing is Pawn held && Qualifies(p, held)))
                return true;
        }
        return false;
    }

    private static bool Qualifies(Pawn adult, Pawn child)
    {
        var stage = child.DevelopmentalStage;
        return (stage.Baby() || stage.Child()) && child.def != adult.def &&
               !child.Dead && child.IsFreeColonist && !child.IsSlave && !child.IsQuestLodger();
    }
}
