using HarmonyLib;
using RimWorld;
using CombatExtended;
using Verse;

namespace HSK.Ogres;

// Only FPOGRE_Rock uses this verb. CE destroys the equipped stone during the
// shot. Verse then creates a cooldown pointing back to that unsaveable verb.
public sealed class ThrowStone : Verb_ShootCEOneUse
{
    public override void WarmupComplete()
    {
        var pawn = CasterIsPawn ? CasterPawn : null;
        var stone = EquipmentSource;
        base.WarmupComplete();

        // Keep the remaining cooldown, its target and CE's weapon switch.
        // The extra aiming phase can finish without a shot.
        if (stone?.Destroyed == true && pawn?.stances?.curStance is Stance_Cooldown cooldown
            && cooldown.verb == this)
            cooldown.verb = null;
    }
}

// Menu availability alone does not stop orders already on a saved workbench.
// Leave filters, suspension and repeat counts untouched. Do not affect other bills.
[StaticConstructorOnStartup]
internal static class OgreOrders
{
    static OgreOrders()
    {
        new Harmony("hsk.local.ogrebridge.orders").Patch(
            AccessTools.Method(typeof(Bill_Production), nameof(Bill_Production.ShouldDoNow)),
            postfix: new HarmonyMethod(typeof(OgreOrders), nameof(CheckKnowledge)));
    }

    private static void CheckKnowledge(Bill_Production __instance, ref bool __result)
    {
        if (__result && __instance.recipe?.defName is
            "Make_FP_OGRE_meleeone" or "Make_FP_OGRE_meleetwo" or "Make_FP_OGRE_rock")
            __result = __instance.recipe.AvailableNow;
    }
}
