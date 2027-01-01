using System;
using CombatExtended;
using DubsBadHygiene;
using HarmonyLib;
using UniversalFermenterSK;
using Verse;
using Verse.AI;

namespace HskHygiene;

[StaticConstructorOnStartup]
internal static class HygieneIntegration
{
    static HygieneIntegration()
    {
        var harmony = new Harmony("hsk.hygiene.integration");
        harmony.Patch(AccessTools.Method(typeof(JoyGiver_SwimPoolTiles), "TryGivePlayJob"),
            postfix: new HarmonyMethod(typeof(HygieneIntegration), nameof(CheckPoolSize)));
        harmony.Patch(AccessTools.Method(typeof(JobDriver_FillUF), "CommitIngredients"),
            prefix: new HarmonyMethod(typeof(HygieneIntegration), nameof(CountDrumsOnce)));
        if (ModsConfig.IsActive("Mehni.PickUpAndHaul") && ModsConfig.IsActive("CETeam.CombatExtended"))
        {
            var capacity = AccessTools.Method("PickUpAndHaul.CompatHelper:CanFitInInventory",
                new[] { typeof(Pawn), typeof(Thing) });
            if (capacity != null)
                harmony.Patch(capacity, postfix: new HarmonyMethod(typeof(HygieneIntegration), nameof(LimitDrums)));
        }
    }

    // The bundled PUAH helper returns the entire stack even for a partial pickup.
    // Recheck CE after previous pickups and respect both the planned count and other mods' limits.
    static void LimitDrums(Pawn __0, Thing __1, ref int __result)
    {
        if (__result <= 0 || __1.def.defName != "FecalSludge") return;
        var inventory = __0.TryGetComp<CompInventory>();
        if (inventory == null) return;
        inventory.UpdateInventory();
        int planned = __0.CurJob?.count ?? -1;
        if (planned > 0) __result = Math.Min(__result, planned);
        __result = inventory.CanFitInInventory(__1, out int available)
            ? Math.Min(__result, available) : 0;
    }

    // Reuse the water body's own connectivity. Leave the fixed pool and all DBH checks intact.
    static void CheckPoolSize(Thing __1, ref Job __result)
    {
        if (__result != null && __1 is Building_PoolTile tile && (tile.body?.tiles.Count ?? 0) < 9)
            __result = null;
    }

    // On unload UF records the total stack after each TryDrop. When two drops merge,
    // the same stack appears twice (e.g. 4, then 14). Keep the final observation.
    // Incomplete, destroyed and independently placed stacks still go through UF validation.
    static void CountDrumsOnce(Pawn __0)
    {
        var job = __0.CurJob;
        var recipe = job?.bill?.recipe?.defName;
        if (recipe != "Make_Nitre_Fecal" && recipe != "Make_ChemfuelFromFecalSludge") return;
        var placed = job.placedThings;
        if (placed == null) return;
        for (int i = placed.Count - 1; i > 0; --i)
        {
            var last = placed[i];
            var stack = last?.thing;
            if (stack == null || !stack.Spawned || stack.def.defName != "FecalSludge"
                || last.Count != stack.stackCount) continue;
            int upper = last.Count;
            for (int j = i - 1; j >= 0; --j)
            {
                var earlier = placed[j];
                if (earlier?.thing != stack || earlier.Count <= 0 || earlier.Count >= upper) continue;
                upper = earlier.Count;
                placed.RemoveAt(j);
                --i;
            }
        }
    }
}
