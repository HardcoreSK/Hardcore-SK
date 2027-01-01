using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ResearchTreeSK;
using RimWorld;
using Verse;

namespace HSK.ResearchUI;

// Связи определений строятся лениво при первом просмотре уже загруженной партии.
// Сведения о карте никогда не попадают в ResearchUnlocks, Node и UnlockIcon.
internal static class Details
{
    private static readonly Dictionary<RecipeDef, List<ThingDef>> Tables = new();
    private static readonly Dictionary<ThingDef, List<RecipeDef>> Recipes = new();
    private static readonly Dictionary<ThingDef, List<ThingDef>> Sources = new();
    private static readonly Dictionary<(Def, bool), string> Texts = new();
    private static readonly AccessTools.FieldRef<ResearchProjectDef,List<ResearchMod>> Effects =
        AccessTools.FieldRefAccess<ResearchProjectDef,List<ResearchMod>>("researchMods");
    private static readonly System.WeakReference<Game> GameRef = new(null);
    private static readonly System.WeakReference<Map> MapRef = new(null);
    private static Map map => Find.CurrentMap;
    private static int frame;
    private static readonly Func<ResearchProjectDef,IEnumerable<ExtraRequirement>> External =
        AccessTools.Method(typeof(ResearchRequirements), "UnmetFor")
            ?.CreateDelegate<Func<ResearchProjectDef,IEnumerable<ExtraRequirement>>>();

    internal static string T(string key) => ("HSK_RU_" + key).Translate().ToString();
    private static string Name(Def d) => d.LabelCap.ToString();
    private static string Either(IEnumerable<string> names) => string.Join(" " + T("Or") + " ", names);
    private static string Projects(IEnumerable<ResearchProjectDef> projects) =>
        string.Join(", ", projects.Distinct().Select(p => Name(p) + (p.IsFinished ? " ✓" : " (" + T("Unstudied") + ")")));
    private static string WithTech(ThingDef t) => t.researchPrerequisites?.Count == 1 && Name(t) == Name(t.researchPrerequisites[0])
        ? Projects(t.researchPrerequisites) : Name(t) + (t.researchPrerequisites?.Count > 0
        ? " [" + Projects(t.researchPrerequisites) + "]" : "");

    private static void Add<K,V>(Dictionary<K,List<V>> dict, K key, V value)
    {
        if (key == null) return;
        if (!dict.TryGetValue(key, out var list)) dict.Add(key, list = new());
        if (!list.Contains(value)) list.Add(value);
    }

    private static void Index()
    {
        Tables.Clear();
        Recipes.Clear();
        Sources.Clear();
        foreach (ThingDef t in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (t.category == ThingCategory.Building)
            {
                foreach (RecipeDef r in t.AllRecipes) Add(Tables, r, t);
                if (t.mineable) Add(Sources, t.building?.mineableThing, t);
            }
            if (t.plant != null) Add(Sources, t.plant.harvestedThingDef, t);
        }
        foreach (var r in Tables.Keys)
            if (r.products != null)
                foreach (var p in r.products)
                    if (p.thingDef != null && !r.IsIngredient(p.thingDef))
                        Add(Recipes, p.thingDef, r);
    }

    internal static void Refresh() => Texts.Clear();

    internal static string Get(Def target, bool brief = false)
    {
        if (target == null || Current.Game == null || Find.ResearchManager == null) return "";
        if (!GameRef.TryGetTarget(out var game) || game != Current.Game)
        {
            GameRef.SetTarget(Current.Game);
            Index();
            Refresh();
        }
        int now = UnityEngine.Time.frameCount;
        MapRef.TryGetTarget(out var oldMap);
        if (oldMap != map || now - frame >= 15 || now < frame)
        {
            MapRef.SetTarget(map);
            frame = now;
            Refresh();
        }
        if (!Texts.TryGetValue((target, brief), out var text))
        {
            var lines = new List<string>();
            if (target is ResearchProjectDef p) Research(p, lines, brief);
            else if (target is RecipeDef r) Production(r, lines);
            else if (target is ThingDef t && t.category == ThingCategory.Building) Building(t, lines);
            text = string.Join("\n", lines);
            Texts[(target, brief)] = text;
        }
        return text;
    }

    private static IEnumerable<ResearchProjectDef> Gates(RecipeDef r)
    {
        if (BowlRules.Requirement(r) is { } first) yield return first;
        if (r.researchPrerequisites != null)
            foreach (var p in r.researchPrerequisites) yield return p;
    }

    private static bool NoPower(Building b) => b.TryGetComp<CompPowerTrader>()?.PowerOn == false
        && b is not Building_WorkTable { CanWorkWithoutPower: true };

    private static void Research(ResearchProjectDef p, List<string> lines, bool brief)
    {
        var parents = (p.prerequisites ?? Enumerable.Empty<ResearchProjectDef>())
            .Concat(p.hiddenPrerequisites ?? Enumerable.Empty<ResearchProjectDef>()).Distinct().ToList();
        if (brief)
        {
            if (p.IsFinished) lines.Add(T("Studied"));
            else if (parents.FirstOrDefault(x => !x.IsFinished) is { } missing)
                lines.Add(T("Unstudied") + " — " + Name(missing));
            else
            {
                var reasons = new List<string>();
                Access(p, reasons, true);
                if (reasons.Count == 0) Equipment(p, reasons, true);
                if (reasons.Count != 0) lines.Add(reasons[0]);
            }
            return;
        }
        lines.Add(p.IsFinished ? T("Studied") : T("Unstudied"));
        if (parents.Count != 0) lines.Add(T("Requires") + " — " + Projects(parents));
        Access(p, lines, false);
        Equipment(p, lines, false);
        if (Effects(p) != null)
            foreach (var mod in Effects(p).OfType<SK.ResearchMod_IncreaseMechSkill>().Where(m =>
                !m.mechRaces.All(t => p.description?.Contains(t.label) == true)))
                lines.Add(T("Skill") + " " + mod.setLevelTo + " — " + string.Join(", ", mod.mechRaces.Select(Name)));
        if (p.customUnlockTexts != null)
            foreach (var text in p.customUnlockTexts) lines.Add(text.ToString());
        var unlocks = ResearchUnlocks.For(p);
        if (unlocks.Count == 0)
        {
            var children = ResearchGraph.Children(p).Where(x => !x.IsHidden).Select(Name).ToArray();
            if (children.Length != 0) lines.Add(T("Next") + " — " + string.Join(", ", children));
        }
        else lines.Add(T("Hover"));
    }

    private static void Access(ResearchProjectDef p, List<string> lines, bool missingOnly)
    {
        if (p.TechprintCount > 0 && (!missingOnly || !p.TechprintRequirementMet))
            lines.Add(T("Techprint") + " " + p.TechprintsApplied + "/" + p.TechprintCount);
        if (p.requiresMechanitor && (!missingOnly || !p.PlayerMechanitorRequirementMet))
            lines.Add(T("Mechanitor") + (p.PlayerMechanitorRequirementMet ? " ✓" : " — " + T("Missing")));
        if (p.requiredAnalyzed?.Count > 0 && (!missingOnly || !p.AnalyzedThingsRequirementsMet))
            lines.Add(T("Analyze") + " " + p.AnalyzedThingsCompleted + "/" + p.RequiredAnalyzedThingCount
                + " — " + string.Join(", ", p.requiredAnalyzed.Select(Name)));
        if (p.knowledgeCategory != null && (!missingOnly || !p.IsFinished))
            lines.Add(Name(p.knowledgeCategory) + " — " + p.knowledgeCost.ToString("0.##"));
        if (p.requireGravEngineInspected && !p.InspectionRequirementsMet) lines.Add(T("Inspect"));
        if (External != null)
            foreach (var item in External(p))
            {
                lines.Add(item.Reason);
                if (!missingOnly && item.Things != null)
                    foreach (var thing in item.Things)
                        if (thing.Def != null) lines.Add(Source(thing.Def));
            }
    }

    private static void Equipment(ResearchProjectDef p, List<string> lines, bool brief)
    {
        if (p.requiredResearchBuilding == null) return;
        var accepted = p.GetModExtension<SK.AdvancedResearchExtension>()?.requiredResearchBuildings;
        if (accepted == null || accepted.Count == 0) accepted = new() { p.requiredResearchBuilding };
        if (!brief)
        {
            lines.Add(T("Bench") + " — " + Either(accepted.Distinct().Select(WithTech)));
            if (p.requiredResearchFacilities?.Count > 0)
                lines.Add(T("Link") + " — " + string.Join(", ", p.requiredResearchFacilities.Distinct().Select(WithTech)));
        }
        if (map == null) { lines.Add(T("Unknown")); return; }
        string reason = T("NoTable");
        var best = int.MaxValue;
        foreach (var t in accepted)
        foreach (var b in map.listerBuildings.AllBuildingsColonistOfDef(t).OfType<Building_ResearchBench>())
        {
            if (NoPower(b))
            {
                if (best == int.MaxValue) reason = Name(b.def) + " — " + T("NoPower");
                continue;
            }
            var links = b.GetComp<CompAffectedByFacilities>();
            var missing = p.requiredResearchFacilities?.Distinct().Where(f =>
                links == null || !links.LinkedFacilitiesListForReading.Any(a => a.def == f && links.IsFacilityActive(a))).ToArray();
            if ((missing == null || missing.Length == 0) && p.CanBeResearchedAt(b, false))
            {
                if (!brief) lines.Add(T("OnMap") + " — " + Name(t) + " ✓");
                return;
            }
            if (missing?.Length >= best) continue;
            best = missing?.Length ?? 0;
            reason = Name(t) + " — " + (best == 0 ? T("Unknown") : T("NoLink") + " " + string.Join(", ", missing.Select(Name)));
        }
        lines.Add(T("OnMap") + " — " + reason);
    }

    private static string Station(ThingDef t, RecipeDef r)
    {
        string state = T("NoTable");
        if (map == null) state = T("Unknown");
        else foreach (var b in map.listerBuildings.AllBuildingsColonistOfDef(t))
        {
            if (NoPower(b)) { if (state == T("NoTable")) state = T("NoPower"); continue; }
            if (b.TryGetComp<CompBreakdownable>()?.BrokenDown == true) { state = T("Broken"); continue; }
            if (b is not IBillGiver giver || !giver.CurrentlyUsableForBills() || !r.AvailableOnNow(b, null))
            { state = T("Unavailable"); continue; }
            state = T("Usable");
            break;
        }
        return WithTech(t) + " — " + state;
    }

    private static void Production(RecipeDef r, List<string> lines)
    {
        string gates = Projects(Gates(r));
        if (gates.Length != 0) lines.Add(T("Requires") + " — " + gates);
        if (!r.AvailableNow && Gates(r).All(p => p.IsFinished)) lines.Add(T("Restricted"));
        if (r.mechanitorOnlyRecipe) lines.Add(T("Mechanitor"));
        if (r.skillRequirements?.Count > 0) lines.Add(string.Join(", ", r.skillRequirements.Select(s => s.Summary)));
        if (r.IsSurgery) lines.Add(T("Operation"));
        else if (Tables.TryGetValue(r, out var options))
            lines.Add(T("Table") + " — " + Either(options.Select(t => Station(t, r))));
        else lines.Add(T("Unknown"));
        foreach (var i in r.ingredients)
        {
            var choices = i.filter.AllowedThingDefs.Where(t => i.IsFixedIngredient || r.fixedIngredientFilter?.Allows(t) != false).ToArray();
            if (choices.Length == 1)
                Material(choices[0], i.CountRequiredOfFor(choices[0], r, null), lines);
            else
            {
                var samples = choices.Length > 0 ? " (" + Either(choices.Take(3).Select(Name)) + (choices.Length > 3 ? "…" : "") + ")" : "";
                lines.Add(i.SummaryFor(r) + samples + " — " + T("Unknown"));
            }
        }
        if (r.products?.Count > 0)
            lines.Add(T("Output") + " — " + string.Join(", ", r.products.Select(a => Name(a.thingDef)
                + (r.efficiencyStat == null && !(r.specialProducts?.Count > 0)
                   && (r.workTableEfficiencyStat == null || (r.workTableEfficiencyStat == StatDefOf.WorkTableEfficiencyFactor
                       && Tables.TryGetValue(r, out var stations) && stations.All(t => t.GetStatValueAbstract(r.workTableEfficiencyStat) == 1f)))
                    ? " ×" + a.count : ""))));
        lines.Add(T("Caution"));
    }

    private static void Building(ThingDef t, List<string> lines)
    {
        lines.Add(WithTech(t));
        if (t.CostList != null) foreach (var cost in t.CostList) Material(cost.thingDef, cost.count, lines);
        if (t.CostStuffCount > 0) lines.Add(T("Stuff") + " ×" + t.CostStuffCount);
        if (map != null && map.listerBuildings.AllBuildingsColonistOfDef(t).Count > 0)
            lines.Add(T("OnMap") + " ✓");
    }

    private static void Material(ThingDef t, int count, List<string> lines)
    {
        string state = T("Unknown");
        if (map != null)
        {
            var found = map.listerThings.ThingsOfDef(t);
            if (found.Count == 0 || !found.Any(x => !x.Position.Fogged(map))) state = T("NoMaterial");
            else if (found.Where(x => !x.Position.Fogged(map) && !x.IsForbidden(Faction.OfPlayer)).Sum(x => x.stackCount) >= count)
                state = T("Stock");
        }
        lines.Add(Name(t) + " ×" + count + " — " + state);
        if (state != T("Stock")) lines.Add("  " + Source(t));
    }

    private static string Source(ThingDef t)
    {
        var options = new List<string>();
        if (Recipes.TryGetValue(t, out var recipes))
            foreach (var r in recipes.OrderByDescending(x => Gates(x).All(p => p.IsFinished)
                && Tables[x].Any(b => b.IsResearchFinished)).ThenBy(x => Tables[x].Count)
                .Take(recipes.Count <= 2 ? 2 : 1))
            {
                var tech = Projects(Gates(r));
                options.Add(Name(r) + (tech.Length > 0 ? " [" + tech + "]" : "")
                    + " — " + Either(Tables[r].Select(WithTech)));
            }
        if (Sources.TryGetValue(t, out var sources))
            foreach (var s in sources.Take(2))
                options.Add(s.plant == null ? T("Mining") + " " + Name(s)
                    : T("Harvest") + " " + Name(s) + (s.plant.sowResearchPrerequisites?.Count > 0
                        ? " [" + Projects(s.plant.sowResearchPrerequisites) + "]" : ""));
        if (t.tradeability is Tradeability.All or Tradeability.Buyable) options.Add(T("Trade"));
        return options.Count == 0 ? T("UnknownSource") : Either(options.Distinct());
    }
}
