using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskClassic;

internal static class CannibalismByRace
{
    [Flags]
    enum Meat { None = 0, Own = 1, Other = 2 }
    const string Meal = "HSK_Meal";
    static HistoryEventDef ateOther, butcheredOther;
    static Harmony patches;
    static Func<ThingDef, ThingDef, bool> differentRace;
    static AccessTools.FieldRef<object, int> lastAlienTick;
    static Type alienComp;
    static Action<Pawn, ThoughtDef, Precept, List<FoodUtility.ThoughtFromIngesting>, ThingDef, MeatSourceCategory> addThought;

    static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(CannibalismByRace), name);

    public static void Install(Harmony harmony)
    {
        patches = harmony;
        MeatOrigins.Install(harmony);
        differentRace = (Func<ThingDef, ThingDef, bool>)AccessTools.Method(
            "AlienRace.Utilities:DifferentRace").CreateDelegate(typeof(Func<ThingDef, ThingDef, bool>));
        alienComp = AccessTools.TypeByName("AlienRace.AlienPartGenerator+AlienComp");
        lastAlienTick = AccessTools.FieldRefAccess<int>(alienComp, "lastAlienMeatIngestedTick");
        addThought = AccessTools.Method(typeof(FoodUtility), "TryAddIngestThought")
            .CreateDelegate<Action<Pawn, ThoughtDef, Precept, List<FoodUtility.ThoughtFromIngesting>, ThingDef, MeatSourceCategory>>();

        harmony.Patch(AccessTools.Method(typeof(StaticConstructorOnStartupUtility), "CallAll"),
            postfix: Patch(nameof(AfterStartup)));
        harmony.Patch(AccessTools.Method(typeof(Thing), nameof(Thing.Ingested)),
            transpiler: Patch(nameof(RouteMeal)));
        harmony.Patch(AccessTools.Method(typeof(LoadedLanguage), "InjectIntoData_AfterImpliedDefs"),
            postfix: Patch(nameof(LabelRules)));
        harmony.Patch(AccessTools.Method(typeof(FoodUtility), nameof(FoodUtility.ThoughtsFromIngesting)),
            postfix: new HarmonyMethod(typeof(CannibalismByRace), nameof(Thoughts)) { priority = Priority.Last });
        harmony.Patch(AccessTools.Method(typeof(HistoryEventsManager), nameof(HistoryEventsManager.RecordEvent)),
            prefix: Patch(nameof(Butcher)));
        harmony.Patch(AccessTools.Method(typeof(Ideo), nameof(Ideo.Notify_MemberKnows)),
            prefix: Patch(nameof(Witness)));
    }

    static void LabelRules(LoadedLanguage __instance)
    {
        if (__instance != LanguageDatabase.activeLanguage ||
            !(__instance.folderName.StartsWith("Russian", StringComparison.Ordinal) ||
              __instance.folderName.StartsWith("English", StringComparison.Ordinal))) return;
        var own = DefDatabase<IssueDef>.GetNamed("Cannibalism");
        var other = DefDatabase<IssueDef>.GetNamed("HAR_EatingAliens");
        own.label = "HSK_OwnRaceMeat".Translate();
        other.label = "HSK_OtherRaceMeat".Translate();
        own.ClearCachedData();
        other.ClearCachedData();
    }

    static void AfterStartup()
    {
        ateOther = DefDatabase<HistoryEventDef>.GetNamed("HAR_AteAlienMeat");
        butcheredOther = DefDatabase<HistoryEventDef>.GetNamed("HAR_ButcheredAlien");
        // HAR's prefix independently records a second event before vanilla
        // ingestion. Route both through the original meal event instead.
        var ingested = AccessTools.Method(typeof(Thing), nameof(Thing.Ingested));
        patches.Unpatch(ingested, AccessTools.Method("AlienRace.HarmonyPatches:IngestedPrefix"));
    }

    static Meat Kind(Pawn p, ThingDef race) => race?.race?.Humanlike != true ? Meat.None :
        differentRace(p.def, race) ? Meat.Other : Meat.Own;

    static Meat Contents(Pawn p, Thing food)
    {
        if (food is Corpse corpse) return Kind(p, corpse.InnerPawn?.def);
        Meat result = Meat.None;
        var list = food.TryGetComp<CompIngredients>()?.ingredients;
        if (list != null)
            foreach (var ingredient in list)
                result |= Kind(p, MeatOrigins.Source(ingredient));
        return result != Meat.None ? result : Kind(p, MeatOrigins.Source(food.def));
    }

    static bool IsRule(FoodUtility.ThoughtFromIngesting t)
    {
        string issue = t.fromPrecept?.def.issue?.defName;
        return issue == "Cannibalism" || issue == "HAR_EatingAliens";
    }

    // Food selection and actual ingestion use this same list. Keep unrelated
    // thoughts, including raw food, corpse, trait and other ideology effects.
    static void Thoughts(Pawn __0, Thing __1, ThingDef __2, List<FoodUtility.ThoughtFromIngesting> __result)
    {
        if (__0?.Ideo == null || __1 == null || __result == null) return;
        Meat kinds = Contents(__0, __1);
        if (kinds == Meat.None) return;
        __result.RemoveAll(IsRule);
        foreach (var rule in __0.Ideo.PreceptsListForReading)
        {
            if (rule.def.comps == null) continue;
            foreach (var comp in rule.def.comps)
            {
                if (comp is not PreceptComp_SelfTookMemoryThought c) continue;
                if ((c.eventDef == HistoryEventDefOf.AteHumanMeat && (kinds & Meat.Own) != 0) ||
                    (c.eventDef == ateOther && (kinds & Meat.Other) != 0))
                    addThought(__0, c.thought, rule, __result, __2, MeatSourceCategory.Humanlike);
            }
        }
    }

    static void Butcher(ref HistoryEvent __0)
    {
        if (__0.def == HistoryEventDefOf.ButcheredHuman &&
            __0.args.TryGetArg(HistoryEventArgsNames.Doer, out Pawn actor) &&
            __0.args.TryGetArg(HistoryEventArgsNames.Victim, out Pawn victim) &&
            actor != null && victim != null && differentRace(actor.def, victim.def))
            __0.def = butcheredOther;
    }

    static void Witness(Ideo __instance, ref HistoryEvent __0, Pawn __1)
    {
        if (__0.def == HistoryEventDefOf.ButcheredHuman || __0.def == butcheredOther)
        {
            if (__0.args.TryGetArg(HistoryEventArgsNames.Victim, out Pawn victim) && victim != null)
                __0.def = differentRace(__1.def, victim.def) ? butcheredOther : HistoryEventDefOf.ButcheredHuman;
            return;
        }
        if ((__0.def != HistoryEventDefOf.AteHumanMeat && __0.def != ateOther) ||
            !__0.args.TryGetArg(Meal, out Thing meal)) return;
        var kinds = Contents(__1, meal);
        __0.def = (kinds & Meat.Own) != 0 ? HistoryEventDefOf.AteHumanMeat : ateOther;
        // A genuine mixed recipe can contain both categories for this
        // observer, regardless of which categories the eater recognised.
        if (kinds == (Meat.Own | Meat.Other) && __0.args.TryGetArg(HistoryEventArgsNames.Doer, out Pawn actor))
            __instance.Notify_MemberKnows(new HistoryEvent(ateOther, actor.Named(HistoryEventArgsNames.Doer)), __1);
    }

    static void RecordMeal(HistoryEventsManager history, HistoryEvent ev, bool self, Thing meal, Pawn actor)
    {
        var kinds = Contents(actor, meal);
        if (kinds != Meat.None)
            ev = new HistoryEvent(kinds == Meat.Other ? ateOther : HistoryEventDefOf.AteHumanMeat,
                actor.Named(HistoryEventArgsNames.Doer), meal.Named(Meal));
        history.RecordEvent(ev, self);
    }

    static void MarkMeal(Pawn_MindState state, int tick, Thing meal, Pawn actor)
    {
        var kinds = Contents(actor, meal);
        if (kinds != Meat.Other) state.lastHumanMeatIngestedTick = tick;
        if ((kinds & Meat.Other) == 0) return;
        foreach (var comp in actor.AllComps)
            if (alienComp.IsInstanceOfType(comp)) { lastAlienTick(comp) = tick; break; }
    }

    // Vanilla updates lastHumanMeatIngestedTick for the meal AND individual
    // ingredients. Keep the two hunger timers separate at both write sites.
    static IEnumerable<CodeInstruction> RouteMeal(IEnumerable<CodeInstruction> instructions)
    {
        var tick = AccessTools.Field(typeof(Pawn_MindState), nameof(Pawn_MindState.lastHumanMeatIngestedTick));
        var ate = AccessTools.Field(typeof(HistoryEventDefOf), nameof(HistoryEventDefOf.AteHumanMeat));
        var record = AccessTools.Method(typeof(HistoryEventsManager), nameof(HistoryEventsManager.RecordEvent));
        bool pending = false;
        foreach (var code in instructions)
        {
            if (code.LoadsField(ate)) pending = true;
            bool mark = code.StoresField(tick);
            if (mark || (pending && code.Calls(record)))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(CannibalismByRace), mark ? nameof(MarkMeal) : nameof(RecordMeal));
                if (!mark) pending = false;
            }
            else yield return code;
        }
    }
}
