using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.ResearchProgression;

internal sealed class Migration
{
    internal const int Version = 1;
    private static readonly ConditionalWeakTable<ResearchManager, Migration> States = new();
    internal static Migration For(ResearchManager manager) => States.GetOrCreateValue(manager);
    internal bool Legacy, Pending, EstimateEra;
    internal TechLevel Floor;
    private int revision = Version;
    private bool sourceKnown, fieldKitConverted;
    private List<string> snapshots;
    private static readonly AccessTools.FieldRef<ResearchManager, Dictionary<ResearchProjectDef,float>> Points =
        AccessTools.FieldRefAccess<ResearchManager, Dictionary<ResearchProjectDef,float>>("progress");

    internal static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.ExposeData)),
            postfix: new HarmonyMethod(typeof(Migration), nameof(Expose)) { priority = Priority.Last,
                after = new[] { "hsk.local.fieldkit" } });
        h.Patch(AccessTools.Method(typeof(Game), nameof(Game.FinalizeInit)),
            prefix: new HarmonyMethod(typeof(Migration), nameof(Loaded)) { priority = Priority.Last,
                after = new[] { "hsk.local.fieldkit" } });
    }

    private static void Expose(ResearchManager __instance)
    {
        if (Scribe.mode != LoadSaveMode.LoadingVars && Scribe.mode != LoadSaveMode.Saving) return;
        var state = For(__instance);
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            var level = Faction.OfPlayer.def.techLevel;
            state.snapshots = Points(__instance).Where(x => x.Value > 0 && x.Key.baseCost > 0)
                .OrderBy(x => x.Key.defName, StringComparer.Ordinal).Select(x =>
                {
                    var p = x.Key;
                    float k = p.CostFactor(level);
                    return FormattableString.Invariant($"{p.defName}|{p.Cost:R}|{x.Value:R}|{p.techLevel}|{level}|{k:R}|{p.Cost * k:R}|{x.Value * k:R}");
                }).ToList();
            if (ModsConfig.IsActive("ghxx.techadvancing") && level > state.Floor) state.Floor = level;
        }
        Scribe_Values.Look(ref state.revision, "HSKRP_revision", 0);
        Scribe_Values.Look(ref state.Floor, "HSKRP_level", TechLevel.Undefined);
        Scribe_Collections.Look(ref state.snapshots, "HSKRP_points", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            state.Legacy = state.revision == 0;
            state.Pending = true;
            var kit = Scribe.loader.curXmlParent?["HSKF_KiiroCostRevision"]?.InnerText;
            state.fieldKitConverted = ModsConfig.IsActive("hsk.local.fieldkit") &&
                (string.IsNullOrEmpty(kit) || kit == "0");
            var ids = ScribeMetaHeaderUtility.loadedModIdsList;
            state.sourceKnown = ids?.Contains("skyarkhangel.hsk", StringComparer.OrdinalIgnoreCase) == true &&
                ids.Contains("skyarkhangel.hsk.core", StringComparer.OrdinalIgnoreCase);
            state.EstimateEra = state.Legacy && state.sourceKnown &&
                ids.Contains("ghxx.techadvancing", StringComparer.OrdinalIgnoreCase);
        }
    }

    // Одинаковый множитель переводит обе величины в отображаемые единицы.
    // Доля есть (points*k)/(cost*k). В progress возвращаются базовые очки.
    internal static bool Convert(float points, float before, float after, out float value)
    {
        value = points;
        if (!(before > 0 && after > 0 && points >= 0) || !float.IsFinite(before) ||
            !float.IsFinite(after) || !float.IsFinite(points)) return false;
        if (before == after) return true;
        value = points >= before ? after : Math.Min(MathF.BitDecrement(after), (float)((double)points * after / before));
        return true;
    }

    private static void Loaded(Game __instance)
    {
        var manager = __instance.researchManager;
        var state = For(manager);
        if (!state.Pending) return;
        state.Pending = false;
        if (state.Legacy)
        {
            int changed = 0;
            var points = Points(manager);
            foreach (var pair in points.ToArray())
            {
                var p = pair.Key;
                if (pair.Value <= 0 || p.baseCost <= 0) continue;
                // FieldKit сам переводит из ревизии 0 непосредственно в p.Cost.
                if (state.fieldKitConverted && p.defName.StartsWith("Kiiro_", StringComparison.Ordinal)) continue;
                if (!state.sourceKnown || !Baseline.Rows.TryGetValue(p.defName, out var old) ||
                    !Convert(pair.Value, old.Cost, p.Cost, out float value))
                {
                    Log.Error($"[HSK Research] Неизвестная прежняя цена {p.defName}, оставлены {pair.Value:R}. Проверьте профиль перед выпуском.");
                    continue;
                }
                if (value == pair.Value) continue;
                points[p] = value;
                changed++;
            }
            state.revision = Version;
            Log.Message($"[HSK Research] Перенос v{Version}, изменено значений {changed}");
        }
        Research.Resume(manager, state);
    }
}

// Контроль после обработки определений игрой и деревом. Техпринты считаются
// с исходными явными и скрытыми предками, включая косвенные зависимости.
internal sealed class Baseline
{
    internal float Cost;
    internal TechLevel Level;
    internal bool NeedsPrint, Ignored;
    internal static readonly Dictionary<string, Baseline> Rows = Load();

    private static Dictionary<string, Baseline> Load()
    {
        var result = new Dictionary<string, Baseline>(StringComparer.Ordinal);
        string root = LoadedModManager.RunningModsListForReading.First(m =>
            string.Equals(m.PackageId, "hsk.local.researchprogression", StringComparison.OrdinalIgnoreCase)).RootDir;
        foreach (var line in File.ReadLines(Path.Combine(root, "Source", "Legacy.tsv")).Skip(1))
        {
            var cells = line.Split('\t');
            result.Add(cells[0], new Baseline {
                Cost = float.Parse(cells[1], CultureInfo.InvariantCulture), Level = Enum.Parse<TechLevel>(cells[2]),
                NeedsPrint = cells[3] == "1", Ignored = cells[4] == "1"
            });
        }
        return result;
    }
}
