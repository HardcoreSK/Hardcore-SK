using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskEvents;

// Scene choice uses the visible notification, never hidden quest parts, future
// outcomes or a joiner's faction. An old offer keeps its original illustration.
internal static class EventArt
{
    private readonly struct Frame
    {
        internal readonly string Sheet;
        internal readonly int Row;
        internal readonly float X, Y;
        internal Frame(string sheet, int row = -1, float x = .5f, float y = .5f)
        {
            Sheet = sheet; Row = row; X = x; Y = y;
        }
    }

    private static readonly Dictionary<string, Texture2D> Sheets = new();
    private static readonly Dictionary<string, Frame> Frames = new()
    {
        ["Traveller"] = new("Traveller",-1,.84f,.86f),
        ["Guests"] = new("Guests",-1,.35f,.7f),
        ["Demand"] = new("Demand"),
        ["Expedition"] = new("Story",0,.23f,.84f),
        ["Success"] = new("Story",1,.53f),
        ["Failure"] = new("Story",2,.25f,.76f),
        ["Raid"] = new("Story",3,.26f,.39f),
        ["Weather"] = new("Story",4,.36f),
        ["Settlement"] = new("Story",5,.83f,.47f),
        ["Health"] = new("World",0,.48f,.73f),
        ["Research"] = new("World",1,.41f),
        ["Trade"] = new("World",2,.50f),
        ["Anomaly"] = new("World",3),
        ["Wildlife"] = new("World",4,.4f),
        ["Memorial"] = new("World",5,.20f),
        ["Family"] = new("Colony",0),
        ["Fire"] = new("Colony",1),
        ["Mechs"] = new("Colony",2),
        ["Hive"] = new("Colony",3),
        ["Harvest"] = new("Colony",4),
        ["Map"] = new("Colony",5)
    };

    internal static void Draw(Rect rect, string scene) => Paint(rect, scene, false);
    internal static void Thumbnail(Rect rect, string scene) => Paint(rect, scene, true);

    private static Texture2D TextureFor(string sheet)
    {
        if (!Sheets.TryGetValue(sheet, out var texture))
            Sheets[sheet] = texture = ContentFinder<Texture2D>.Get("HSKEvents/" + sheet, false);
        return texture;
    }

    private static void Paint(Rect r, string scene, bool thumbnail)
    {
        if (Event.current.type != EventType.Repaint || r.width <= 0 || r.height <= 0) return;
        if (!Frames.TryGetValue(scene ?? "", out var f)) f = Frames["Settlement"];
        var tex = TextureFor(f.Sheet);
        if (tex == null)
        {
            f = Frames["Traveller"];
            tex = TextureFor(f.Sheet);
            if (tex == null) return;
        }
        // Each atlas has six panoramas, numbered from the top. Inset the row
        // slightly to keep bilinear filtering from bleeding into its neighbours.
        float h = f.Row < 0 ? 1f : 1f/6f;
        float start = f.Row < 0 ? 0f : 1-(f.Row+1)*h;
        if (f.Row >= 0)
        {
            float inset = (thumbnail ? 8f : 3f) / tex.height;
            h -= 2*inset;
            start += inset;
        }
        float scale = r.width*tex.height/(r.height*tex.width);
        float w = Mathf.Min(1f, h*scale);
        float visible = Mathf.Min(h, 1f/scale);
        var uv = new Rect((1-w)*f.X, start+(h-visible)*f.Y, w, visible);
        GUI.DrawTextureWithTexCoords(r,tex,uv);
    }

    internal static string ForQuest(Quest q)
    {
        if (q == null || q.hidden || q.hiddenInUI) return "Settlement";
        return q.State switch
        {
            QuestState.EndedSuccess => "Success",
            QuestState.EndedFailed => "Failure",
            QuestState.EndedOfferExpired or QuestState.EndedInvalid or QuestState.EndedUnknownOutcome => "Settlement",
            QuestState.NotYetAccepted => Topic(q.name) ?? "Map",
            _ => Topic(q.name) ?? "Expedition"
        };
    }

    internal static string ForLetter(Letter letter)
    {
        if (letter == null) return "Settlement";
        if (letter is NewQuestLetter) return "Map";
        if (letter is ChoiceLetter_AcceptJoiner or ChoiceLetter_AcceptCreepJoiner) return "Traveller";
        if (letter is ChoiceLetter_AcceptVisitors || letter.GetType().FullName == "Hospitality.ChoiceLetter_GuestJoinRequest") return "Guests";
        if (letter is ChoiceLetter_RansomDemand || letter.GetType().FullName == "SK.Events.ChoiceLetter_TributeDemand") return "Demand";
        string label = letter.Label.Resolve();
        var quest = (letter as ChoiceLetter)?.quest;
        if (quest != null && !quest.hidden && !quest.hiddenInUI)
        {
            if (label == "LetterQuestCompletedLabel".Translate().Resolve()) return "Success";
            if (label == "LetterQuestFailedLabel".Translate().Resolve()) return "Failure";
            if (label == "LetterQuestConcludedLabel".Translate().Resolve()) return "Settlement";
        }
        return Categorise(letter.def?.defName, label, quest);
    }

    internal static string ForMessage(Message msg) => msg == null ? "Settlement" :
        Categorise(msg.def?.defName, msg.text, msg.quest);

    private static string Categorise(string kind, string text, Quest quest)
    {
        string fixedScene = kind switch
        {
            "Death" or "PawnDeath" => "Memorial",
            "BabyBirth" or "BabyToChild" or "ChildToAdult" or "ChildBirthday" => "Family",
            "EntityDiscovered" => "Anomaly",
            "NegativeHealthEvent" => "Health",
            "Bossgroup" => "Mechs",
            "NewQuest" => "Map",
            _ => null
        };
        if (fixedScene != null) return fixedScene;
        if (text != null)
        {
            if (Any(text, Completed)) return "Success";
            if (Any(text, Failed)) return "Failure";
        }
        string topic = Topic(text);
        if (topic != null) return topic;
        if (quest != null && !quest.hidden && !quest.hiddenInUI) return "Expedition";
        return kind switch
        {
            "ThreatBig" or "ThreatSmall" => "Raid",
            "TaskCompletion" or "SituationResolved" or "PositiveEvent" or "RitualOutcomePositive" => "Success",
            "NegativeEvent" or "RitualOutcomeNegative" or "GameEnded" => "Failure",
            _ => "Settlement"
        };
    }

    // Shared string arrays avoid allocating keyword collections on each repaint.
    private static readonly string[] Completed = {"задание выполнено", "задание завершено успешно", "quest completed", "quest succeeded"};
    private static readonly string[] Failed = {"задание провалено", "задание не выполнено", "quest failed"};
    private static readonly (string scene, string[] terms)[] Topics = {
        ("Memorial", new[]{"погиб","смерть","скончал","умерла","умер ", "death of","has died"}),
        ("Fire",new[]{"пожар","возгоран","fire!","wildfire"}),
        ("Mechs",new[]{"механоид","мехкластер","мех-кластер","mechanoid","mech cluster"}),
        ("Hive",new[]{"инсектоид","заражение жуками","жуки","ульев","улей","infestation","insectoid"}),
        ("Weather",new[]{"молни","гроз","буря","бури","замороз","холодан","засух","волна жары","затмение","осадк","storm","eclipse","heat wave","cold snap","lightning","fallout"}),
        ("Anomaly",new[]{"аномал","монолит","обелиск","сущност","anomaly","monolith","obelisk","entity discovered"}),
        ("Health",new[]{"болезн","заболел","инфекци","медицин","хирург","эпидем","маляри","чумой","чума","отравлен","пандем","injur","surgery","disease","plague","infection"}),
        ("Family",new[]{"рождение","родила","роды","беремен","младен","ребён","свадьб","baby","pregnan","wedding","birth"}),
        ("Research",new[]{"исследован","изучен","технолог","открытие","research","breakthrough"}),
        ("Raid",new[]{"рейд","налёт","нападени","засада","осада","вражеск","вторжени","напали","raid","assault","ambush","siege"}),
        ("Trade",new[]{"торгов","торгаш","трейдер","товар","поставк","грузов","снабжени","караван","trade","merchant","supply","caravan","cargo"}),
        ("Guests",new[]{"путешественники","посетител","путники","гости","беженцы","visitors","guests","refugees"}),
        ("Traveller",new[]{"странник","пополнение","присоедин","wanderer","joins"}),
        ("Wildlife",new[]{"животн","прируч","стадо","хищник","людоед","охота","animal","herd","tamed","predator","manhunter"}),
        ("Harvest",new[]{"урожай","посев","растени","саранч","ферм","harvest","crop","blight"}),
        ("Expedition",new[]{"экспедиц","путешеств","поход","expedition","journey"})
    };
    private static bool Any(string text, string[] values)
    {
        // Match word beginnings. For example, «угроза» is not «гроза»,
        // «трейдер» is not «рейд» and «посадка» is not «осадки».
        foreach (var token in values)
        {
            int at = text.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                if (at == 0 || !char.IsLetter(text[at-1])) return true;
                at = text.IndexOf(token, at + token.Length, StringComparison.OrdinalIgnoreCase);
            }
        }
        return false;
    }

    // Archive and live notifications repaint the same string every frame.
    // Do not keep discarded messages or any world objects alive.
    private sealed class Match
    {
        internal readonly string Scene;
        internal Match(string text)
        {
            foreach (var topic in Topics)
                if (Any(text, topic.terms)) { Scene = topic.scene; break; }
        }
    }
    private static readonly ConditionalWeakTable<string, Match> TopicsByText = new();
    private static string Topic(string text) => string.IsNullOrEmpty(text) ? null :
        TopicsByText.GetValue(text, static key => new Match(key)).Scene;
}
