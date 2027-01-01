using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class StratumSolar
{
    static StratumSolar()
    {
        if (!ModsConfig.IsActive("solarweb.stratum")) return;
        var harmony = new Harmony("hsk.custom.stratumsolar");
        var patch = new HarmonyMethod(typeof(StratumSolar), nameof(AdjustSunlight));
        Patch("SolarWeb.Stratum.ThingComps.PowerPlantSolarRooftop", "get_DesiredPowerOutput", typeof(float));
        Patch("SolarWeb.Stratum.MapComponents.SolarRoofMapComponent", "UpdatePowerNets", typeof(void));

        void Patch(string type, string name, Type result)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic |
                                       BindingFlags.Public | BindingFlags.DeclaredOnly;
            var method = AccessTools.TypeByName(type)?.GetMethod(name, flags, null, Type.EmptyTypes, null);
            if (method?.ReturnType != result)
            {
                Log.Warning($"[HSK Stratum Solar] Missing or changed method {type}.{name}. Keeping original output.");
                return;
            }
            harmony.Patch(method, transpiler: patch);
        }
    }

    // Match SK.CompPowerPlantSolar and SK.CompAdvPowerPlantSolar, including
    // the rain threshold and the clamp normally applied by their Mathf.Lerp.
    private static float SolarGlow(Map map)
    {
        float glow = map.skyManager.CurSkyGlow;
        if (glow <= 0f) return 0f;
        float rain = map.weatherManager.RainRate;
        return Mathf.Clamp01(rain > 0.01f ? glow - rain / 3f : glow);
    }

    // Replace only map.skyManager.CurSkyGlow inside the two solar calculations.
    // This runs on a panel cache miss or before the roof network starts its task.
    private static IEnumerable<CodeInstruction> AdjustSunlight(IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
    {
        var code = new List<CodeInstruction>(instructions);
        var sky = AccessTools.Field(typeof(Map), nameof(Map.skyManager));
        var glow = AccessTools.PropertyGetter(typeof(SkyManager), nameof(SkyManager.CurSkyGlow));
        var rain = AccessTools.PropertyGetter(typeof(WeatherManager), nameof(WeatherManager.RainRate));
        int i = code.FindIndex(c => c.Calls(glow));
        if (i < 1 || !code[i - 1].LoadsField(sky) || code[i].labels.Count != 0 ||
            code.FindIndex(i + 1, c => c.Calls(glow)) >= 0 || code.Exists(c => c.Calls(rain)))
        {
            Log.Warning($"[HSK Stratum Solar] Unexpected sunlight calculation in {__originalMethod.DeclaringType}.{__originalMethod.Name}. Keeping original output.");
            return code;
        }

        // Keep the map on the stack and preserve branch labels and exception blocks.
        code[i - 1].opcode = OpCodes.Nop;
        code[i - 1].operand = null;
        code[i].opcode = OpCodes.Call;
        code[i].operand = AccessTools.Method(typeof(StratumSolar), nameof(SolarGlow));
        return code;
    }
}
