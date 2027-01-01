using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalLab;

internal static class TribalUnlocks
{
    internal static void SelectScenario(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"),
            transpiler: new HarmonyMethod(typeof(TribalUnlocks), nameof(ChooseTribe)));
    }

    private static ScenarioDef Tribe() => DefDatabase<ScenarioDef>.GetNamed("LostTribe");

    private static IEnumerable<CodeInstruction> ChooseTribe(IEnumerable<CodeInstruction> original)
    {
        var standard = AccessTools.Field(typeof(ScenarioDefOf), "Crashlanded");
        foreach (var instruction in original)
            yield return instruction.LoadsField(standard)
                ? CodeInstruction.Call(typeof(TribalUnlocks), nameof(Tribe)).MoveLabelsFrom(instruction)
                : instruction;
    }

    internal static void Verify(bool metal, bool air)
    {
        DebugSettings.godMode = false;
        Test.Check(Faction.OfPlayer.def.defName == "PlayerTribe", "tribal faction " + Faction.OfPlayer.def);
        CheckBuilding("FabricationBench", "Craft_B1", metal);
        CheckBuilding("SolarWeb-Stratum-RotaryTurbineVent", "AirConditioning", air);
        CheckBuilding("Vent", "AirConditioning", air);
    }

    private static void CheckBuilding(string name, string project, bool expected)
    {
        var def = ThingDef.Named(name);
        var research = DefDatabase<ResearchProjectDef>.GetNamed(project);
        bool visible = new Designator_Build(def).Visible;
        Test.Check(def.researchPrerequisites?.SingleOrDefault() == research &&
            research.IsFinished == expected && def.IsResearchFinished == expected && visible == expected,
            $"{name} ({def.label}) {research.label} finished={research.IsFinished} visible={visible} expected={expected}");
    }

    internal static void Research()
    {
        Verify(false, false);
        Finish("Craft_B1");
        Verify(true, false);
        Finish("Temperature_control_B1");
        Verify(true, false);
        Finish("AirConditioning");
        Verify(true, true);
    }

    private static void Finish(string name) =>
        Find.ResearchManager.FinishProject(DefDatabase<ResearchProjectDef>.GetNamed(name), false, null, false);
}
