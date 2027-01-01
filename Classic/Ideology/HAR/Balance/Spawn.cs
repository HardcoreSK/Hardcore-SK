using Verse;
namespace HSK.KurinBalance
{
    // Kurin_BackstoryChild_15 is born with just the middle tail. The original component
    // removes the side tails on every spawn, including load, caravan return and transfer.
    // Keep the original initialization and persist only the fact it already ran.
    public sealed class FirstSpawn : global::Kurin.CompKurinPostSpawn
    {
        private bool initialized;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref initialized, "hskKurinSpawnInitialized", false);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            if (initialized) return;
            initialized = true;
            if (respawningAfterLoad) return;
            // An unspawned pawn from an older save may already have the condition
            // or replacement tails. Leave these body parts as saved.
            if (parent is Pawn pawn && pawn.health?.hediffSet != null)
            {
                foreach (var hediff in pawn.health.hediffSet.hediffs)
                {
                    if (hediff.Part?.def.defName != "Kurin_Tail") continue;
                    if (hediff is Hediff_MissingPart || hediff is Hediff_AddedPart) return;
                }
            }
            base.PostSpawnSetup(false);
        }
    }
}
