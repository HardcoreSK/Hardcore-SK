using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLocal;

// These are production priorities, not RimWorld reservations. Never forbid a thing,
// change its stackCount, or interfere with the game's physical hauling locks.
internal static class ReserveLedger
{
    internal sealed class Claim
    {
        internal readonly Bill_Production Owner;
        internal int Count;
        internal Claim(Bill_Production owner, int count) { Owner=owner; Count=count; }
    }

    private static readonly ConditionalWeakTable<Map,Plan> maps = new();
    private static int generation;
    internal static void Invalidate() => generation++;

    internal static bool Supported(Bill_Production b) =>
        b?.billStack?.billGiver is Building && b.recipe?.ingredients?.Count > 0 &&
        (b.repeatMode == BillRepeatModeDefOf.TargetCount || b.repeatMode == BillRepeatModeDefOf.RepeatCount ||
         b.repeatMode == BillRepeatModeDefOf.Forever);

    internal static Plan For(Map map, bool inspect=false)
    {
        var plan = maps.GetValue(map, m=>new Plan(m));
        plan.Refresh(inspect);
        return plan;
    }

    internal static float Age(Thing t) => t.TryGetComp<CompRottable>()?.RotProgressPct ?? 0f;

    internal sealed class Plan
    {
        private readonly Map map;
        private int version = -1;
        private int indexedAt = -1000;
        private int evaluatedAt = -1000;
        private readonly List<Bill_Production> orders = new();
        private readonly Dictionary<Thing, List<Claim>> claims = new();
        private readonly Dictionary<Thing,int> assigned = new();
        private readonly HashSet<Job> jobs = new();
        private readonly Dictionary<Bill,int> underway = new();
        private readonly List<Thing> sources = new();
        private readonly List<Thing> candidates = new();
        private readonly Dictionary<ThingDef,int> amounts = new();
        private readonly List<ThingDef> types = new();
        internal readonly HashSet<ThingDef> managed = new();
        internal readonly Dictionary<Bill_Production,int> batches = new();
        internal bool Active => orders.Count>0;
        internal Plan(Map map) { this.map=map; }

        internal void Refresh(bool inspect)
        {
            int tick=Find.TickManager.TicksGame;
            bool rebuild = version!=generation || tick-indexedAt>=120 || tick<indexedAt;
            if (rebuild)
            {
                version=generation;
                indexedAt=tick;
                orders.Clear();
                foreach (var b in map.listerBuildings.allBuildingsColonist)
                {
                    if (b is not IBillGiver giver || giver.BillStack==null) continue;
                    foreach (var bill in giver.BillStack.Bills)
                        if (bill is Bill_Production order && ReserveUi.Enabled(order) && Supported(order))
                            orders.Add(order);
                }
                // Priority within each table follows the displayed order. Across tables,
                // construction order breaks ties independently of map enumeration order.
                orders.Sort((x,y)=> {
                    var left=(Thing)x.billStack.billGiver;
                    var right=(Thing)y.billStack.billGiver;
                    return left==right ? x.billStack.Bills.IndexOf(x).CompareTo(y.billStack.Bills.IndexOf(y))
                        : left.thingIDNumber.CompareTo(right.thingIDNumber);
                });
            }
            // Work is demand driven. Rendering an inspection pane never forces a
            // complete scan on every frame. A new search can refresh every game tick.
            if (!rebuild && (!Active || tick-evaluatedAt < (inspect ? 30 : 1))) return;
            evaluatedAt=tick;
            claims.Clear();
            managed.Clear();
            batches.Clear();
            assigned.Clear();
            underway.Clear();
            if (!Active) return;
            ReadJobs();
            sources.Clear();
            foreach (var source in map.haulDestinationManager.AllHaulSourcesListForReading)
                if (source.HaulSourceEnabled && source is Thing {Spawned:true} t && !t.IsForbidden(Faction.OfPlayer))
                    ThingOwnerUtility.GetAllThingsRecursively(source, sources);
            foreach (var bill in orders)
            {
                if (bill.deleted || bill.suspended || !ReserveUi.Enabled(bill) ||
                    bill.billStack?.billGiver is not Building {Spawned:true} table || table.Map!=map ||
                    !bill.recipe.AvailableNow || table.IsForbidden(Faction.OfPlayer)) continue;
                int runs=Required(bill);
                bool unfinished = bill is Bill_ProductionWithUft uft && uft.BoundUft!=null;
                int busy=underway.TryGetValue(bill,out int n) ? n : 0;
                runs -= Math.Max(busy,unfinished ? 1 : 0);
                if (runs<=0) continue;
                batches[bill]=runs;
                foreach(var ingredient in bill.recipe.ingredients)
                    Allocate(bill,table,ingredient,runs);
            }
            candidates.Clear();
            sources.Clear();
        }

        private static int Required(Bill_Production b)
        {
            if (b.repeatMode==BillRepeatModeDefOf.Forever) return 1;
            if (b.repeatMode==BillRepeatModeDefOf.RepeatCount) return Math.Max(b.repeatCount,0);
            // Use the active counter including storage groups, quality, etc. Do not
            // call ShouldDoNow from an inspector: that mutates a bill's pause state.
            int stock=b.recipe.WorkerCounter.CountProducts(b);
            if (stock>=b.targetCount || (b.paused && b.pauseWhenSatisfied && stock>b.unpauseWhenYouHave))
                return 0;
            int yield = b.recipe.products?.Count>0 ? Math.Max(1,b.recipe.products[0].count) : 1;
            return 1+(b.targetCount-stock-1)/yield;
        }

        private void ReadJobs()
        {
            jobs.Clear();
            foreach (var r in map.reservationManager.ReservationsReadOnly)
            {
                var job=r.Job;
                if (job?.bill is not Bill_Production b || !jobs.Add(job)) continue;
                underway.TryGetValue(b,out int n);
                underway[b]=n+1;
                // The HSK batching driver may also leave targetB in the queue.
                bool listed=false;
                if (job.targetQueueB!=null && job.countQueue!=null)
                    for(int i=0;i<Math.Min(job.targetQueueB.Count,job.countQueue.Count);i++)
                    {
                        var t=job.targetQueueB[i].Thing;
                        if(t==job.targetB.Thing) listed=true;
                        Assigned(t,job.countQueue[i]);
                    }
                if(!listed) Assigned(job.targetB.Thing,job.count);
                if(job.placedThings!=null)
                    foreach(var part in job.placedThings) Assigned(part.thing,part.Count);
            }
            jobs.Clear();
        }

        private void Assigned(Thing t,int n)
        {
            if(t==null || n<=0 || !t.Spawned) return;
            assigned.TryGetValue(t,out int prev);
            assigned[t]=Math.Min(t.stackCount,prev+n);
        }

        internal int Free(Thing t, Bill forBill=null, bool emergency=false)
        {
            int free=t.stackCount;
            if (claims.TryGetValue(t,out var parts))
                foreach (var p in parts)
                    if (p.Owner!=forBill && !(emergency && ReserveUi.AllowEmergency(p.Owner) && ReserveHunger.FoodIngredient(t.def)))
                        free-=p.Count;
            return Math.Max(0,free);
        }

        internal bool CanSpareFood()
        {
            foreach(var pair in claims)
                if (ReserveHunger.FoodIngredient(pair.Key.def))
                    foreach(var claim in pair.Value)
                        if(ReserveUi.AllowEmergency(claim.Owner)) return true;
            return false;
        }

        private int Remaining(Thing t) => Math.Max(0,Free(t)-(assigned.TryGetValue(t,out int busy)?busy:0));

        private void Take(Thing t,int count,Bill_Production bill)
        {
            if(count<=0) return;
            if (!claims.TryGetValue(t,out var parts)) claims[t]=parts=new List<Claim>(1);
            if(parts.Count>0 && parts[parts.Count-1].Owner==bill) parts[parts.Count-1].Count+=count;
            else parts.Add(new Claim(bill,count));
        }

        private void Allocate(Bill_Production bill, Building table, IngredientCount slot, int runs)
        {
            candidates.Clear();
            amounts.Clear();
            types.Clear();
            float radius=bill.ingredientSearchRadius;
            var center=table.Position;
            var recipe=bill.recipe;
            void Consider(Thing item)
            {
                if (item.Destroyed || item.MapHeld!=map || item.IsForbidden(Faction.OfPlayer) ||
                    (item.PositionHeld-center).LengthHorizontalSquared>=radius*radius ||
                    !slot.filter.Allows(item) || !bill.IsFixedOrAllowedIngredient(item) ||
                    (!slot.IsFixedIngredient && !bill.ingredientFilter.Allows(item))) return;
                int free=Remaining(item);
                if (free==0 || (recipe.ignoreIngredientCountTakeEntireStacks && free!=item.stackCount)) return;
                if (!map.reachability.CanReach(table.InteractionCell, item.PositionHeld, PathEndMode.ClosestTouch,
                    TraverseParms.For(TraverseMode.PassDoors, Danger.Deadly))) return;
                candidates.Add(item);
                amounts.TryGetValue(item.def,out int existing);
                amounts[item.def]=existing+free;
            }
            foreach(var def in slot.filter.AllowedThingDefs)
            {
                if (!slot.IsFixedIngredient && !bill.ingredientFilter.Allows(def)) continue;
                managed.Add(def);
                foreach(var t in map.listerThings.ThingsOfDef(def)) Consider(t);
            }
            foreach(var t in sources)
                if(!t.Spawned && slot.filter.Allows(t.def)) Consider(t);
            if (candidates.Count==0) return;
            candidates.Sort((x,y)=>{
                int rot=Age(x).CompareTo(Age(y));
                if(rot!=0) return rot;
                int dist=(x.PositionHeld-center).LengthHorizontalSquared.CompareTo((y.PositionHeld-center).LengthHorizontalSquared);
                return dist!=0 ? dist : x.thingIDNumber.CompareTo(y.thingIDNumber);
            });
            if (recipe.ignoreIngredientCountTakeEntireStacks)
            {
                foreach(var t in candidates)
                {
                    Take(t,Remaining(t),bill);
                    if(--runs<=0) break;
                }
                return;
            }
            if (recipe.allowMixingIngredients)
            {
                // In mixed recipes a count can represent nutrition or volume. Keep
                // rounding per batch, even when one stack can cover many batches.
                float full=slot.GetBaseCount(), left=full;
                if (full<=0f) return;
                foreach (var t in candidates)
                {
                    float unit=recipe.IngredientValueGetter.ValuePerUnitOf(t.def);
                    if(unit<=0f) continue;
                    int free=Remaining(t), used=0;
                    while (free>0 && runs>0)
                    {
                        int need=Math.Max(1,(int)Math.Ceiling(left/unit));
                        int copies=left==full ? Math.Min(free/need,runs) : 0;
                        if (copies>0)
                        {
                            free-=copies*need;
                            used+=copies*need;
                            runs-=copies;
                            continue;
                        }
                        int n=Math.Min(free,need);
                        free-=n;
                        used+=n;
                        left-=n*unit;
                        if(left<=0.0001f) { runs--; left=full; }
                    }
                    Take(t,used,bill);
                    if(runs<=0) break;
                }
                return;
            }
            // A no-mix batch must be made from one material. Prefer complete
            // batches over fragments, then protect one best partial batch.
            var seen=new HashSet<ThingDef>();
            foreach(var t in candidates) if(seen.Add(t.def)) types.Add(t.def);
            ThingDef partialDef=null;
            float best=0f;
            foreach (var def in types)
            {
                int need=slot.CountRequiredOfFor(def,recipe,bill);
                if(need<=0) continue;
                int have=amounts[def];
                int copies=Math.Min(runs,have/need);
                float fraction=(have%need)/(float)need;
                if(fraction>best) { best=fraction; partialDef=def; }
                if(copies==0) continue;
                int left=copies*need;
                foreach(var t in candidates)
                    if(t.def==def)
                    {
                        int n=Math.Min(left,Remaining(t));
                        Take(t,n,bill);
                        left-=n;
                        if(left==0) break;
                    }
                runs-=copies;
                if(runs<=0) return;
            }
            if(partialDef!=null)
                foreach(var t in candidates) if(t.def==partialDef) Take(t,Remaining(t),bill);
        }

        internal string ForStack(Thing t)
        {
            if(!claims.TryGetValue(t,out var parts)) return null;
            return "HSKIR_Stack".Translate(t.stackCount-Free(t), Free(t)) + "\n" +
                string.Join("\n",parts.Select(p=>"HSKIR_For".Translate(p.Count,p.Owner.LabelCap).ToString()));
        }

        internal string ForOrder(Bill_Production bill)
        {
            if (!batches.TryGetValue(bill,out var n)) return "HSKIR_NoNeed".Translate();
            var totals=new Dictionary<ThingDef,int>();
            foreach(var kv in claims)
                foreach(var part in kv.Value)
                    if(part.Owner==bill)
                    {
                        totals.TryGetValue(kv.Key.def,out int amount);
                        totals[kv.Key.def]=amount+part.Count;
                    }
            string list=totals.Count>0 ? string.Join(", ",totals.Select(k=>k.Key.label+" × "+k.Value)) :
                "HSKIR_Missing".Translate().ToString();
            return "HSKIR_Order".Translate(n,list);
        }
    }

    internal static string Describe(Thing t) => t?.Map==null ? null : For(t.Map,true).ForStack(t);
    internal static string Describe(Bill_Production b) => !ReserveUi.Enabled(b) || b.Map==null ? null : For(b.Map,true).ForOrder(b);
}
