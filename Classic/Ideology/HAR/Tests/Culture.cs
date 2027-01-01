using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RaceFleetProbe;

internal static class Culture
{
    static bool Russian(string s) => s?.Any(c => c >= 'А' && c <= 'я') == true;
    static void Check(bool ok, string detail) => Probe.S((ok ? "OK " : "FAIL ") + "CULTURE " + detail);
    internal static void Run(Pawn[] fleet)
    {
        var precept = DefDatabase<PreceptDef>.GetNamed("HSKR_SharedCradle");
        var thought = DefDatabase<ThoughtDef>.GetNamed("HSKR_ChildrenTogether");
        var category = DefDatabase<IdeoPresetCategoryDef>.GetNamed("HSKR_Peoples");
        var presets = DefDatabase<IdeoPresetDef>.AllDefs.Where(d => d.categoryDef == category).ToList();
        var pawn = fleet.Single(p => p.def.defName == "HalfOgre" && p.DevelopmentalStage.Adult());
        var child = fleet.Single(p => p.def == pawn.def && p.DevelopmentalStage.Child());
        Check(presets.Count == 12 && presets.Any(p => p.defName == "HSKR_Kiiro" && p.label == "Приют кииро") &&
              category.groupLabel == "Народы ХСК" && Russian(category.description), "presets " + presets.Count);
        Check(precept.label == "Общая колыбель" && Russian(precept.description) && Russian(precept.issue.label) &&
              precept.visible && precept.visibleOnAddFloatMenu && !precept.issue.HasDefaultPrecept && precept.issue.Icon != null &&
              Russian(thought.stages[0].label) && Russian(thought.stages[0].description) && thought.stages[0].baseMoodEffect == 2,
              "precept and thought " + precept.label + " / " + thought.stages[0].label);
        bool Active(Pawn p) => thought.Worker.CurrentState(p).Active;
        if (!Probe.Reload)
        {
            Check(!fleet.Any(Active) && !Find.IdeoManager.IdeosListForReading.Any(i => i.HasPrecept(precept)), "no automatic selection");
            var faction = Faction.OfPlayer.def;
            Ideo choice = null;
            foreach (var preset in presets)
            {
                var issues = preset.memes.SelectMany(m => m.exclusionTags).ToList();
                var valid = issues.Count == issues.Distinct().Count() &&
                    preset.memes.All(m => IdeoUtility.IsMemeAllowedFor(m, faction) && m.Icon != null);
                int combinations = 0;
                foreach (var structure in DefDatabase<MemeDef>.AllDefs.Where(m => m.category == MemeCategory.Structure &&
                             IdeoUtility.IsMemeAllowedFor(m, faction)))
                {
                    var memes = new List<MemeDef>(preset.memes) { structure };
                    var ideo = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(faction, forcedMemes: memes, forceNoWeaponPreference: true));
                    if (!memes.All(m => ideo.memes.Contains(m)) || ideo.HasPrecept(precept) ||
                        !IdeoUIUtility.CanListPrecept(ideo, precept, IdeoEditMode.GameStart).Accepted ||
                        ideo.HasMaxPreceptsForIssue(precept.issue) || ideo.PreceptsListForReading.Count == 0)
                    {
                        valid = false;
                        Probe.S("CULTURE unexpected " + preset + " " + structure + " " + string.Join(",", ideo.memes.Select(m => m.defName)));
                    }
                    if (preset.defName == "HSKR_HalfOgre" && choice == null) choice = ideo;
                    combinations++;
                }
                Check(valid && combinations > 0 && Russian(preset.label) && Russian(preset.description),
                      preset.defName + " " + preset.label + " structures=" + combinations);
                var matching = preset.defName switch {
                    "HSKR_Nova" => "PlayerNova", "HSKR_Norbal" => "PlayerNorbal",
                    "HSKR_Orassan" => "OrassanPlayerColony", "HSKR_Asari" => "AsariPlayerColony",
                    "HSKR_Ratkin" => "RK_PlayerFaction", "HSKR_Rabbie" => "RB_PlayerFaction",
                    "HSKR_Anty" => "AT_PlayerFaction", "HSKR_Kurin" => "Kurin_PlayerFaction",
                    _ => "PlayerColony"
                };
                var start = DefDatabase<FactionDef>.GetNamed(matching);
                var basis = DefDatabase<MemeDef>.AllDefs.First(m=>m.category == MemeCategory.Structure &&
                            IdeoUtility.IsMemeAllowedFor(m,start));
                var selected = new List<MemeDef>(preset.memes) { basis };
                var actual = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(start,forcedMemes:selected,forceNoWeaponPreference:true));
                Check(selected.All(m => IdeoUtility.IsMemeAllowedFor(m,start) && actual.memes.Contains(m)) &&
                    (start.requiredMemes == null || start.requiredMemes.All(actual.memes.Contains)),
                    "scenario " + matching + " " + preset.defName);
            }
            var opposing = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(faction, forcedMemes:
                new List<MemeDef>{DefDatabase<MemeDef>.GetNamed("HAR_Xenophobia"),
                                  DefDatabase<MemeDef>.GetNamed("Structure_Animist")}));
            Check(!IdeoUIUtility.CanListPrecept(opposing,precept,IdeoEditMode.GameStart).Accepted, "xenophobia blocks shared cradle");
            Find.IdeoManager.Add(choice);
            choice.AddPrecept(PreceptMaker.MakePrecept(precept), init:true);
            pawn.ideo.SetIdeo(choice);
            child.ideo.SetIdeo(choice);
            var away = pawn.Map.mapPawns.FreeColonistsSpawned.Where(p => p.def != pawn.def &&
                (p.DevelopmentalStage.Child() || p.DevelopmentalStage.Baby())).Select(p => (p,p.Position,p.Map)).ToList();
            try
            {
                foreach (var entry in away) entry.p.DeSpawn();
                Check(away.Count > 0 && !Active(pawn), "own race only");
                var carried = away.First().p;
                var tracker = pawn.carryTracker;
                if (tracker.CarriedThing != null) throw new InvalidOperationException("carrier busy");
                try
                {
                    Check(tracker.TryStartCarry(carried) && !carried.Spawned && Active(pawn), "carried child");
                }
                finally
                {
                    if (tracker.CarriedThing == carried) tracker.innerContainer.Remove(carried);
                }
            }
            finally
            {
                foreach (var entry in away)
                    if (!entry.p.Spawned && entry.p.holdingOwner == null)
                        GenSpawn.Spawn(entry.p, entry.Position, entry.Map);
            }
        }
        Check(pawn.Ideo == child.Ideo && pawn.Ideo.HasPrecept(precept) && pawn.Ideo.memes.Any(m => m.defName == "HAR_Xenophilia") &&
              Active(pawn) && !Active(child) && !fleet.Any(p => p != pawn && Active(p)), "single consenting adult " + pawn.ThingID);
    }
}
