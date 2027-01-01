using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal.ScenarioWrecks;

[StaticConstructorOnStartup]
internal static class Policy
{
    internal static readonly string[] Names = { "ShipChunkDrop", "ResourcePodCrash", "MysteriousTransmission" };

    static Policy()
    {
        // Preserve the actual defs and workers, including the old sealed wreck's save hooks.
        foreach (var name in Names) DefDatabase<IncidentDef>.GetNamed(name).baseChance = 0f;
        // Affect the two ambient steps wherever inherited. Scenario parts use their own
        // scatterers and explicit counts, including the campaign starting supplies.
        DisableScatter("ScatterCrashedShipWrecks", "CrashedShipWreck");
        DisableScatter("ScatterShipWrecks", "ShipWreck");
        new Harmony("hsk.local.scenariowrecks").PatchAll(typeof(Policy).Assembly);
    }

    static void DisableScatter(string step, string expected)
    {
        if (DefDatabase<GenStepDef>.GetNamed(step).genStep is GenStep_ScatterThings s &&
            s.thingDef.defName == expected)
            s.count = 0;
        else Log.Error("[HSK ScenarioWrecks] Unexpected scatter step " + step);
    }

    internal static bool Blocked(IncidentWorker worker) =>
        worker.def?.defName is "ShipChunkDrop" or "ResourcePodCrash" or "MysteriousTransmission";
}

[HarmonyPatch]
internal static class NoNewWreck
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        // The dedicated MTB storyteller directly requests ShipChunkDrop. Forced
        // incidents can bypass all usual eligibility checks and weighted choices.
        yield return AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.CanFireNow));
        yield return AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute));
        foreach (var name in Policy.Names)
        {
            var type = DefDatabase<IncidentDef>.GetNamed(name).workerClass;
            yield return AccessTools.DeclaredMethod(type, "TryExecuteWorker");
        }
    }

    [HarmonyPriority(Priority.First)]
    static bool Prefix(IncidentWorker __instance, ref bool __result)
    {
        if (!Policy.Blocked(__instance)) return true;
        __result = false;
        return false;
    }
}

// Only SkyFall's ship branch looks for a chunk cell. Its own failure path
// returns false before spawning, messaging or recording a successful incident.
// Do not reroll into a meteorite, passenger, lightning storm or supply drop.
[HarmonyPatch(typeof(SK.Events.IncidentWorker_SkyFall), "TryFindShipChunkDropCell")]
internal static class NoSkyFallChunks
{
    static bool Prefix(ref IntVec3 pos, ref bool __result)
    {
        pos = IntVec3.Invalid;
        __result = false;
        return false;
    }
}

// The passenger incident mixes rescue pods and meteors. Track just the new
// meteors it launches, so scenario and already airborne meteors keep their rules.
internal static class PassengerMeteors
{
    static readonly ConditionalWeakTable<Thing, object> flying = new();
    internal static bool Contains(Thing thing) => flying.TryGetValue(thing, out _);
    internal static void Mark(Thing thing) => flying.GetOrCreateValue(thing);

    internal static void Launch(IntVec3 loc, Map map, int delay)
    {
        // Same as the void SK.SkyfallerUtil.MakeMeteoriteCrashingAt. Keep an
        // exact reference without a map search, new def or custom save class.
        var meteor = (SK.SkyfallerFlying)ThingMaker.MakeThing(ThingDef.Named("MeteoriteFlying"));
        Mark(meteor);
        GenSpawn.Spawn(meteor, loc, map);
        meteor.ticksToImpact += delay;
    }
}

[HarmonyPatch(typeof(SK.Events.IncidentWorker_PodCrash), "TryExecuteWorker")]
internal static class Rescue
{
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.Method(typeof(SK.SkyfallerUtil), "MakeMeteoriteCrashingAt",
            new[] { typeof(IntVec3), typeof(Map), typeof(int) });
        var code = instructions.ToList();
        var launch = code.Single(x => x.Calls(original));
        launch.operand = AccessTools.Method(typeof(PassengerMeteors), nameof(PassengerMeteors.Launch));
        return code;
    }
}

[HarmonyPatch(typeof(SK.SkyfallerFlying), nameof(SK.SkyfallerFlying.ExposeData))]
internal static class PersistRescue
{
    static void Postfix(SK.SkyfallerFlying __instance)
    {
        if (__instance.def?.defName != "MeteoriteFlying") return;
        bool value = PassengerMeteors.Contains(__instance);
        if (Scribe.mode == LoadSaveMode.LoadingVars || (Scribe.mode == LoadSaveMode.Saving && value))
        {
            Scribe_Values.Look(ref value, "hskRescueMeteor", false);
            if (value) PassengerMeteors.Mark(__instance);
        }
    }
}

[HarmonyPatch(typeof(SK.SkyfallerUtil), nameof(SK.SkyfallerUtil.DoImpactExplosion))]
internal static class NoRescueSalvage
{
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        // Preserve the impact, crater and explosion. Skip only SK's optional
        // ShipMechChunk payload, inside its MeteoriteFlying-only block.
        var code = instructions.ToList();
        int payload = code.FindIndex(i => i.opcode == OpCodes.Ldsfld &&
            i.operand is FieldInfo f && f.Name == "ShipMechChunk");
        if (payload < 6 || code[payload-6].operand is not FieldInfo meteor || meteor.Name != "MeteoriteFlying" ||
            code[payload-5].opcode.FlowControl != FlowControl.Cond_Branch ||
            code[payload-2].operand is not FieldInfo chance || chance.Name != "postExplosionSpawnChance" ||
            code[payload+1].operand is not FieldInfo dest || dest.Name != "postExplosionSpawnThingDef")
            throw new InvalidOperationException("[HSK ScenarioWrecks] Changed Core_SK impact block");
        var skip = (Label)code[payload-5].operand;
        code.InsertRange(payload-4, new[] {
            new CodeInstruction(OpCodes.Ldarg_0),
            CodeInstruction.Call(typeof(PassengerMeteors), nameof(PassengerMeteors.Contains)),
            new CodeInstruction(OpCodes.Brtrue, skip)
        });
        return code;
    }
}
