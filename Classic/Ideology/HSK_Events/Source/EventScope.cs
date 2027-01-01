using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskEvents;

// WindowStack.Add calls PreOpen synchronously. Identify the source only during
// that call chain. Never carry a scope into a later tick or retain a callback.
[StaticConstructorOnStartup]
internal sealed class EventScope
{
    [ThreadStatic] internal static EventScope Current;
    internal readonly string Scene;
    internal readonly string Title;
    internal readonly ChoiceLetter Letter;
    internal readonly bool IsWanderer;
    internal readonly bool Informational;

    private EventScope(string scene, string title = null, ChoiceLetter letter = null, bool isWanderer = false,
        bool informational = false)
    {
        Scene = scene;
        Title = title;
        Letter = letter;
        IsWanderer = isWanderer;
        Informational = informational;
    }

    static EventScope()
    {
        var harmony = new Harmony("hsk.local.events.scope");
        var watched = new HashSet<MethodInfo>();
        void Watch(Type type, string method, string prefix)
        {
            if (type == null) return;
            try
            {
                var target = AccessTools.DeclaredMethod(type, method);
                if (target == null || target.IsAbstract || !watched.Add(target)) return;
                var before = new HarmonyMethod(typeof(EventScope), prefix) { priority = Priority.Last };
                harmony.Patch(target, prefix: before,
                    finalizer: new HarmonyMethod(typeof(EventScope), nameof(Restore)));
            }
            catch (Exception ex)
            {
                Log.Warning("[HSK Events] Using native dialog for " + type.FullName + "." + method +
                    ". " + ex.GetBaseException().Message);
            }
        }

        Watch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute), nameof(Incident));
        Watch(typeof(QuestPart_Dialog), nameof(QuestPart_Dialog.Notify_QuestSignalReceived), nameof(QuestDialog));
        Watch(typeof(ResearchManager), nameof(ResearchManager.FinishProject), nameof(Research));
        Watch(typeof(ScenPart_GameStartDialog), nameof(ScenPart_GameStartDialog.PostGameStart), nameof(Introduction));
        Watch(typeof(ChoiceLetter), nameof(ChoiceLetter.OpenLetter), nameof(OpeningLetter));
        foreach (var def in DefDatabase<LetterDef>.AllDefsListForReading)
        {
            Type type = def.letterClass;
            if (type == null || !typeof(Letter).IsAssignableFrom(type)) continue;
            var owner = type.GetMethod(nameof(Letter.OpenLetter),Type.EmptyTypes)?.DeclaringType;
            Watch(owner, nameof(Letter.OpenLetter), nameof(OpeningLetter));
        }
        foreach (var type in new[] {typeof(Message),typeof(ArchivedDialog)})
        {
            var handlers = type.GetInterfaceMap(typeof(IArchivable));
            int i = Array.FindIndex(handlers.InterfaceMethods,m => m.Name == nameof(IArchivable.OpenArchived));
            if (i >= 0) Watch(type, handlers.TargetMethods[i].Name, nameof(Archive));
        }
        Watch(AccessTools.TypeByName("SK.Events.IncidentWorker_WandererJoin"), "CreateDialogOptions", nameof(Join));
        Watch(AccessTools.TypeByName("SK.IncidentWorker_RefugeeChased"), "CreateDialogOptions", nameof(Refugee));
        // Scope the actual presentation, including callbacks outside TryExecute.
        Watch(AccessTools.TypeByName("Hospitality.IncidentWorker_VisitorGroup"), "ShowAskMayComeDialog", nameof(Guests));
        Watch(AccessTools.TypeByName("HSKTacticalAI.Ambush"), "Toll", nameof(Demand));
        // Window just constructs the tree. Ask adds it to the window stack.
        Watch(AccessTools.TypeByName("HSKTacticalAI.CheckpointToll"), "Ask", nameof(Demand));
    }

    // Harmony can skip our prefix when another patch has already handled the
    // request. In that case the default finalizer state must not pop a parent.
    private readonly struct Frame
    {
        internal readonly EventScope Previous;
        internal readonly bool Entered;
        internal Frame(EventScope next)
        {
            Previous = Current;
            Entered = true;
            Current = next;
        }
    }

    private static void Restore(Frame __state)
    {
        if (__state.Entered) Current = __state.Previous;
    }

    private static void Incident(IncidentWorker __instance, out Frame __state)
    {
        // Vanilla caravan meetings include trade. Terminal rescue and the
        // wild-man notification are not ordinary choices about a new arrival.
        __state = new Frame(__instance switch
        {
            IncidentWorker_CaravanDemand => new EventScope("Demand"),
            IncidentWorker_CaravanMeeting => null,
            _ when __instance.GetType().Assembly == typeof(IncidentWorker).Assembly => null,
            _ when __instance.GetType().FullName is "SK.Events.IncidentWorker_EndRescue"
                or "SK.Events.IncidentWorker_WildManWandersIn" => null,
            _ => new EventScope("Settlement")
        });
    }

    private static void Join(Pawn __1, out Frame __state)
    {
        // Both HSK variants must have the same visible title and illustration.
        string title = __1 == null ? null : "HSKEvents_WandererShort".Translate(__1.LabelShortCap).Resolve();
        __state = new Frame(new EventScope("Traveller", title, isWanderer: true));
    }

    private static void Refugee(out Frame __state) => __state = new Frame(new EventScope("Traveller"));
    private static void Guests(out Frame __state) => __state = new Frame(new EventScope("Guests"));
    private static void Demand(out Frame __state) => __state = new Frame(new EventScope("Demand"));

    private static void Archive(IArchivable __instance, out Frame __state)
    {
        __state = new Frame(new EventScope(__instance is Message msg ? EventArt.ForMessage(msg) : "Settlement",
            (__instance as ArchivedDialog)?.title ?? "HSKEvents_Archive".Translate().Resolve(), informational:true));
    }

    private static void QuestDialog(QuestPart_Dialog __instance, Signal __0, out Frame __state)
    {
        __state = default;
        if (__0.tag != __instance.inSignal) return;
        __state = new Frame(new EventScope(EventArt.ForQuest(__instance.quest),
            informational: __instance.options.NullOrEmpty()));
    }

    private static void Research(out Frame __state) =>
        __state = new Frame(new EventScope("Research", informational: true));

    private static void Introduction(out Frame __state) =>
        __state = new Frame(new EventScope("Settlement", informational: true));

    private static void OpeningLetter(Letter __instance, out Frame __state)
    {
        // Do not enumerate Choices here. The original OpenLetter must build
        // the options once, including restrictions on the last available tick.
        var letter = __instance as ChoiceLetter;
        bool info = letter == null || letter.ArchivedOnly || !IsDecision(letter);
        __state = new Frame(new EventScope(EventArt.ForLetter(__instance),
            letter == null ? __instance.Label.Resolve() : Decisions.Name(letter), letter, informational:info));
    }

    private static bool IsDecision(ChoiceLetter letter)
    {
        if (letter is StandardLetter) return false;
        var type = letter.GetType();
        if (type.Assembly == typeof(ChoiceLetter).Assembly)
            return letter is ChoiceLetter_AcceptJoiner or ChoiceLetter_AcceptVisitors
                or ChoiceLetter_AcceptCreepJoiner or ChoiceLetter_RansomDemand or ChoiceLetter_ChoosePawn;
        return type.GetMethod(nameof(ChoiceLetter.OpenLetter), Type.EmptyTypes)?.DeclaringType == typeof(ChoiceLetter);
    }
}
