using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

// Multiple active mods translate these defs. Apply the local wording once
// after their translations, before RimWorld derives blueprint and frame labels.
public sealed class StratumLanguage : Mod
{
    public StratumLanguage(ModContentPack content) : base(content)
    {
        new Harmony("hsk.custom.stratumlanguage").Patch(
            AccessTools.Method(typeof(LoadedLanguage), nameof(LoadedLanguage.InjectIntoData_BeforeImpliedDefs)),
            postfix: new HarmonyMethod(typeof(StratumLanguage), nameof(Localize)));
    }

    private static void Localize(LoadedLanguage __instance)
    {
        if (__instance.LegacyFolderName != "Russian") return;
        const string prefix = "SolarWeb-Stratum-";
        void Apply(Def def, string key, bool label = true, bool append = false)
        {
            if (def == null) return;
            if (label && __instance.TryGetTextFromKey("HSK_Roof_" + key, out var name))
                def.label = name.RawText;
            if (__instance.TryGetTextFromKey("HSK_Roof_" + key + "_Desc", out var text))
                def.description = append ? def.description + " " + text.RawText : text.RawText;
            def.ClearCachedData();
        }

        foreach (var key in new[] { "RooftopSolarGenerator", "RotaryTurbineVent", "RooftopScannerBooster",
                                     "RetractableRoofConsole", "Thermostat" })
            Apply(DefDatabase<ThingDef>.GetNamedSilentFail(prefix + key), key);
        foreach (var key in new[] { "RoofSolarShingles", "SolarSkylight", "SolarHullPlate", "ThermalRadiatorRoof",
                                     "RetractableRoof", "RetractableRoofLight", "HMH_RoofShingleWood", "HMH_RoofMud" })
        {
            string id = key.StartsWith("HMH_") ? key : prefix + key;
            Apply(DefDatabase<ThingDef>.GetNamedSilentFail(id + "_Buildable"), key);
            Apply(DefDatabase<RoofDef>.GetNamedSilentFail(id), key);
        }
        foreach (var key in new[] { "SolarPanels", "AirConditioning", "Temperature_control_C3",
                                     "Electronics_C2", "Electronics_D1", "Roof_D2", "Roof_D3", "MicroelectronicsBasics" })
            Apply(DefDatabase<ResearchProjectDef>.GetNamedSilentFail(key), key, false,
                key == "Roof_D2" || key == "Roof_D3" || key == "MicroelectronicsBasics");
    }
}
