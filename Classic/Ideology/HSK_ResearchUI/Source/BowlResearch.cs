using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

using RimWorld;
using Verse;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("HSKResearchTree")]
namespace HSK.ResearchUI;

// Saved as part of the scenario, so pre-update worlds have no marker. No version
// inference from a translated name, research progress or the age of the colony.
public sealed class BowlStudies : ScenPart
{
    internal const string Weapons = "HSK_BasicWeapons";
    private static readonly string[] Initial = { "Food_00", "Food_0", "Craft_0", Weapons };
    internal static ResearchManager Starting;
    private bool selected;
    // CopyForEditing copies fixed parts too. Only the original scenario can
    // opt in on day one. After loading, only the saved marker is authoritative.
    internal static bool IsTemplate(Scenario scen) =>
        scen != null && ReferenceEquals(scen, DefDatabase<ScenarioDef>.GetNamedSilentFail("HSKLS_SeventhBowl")?.scenario);
    internal static bool Active => Current.Game?.Scenario?.AllParts.Any(p => p is BowlStudies b && b.selected) == true;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref selected, "seventhBowlResearch", false);
    }

    public override string Summary(Scenario scen) =>
        selected || IsTemplate(scen)
            ? "HSK_BowlStart".Translate(string.Join(", ", Initial.Select(id => DefDatabase<ResearchProjectDef>.GetNamed(id).LabelCap.ToString()))).ToString()
            : null;

    public override void PostGameStart()
    {
        selected = IsTemplate(Current.Game?.Scenario);
        if (!selected) return;
        // The game awards faction/meme research after PostGameStart. HSKFaith
        // also grants projects in StartedNewGame. Limit both to this init only.
        Starting = Find.ResearchManager;
        foreach (string id in Initial)
            Starting.FinishProject(DefDatabase<ResearchProjectDef>.GetNamed(id), false, null, false);
    }

    internal static bool Allow(ResearchManager __instance, ResearchProjectDef __0) =>
        !ReferenceEquals(Starting, __instance) || Array.IndexOf(Initial, __0?.defName) >= 0;

    internal static void End() => Starting = null;
}

[StaticConstructorOnStartup]
internal static class BowlRules
{
    internal static readonly string[] Simple = {
        "Make_MeleeWeapon_Club", "Make_Sling", "Make_Bow_Short", "MakeAmmo_Arrow_Stone", "MakeAmmo_SlingBall_Stone"
    };
    internal static readonly ResearchProjectDef Weapons = DefDatabase<ResearchProjectDef>.GetNamed(BowlStudies.Weapons);

    static BowlRules()
    {
        var h = new Harmony("hsk.custom.seventhbowl");
        HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(BowlRules), name);
        h.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.FinishProject)),
            prefix: new HarmonyMethod(typeof(BowlStudies), nameof(BowlStudies.Allow)));
        h.Patch(AccessTools.Method(typeof(Game), nameof(Game.InitNewGame)),
            finalizer: new HarmonyMethod(typeof(BowlStudies), nameof(BowlStudies.End)));
        h.Patch(AccessTools.Method(typeof(IdeoUIUtility), "GetMemeTip"),
            postfix: new HarmonyMethod(typeof(BowlRules), nameof(Tip)) { priority = Priority.Last });
        h.Patch(AccessTools.PropertyGetter(typeof(RecipeDef), nameof(RecipeDef.AvailableNow)), transpiler: Patch(nameof(Requirements)));
        h.Patch(AccessTools.Method(typeof(Bill_Production), nameof(Bill_Production.ShouldDoNow)), postfix: Patch(nameof(Eligible)));
        h.Patch(AccessTools.PropertyGetter(typeof(ResearchProjectDef), nameof(ResearchProjectDef.IsHidden)), postfix: Patch(nameof(Hidden)));
        h.Patch(AccessTools.Method(typeof(ScenPart_StartingResearch), "NonRedundantResearchProjects"), postfix: Patch(nameof(ScenarioChoices)));
    }

    private static void Tip(MemeDef __0, ref string __result)
    {
        if (__0?.defName is "NaturePrimacy" or "TreeConnection" or "HighLife" or "Tunneler"
            && Current.ProgramState != ProgramState.Playing && BowlStudies.IsTemplate(Current.Game?.Scenario))
            __result += "\n\n" + "HSK_BowlMeme".Translate();
    }

    // Leave the common RecipeDefs intact across loading a different save, even
    // within the same process. Preserve the vanilla checks after this field read.
    internal static ResearchProjectDef Requirement(RecipeDef recipe) =>
        Array.IndexOf(Simple, recipe.defName) >= 0 && BowlStudies.Active ? Weapons : recipe.researchPrerequisite;

    private static IEnumerable<CodeInstruction> Requirements(IEnumerable<CodeInstruction> instructions)
    {
        var field = AccessTools.Field(typeof(RecipeDef), nameof(RecipeDef.researchPrerequisite));
        foreach (var i in instructions)
            yield return i.LoadsField(field)
                ? CodeInstruction.Call(typeof(BowlRules), nameof(Requirement)).MoveLabelsFrom(i).MoveBlocksFrom(i) : i;
    }

    // Existing knife orders may have been issued before metallurgy. Keep all
    // their settings; just wait for research before starting the next item.
    private static void Eligible(Bill_Production __instance, ref bool __result)
    {
        if (__result && __instance.recipe?.defName == "Make_MeleeWeapon_Knife")
            __result = __instance.recipe.AvailableNow;
    }

    private static void Hidden(ResearchProjectDef __instance, ref bool __result) => TreeHidden(__instance, ref __result);

    internal static void TreeHidden(ResearchProjectDef __0, ref bool __result)
    {
        if (__0 == Weapons) __result = !BowlStudies.Active;
    }

    private static void ScenarioChoices(ref IEnumerable<ResearchProjectDef> __result) =>
        __result = __result.Where(d => d != Weapons);
}
