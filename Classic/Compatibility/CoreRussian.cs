using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld.IO;
using Verse;

namespace HskClassic;

// Core and the official expansions distribute languages as read-only archives.
// Apply the HSK schema locally, leaving the archives and translation checks intact.
internal static class CoreRussian
{
    static readonly HashSet<string> optional = new();
    static readonly Dictionary<string,string> paths = new();
    // Vile replaces both the label and the attack names of two Royalty weapons.
    static readonly Dictionary<string,List<(string target, string translation)>> vileText = new();
    static string throwTox;

    public static void Install(ModContentPack mod, Harmony harmony)
    {
        var source = Path.Combine(mod.RootDir, "Classic", "LanguagesCompat", "Russian.tsv");
        foreach (var line in File.ReadLines(source))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var row = line.Split('\t');
            if (row[0] == "Biotech" && ModsConfig.BiotechActive) continue;
            // DefDatabase is still being populated when the official translations are read.
            // Use the source MayRequireAnyOf for these shared Royalty and Biotech definitions.
            if (row[0] == "RoyaltyOrBiotech" && (ModsConfig.RoyaltyActive || ModsConfig.BiotechActive)) continue;
            var name = row[1] + "." + row[2];
            if (row[0] == "VileRoyalty")
            {
                if (ModsConfig.RoyaltyActive && ModsConfig.IsActive("vitech.metallurgy"))
                {
                    if (!vileText.TryGetValue(name, out var replacements))
                        vileText.Add(name, replacements = new());
                    replacements.Add((row[3], row[4]));
                }
                continue;
            }
            if (row[0] == "OptionalDef" || row[0] == "RoyaltyOrBiotech") optional.Add(name);
            else paths.Add(name, row[0] == "Rename" ? row[3] : null);
        }
        harmony.Patch(AccessTools.Method(typeof(DefInjectionPackage), "AddDataFromFile"),
            transpiler: new HarmonyMethod(typeof(CoreRussian), nameof(ReadVariant)));
        if (ModsConfig.BiotechActive)
            harmony.Patch(AccessTools.Method(typeof(LoadedLanguage), "InjectIntoData_AfterImpliedDefs"),
                postfix: new HarmonyMethod(typeof(CoreRussian), nameof(TranslateGrenade)));
    }

    // CE AmmoDef inherits a private verbs field that the translation loader
    // cannot traverse. Apply the archive's original translation to its verb.
    static void TranslateGrenade(LoadedLanguage __instance)
    {
        if (__instance != LanguageDatabase.activeLanguage || string.IsNullOrEmpty(throwTox) ||
            !__instance.folderName.StartsWith("Russian", StringComparison.Ordinal)) return;
        var grenade = DefDatabase<ThingDef>.GetNamedSilentFail("Weapon_GrenadeTox");
        if (grenade == null) return;
        foreach (var verb in grenade.Verbs)
            if (verb.label == "throw tox grenade") verb.label = throwTox;
    }

    static IEnumerable<CodeInstruction> ReadVariant(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.operand is MethodInfo m && m.Name == "LoadAsXDocument")
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(CoreRussian), nameof(Prepare));
            }
        }
    }

    static XDocument Prepare(XDocument xml, DefInjectionPackage package, VirtualFile file)
    {
        var location = file.FullPath.Replace('\\','/');
        if (!location.Contains("Russian") || !(location.Contains("Core/Languages/") ||
            (ModsConfig.RoyaltyActive && location.Contains("/Data/Royalty/Languages/")) ||
            (ModsConfig.IdeologyActive && location.Contains("Ideology/Languages/")) ||
            (ModsConfig.BiotechActive && location.Contains("Biotech/Languages/")) ||
            (ModsConfig.AnomalyActive && location.Contains("/Data/Anomaly/Languages/"))))
            return xml;
        var type = package.defType.Name + ".";
        foreach (var element in new List<XElement>(xml.Root.Elements()))
        {
            string key = element.Name.LocalName;
            int dot = key.IndexOf('.');
            if (dot < 0) continue;
            var defName = key.Substring(0, dot);
            if (optional.Contains(type + defName)
                && GenDefDatabase.GetDefSilentFail(package.defType, defName, false) == null)
                element.Remove();
            else if (vileText.TryGetValue(type + key, out var replacements))
            {
                foreach (var (target, translation) in replacements)
                    element.AddBeforeSelf(new XElement(target, translation));
                element.Remove();
            }
            else if (paths.TryGetValue(type + key, out var updated))
            {
                if (key == "Weapon_GrenadeTox.verbs.throw_tox_grenade.label") throwTox = element.Value;
                if (updated == null) element.Remove();
                else element.Name = updated;
            }
        }
        return xml;
    }
}
