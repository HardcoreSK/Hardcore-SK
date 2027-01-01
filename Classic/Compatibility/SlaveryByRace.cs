using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace HskClassic;

// Keep one history record for the action. Its meaning can differ for the
// warden, the negotiator and each witness, even if they all share one ideo.
internal static class SlaveryByRace
{
    static Func<ThingDef, ThingDef, bool> differentRace;
    static HistoryEventDef alienEnslaved, alienFirst, alienSold;

    public static void Install(Harmony harmony)
    {
        differentRace = (Func<ThingDef, ThingDef, bool>)AccessTools.Method(
            "AlienRace.Utilities:DifferentRace").CreateDelegate(typeof(Func<ThingDef, ThingDef, bool>));
        harmony.Patch(AccessTools.Method(typeof(DefGenerator), "GenerateImpliedDefs_PreResolve"),
            prefix: Patch(nameof(Configure)));
        harmony.Patch(AccessTools.Method(typeof(LoadedLanguage), "InjectIntoData_AfterImpliedDefs"),
            postfix: Patch(nameof(LabelRules)));
        harmony.Patch(AccessTools.Method(typeof(Ideo), nameof(Ideo.Notify_MemberTookAction)),
            prefix: Patch(nameof(Actor)));
        harmony.Patch(AccessTools.Method(typeof(Ideo), nameof(Ideo.Notify_MemberKnows)),
            prefix: Patch(nameof(Witness)));
        harmony.Patch(AccessTools.Method(typeof(GenGuest), nameof(GenGuest.TryEnslavePrisoner)),
            prefix: Patch(nameof(CheckWarden)), transpiler: Patch(nameof(AddTarget)));
        harmony.Patch(AccessTools.Method(typeof(WorkGiver_Warden_Enslave), "JobOnThing"),
            transpiler: Patch(nameof(AddTarget)));
        harmony.Patch(AccessTools.Method(typeof(ITab_Pawn_Visitor), "ColonyHasAnyWardenCapableOfEnslavement"),
            transpiler: Patch(nameof(AddTarget)));
        harmony.Patch(AccessTools.Method(typeof(TransportersArrivalAction_GiveGift), "Arrived"),
            transpiler: Patch(nameof(AddTarget)));
        // Run before HAR adds a second sale event or its fallback willingness
        // check. Our sale already has a target and follows exactly one rule.
        harmony.Patch(AccessTools.Method(typeof(TradeUI), "DrawTradeableRow"),
            transpiler: new HarmonyMethod(typeof(SlaveryByRace), nameof(SaleUI)) { priority = Priority.First });
        harmony.Patch(AccessTools.Method(typeof(Tradeable_Pawn), "ResolveTrade"),
            transpiler: new HarmonyMethod(typeof(SlaveryByRace), nameof(Sale)) { priority = Priority.First });
    }

    static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(SlaveryByRace), name);
    static readonly string[] levels = { "Abhorrent", "Horrible", "Disapproved", "Honorable" };

    // All defs are present at this point, before their workers and the
    // situational thought lists are built. No changes to either mod's XML.
    static void Configure()
    {
        alienEnslaved = DefDatabase<HistoryEventDef>.GetNamed("HAR_Alien_EnslavedPrisoner");
        alienFirst = DefDatabase<HistoryEventDef>.GetNamed("HAR_Alien_EnslavedPrisonerNotPreviouslyEnslaved");
        alienSold = DefDatabase<HistoryEventDef>.GetNamed("HAR_Alien_SoldSlave");
        foreach (string prefix in new[] { "Slavery_", "HAR_Alien_Slavery_" })
        {
            foreach (string level in levels)
            {
                var thought = DefDatabase<ThoughtDef>.GetNamed(prefix + level + "_SlavesInColony");
                thought.workerClass = typeof(SlavePresence);
                thought.thoughtClass = typeof(SlaveCountThought);
            }
            DefDatabase<ThoughtDef>.GetNamed(prefix + "Honorable_NoSlavesInColony").workerClass =
                typeof(SlavePresence);
        }
    }

    static void LabelRules(LoadedLanguage __instance)
    {
        if (__instance != LanguageDatabase.activeLanguage ||
            !(__instance.folderName.StartsWith("Russian", StringComparison.Ordinal) ||
              __instance.folderName.StartsWith("English", StringComparison.Ordinal))) return;
        LabelRule("Slavery", "Slavery_", "HSK_SameRace");
        LabelRule("HAR_AlienSlavery", "HAR_Alien_Slavery_", "HSK_OtherRace");
    }

    static void LabelRule(string issueName, string thoughtPrefix, string key)
    {
        var issue = DefDatabase<IssueDef>.GetNamed(issueName);
        issue.label = (key + "Slavery").Translate();
        issue.ClearCachedData();
        foreach (var level in levels)
        {
            var thought = DefDatabase<ThoughtDef>.GetNamed(thoughtPrefix + level + "_SlavesInColony");
            thought.stages[0].label = (key + "Slaves").Translate();
            var rule = DefDatabase<PreceptDef>.GetNamed(issueName + "_" + level);
            foreach (var comp in rule.comps)
                if (comp is PreceptComp_SituationalThought c && c.thought == thought)
                    c.description = (key + "PerSlave").Translate();
        }
        DefDatabase<ThoughtDef>.GetNamed(thoughtPrefix + "Honorable_NoSlavesInColony").stages[0].label =
            (key + "NoSlaves").Translate();
    }

    internal static bool Eligible(Pawn p) => p.IsColonist && !p.IsSlave && !p.IsPrisoner;

    internal static int Count(Pawn observer, ThoughtDef def)
    {
        if (!Eligible(observer)) return 0;
        var pawns = observer.GetCaravan()?.PawnsListForReading ??
            observer.MapHeld?.mapPawns.SpawnedPawnsInFaction(observer.Faction);
        if (pawns == null) return 0;
        bool alien = def.defName.StartsWith("HAR_", StringComparison.Ordinal);
        int count = 0;
        foreach (var other in pawns)
            if (other.IsSlave && other.Faction == observer.Faction &&
                differentRace(observer.def, other.def) == alien)
                count++;
        return count;
    }

    static bool IsRule(HistoryEventDef def) => def == HistoryEventDefOf.EnslavedPrisoner ||
        def == HistoryEventDefOf.EnslavedPrisonerNotPreviouslyEnslaved || def == HistoryEventDefOf.SoldSlave ||
        def == alienEnslaved || def == alienFirst || def == alienSold;

    static HistoryEvent ForObserver(HistoryEvent ev, Pawn observer, Pawn target)
    {
        if (observer == null || target == null) return ev;
        bool alien = differentRace(observer.def, target.def);
        if (ev.def == HistoryEventDefOf.EnslavedPrisoner || ev.def == alienEnslaved)
            ev.def = alien ? alienEnslaved : HistoryEventDefOf.EnslavedPrisoner;
        else if (ev.def == HistoryEventDefOf.EnslavedPrisonerNotPreviouslyEnslaved || ev.def == alienFirst)
            ev.def = alien ? alienFirst : HistoryEventDefOf.EnslavedPrisonerNotPreviouslyEnslaved;
        else if (ev.def == HistoryEventDefOf.SoldSlave || ev.def == alienSold)
            ev.def = alien ? alienSold : HistoryEventDefOf.SoldSlave;
        return ev;
    }

    static bool Actor(ref HistoryEvent __0)
    {
        if (!IsRule(__0.def) || !__0.args.TryGetArg(HistoryEventArgsNames.Doer, out Pawn actor)) return true;
        return Witness(ref __0, actor);
    }

    static bool Witness(ref HistoryEvent __0, Pawn __1)
    {
        if (!IsRule(__0.def)) return true;
        if (__1.IsSlave || __1.IsPrisoner) return false;
        if (__0.args.TryGetArg(HistoryEventArgsNames.Victim, out Pawn victim))
        {
            if (__1 == victim) return false;
            __0 = ForObserver(__0, __1, victim);
        }
        return true;
    }

    static HistoryEvent WithTarget(HistoryEvent ev, Pawn victim)
    {
        if (victim != null) ev.args.Add(victim.Named(HistoryEventArgsNames.Victim));
        return ev;
    }

    static HistoryEvent WardenRule(HistoryEvent ev, Pawn victim)
    {
        ev.args.TryGetArg(HistoryEventArgsNames.Doer, out Pawn actor);
        return ForObserver(WithTarget(ev, victim), actor, victim);
    }

    static bool CheckWarden(Pawn __0, Pawn __1)
    {
        if (__0?.Ideo == null || __1 == null) return true;
        var ev = new HistoryEvent(HistoryEventDefOf.EnslavedPrisoner, __0.Named(HistoryEventArgsNames.Doer));
        return IdeoUtility.DoerWillingToDo(WardenRule(ev, __1));
    }

    // Only the vanilla events that omit the prisoner need the extra argument.
    static IEnumerable<CodeInstruction> AddTarget(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        Type owner = original.DeclaringType;
        bool pending = false;
        int giftPawn = -1;
        if (owner == typeof(TransportersArrivalAction_GiveGift))
        {
            // The first pawn local is the passenger. The later one is the
            // colonist selected as the actor for this off-map gift.
            foreach (var local in original.GetMethodBody().LocalVariables)
                if (local.LocalType == typeof(Pawn)) { giftPawn = local.LocalIndex; break; }
            if (giftPawn < 0) throw new InvalidOperationException("Missing gift passenger in " + original);
        }
        int changed = 0;
        foreach (var code in instructions)
        {
            yield return code;
            if (code.opcode == OpCodes.Ldsfld && code.operand is FieldInfo field &&
                field.DeclaringType == typeof(HistoryEventDefOf) &&
                (field.Name == "EnslavedPrisoner" || field.Name == "EnslavedPrisonerNotPreviouslyEnslaved" ||
                 field.Name == "SoldSlave")) pending = true;
            if (!pending || code.opcode != OpCodes.Newobj ||
                !(code.operand is ConstructorInfo ctor) || ctor.DeclaringType != typeof(HistoryEvent)) continue;
            pending = false;
            changed++;
            if (owner == typeof(ITab_Pawn_Visitor))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(ITab), "SelPawn"));
            }
            else if (owner == typeof(WorkGiver_Warden_Enslave))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Castclass, typeof(Pawn));
            }
            else if (owner == typeof(GenGuest))
                yield return new CodeInstruction(OpCodes.Ldarg_1);
            else
                yield return CodeInstruction.LoadLocal(giftPawn);
            yield return CodeInstruction.Call(typeof(SlaveryByRace),
                owner == typeof(GenGuest) || owner == typeof(TransportersArrivalAction_GiveGift)
                    ? nameof(WithTarget) : nameof(WardenRule));
        }
        if (changed != (owner == typeof(GenGuest) ? 2 : 1))
            throw new InvalidOperationException("Unexpected slavery event sites in " + original);
    }

    static bool CanSell(HistoryEvent ev, Tradeable item) =>
        IdeoUtility.DoerWillingToDo(WardenRule(ev, item.AnyThing as Pawn));

    static IEnumerable<CodeInstruction> SaleUI(IEnumerable<CodeInstruction> instructions)
    {
        var check = AccessTools.Method(typeof(IdeoUtility), "DoerWillingToDo", new[] { typeof(HistoryEvent) });
        foreach (var code in instructions)
        {
            if (!code.Calls(check)) { yield return code; continue; }
            yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(code);
            yield return CodeInstruction.Call(typeof(SlaveryByRace), nameof(CanSell));
        }
    }

    static bool Selling(Pawn pawn, Faction buyer, out Pawn target)
    {
        target = pawn;
        return GuestUtility.IsSellingToSlavery(pawn, buyer);
    }

    static IEnumerable<CodeInstruction> Sale(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var check = AccessTools.Method(typeof(GuestUtility), "IsSellingToSlavery");
        var target = generator.DeclareLocal(typeof(Pawn));
        bool pending = false;
        foreach (var code in instructions)
        {
            if (code.Calls(check))
            {
                yield return new CodeInstruction(OpCodes.Ldloca, target).MoveLabelsFrom(code);
                yield return CodeInstruction.Call(typeof(SlaveryByRace), nameof(Selling));
                pending = true;
                continue;
            }
            yield return code;
            if (pending && code.opcode == OpCodes.Newobj && code.operand is ConstructorInfo ctor &&
                ctor.DeclaringType == typeof(HistoryEvent))
            {
                yield return new CodeInstruction(OpCodes.Ldloc, target);
                yield return CodeInstruction.Call(typeof(SlaveryByRace), nameof(WithTarget));
                pending = false;
            }
        }
    }
}

public sealed class SlavePresence : ThoughtWorker_Precept
{
    protected override ThoughtState ShouldHaveThought(Pawn p)
    {
        if (!SlaveryByRace.Eligible(p)) return false;
        bool none = def.defName.EndsWith("_NoSlavesInColony", StringComparison.Ordinal);
        return (SlaveryByRace.Count(p, def) == 0) == none;
    }
}

public sealed class SlaveCountThought : Thought_Situational
{
    public override float MoodOffset() => base.MoodOffset() * SlaveryByRace.Count(pawn, def);
}
