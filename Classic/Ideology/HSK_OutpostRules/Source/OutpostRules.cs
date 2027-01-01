using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Outposts;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Vehicles;

namespace HskLocal;

// The map owns deployed pawns. A pawn must never be deep-saved in both lists.
public sealed class RemoteAttack : IncidentWorker
{
    internal static readonly AccessTools.FieldRef<Outpost, List<Pawn>> Roster =
        AccessTools.FieldRefAccess<Outpost, List<Pawn>>("occupants");

    private static IEnumerable<Outpost> Candidates()
    {
        return Find.WorldObjects.AllWorldObjects.OfType<Outpost>().Where(o =>
            o.Faction == Faction.OfPlayer && !o.Packing && !o.HasMap && o.raidPoints <= 0 &&
            o.PawnCount >= 2 && o.AllPawns.All(p => p.IsFreeColonist && !p.Dead && !p.Spawned)
            && o.CapablePawns.Any() && o.Tile.Valid);
    }

    protected override bool CanFireNowSub(IncidentParms parms) =>
        parms.target is Map m && m.IsPlayerHome && Candidates().Any() &&
        !Find.WorldObjects.AllWorldObjects.OfType<Outpost>().Any(o => o.raidPoints > 0);

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        if (!CanFireNowSub(parms) || !Candidates().TryRandomElement(out var op)) return false;
        // The standard raid worker still selects equipment, tactics, and groups.
        var enemies = Find.FactionManager.AllFactionsVisible.Where(f => f.HostileTo(Faction.OfPlayer)
            && f.def.humanlikeFaction && !f.defeated &&
            f.def.pawnGroupMakers?.Any(p => p.kindDef == PawnGroupKindDefOf.Combat) == true);
        if (!enemies.TryRandomElement(out var faction)) return false;
        float points = Math.Min(120f + op.PawnCount * 125f, Math.Max(200f, parms.points * .55f));
        op.raidPoints = points;
        op.raidFaction = faction;
        try
        {
            var map = GetOrGenerateMapUtility.GetOrGenerateMap(op.Tile, new IntVec3(120,1,120), null);
            if (map?.Parent != op) return false;
            IntVec3 spot = CellFinder.RandomClosewalkCellNear(map.Center, map, 15);
            foreach (var pawn in op.AllPawns.ToArray())
            {
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(spot, map, 6);
                GenSpawn.Spawn(pawn, cell, map);
                Roster(op).Remove(pawn);
            }
            var raid = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            raid.points = points;
            raid.faction = faction;
            raid.forced = true;
            raid.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            raid.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            if (!IncidentDefOf.RaidEnemy.Worker.TryExecute(raid)) return false;
            Find.LetterStack.ReceiveLetter("HSKRemoteAttack".Translate(op.Label),
                "HSKRemoteDesc".Translate(op.Label), LetterDefOf.ThreatBig, new TargetInfo(spot,map));
            return true;
        }
        finally
        {
            if (!op.HasMap) Reset(op);
            else if (!GenHostility.AnyHostileActiveThreatToPlayer(op.Map)) Recall(op);
        }
    }

    private static void Reset(Outpost op)
    {
        op.raidPoints = 0;
        op.raidFaction = null;
        op.RecachePawnTraits();
    }

    public static bool Recall(Outpost op)
    {
        var map = op.Map;
        if (op.raidPoints <= 0 || map == null || GenHostility.AnyHostileActiveThreatToPlayer(map)) return false;
        var survivors = map.mapPawns.FreeColonistsSpawned.ToList();
        if (map.mapPawns.AllPawnsSpawned.Any(p => p.IsPrisonerOfColony || p.IsSlaveOfColony)) return false;
        if (map.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer && !survivors.Contains(p))
            || survivors.Any(p => p.carryTracker?.CarriedThing != null || p.InMentalState)) return false;
        foreach (var p in survivors)
        {
            p.DeSpawn();
            Roster(op).Add(p);
        }
        Reset(op);
        Current.Game.DeinitAndRemoveMap(map, false);
        if (op.PawnCount == 0) op.Destroy();
        return true;
    }
}

[StaticConstructorOnStartup]
internal static class OutpostRules
{
    private static readonly Harmony H = new Harmony("hsk.custom.remote");
    static OutpostRules()
    {
        H.Patch(AccessTools.Method(AccessTools.TypeByName("Vehicles.Patch_Construction"), "CompleteConstructionVehicle"),
            transpiler:new HarmonyMethod(typeof(OutpostRules),nameof(BuildVehicle)));
        foreach (var target in new[]{ "Vehicles.VehiclePathFollower:ConfigureSearchSettings",
            "Vehicles.AccelerationController:Recalculate" })
            H.Patch(AccessTools.Method(target), prefix:new HarmonyMethod(typeof(OutpostRules),nameof(DelayUntilLoaded)));
        H.Patch(AccessTools.Method(typeof(Game),nameof(Game.FinalizeInit)),
            prefix:new HarmonyMethod(typeof(OutpostRules),nameof(ResumeVehicles)));
        void Patch(MethodBase m, string name, bool post = false)
        {
            var method = new HarmonyMethod(typeof(OutpostRules),name);
            H.Patch(m, prefix:post ? null : method, postfix:post ? method : null);
        }
        foreach (var t in DefDatabase<WorldObjectDef>.AllDefs.Select(d => d.worldObjectClass)
            .Where(t => typeof(Outpost).IsAssignableFrom(t)).Append(typeof(Outpost))
            .Append(typeof(Outpost_ChooseResult)).Distinct())
        {
            foreach (string key in new[]{"Tick","TickInterval","GetGizmos","GetCaravanGizmos","GetInspectString","RecachePawnTraits"})
            {
                var m = AccessTools.DeclaredMethod(t,key);
                if (m == null) continue;
                string prefix = key switch {
                    "GetGizmos" => nameof(Commands), "GetCaravanGizmos" => nameof(Commands),
                    "GetInspectString" => nameof(Inspect), _ => nameof(Idle)
                };
                Patch(m,prefix);
            }
        }
        Patch(AccessTools.Method(typeof(Outpost),"TickInterval"),nameof(DefeatCheck),true);
        Patch(AccessTools.Method(typeof(Outpost),"AddPawn"),nameof(CheckPawn));
        Patch(AccessTools.Constructor(typeof(Dialog_CreateCamp),new[]{typeof(Caravan)}),nameof(Camp),true);
        Patch(AccessTools.Method(AccessTools.TypeByName("VOE.Outpost_Artillery"),"Fire"),nameof(Barrage));
        Patch(AccessTools.Method(AccessTools.TypeByName("VOE.Outpost_Scavenging"),"ProducedThings"),nameof(Salvage));
        H.Patch(AccessTools.Method(typeof(ChunkSearch), "DetermineStartRegions"),
            transpiler:new HarmonyMethod(typeof(OutpostRules),nameof(StartRegions)));
    }

    // VF 1.7 tests walkability, then queues a region even when the vehicle's
    // footprint has no region yet. Reuse its existing eight-neighbour search
    // in this case. Keep normal traversal rules and all destination checks.
    private static IEnumerable<CodeInstruction> StartRegions(IEnumerable<CodeInstruction> instructions,
        ILGenerator generator)
    {
        var code = instructions.ToList();
        int walk = code.FindIndex(c => c.operand is MethodInfo m && m.Name == "WalkableFast");
        int query = code.FindIndex(c => c.operand is MethodInfo m && m.Name == "GetValidRegionAt");
        if (walk < 0 || query < walk + 2 || query + 1 >= code.Count ||
            (code[walk+1].opcode != OpCodes.Brfalse_S && code[walk+1].opcode != OpCodes.Brfalse) ||
            code[walk+1].operand is not Label neighbors)
            throw new InvalidOperationException("Unexpected Vehicle Framework region search. Review StartRegions.");
        var normal = generator.DefineLabel();
        code[query+1].labels.Add(normal);
        code.InsertRange(query+1, new[] {
            new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Brtrue, normal),
            new CodeInstruction(OpCodes.Pop), new CodeInstruction(OpCodes.Br, neighbors)
        });
        return code;
    }

    // During Scribe.LoadingVars faction relations are not resolved. During
    // PostLoadInit the acceleration controller may precede the armour components.
    // Run the two original VF methods once their dependencies are available.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game,
        List<(MethodBase method,object target)>> pending = new();

    private static bool DelayUntilLoaded(object __instance, MethodBase __originalMethod)
    {
        if (Scribe.mode != LoadSaveMode.LoadingVars && Scribe.mode != LoadSaveMode.ResolvingCrossRefs
            && Scribe.mode != LoadSaveMode.PostLoadInit) return true;
        if (Current.Game == null) return true;
        var calls = pending.GetOrCreateValue(Current.Game);
        var item = (__originalMethod,__instance);
        if (!calls.Contains(item)) calls.Add(item);
        return false;
    }

    private static void ResumeVehicles(Game __instance)
    {
        if (!pending.TryGetValue(__instance, out var calls)) return;
        pending.Remove(__instance);
        foreach (var call in calls) call.method.Invoke(call.target, null);
        Log.Message($"[HSK integration] Vehicle state restored after loading ({calls.Count} calls).");
    }

    // VehicleSpawner already assigns the worker faction on VF 1.7. Repeating
    // SetFaction also repeats pawn bookkeeping. Keep the call for actual changes.
    private static IEnumerable<CodeInstruction> BuildVehicle(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            if (instruction.operand is MethodInfo m && m.Name == "SetFaction"
                && typeof(Thing).IsAssignableFrom(m.DeclaringType) &&
                m.GetParameters().Select(x => x.ParameterType).SequenceEqual(new[]{typeof(Faction),typeof(Pawn)}))
            {
                instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(OutpostRules),nameof(EnsureFaction));
            }
            yield return instruction;
        }
    }

    private static void EnsureFaction(Thing thing, Faction faction, Pawn recruiter)
    {
        if (thing.Faction != faction) thing.SetFaction(faction, recruiter);
    }

    // Check only deployed outposts. A lost garrison must not leave the map or
    // the storyteller locked. Defer removal until after the world tick.
    private static void DefeatCheck(Outpost __instance)
    {
        var op = __instance;
        if (op.raidPoints <= 0 || !op.HasMap || op.PawnCount != 0 ||
            op.Map.mapPawns.AnyPawnBlockingMapRemoval) return;
        op.raidPoints = -1;
        LongEventHandler.QueueLongEvent(() => {
            if (op.Destroyed || !op.Spawned || !op.HasMap) return;
            if (op.Map.mapPawns.AnyPawnBlockingMapRemoval) { op.raidPoints = 1; return; }
            Find.LetterStack.ReceiveLetter("Outposts.Abandoned".Translate(),
                "Outposts.Abandoned.Desc".Translate(op.Label), LetterDefOf.NegativeEvent);
            op.Destroy();
        }, null, false, null);
    }

    private static bool Idle(Outpost __instance) => __instance.raidPoints == 0;
    private static bool Inspect(Outpost __instance, ref string __result)
    {
        if (Idle(__instance)) return true;
        __result = "HSKRemoteAttack".Translate(__instance.Label);
        return false;
    }

    private static bool Commands(Outpost __instance, ref IEnumerable<Gizmo> __result)
    {
        if (Idle(__instance)) return true;
        __result = Actions(__instance);
        return false;
    }

    private static IEnumerable<Gizmo> Actions(Outpost op)
    {
        if (!op.HasMap) yield break;
        yield return new Command_Action {
            defaultLabel = "HSKRemoteView".Translate(), defaultDesc = "HSKRemoteDesc".Translate(op.Label),
            action = () => CameraJumper.TryJump(new GlobalTargetInfo(op.Map.Center,op.Map))
        };
        var finish = new Command_Action {
            defaultLabel = "HSKRemoteRecall".Translate(), defaultDesc = "HSKRemoteLoss".Translate(),
            action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "HSKRemoteLoss".Translate(), () => {
                    if (!RemoteAttack.Recall(op)) Messages.Message("HSKRemoteWait".Translate(), MessageTypeDefOf.RejectInput);
                }))
        };
        if (GenHostility.AnyHostileActiveThreatToPlayer(op.Map)) finish.Disable("HSKRemoteWait".Translate());
        yield return finish;
    }

    // VF 1.7 no longer exposes the RemoveAllPawns method invoked by VEF.
    private static bool CheckPawn(Outpost __instance, Pawn pawn) =>
        Idle(__instance) && pawn is not VehiclePawn && pawn.GetCaravan()?.PawnsListForReading.Any(p=>p is VehiclePawn) != true;

    private static void Camp(Caravan creator, Dictionary<WorldObjectDef,Pair<string,string>> ___validity)
    {
        var drilling = DefDatabase<WorldObjectDef>.GetNamedSilentFail("Outpost_Drilling");
        var tech = DefDatabase<ResearchProjectDef>.GetNamed("Oil_Industry_C2");
        if (drilling != null && ___validity.TryGetValue(drilling, out var item) && !tech.IsFinished)
            ___validity[drilling] = new Pair<string,string>("HSKRemoteTech".Translate(tech.LabelCap), item.Second);
        if (!creator.PawnsListForReading.Any(p => p is VehiclePawn)) return;
        foreach (var key in ___validity.Keys.ToArray())
            ___validity[key] = new Pair<string,string>("HSKRemoteDismount".Translate(), ___validity[key].Second);
    }

    // VOE normally materialises vanilla shells for free on the destination map.
    // Send CE world projectiles from the outpost instead. Charge one round per
    // gunner, preserve the VOE cooldown, and use CE for the terminal trajectory.
    private static bool Barrage(Outpost __instance, GlobalTargetInfo target,
        ref int ___cooldownTicksLeft, int ___CooldownTicks)
    {
        var op = __instance;
        if (!Idle(op) || ___cooldownTicksLeft > 0) return false;
        var crew = op.CapablePawns.ToArray();
        var ammo = ThingDef.Named("Shell_HighExplosive");
        var projectile = ThingDef.Named("Bullet_81mmMortarShell_HE");
        var props = (CombatExtended.ProjectilePropertiesCE)projectile.projectile;
        if (target.Map == null || !target.Cell.InBounds(target.Map) || op.Tile == target.Tile ||
            target.Map.IsPocketMap || Find.WorldGrid.ApproxDistanceInTiles(op.Tile, target.Tile) >
                Math.Min(op.Range, props.shellingProps.range))
        {
            Messages.Message("HSKRemoteRange".Translate(props.shellingProps.range), MessageTypeDefOf.RejectInput);
            return false;
        }
        var stock = op.Things.Where(t => t.def == ammo && !t.Destroyed).ToArray();
        if (crew.Length == 0)
        {
            Messages.Message("HSKRemoteCrew".Translate(), MessageTypeDefOf.RejectInput);
            return false;
        }
        if (stock.Sum(t => t.stackCount) < crew.Length)
        {
            Messages.Message("HSKRemoteAmmo".Translate(ammo.LabelCap, crew.Length), MessageTypeDefOf.RejectInput);
            return false;
        }
        int fired = 0;
        foreach (var pawn in crew)
        {
            var shell = (CombatExtended.TravelingShell)WorldObjectMaker.MakeWorldObject(
                DefDatabase<WorldObjectDef>.GetNamed("TravelingShell"));
            shell.SetFaction(op.Faction);
            shell.Tile = op.Tile;
            shell.launcher = pawn;
            shell.shellDef = projectile;
            shell.equipmentDef = ThingDef.Named("Turret_Mortar");
            shell.globalSource = new GlobalTargetInfo(op);
            int skill = (pawn.skills.GetSkill(SkillDefOf.Shooting).Level +
                pawn.skills.GetSkill(SkillDefOf.Intellectual).Level) / 2;
            int radius = Math.Max(1, (20-skill)/4);
            var impact = GenRadial.RadialCellsAround(target.Cell,radius,true)
                .Where(c => c.InBounds(target.Map)).RandomElement();
            shell.globalTarget = new GlobalTargetInfo(impact, target.Map);
            Find.WorldObjects.Add(shell);
            if (!shell.TryTravel(op.Tile, target.Tile))
            {
                shell.Destroy();
                break;
            }
            var stack = stock.First(t => !t.Destroyed && t.stackCount > 0);
            if (stack.stackCount == 1) op.TakeItem(stack).Destroy();
            else stack.SplitOff(1).Destroy();
            fired++;
        }
        if (fired > 0)
            ___cooldownTicksLeft = (int)Math.Round(___CooldownTicks * OutpostsMod.Settings.TimeMultiplier);
        return false;
    }

    // Never draw from vanilla quest rewards. Unprocessed goods still need local workshops.
    private static bool Salvage(Outpost __instance, ref IEnumerable<Thing> __result)
    {
        var workers = __instance.CapablePawns.ToList();
        if (workers.Count == 0) { __result = Array.Empty<Thing>(); return false; }
        var product = ThingDef.Named(new[]{"Iron","Tin","Copper","Coal"}[Rand.Range(0,4)]);
        int skill = workers.Sum(p => p.skills?.GetSkill(SkillDefOf.Construction)?.Level ?? 0);
        var t = ThingMaker.MakeThing(product);
        t.stackCount = Math.Min(product.stackLimit, Math.Min(45, workers.Count*3 + skill/2));
        __result = new[]{t};
        return false;
    }
}
