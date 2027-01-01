using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.ResearchProgression;

[StaticConstructorOnStartup]
internal static class Research
{
    private static readonly PropertyInfo Queued;

    static Research()
    {
        var h = new Harmony("hsk.local.researchprogression");
        HarmonyMethod Patch(string name) => new(typeof(Research), name);
        if (ModsConfig.IsActive("qwerty19106.researchtreesk"))
        {
            var queue = AccessTools.TypeByName("ResearchTreeSK.ResearchQueue");
            Queued = queue == null ? null : AccessTools.Property(queue, "Queued");
            if (Queued == null || AccessTools.Field(queue, "saved") == null)
                Log.Error("[HSK Research] Неизвестная версия очереди Research Tree SK");
            else
            {
                h.Patch(AccessTools.Method(queue, "ExposeData"), prefix: Patch(nameof(ReadQueue)), postfix: Patch(nameof(RestoreOrder)));
            }
        }
        h.Patch(AccessTools.Method(typeof(WorkGiver_Researcher), nameof(WorkGiver_Researcher.HasJobOnThing)),
            postfix: Patch(nameof(Work)));
        h.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.ResearchPerformed)),
            prefix: Patch(nameof(Perform)));
        h.Patch(AccessTools.Method(typeof(Verse.AI.JobDriver), "SetupToils"), postfix: Patch(nameof(GuardOldJob)));
        Orders.Install(h);
        Migration.Install(h);
        Era.Install(h);
    }

    private static void ReadQueue(List<ResearchProjectDef> ___saved, out List<ResearchProjectDef> __state)
    {
        __state = null;
        if (Scribe.mode != LoadSaveMode.PostLoadInit || ___saved == null) return;
        __state = ___saved.Where(p => p != null).Distinct().ToList();
    }

    // Reset у дерева меняет порядок под новых предков. Явное редактирование игроком
    // остаётся штатным, при чтении восстанавливаем только сохранённые цели.
    private static void RestoreOrder(List<ResearchProjectDef> __state)
    {
        if (__state == null) return;
        if (Queued.GetValue(null) is not List<ResearchProjectDef> items)
        {
            Log.Error("[HSK Research] Неизвестная реализация Queued");
            return;
        }
        if (items.SequenceEqual(__state)) return;
        items.Clear();
        items.AddRange(__state);
    }

    internal static void Resume(ResearchManager manager, Migration state)
    {
        var pending = manager.GetProject();
        if (state.Legacy && pending != null && !pending.PrerequisitesCompleted)
            LongEventHandler.ExecuteWhenFinished(() => Messages.Message("HRP_Pending".Translate(pending.LabelCap), MessageTypeDefOf.NeutralEvent, false));
    }

    // Не вызываем CanStartNow из CanBeResearchedAt — это рекурсия при поиске стола.
    private static bool Ready(ResearchProjectDef p) => p != null && !p.IsFinished &&
        p.PrerequisitesCompleted && p.TechprintRequirementMet && p.PlayerMechanitorRequirementMet &&
        p.AnalyzedThingsRequirementsMet && p.InspectionRequirementsMet && !p.IsHidden;
    private static void Work(ref bool __result)
    {
        if (__result && !Ready(Find.ResearchManager.GetProject())) __result = false;
    }

    private static void GuardOldJob(Verse.AI.JobDriver __instance)
    {
        if (__instance is JobDriver_Research)
            __instance.AddEndCondition(() => Ready(Find.ResearchManager.GetProject()) ?
                Verse.AI.JobCondition.Ongoing : Verse.AI.JobCondition.Incompletable);
    }

    private static bool Perform(ResearchManager __instance, Pawn __1)
    {
        var p = __instance.GetProject();
        if (!Ready(p)) return false;
        return __1?.CurJob?.targetA.Thing is not Building_ResearchBench bench ||
            p.CanBeResearchedAt(bench, ignoreResearchBenchPowerStatus: false);
    }
}
