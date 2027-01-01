using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class UrbanQuestLimit
{
    private const int Limit = 3;

    static UrbanQuestLimit()
    {
        new Harmony("hsk.custom.urban.questlimit").Patch(
            AccessTools.Method(typeof(NaturalRandomQuestChooser),
                nameof(NaturalRandomQuestChooser.GetNaturalRandomSelectionWeight)),
            postfix: new HarmonyMethod(typeof(UrbanQuestLimit), nameof(LimitWeight)));
    }

    private static bool IsUrban(QuestScriptDef root) => root?.defName is
        "AM_Quest_Street" or "AM_Quest_Reserve" or "AM_Quest_Mall_S" or
        "AM_Quest_Mall_L" or "ACM_AncientRandomSite";

    // All open sites count, including old saves. Only change the storyteller's
    // draw. Maps and waybills grant a specific quest directly and may exceed
    // the limit. The sites are auto-accepted, so never expire or remove them.
    private static void LimitWeight(QuestScriptDef quest, ref float __result)
    {
        if (__result <= 0f || !IsUrban(quest)) return;
        var active = Current.Game?.questManager?.ActiveQuestsListForReading;
        if (active == null) return;

        int count = 0;
        foreach (var existing in active)
        {
            // QuestManagerTick briefly leaves nulls and newly ended quests here.
            if (!IsUrban(existing?.root) || existing.Historical) continue;
            if (++count < Limit) continue;
            __result = 0f;
            return;
        }
    }
}
