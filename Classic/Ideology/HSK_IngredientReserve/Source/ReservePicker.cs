using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class ReservePicker
{
    private static readonly Type Worker=typeof(WorkGiver_DoBill);
    private static readonly MethodInfo FindIngredients=AccessTools.Method(Worker,"TryFindBestBillIngredients");
    private struct View
    {
        internal ReserveLedger.Plan plan;
        internal Bill bill;
        internal bool emergency;
        internal List<ThingCount> chosen;
    }
    [ThreadStatic] private static View current;
    [ThreadStatic] private static Bill retry;

    static ReservePicker()
    {
        var h=new Harmony("hsk.custom.ingredientreserve");
        HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(ReservePicker),name);
        var counts=Patch(nameof(LimitCounts));
        h.Patch(AccessTools.Method(AccessTools.Inner(Worker,"DefCountList"),"GenerateFrom"),transpiler:counts);
        h.Patch(AccessTools.Method(Worker,"TryFindBestIngredientsInSet_NoMixHelper"),transpiler:counts);
        h.Patch(AccessTools.Method(Worker,"TryFindBestBillIngredientsInSet_AllowMix"),transpiler:counts);
        h.Patch(AccessTools.Method(Worker,"TryFindBestBillIngredientsInSet"),prefix:Patch(nameof(Begin)),
            postfix:Patch(nameof(Finish)),finalizer:Patch(nameof(Restore)));
        var fallback=Patch(nameof(IfHungry));
        fallback.priority=Priority.Last;
        h.Patch(FindIngredients,postfix:fallback);
        var reset=new HarmonyMethod(typeof(ReserveLedger),nameof(ReserveLedger.Invalidate));
        foreach (var method in new[]{"AddBill","Delete","Reorder"})
            h.Patch(AccessTools.Method(typeof(BillStack),method),postfix:reset);
        h.Patch(AccessTools.DeclaredMethod(typeof(Bill_Production),"Notify_IterationCompleted"),postfix:reset);
        ReserveUi.Install(h);
    }

    // Patch the amounts read by the two vanilla solvers and their per-def sum.
    // Keep actual item identity, filters, distances, reservations and modded sort rules.
    private static IEnumerable<CodeInstruction> LimitCounts(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var field=AccessTools.Field(typeof(Thing),"stackCount");
        bool mix=original.Name.EndsWith("_AllowMix",StringComparison.Ordinal);
        var call=AccessTools.Method(typeof(ReservePicker),mix ? nameof(MixedCount) : nameof(VisibleCount));
        int changed=0;
        foreach(var instruction in instructions)
        {
            if(instruction.LoadsField(field))
            {
                instruction.opcode=OpCodes.Call;
                instruction.operand=call;
                changed++;
            }
            yield return instruction;
        }
        if(changed!=1) throw new InvalidOperationException($"HSK Ingredient Reserve: expected one count read in {original}, found {changed}");
    }

    private static int VisibleCount(Thing t) => current.plan==null ? t.stackCount :
        current.plan.Free(t,current.bill,current.emergency);

    private static int MixedCount(Thing t) => current.plan==null || !current.plan.managed.Contains(t.def)
        ? t.stackCount : Math.Max(0,VisibleCount(t)-ThingCountUtility.CountOf(current.chosen,t));

    private static void Begin(ref List<Thing> availableThings, Bill bill, List<ThingCount> chosen, out View __state)
    {
        __state=current;
        current=default;
        if(bill is not Bill_Production || availableThings.Count==0 || bill.Map==null) return;
        var plan=ReserveLedger.For(bill.Map);
        if(!plan.Active || plan.managed.Count==0) return;
        bool affected=false;
        foreach(var t in availableThings)
            if(plan.managed.Contains(t.def)) { affected=true; break; }
        if(!affected) return;
        current=new View { plan=plan, bill=bill, emergency=bill==retry, chosen=chosen };
        // The region search reuses its candidate list. Never remove things from it.
        var filtered=new List<Thing>(availableThings.Count);
        foreach(var t in availableThings)
        {
            int free=VisibleCount(t);
            if(free>0 && (!bill.recipe.ignoreIngredientCountTakeEntireStacks || free==t.stackCount))
                filtered.Add(t);
        }
        availableThings=filtered;
    }

    private static void Restore(View __state) => current=__state;

    private static void Finish(List<Thing> availableThings, Bill bill, List<ThingCount> chosen, ref bool __result)
    {
        if(!__result || current.plan==null) return;
        foreach(var part in chosen)
            if(current.plan.managed.Contains(part.Thing.def) && ThingCountUtility.CountOf(chosen,part.Thing)>VisibleCount(part.Thing))
            {
                chosen.Clear();
                __result=false;
                return;
            }
        // Only exchange perishable raw food in the set already approved by the
        // pawn. Preserve recipe slots, special filters and the selected totals.
        if(!bill.recipe.ignoreIngredientCountTakeEntireStacks)
            PreferFreshness(availableThings,bill,chosen);
    }

    private static void PreferFreshness(List<Thing> available, Bill bill, List<ThingCount> chosen)
    {
        var plan=current.plan;
        HashSet<ThingDef> done=null;
        foreach(var part in chosen)
        {
            var def=part.Thing.def;
            if(!plan.managed.Contains(def) || !ReserveHunger.FoodIngredient(def) ||
                part.Thing.TryGetComp<CompRottable>()==null) continue;
            (done??=new HashSet<ThingDef>()).Add(def);
        }
        if(done==null) return;
        foreach(var def in done)
        {
            var choices=new List<(Thing item,int rank,float age,int index)>();
            for(int i=0;i<available.Count;i++)
            {
                var t=available[i];
                if(t.def!=def) continue;
                int ordinary=plan.Free(t,bill);
                int rank=ordinary>plan.Free(t) ? 0 : ordinary>0 ? 1 : 2;
                float age=ReserveLedger.Age(t);
                choices.Add((t,rank,rank==0 ? age : -age,i));
            }
            if(choices.Count<2) continue;
            var first=choices[0].item;
            bool equivalent=true;
            foreach(var choice in choices)
            {
                var t=choice.item;
                if(t.Stuff!=first.Stuff || bill.ingredientFilter.Allows(t)!=bill.ingredientFilter.Allows(first)) equivalent=false;
                foreach(var slot in bill.recipe.ingredients)
                    if(slot.filter.Allows(t)!=slot.filter.Allows(first)) equivalent=false;
                if(!equivalent) break;
            }
            if(!equivalent) continue;
            int amount=0;
            foreach(var tc in chosen) if(tc.Thing.def==def) amount+=tc.Count;
            choices.Sort((x,y)=>{
                int rank=x.rank.CompareTo(y.rank);
                if(rank!=0) return rank;
                int age=x.age.CompareTo(y.age);
                return age!=0 ? age : x.index.CompareTo(y.index);
            });
            var replacement=new List<ThingCount>();
            // During a famine exhaust the ordinary portion before using any reserve.
            for(int pass=0;pass<=(current.emergency?1:0) && amount>0;pass++)
                foreach(var choice in choices)
                {
                    var t=choice.item;
                    int take=Math.Min(amount,plan.Free(t,bill,pass==1)-ThingCountUtility.CountOf(replacement,t));
                    if(take<=0) continue;
                    ThingCountUtility.AddToList(replacement,t,take);
                    amount-=take;
                    if(amount==0) break;
                }
            // Another mod may have supplied an extra ingredient outside this set.
            if(amount!=0) continue;
            int index=chosen.FindIndex(x=>x.Thing.def==def);
            chosen.RemoveAll(tc=>tc.Thing.def==def);
            chosen.InsertRange(index,replacement);
        }
    }

    // Give the whole ordinary search (including other mods' alternatives) first chance.
    private static void IfHungry(Bill bill, Pawn pawn, Thing billGiver, List<ThingCount> chosen,
        List<IngredientCount> missingIngredients, ref bool __result)
    {
        if(__result || retry!=null || bill is not Bill_Production || bill.Map==null ||
            !ReserveHunger.IsMeal(bill) || !ReserveLedger.For(bill.Map).Active || !ReserveHunger.IsEmergency(bill.Map) ||
            !ReserveLedger.For(bill.Map).CanSpareFood()) return;
        try
        {
            retry=bill;
            __result=(bool)FindIngredients.Invoke(null,new object[]{bill,pawn,billGiver,chosen,missingIngredients});
        }
        finally { retry=null; }
    }
}
