using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace HskToolPolicies
{
    internal static class InventoryGuard
    {
        // CE also asks these questions in the gear tab and during manual orders.
        // Only change candidate selection while CE is looking for an automatic drop.
        [ThreadStatic] private static Pawn selectingFor;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.PropertyGetter(typeof(Pawn_InventoryTracker), "FirstUnloadableThing"),
                transpiler: Patch(nameof(SkipAssignedItems)),
                postfix: Patch(nameof(CheckVanillaResult), Priority.Last));

            var ce = AccessTools.TypeByName("CombatExtended.Utility_HoldTracker");
            if (ce != null)
            {
                var locks = AccessTools.TypeByName("CombatExtended.Utility_Loadouts");
                harmony.Patch(AccessTools.Method(locks, "IsItemQuestLocked", new[] { typeof(Pawn), typeof(Thing) }),
                    postfix: Patch(nameof(KeepDuringSelection)));

                var extended = AccessTools.TypeByName("CombatExtended.ExtendedLoadout.Loadout_Extended");
                if (extended != null)
                    harmony.Patch(AccessTools.Method(extended, "Allows", new[] { typeof(Thing) }),
                        postfix: Patch(nameof(KeepDuringQualityCheck)));

                var args = new[] { typeof(Pawn), typeof(Thing).MakeByRefType(), typeof(int).MakeByRefType() };
                foreach (var name in new[] { "GetAnythingForDrop", "GetExcessThing" })
                    harmony.Patch(AccessTools.Method(ce, name, args),
                        prefix: Patch(nameof(BeginSelection), Priority.First),
                        postfix: Patch(nameof(CheckDropResult), Priority.Last),
                        finalizer: Patch(nameof(EndSelection)));
            }

            var tools = AccessTools.TypeByName("SurvivalToolsLite.RightToolForJob");
            if (tools != null)
                harmony.Patch(AccessTools.Method(tools, "EquipRightTool"),
                    prefix: Patch(nameof(AllowWorkSwitch)));

            var upgrades = AccessTools.TypeByName("CEQuickLoadout.WeaponUpgradeChecker");
            if (upgrades != null)
            {
                harmony.Patch(AccessTools.Method(upgrades, "TryUpgradeWeapon", new[] { typeof(Pawn) }),
                    transpiler: Patch(nameof(SkipAssignedItems)));
                // A policy may have changed after CEQuickLoadout queued the swap.
                var swap = AccessTools.TypeByName("CEQuickLoadout.JobDriver_SwapWeapon");
                if (swap != null)
                    harmony.Patch(AccessTools.DeclaredMethod(swap, "TryMakePreToilReservations"),
                        prefix: Patch(nameof(AllowQueuedSwap)));
            }
        }

        private static HarmonyMethod Patch(string name, int priority = Priority.Normal) =>
            new HarmonyMethod(typeof(InventoryGuard), name) { priority = priority };

        private static bool Keep(Pawn pawn, Thing thing) =>
            pawn != null && thing != null && ToolManager.IsProtected(pawn, thing);

        private static bool BeginSelection(Pawn __0, out Pawn __state, ref Thing __1, ref int __2, ref bool __result)
        {
            // GetAnythingForDrop can call GetExcessThing. Restore the outer scope
            // after every call, including an early return from ExtendedLoadout.
            __state = selectingFor;
            selectingFor = __0;
            // CE calls RandomElement on the filtered contents of a default backpack.
            // Avoid an empty selection (and warning) if all cargo is managed.
            var bag = __0?.inventory?.innerContainer;
            if (bag == null || bag.Count == 0 || !ToolManager.Active(__0)) return true;
            foreach (var t in bag)
                if (!Keep(__0, t)) return true;
            __1 = null;
            __2 = 0;
            __result = false;
            return false;
        }

        private static void EndSelection(Pawn __state) => selectingFor = __state;

        private static void KeepDuringSelection(Pawn __0, Thing __1, ref bool __result)
        {
            if (!__result && __0 == selectingFor && Keep(__0, __1))
                __result = true;
        }

        private static void KeepDuringQualityCheck(Thing __0, ref bool __result)
        {
            if (!__result && Keep(selectingFor, __0))
                __result = true;
        }

        private static void CheckDropResult(Pawn __0, ref Thing __1, ref int __2, ref bool __result)
        {
            if (!__result || !Keep(__0, __1)) return;
            __1 = null;
            __2 = 0;
            __result = false;
        }

        private static void CheckVanillaResult(Pawn_InventoryTracker __instance, ref ThingCount __result)
        {
            // Other inventory postfixes can substitute their own candidate.
            if (Keep(__instance.pawn, __result.Thing)) __result = default;
        }

        private static bool AllowWorkSwitch(Pawn __0) => __0 == null || !ToolManager.Active(__0);

        private static bool AllowQueuedSwap(JobDriver __instance, ref bool __result)
        {
            if (!Keep(__instance.pawn, __instance.job?.targetB.Thing)) return true;
            __result = false;
            return false;
        }

        // Add "if (Keep(pawn, item)) continue" to the innerContainer loop only.
        // Keep vanilla's stock, drug and meal accounting and CEQL's map search intact.
        private static IEnumerable<CodeInstruction> SkipAssignedItems(
            IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = new List<CodeInstruction>(instructions);
            var inventory = AccessTools.Field(typeof(Pawn_InventoryTracker), "innerContainer");
            int start = code.FindIndex(i => i.LoadsField(inventory));
            bool vanilla = __originalMethod.DeclaringType == typeof(Pawn_InventoryTracker);
            for (int i = start + 1; start >= 0 && i + 5 < code.Count; i++)
            {
                if (!(code[i].operand is MethodInfo get) || get.Name != "GetEnumerator" ||
                    !code[i + 1].IsStloc() || !code[i + 2].Branches(out var next) ||
                    code[i + 2].opcode.FlowControl != FlowControl.Branch ||
                    !(code[i + 4].operand is MethodInfo current) || current.Name != "get_Current" ||
                    !typeof(Thing).IsAssignableFrom(current.ReturnType) ||
                    !code[i + 5].IsStloc() || !(code[i + 5].operand is LocalBuilder item))
                    continue;

                var guard = new List<CodeInstruction> { new CodeInstruction(vanilla ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1) };
                if (vanilla)
                    guard.Add(CodeInstruction.LoadField(typeof(Pawn_InventoryTracker), "pawn"));
                guard.Add(new CodeInstruction(OpCodes.Ldloc, item));
                guard.Add(CodeInstruction.Call(typeof(InventoryGuard), nameof(Keep)));
                guard.Add(new CodeInstruction(OpCodes.Brtrue, next));
                code.InsertRange(i + 6, guard);
                return code;
            }
            Log.Warning("[HSK Tool Policies] Inventory loop not found in " + __originalMethod);
            return code;
        }
    }
}
