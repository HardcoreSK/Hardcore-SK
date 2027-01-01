using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.ResearchProgression;

// Сохраняем достигнутую эпоху при изменении уровней шести проектов.
internal static class Era
{
    private static Type settings;
    private static FieldInfo total, finished;
    private static MethodInfo calculate;

    internal static void Install(Harmony h)
    {
        if (!ModsConfig.IsActive("ghxx.techadvancing")) return;
        var rules = AccessTools.TypeByName("TechAdvancing.Rules");
        settings = AccessTools.TypeByName("TechAdvancing.TechAdvancing_Config_Tab");
        total = AccessTools.Field(rules, "researchProjectStoreTotal");
        finished = AccessTools.Field(rules, "researchProjectStoreFinished");
        calculate = AccessTools.Method(rules, "GetNewTechLevel");
        var loaded = AccessTools.Method("TechAdvancing.TA_PostOnMapLoad_Event:LoadCfgValues");
        if (settings == null || total == null || finished == null || calculate == null || loaded == null)
        {
            Log.Error("[HSK Research] Неизвестная версия Tech Advancing");
            return;
        }
        h.Patch(loaded, postfix: new HarmonyMethod(typeof(Era), nameof(PreviousLevel)));
        h.Patch(calculate, postfix: new HarmonyMethod(typeof(Era), nameof(Retain)));
    }

    private static void Retain(ref TechLevel __result)
    {
        if (Current.Game?.researchManager is not { } manager) return;
        var floor = Migration.For(manager).Floor;
        if (floor > __result) __result = floor;
    }

    // В старой партии нет поля с эпохой фракции. Вызываем родные правила на
    // прежних счётчиках после чтения настроек именно этого мира. Ничего не
    // применяем к проектам, немедленно возвращаем рабочие счётчики.
    private static void PreviousLevel()
    {
        if (Current.Game?.researchManager is not { } manager) return;
        var state = Migration.For(manager);
        if (!state.EstimateEra) return;
        state.EstimateEra = false;
        bool Flag(string name) => (bool)AccessTools.Field(settings, name).GetValue(null);
        bool main = Flag("b_configCheckboxIgnoreNonMainTreeTechs");
        bool skipUndefined = Flag("b_configCheckboxIgnoreTechlevelUndefined");
        bool skipPrints = Flag("b_configCheckboxIgnoreResearchNeedingTechprints");
        var all = new Dictionary<TechLevel, int>();
        var done = new Dictionary<TechLevel, int>();
        foreach (var level in Enum.GetValues<TechLevel>()) all[level] = done[level] = 0;
        foreach (var p in DefDatabase<ResearchProjectDef>.AllDefs)
        {
            if (!Baseline.Rows.TryGetValue(p.defName, out var old) || old.Ignored ||
                main && p.tab != ResearchTabDefOf.Main || skipUndefined && old.Level == TechLevel.Undefined ||
                skipPrints && old.NeedsPrint) continue;
            all[old.Level]++;
            if (p.IsFinished) done[old.Level]++;
        }
        object currentTotal = total.GetValue(null), currentFinished = finished.GetValue(null);
        try
        {
            total.SetValue(null, all);
            finished.SetValue(null, done);
            state.Floor = (TechLevel)calculate.Invoke(null, null);
            Log.Message($"[HSK Research] Сохранённая эпоха {state.Floor}");
        }
        finally
        {
            total.SetValue(null, currentTotal);
            finished.SetValue(null, currentFinished);
        }
    }
}
