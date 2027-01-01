using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskEvents;

// Never persist a delegate or a window. The letter owns its game state.
public sealed class Decision : IExposable
{
    public int id;
    public int tick;
    public string title;
    public string description;
    public string answer;
    public string scene;

    public void ExposeData()
    {
        Scribe_Values.Look(ref id, "letter");
        Scribe_Values.Look(ref tick, "tick");
        Scribe_Values.Look(ref title, "title");
        Scribe_Values.Look(ref description, "description");
        Scribe_Values.Look(ref answer, "answer");
        Scribe_Values.Look(ref scene, "scene");
    }
}

public sealed class EventLog : GameComponent
{
    private List<Decision> records = new();
    public EventLog(Game game) { }
    public int Count => records.Count;
    public IReadOnlyList<Decision> Entries => records;
    internal int NextEventId => records.Count == 0 ? -1 : Math.Min(0, records.Min(d => d.id)) - 1;

    internal void Remember(Decision record)
    {
        if (records.Any(r => r.id == record.id)) return;
        records.Insert(0, record);
        if (records.Count > 100) records.RemoveRange(100, records.Count - 100);
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref records, "eventResponses", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            records ??= new List<Decision>();
            records.RemoveAll(d => d == null);
        }
    }
}

[StaticConstructorOnStartup]
internal static class Decisions
{
    private static readonly AccessTools.FieldRef<DiaOption, string> Caption =
        AccessTools.FieldRefAccess<DiaOption, string>("text");
    internal static readonly Action<DiaOption> Activate =
        AccessTools.MethodDelegate<Action<DiaOption>>(AccessTools.Method(typeof(DiaOption), "Activate"));
    [ThreadStatic] private static bool original;
    private static readonly HashSet<Type> warned = new();

    static Decisions()
    {
        var harmony = new Harmony("hsk.local.events.letters");
        harmony.Patch(
            AccessTools.Method(typeof(ChoiceLetter), nameof(ChoiceLetter.OpenLetter)),
            prefix: new HarmonyMethod(typeof(Decisions), nameof(Route)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(ChoiceLetter_AcceptJoiner), nameof(ChoiceLetter.Choices)),
            prefix: new HarmonyMethod(typeof(Decisions), nameof(EnsureJoinerTarget)));
        harmony.Patch(AccessTools.Method(typeof(MainTabWindow_Quests), nameof(MainTabWindow_Quests.Select),
                new[] {typeof(Quest)}), prefix: new HarmonyMethod(typeof(Decisions), nameof(FollowQuest)));
    }

    private static void FollowQuest(MainTabWindow_Quests __instance, Quest __0)
    {
        if (__0 != null && __instance is EventsTab panel) panel.ReturnToQuests();
    }

    internal static string Scene(ChoiceLetter letter) => EventArt.ForLetter(letter);

    // Cybranian OldMan supplies neither overrideMap nor lookTargets. 1.7
    // dereferences PrimaryTarget before reaching its AnyPlayerHomeMap fallback.
    // Empty targets allow the vanilla fallback without inventing a jump point.
    private static void EnsureJoinerTarget(ChoiceLetter_AcceptJoiner __instance) =>
        __instance.lookTargets ??= new LookTargets();

    internal static EventLog History => Current.Game.GetComponent<EventLog>();
    internal static string Name(ChoiceLetter letter) =>
        letter.title.NullOrEmpty() ? letter.Label.Resolve() : letter.title;
    internal static string Body(ChoiceLetter letter) => letter.Text.Resolve();
    internal static string Label(DiaOption option) => Caption(option) ?? "";
    internal static bool Live(ChoiceLetter letter) =>
        letter != null && !letter.ArchivedOnly && letter.CanShowInLetterStack && !letter.TimeoutPassed;

    // StandardLetter is also a ChoiceLetter. Inspect modded types conservatively:
    // only regular one-step choices that explicitly support postponement.
    private static bool Candidate(ChoiceLetter letter, out bool requirePostpone)
    {
        requirePostpone = false;
        Type t = letter.GetType();
        if (t.Assembly == typeof(ChoiceLetter).Assembly)
            return t == typeof(ChoiceLetter_AcceptJoiner) || t == typeof(ChoiceLetter_AcceptVisitors) ||
                t == typeof(ChoiceLetter_ChoosePawn) || t == typeof(ChoiceLetter_RansomDemand) ||
                t == typeof(ChoiceLetter_AcceptCreepJoiner);
        if (letter is StandardLetter || t.GetMethod(nameof(ChoiceLetter.OpenLetter), Type.EmptyTypes)?.DeclaringType != typeof(ChoiceLetter))
            return false;
        if (t.FullName == "SK.Events.ChoiceLetter_TributeDemand" ||
            t.FullName == "Hospitality.ChoiceLetter_GuestJoinRequest") return true;
        requirePostpone = true;
        return true;
    }

    internal static DiaOption[] Options(ChoiceLetter letter)
    {
        try
        {
            if (!Live(letter) || !Candidate(letter, out var requirePostpone)) return null;
            var options = letter.Choices.ToArray();
            if (options.Length < 2 || options.Any(o => o == null || o.link != null ||
                o.linkLateBind != null || o.hyperlink.def != null || Label(o).NullOrEmpty()) ||
                !options.Any(o => o.action != null)) return null;
            if (requirePostpone && !options.Any(o => o.action == null && o.resolveTree &&
                Label(o) == "PostponeLetter".Translate().ToString())) return null;
            return options;
        }
        catch (Exception ex)
        {
            if (warned.Add(letter.GetType()))
                Log.Warning("[HSK Events] Using native dialog for " + letter.GetType().FullName + ". " + ex);
            return null;
        }
    }

    internal static IEnumerable<ChoiceLetter> Pending() =>
        Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
            .Where(l => Options(l) != null)
            .OrderBy(l => l.TimeoutActive ? l.disappearAtTick : int.MaxValue)
            .ThenByDescending(l => l.arrivalTick);

    private static bool Route(ChoiceLetter __instance)
    {
        // A forced last-tick decision must still stop time. The archive is read-only.
        if (original || Current.ProgramState != ProgramState.Playing || __instance.ShouldAutomaticallyOpenLetter ||
            __instance.ArchivedOnly || Find.WindowStack.NonImmediateDialogWindowOpen ||
            Options(__instance) == null) return true;
        var def = MainButtonDefOf.Quests;
        if (def?.TabWindow is not EventsTab tab || def.Worker.Disabled || !def.Worker.Visible) return true;
        Find.MainTabsRoot.SetCurrentTab(def);
        if (Find.MainTabsRoot.OpenTab != def) return true;
        tab.FocusLetter(__instance);
        return false;
    }

    internal static void Native(ChoiceLetter letter)
    {
        if (!Live(letter)) return;
        original = true;
        try { letter.OpenLetter(); }
        finally { original = false; }
    }

    internal static void Run(ChoiceLetter letter, DiaOption[] options, int index)
    {
        // Supply the same owning context as ChoiceLetter.OpenLetter, without adding
        // a modal window. DiaOption.Activate keeps each provider's original action.
        var node = new DiaNode(letter.Text);
        node.options.AddRange(options);
        _ = new Dialog_NodeTreeWithFactionInfo(node, letter.relatedFaction, false, letter.radioMode, letter.title);
        var record = new Decision {
            id = letter.ID, tick = Find.TickManager.TicksGame,
            title = Name(letter), description = Body(letter), answer = Label(options[index]), scene = Scene(letter)
        };
        var prior = letter is ChoiceLetter_AcceptVisitors
            ? Find.WindowStack.Windows.OfType<Dialog_MessageBox>().ToList() : null;
        Activate(options[index]);
        // Postpone, jump and secondary confirmations may all leave the offer open.
        if (!Live(letter)) History.Remember(record);
        else if (prior != null)
        {
            // Charity refusal has one more confirmation. Only record on actual
            // confirmation, including the keyboard path. Cancel leaves it pending.
            var box = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().FirstOrDefault(b => !prior.Contains(b));
            if (box?.buttonAAction == null || box.buttonAAction != box.acceptAction) return;
            var confirm = box.buttonAAction;
            box.buttonAAction = box.acceptAction = () =>
            {
                if (!Live(letter)) return;
                confirm();
                if (!Live(letter)) History.Remember(record);
            };
        }
    }
}
