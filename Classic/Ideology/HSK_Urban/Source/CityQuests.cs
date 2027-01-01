using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace HskLocal;

// RimWorld saves the resolved text, so DefInjected only fixes newly created quests.
// Run once after references have been restored. Do not regenerate any quest or site.
[StaticConstructorOnStartup]
internal static class CityQuests
{
    static CityQuests()
    {
        if (LanguageDatabase.activeLanguage?.folderName.Split(' ')[0] != "Russian") return;
        new Harmony("hsk.custom.cityquests").Patch(
            AccessTools.Method(typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame)),
            postfix: new HarmonyMethod(typeof(CityQuests), nameof(TranslateExisting)));
    }

    private static bool Supported(string id) => id == "AM_Quest_Street" || id == "AM_Quest_Reserve" ||
        id == "AM_Quest_Mall_S" || id == "AM_Quest_Mall_L" || id == "ACM_AncientRandomSite";

    private static string[] Options(List<Rule> rules, string key) =>
        rules.OfType<Rule_String>().Where(r => r.keyword == key).Select(r => r.Generate().Trim()).ToArray();

    private static string Title(RulePack pack, string original)
    {
        if (string.IsNullOrEmpty(original) || original[0] > 127) return original;
        string name = original.Replace("Neighborhood", "Neighbourhood").Replace("neighborhood", "neighbourhood");
        var adjectives = Options(pack.UntranslatedRules, "complexAdj");
        var nouns = Options(pack.UntranslatedRules, "complex");
        // The construction quest has two feminine nouns and two plurals in Russian.
        bool Plural(string noun) => noun == "ruin" || noun == "architectural ruins";
        foreach (bool plural in new[] { false, true })
        {
            string suffix = plural ? "Plural" : "";
            var group = nouns.Where(n => Plural(n) == plural).ToArray();
            var ru = Options(pack.Rules, "complex" + suffix);
            var adj = Options(pack.Rules, "complexAdj" + suffix);
            if (group.Length != ru.Length || adjectives.Length != adj.Length) continue;
            for (int i = 0; i < group.Length; i++)
            {
                if (name.Equals(group[i], StringComparison.OrdinalIgnoreCase)) return ru[i].CapitalizeFirst();
                for (int j = 0; j < adjectives.Length; j++)
                    if (name.Equals(adjectives[j] + " " + group[i], StringComparison.OrdinalIgnoreCase))
                        return adj[j].CapitalizeFirst() + " " + ru[i];
            }
        }
        return original;
    }

    private static void TranslateExisting()
    {
        var renamed = new Dictionary<Quest, string>();
        foreach (var q in Find.QuestManager.QuestsListForReading)
        {
            var def = q.root;
            if (!Supported(def?.defName) || def.questNameRules == null || def.questDescriptionRules == null) continue;
            string title = Title(def.questNameRules, q.name);
            if (title != q.name)
            {
                renamed[q] = q.name;
                q.name = title;
            }
            var desc = def.questDescriptionRules;
            // QuestGen trims the whitespace following the rule arrow when resolving text.
            if (Options(desc.UntranslatedRules, "questDescription").Contains(q.description.RawText?.Trim()) &&
                Options(desc.Rules, "questDescription").FirstOrDefault() is string translated)
                q.description = translated;
            foreach (var part in q.PartsListForReading.OfType<QuestPart_Letter>())
                if (part.letter is ChoiceLetter pending) TranslateCompletion(pending, def);
        }

        var letters = Find.Archive.ArchivablesListForReading.OfType<ChoiceLetter>()
            .Union(Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>());
        foreach (var letter in letters)
        {
            var q = letter.quest;
            if (!Supported(q?.root?.defName)) continue;
            TranslateCompletion(letter, q.root);
            if (!renamed.TryGetValue(q, out string old) || letter.title != old) continue;
            letter.title = q.name;
            letter.Label = letter.Label.RawText.Replace(old, q.name);
            letter.Text = letter.Text.RawText.Replace(old, q.name);
        }
    }

    private static void TranslateCompletion(ChoiceLetter letter, QuestScriptDef def)
    {
        if (letter.Label.RawText != "Location cleared" || def.root is not QuestNode_Sequence sequence) return;
        var end = sequence.nodes.OfType<QuestNode_Signal>().Select(n => n.node)
            .OfType<QuestNode_Sequence>().SelectMany(n => n.nodes).OfType<QuestNode_Letter>().FirstOrDefault();
        if (end == null) return;
        var slate = new Slate();
        letter.Label = end.label.GetValue(slate);
        letter.Text = end.text.GetValue(slate);
    }
}
