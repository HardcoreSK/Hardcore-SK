using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

// Keep the editor draft separate from the running game and from the last saved
// profile. In particular, DiscardChanges disables and enables every mod in turn.
[StaticConstructorOnStartup]
internal static class DlcMenu
{
    private static readonly string[] Expansions = {
        "ludeon.rimworld.royalty", "ludeon.rimworld.ideology",
        "ludeon.rimworld.biotech", "ludeon.rimworld.anomaly"
    };
    private static readonly StringComparer Id = StringComparer.OrdinalIgnoreCase;
    private static bool Russian => LanguageDatabase.activeLanguage.folderName.StartsWith("Russian", StringComparison.OrdinalIgnoreCase);
    private static string PathName => Path.Combine(GenFilePaths.ConfigFolderPath, "HSK_DlcPaused.xml");
    private static Draft draft;

    static DlcMenu()
    {
        var harmony = new Harmony("hsk.custom.dlcmenu");
        void After(string target, string method) => harmony.Patch(
            AccessTools.Method(typeof(Page_ModsConfig), target),
            postfix: new HarmonyMethod(typeof(DlcMenu), method));
        After(nameof(Page_ModsConfig.PreOpen), nameof(Open));
        harmony.Patch(AccessTools.Method(typeof(Page_ModsConfig), "TrySetModActive"),
            prefix: new HarmonyMethod(typeof(DlcMenu), nameof(CanEnable)),
            postfix: new HarmonyMethod(typeof(DlcMenu), nameof(Toggle)));
        After("TrySetModInactive", nameof(Toggle));
        After("LoadModList", nameof(Import));
        After(nameof(Page_ModsConfig.DoWindowContents), nameof(Refresh));
        After(nameof(Page_ModsConfig.PostClose), nameof(Close));
        harmony.Patch(AccessTools.Method(typeof(Page_ModsConfig), nameof(Page_ModsConfig.OnCloseRequest)),
            prefix: new HarmonyMethod(typeof(DlcMenu), nameof(BeforeClose)));
    }

    private static List<string> Active() =>
        ModsConfig.ActiveModsInLoadOrder.Select(m => m.PackageId).ToList();

    private static void Open(Page_ModsConfig __instance, ref bool ___modListsDirty)
    {
        draft = new Draft(__instance);
        draft.Read();
        if (draft.Original.Distinct(Id).Count() != draft.Original.Count)
            ___modListsDirty |= draft.Apply();
    }

    private static void Toggle(Page_ModsConfig __instance, ModMetaData __0,
        List<ModMetaData> ___selectedMods, ref bool ___modListsDirty)
    {
        if (draft?.Page == __instance && ___selectedMods.Count <= 1 && Expansions.Contains(__0.PackageId, Id))
            ___modListsDirty |= draft.Apply();
    }

    private static bool CanEnable(Page_ModsConfig __instance, ModMetaData __0)
    {
        if (draft?.Page != __instance || __0.Official || !DlcRules.Blocked(Active()).Contains(__0.PackageId))
            return true;
        string text = Russian ? $"Для мода «{__0.Name}» сначала включите нужные дополнения."
            : $"Enable the required expansions before enabling {__0.Name}.";
        Messages.Message(text, MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }

    // Double-click toggles every selected row by testing its current state.
    // Wait until the whole batch and any pending drag operation have finished.
    private static void Refresh(Page_ModsConfig __instance, ref bool ___modListsDirty,
        Queue<string> ___pendingReorders)
    {
        if (draft?.Page == __instance && ___modListsDirty && ___pendingReorders.Count == 0)
            draft.Apply();
    }

    private static void Import(Page_ModsConfig __instance, ref bool ___modListsDirty)
    {
        if (draft?.Page != __instance) return;
        // An explicitly loaded preset replaces the selection, including omissions.
        draft.Paused.Clear();
        ___modListsDirty |= draft.Apply();
    }

    private static bool BeforeClose(Page_ModsConfig __instance, ref bool ___saveChanges, ref bool __result)
    {
        if (draft?.Page != __instance || !___saveChanges) return true;
        draft.Apply();
        try
        {
            draft.Stage();
            return true;
        }
        catch (Exception ex)
        {
            // Save sets this flag on each click. Clear it so X/Escape still
            // means discard if the player decides against retrying.
            ___saveChanges = false;
            __result = false;
            GenUI.ErrorDialog("ProblemSavingFile".Translate(PathName, ex.ToString()));
            return false;
        }
    }

    private static void Close(Page_ModsConfig __instance, bool ___saveChanges)
    {
        if (draft?.Page != __instance) return;
        var closing = draft;
        draft = null;
        if (!___saveChanges)
        {
            // Vanilla re-enables entries one by one and may move forced-order mods.
            if (!closing.Original.SequenceEqual(Active(), Id))
                ModsConfig.SetActiveToList(closing.Original);
            return;
        }
        if (closing.Staged == null) return;
        try
        {
            // DirectXmlSaver handles its own errors. Only replace history if the
            // game really saved this selection, never on a failed or skipped save.
            var stored = XElement.Load(GenFilePaths.ModsConfigFilePath)
                .Element("activeMods")?.Elements("li").Select(e => e.Value);
            if (stored != null && stored.SequenceEqual(Active(), Id))
                File.Move(closing.Staged, PathName, true);
        }
        catch (Exception ex)
        {
            GenUI.ErrorDialog("ProblemSavingFile".Translate(PathName, ex.ToString()));
        }
        finally
        {
            if (File.Exists(closing.Staged)) File.Delete(closing.Staged);
        }
    }

    private sealed class Draft
    {
        internal readonly Page_ModsConfig Page;
        internal readonly List<string> Original = Active();
        internal readonly HashSet<string> Paused = new HashSet<string>(Id);
        internal string Staged;
        private List<string> order = new List<string>();
        private bool hadHistory;

        internal Draft(Page_ModsConfig page) => Page = page;

        internal void Read()
        {
            if (!File.Exists(PathName)) return;
            try
            {
                var xml = XElement.Load(PathName);
                if (xml.Name != "HSKDlcPause") return;
                var blocked = DlcRules.Blocked(Original);
                foreach (var node in xml.Elements())
                {
                    if (node.Name == "paused" && blocked.Contains(node.Value))
                        Paused.Add(node.Value);
                    order.Add(node.Value);
                }
                Paused.ExceptWith(Original);
                hadHistory = xml.Elements("paused").Any();
            }
            catch (Exception ex)
            {
                Log.Warning("[HSK DLC] " + ex.Message);
            }
        }

        internal bool Apply()
        {
            var current = Active();
            var active = current.Distinct(Id).ToList();
            var blocked = DlcRules.Blocked(active);
            var expanded = active.Where(id => !Expansions.Contains(id, Id)).ToList();
            var selected = Expansions.Where(id => active.Contains(id, Id));
            int core = expanded.FindIndex(id => Id.Equals(id, "ludeon.rimworld"));
            expanded.InsertRange(core + 1, selected);

            // Active entries always come from the live draft. Only fill the holes
            // we previously created, using surviving neighbours as anchors.
            for (int i = 0; i < order.Count; i++)
            {
                string item = order[i];
                if (!Paused.Contains(item) || expanded.Contains(item, Id) ||
                    ModLister.GetModWithIdentifier(item)?.RootDir.Exists != true) continue;
                int next = order.FindIndex(i + 1, id => expanded.Contains(id, Id));
                int index = next < 0 ? expanded.Count : expanded.FindIndex(id => Id.Equals(id, order[next]));
                expanded.Insert(index, item);
            }
            order = expanded;
            Paused.Clear();
            Paused.UnionWith(order.Where(blocked.Contains));
            var result = order.Where(id => !Paused.Contains(id)).ToList();
            if (current.SequenceEqual(result, Id)) return false;
            ModsConfig.SetActiveToList(result);
            int removed = current.Except(result, Id).Count();
            int restored = result.Except(current, Id).Count();
            if (removed + restored > 0)
            {
                string text = Russian ? $"ХСК • Дополнения. Приостановлено модов {removed}, возвращено {restored}."
                    : $"HSK • Expansions. Mods paused {removed}, restored {restored}.";
                Messages.Message(text, MessageTypeDefOf.SilentInput, historical: false);
            }
            return true;
        }

        internal void Stage()
        {
            if ((!hadHistory && Paused.Count == 0) || Environment.GetCommandLineArgs().Any(arg =>
                Id.Equals(arg, "-mod") || arg.StartsWith("-mod=", StringComparison.OrdinalIgnoreCase))) return;
            var xml = new XElement("HSKDlcPause");
            if (Paused.Count > 0)
                foreach (string item in order)
                    xml.Add(new XElement(Paused.Contains(item) ? "paused" : "anchor", item));
            Staged = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            xml.Save(Staged);
        }
    }
}
