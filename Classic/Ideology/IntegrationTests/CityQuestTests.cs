using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Grammar;

namespace LocalLab;

internal static class CityQuestTests
{
    static readonly string[] Roots = { "AM_Quest_Street", "AM_Quest_Reserve", "AM_Quest_Mall_S",
        "AM_Quest_Mall_L", "ACM_AncientRandomSite" };
    static Dictionary<int,string> before;
    static IEnumerable<Quest> Quests => Find.QuestManager.QuestsListForReading.Where(q => Roots.Contains(q.root?.defName));
    static bool Russian(string value) => !string.IsNullOrEmpty(value) &&
        value.Any(c => c >= 'А' && c <= 'я') && !value.Any(c => c == '[' || c == ']' || (c < 128 && char.IsLetter(c)));

    internal static void Prepare()
    {
        void Issue(string root, params string[] names)
        {
            foreach (string name in names)
            {
                var q = QuestUtility.GenerateQuestAndMakeAvailable(DefDatabase<QuestScriptDef>.GetNamed(root), 1000f);
                Test.Check(!Russian(q.description.RawText), "English baseline " + root);
                q.name = name;
                QuestUtility.SendLetterQuestAvailable(q);
            }
        }
        Issue("AM_Quest_Street", "Dusty Block Ruins", "Old Neighbourhood Ruins");
        Issue("ACM_AncientRandomSite", "Ancient Construction Site", "Secret Construction Work Site",
            "Ruin", "Hidden Construction Site", "Old Construction Site");
        Issue("AM_Quest_Reserve", "Secret Military Warehouse");
        Issue("AM_Quest_Mall_S", "Giant Shopping Plaza");
        Issue("AM_Quest_Mall_L", "Dusty Mall");
    }

    static void Check(Quest q, string phase)
    {
        Test.S("TEXT " + phase + " " + q.root.defName + " " + q.name + " / " + q.description.RawText);
        Test.Check(Russian(q.name) && Russian(q.description.RawText), phase + " " + q.name);
        foreach (var l in q.PartsListForReading.OfType<QuestPart_Letter>().Select(p => (ChoiceLetter)p.letter))
            Test.Check(Russian(l.Label.RawText) && Russian(l.Text.RawText), "completion " + l.Label.RawText);
        var notice = Find.Archive.ArchivablesListForReading.OfType<ChoiceLetter>()
            .FirstOrDefault(l => l.quest == q && l.title == q.name);
        Test.Check(notice != null && notice.Label.RawText.Contains(q.name) && notice.Text.RawText.Contains(q.name),
            "notice " + q.name);
    }

    internal static void Run()
    {
        foreach (var item in new[] { "AM_WayBill","AM_IntelMap","AM_ConfidentialIntelMapA","AM_ConfidentialIntelMapB","AM_DilapidatedMap" })
        {
            var use = ThingDef.Named(item).GetCompProperties<CompProperties_Usable>().useLabel;
            Test.Check(Russian(use), item + " action " + use);
        }
        foreach (var def in DefDatabase<QuestScriptDef>.AllDefs)
        {
            foreach (var pack in new[] { def.questNameRules, def.questDescriptionRules, def.questDescriptionAndNameRules })
            {
                if (pack == null) continue;
                foreach (var rule in pack.Rules.OfType<Rule_String>())
                    Test.S("AUDIT " + def.defName + " " + rule.keyword + " " + rule.Generate().Replace("\n"," "));
            }
        }
        var old = Quests.ToArray();
        Test.Check(old.Length == 10, "ten pre-existing city quests");
        foreach (var q in old) Check(q, "old");
        foreach (var id in Roots)
        {
            var def = DefDatabase<QuestScriptDef>.GetNamed(id);
            var pack = def.questNameRules;
            var title = AccessTools.Method(AccessTools.TypeByName("HskLocal.CityQuests"), "Title");
            string Convert(string input) => (string)title.Invoke(null, new object[] { pack, input });
            var rules = pack.UntranslatedRules.OfType<Rule_String>().ToArray();
            var names = (from n in rules where n.keyword == "complex"
                from a in rules.Where(r => r.keyword == "complexAdj").Select(r => r.Generate()).Append("")
                select (a + " " + n.Generate()).Trim()).Distinct().ToList();
            Test.Check(names.Count > 0 && names.All(s => Russian(Convert(s))) &&
                Convert("Custom name") == "Custom name", id + " translated " + names.Count + " original titles");
            if (id == "AM_Quest_Street")
                Test.Check(Convert("Old Neighborhood Ruins") == "Старые руины жилого района", "US spelling");
            var q = QuestUtility.GenerateQuestAndMakeAvailable(def, 1000f);
            QuestUtility.SendLetterQuestAvailable(q);
            Check(q, "new");
        }
        before = Quests.ToDictionary(q => q.id, q => q.name + q.description.RawText);
    }

    internal static void Reload()
    {
        Test.Check(Quests.Count() == 15 && Quests.All(q => before[q.id] == q.name + q.description.RawText),
            "same quest IDs, titles and descriptions after a second load");
    }
}
