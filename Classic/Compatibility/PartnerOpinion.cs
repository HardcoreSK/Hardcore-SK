using RimWorld;
using Verse;

namespace HskClassic;

// HAR reports the same new couple once in each direction. The other
// partner is the Victim argument. Bystanders get no personal bonus.
public sealed class PartnerOpinion : PreceptComp_KnowsMemoryThought
{
    public override void Notify_MemberWitnessedAction(HistoryEvent ev, Precept precept, Pawn observer)
    {
        if (ev.def == eventDef && ev.args.TryGetArg(HistoryEventArgsNames.Victim, out Pawn partner)
            && partner == observer)
            base.Notify_MemberWitnessedAction(ev, precept, observer);
    }
}
