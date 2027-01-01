using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Hsk.IdeologyBalance;

[StaticConstructorOnStartup]
internal static class RitualVenues
{
    const string DrumFilter = "RitualSpotOrCampfireParty";
    const string LanternFilter = "CampfireSkylanterns";

    static RitualVenues()
    {
        var harmony = new Harmony("hsk.local.ideologybalance.venues");
        var drums = typeof(RitualObligationTargetWorker_CampfireParty);
        var lanterns = typeof(RitualObligationTargetWorker_SkyLanterns);
        harmony.Patch(AccessTools.Method(drums, "CanUseTargetInternal"),
            postfix: new HarmonyMethod(typeof(RitualVenues), nameof(CheckPower)));
        foreach (var type in new[] { drums, lanterns })
            harmony.Patch(AccessTools.Method(type, nameof(RitualObligationTargetFilter.GetTargetInfos)),
                postfix: new HarmonyMethod(typeof(RitualVenues), nameof(DescribeVenues)));

        // The original translated factor names only the campfire. Update its text
        // after language injection without replacing its class or saved position.
        var outcome = DefDatabase<RitualOutcomeEffectDef>.GetNamed("CelebrationPartyDanceDrum");
        foreach (var component in outcome.comps)
        {
            if (component is RitualOutcomeComp_RitualTargetDefs factor &&
                factor.defs.Contains(ThingDefOf.Campfire) && factor.defs.Contains(ThingDefOf.LightBall))
            {
                AccessTools.Field(typeof(RitualOutcomeComp), "label")
                    .SetValue(factor, "HSKRV_CentreLabel".Translate().ToString());
                factor.expectedThingLabelTip = "HSKRV_CentreTip".Translate();
            }
        }
    }

    private static void CheckPower(RitualObligationTargetWorker_CampfireParty __instance,
        TargetInfo target, ref RitualTargetUseReport __result)
    {
        // Preserve the original room, ownership and drum checks. The auto-powered
        // ball normally stays off until it receives RitualStarted.
        if (!__result.canUse || __instance.def.defName != DrumFilter ||
            target.Thing?.def != ThingDefOf.LightBall)
            return;

        if (target.Thing.TryGetComp<CompFlickable>()?.SwitchIsOn == false)
            __result = "HSKRV_SwitchedOff".Translate();
        else if (target.Thing.IsBrokenDown() ||
                 target.Thing.TryGetComp<CompLightball>()?.AppearsPowered != true)
            __result = "RitualTargetLightBallIsNotPowered".Translate();
    }

    private static void DescribeVenues(RitualObligationTargetFilter __instance,
        ref IEnumerable<string> __result)
    {
        // Existing precepts may already have saved their descriptions. These
        // lines are generated when the player opens the ritual information.
        var def = __instance.def;
        if (def?.defName == DrumFilter)
        {
            __result = new string[]
            {
                "HSKRV_DrumSpot".Translate(),
                "HSKRV_DrumFire".Translate(),
                "HSKRV_DrumBall".Translate(def.maxDrumDistance)
            };
        }
        else if (def?.defName == LanternFilter)
        {
            __result = new string[]
            {
                "HSKRV_LanternSpot".Translate(),
                "HSKRV_LanternFire".Translate(def.minUnroofedCells, def.unroofedCellSearchRadius, def.woodPerParticipant)
            };
        }
    }
}
