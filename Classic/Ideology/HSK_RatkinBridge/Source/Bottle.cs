using CombatExtended;
using RimWorld;
using Verse;

namespace NewRatkin.CombatExtended;

// The bottle shatters on impact. CE handles flight, damage and beer foam.
// Retain the original Ratkin effect for nearby humanlikes.
public sealed class Projectile_StrawberryBeerCE : ProjectileCE_Explosive
{
    public override void Impact(Thing hitThing)
    {
        if (Map != null)
        {
            foreach (var cell in GenRadial.RadialCellsAround(
                         ExactPosition.ToIntVec3(), def.projectile.explosionRadius, true))
            {
                if (!cell.InBounds(Map)) continue;
                foreach (var thing in cell.GetThingList(Map))
                {
                    if (thing is Pawn pawn && pawn.RaceProps.Humanlike && !pawn.Dead
                        && pawn.health?.hediffSet != null)
                        HealthUtility.AdjustSeverity(pawn, HediffDefOf.AlcoholHigh, 0.05f);
                }
            }
        }
        base.Impact(hitThing);
    }
}
