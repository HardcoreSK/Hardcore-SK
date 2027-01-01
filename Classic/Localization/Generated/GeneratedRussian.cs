using System;
using RimWorld;
using Verse;

namespace HskClassic;

// Some defs only exist after DefInjected has run. HSK also reuses legacy
// names (e.g. ScytherBlade) which RimWorld remaps in DefInjected files.
[StaticConstructorOnStartup]
internal static class GeneratedRussian
{
    static GeneratedRussian()
    {
        if (LanguageDatabase.activeLanguage.folderName.StartsWith("Russian", StringComparison.Ordinal))
            LongEventHandler.ExecuteWhenFinished(Apply);
    }

    static void Apply()
    {
        var blade = DefDatabase<ThingDef>.GetNamedSilentFail("ScytherBlade");
        if (blade?.label == "Scyther Blade")
            blade.label = "HSK_RU_ScytherBlade".Translate();
        if (blade?.description == "Mechanoid close-range weapon.")
            blade.description = "HSK_RU_ScytherBladeDesc".Translate();

        var hair = DefDatabase<HairDef>.GetNamedSilentFail("ShavedFemale");
        if (hair?.label == "shaved") hair.label = "HSK_RU_ShavedFemale".Translate();
        var column = DefDatabase<PawnColumnDef>.GetNamedSilentFail("LifeStage");
        if (column?.headerTip == "Lifestage") column.headerTip = "HSK_RU_LifeStage".Translate();
        var goodwill = DefDatabase<HistoryEventDef>.GetNamedSilentFail("DebugGoodwill");
        if (goodwill?.label == "debug event") goodwill.label = "HSK_RU_DebugGoodwill".Translate();

        foreach (var part in DefDatabase<ScenPartDef>.AllDefsListForReading)
            if (part.defName == "StartingHumanlikes" && part.label == "Starting with Humanlikes")
                part.label = "HSK_RU_StartingHumanlikes".Translate();

        foreach (var type in GenDefDatabase.AllDefTypesWithDatabases())
        {
            if (type.FullName == "CombatExtended.LoadoutGenericDef")
            {
                foreach (var def in GenDefDatabase.GetAllDefsInDatabaseForDef(type))
                {
                    const string prefix = "Generic Loadout ammo for ";
                    const string suffix = ". Intended for generic collection of ammo for given gun.";
                    var description = def.description;
                    if (def.defName.StartsWith("GenericAmmo-", StringComparison.Ordinal)
                        && description?.StartsWith(prefix, StringComparison.Ordinal) == true
                        && description.EndsWith(suffix, StringComparison.Ordinal)
                        && description.Length > prefix.Length + suffix.Length)
                    {
                        var gun = description.Substring(prefix.Length, description.Length - prefix.Length - suffix.Length);
                        def.description = "HSK_RU_GenericAmmo".Translate(gun);
                        continue;
                    }
                    if (def.description?.StartsWith("Generic Loadout for ", StringComparison.Ordinal) != true) continue;
                    switch (def.defName)
                    {
                        case "GenericMeal":
                        case "GenericRawFood":
                        case "GenericDrugs":
                        case "GenericMedicine":
                            def.description = ("HSK_RU_" + def.defName).Translate();
                            break;
                    }
                }
            }
            if (type.FullName == "TD_Find_Lib.ThingQueryCategoryDef")
                foreach (var def in GenDefDatabase.GetAllDefsInDatabaseForDef(type))
                    if (def.defName == "UnnamedDef" && (def.label == "Ideology" || def.label == "ludeon.rimworld.ideology"))
                        def.label = "HSK_RU_Ideology".Translate();
        }
    }
}
