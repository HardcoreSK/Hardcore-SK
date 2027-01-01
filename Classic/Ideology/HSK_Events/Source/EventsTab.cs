using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskEvents;

public sealed class EventsButton : MainButtonWorker_ToggleTab
{
    // One thin accent along the top instead of widening the main button bar.
    public override void DoButton(Rect rect)
    {
        base.DoButton(rect);
        if (Event.current.type == EventType.Repaint && EventsTab.HasPending())
            Widgets.DrawBoxSolid(new Rect(rect.x+3, rect.y, rect.width-6, 3f), EventsTab.Gold);
    }
}

public sealed class EventsTab : MainTabWindow_Quests
{
    internal static readonly Color Gold = new Color32(245, 198, 118, 255);
    private static readonly Color Muted = new Color32(168, 189, 213, 255);
    private static readonly Color Light = new Color32(237, 242, 251, 255);
    private static readonly Color Panel = new Color32(18, 30, 48, 246);
    private static readonly Color Edge = new Color32(62, 83, 111, 255);
    private static readonly Color Chosen = new Color32(42, 64, 93, 255);
    private static readonly Color Alert = new Color32(250, 149, 115, 255);

    private int chosenId = -1;
    private bool history, busy, showDecisions;
    public bool ShowingDecisions => showDecisions;
    private Vector2 sidebar, detail, actions;
    private System.WeakReference<Game> lastGame;
    private List<ChoiceLetter> pending = new();
    private int checkedAt = -1;
    private int letterCount = -1;
    public override Vector2 RequestedTabSize => new(1060f, 704f);

    private static string T(string key) => ("HSKEvents_" + key).Translate().ToString();
    private static string Age(Decision d)
    {
        int age = Find.TickManager.TicksGame - d.tick;
        return age < 60 ? T("Now") : (string)"HSKEvents_Ago".Translate(age.ToStringTicksToPeriod());
    }

    private static string TimeLeft(ChoiceLetter letter)
    {
        if (!letter.TimeoutActive) return T("NoLimit");
        int ticks = letter.disappearAtTick - Find.TickManager.TicksGame;
        return ticks < 2 ? T("TimeUp") : (string)"HSKEvents_Remaining".Translate(ticks.ToStringTicksToPeriod());
    }

    internal static bool HasPending()
    {
        if (Current.ProgramState != ProgramState.Playing || Find.LetterStack == null) return false;
        var def = MainButtonDefOf.Quests;
        if (def?.TabWindow is not EventsTab tab) return false;
        tab.Refresh();
        return tab.pending.Count > 0;
    }

    private void Refresh(bool force=false)
    {
        var letters = Find.LetterStack.LettersListForReading;
        int now = Find.TickManager.TicksGame;
        if (lastGame == null || !lastGame.TryGetTarget(out var game) || game != Current.Game)
        {
            lastGame = new System.WeakReference<Game>(Current.Game);
            SelectRecord(-1, false);
            force = true;
        }
        // Avoid materialising choices each frame on the always-visible toolbar.
        if (!force && letterCount == letters.Count && now >= checkedAt && now - checkedAt < 60 &&
            !pending.Any(l => !letters.Contains(l))) return;
        checkedAt = now;
        letterCount = letters.Count;
        pending = Decisions.Pending().ToList();
    }

    private void SelectRecord(int id, bool archived)
    {
        if (history != archived) sidebar = Vector2.zero;
        chosenId = id;
        history = archived;
        detail = actions = Vector2.zero;
    }

    public override void PreOpen()
    {
        base.PreOpen();
        Refresh(true);
        showDecisions = false;
        SelectRecord(pending.Count == 0 ? -1 : pending[0].ID, false);
        sidebar = Vector2.zero;
    }

    public override void PostClose()
    {
        pending.Clear();
        letterCount = -1;
        base.PostClose();
    }

    public void FocusLetter(ChoiceLetter letter)
    {
        Refresh(true);
        showDecisions = true;
        SelectRecord(letter.ID, false);
        sidebar.y = Math.Max(0, pending.IndexOf(letter) * 67f - 67f);
    }

    public void ReturnToQuests() => showDecisions = false;

    public void OpenDecisions(bool archived)
    {
        Refresh(true);
        showDecisions = true;
        SelectRecord(-1, archived);
        sidebar = Vector2.zero;
    }

    public bool Resolve(ChoiceLetter letter, int index) => Resolve(letter, index, null);

    private bool Resolve(ChoiceLetter letter, int index, string caption)
    {
        if (busy) return false;
        var options = Decisions.Options(letter);
        if (options == null || index < 0 || index >= options.Length || options[index].disabled ||
            (caption != null && caption != Decisions.Label(options[index]))) return false;
        busy = true;
        try
        {
            Decisions.Run(letter, options, index);
            Refresh(true);
            if (IsOpen && showDecisions && options[index].resolveTree) Close();
            return true;
        }
        finally { busy = false; }
    }

    internal static void Label(Rect r, string label, Color color, GameFont font = GameFont.Small,
        TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        Text.Font = font;
        Text.Anchor = anchor;
        GUI.color = color;
        Widgets.Label(r, label);
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;
    }

    internal static bool Button(Rect r, string label, bool active = false, bool disabled = false, bool destructive = false)
    {
        bool over = !disabled && Mouse.IsOver(r);
        Color fill = active ? Chosen : Panel;
        var highlight = destructive ? Alert : Gold;
        Widgets.DrawBoxSolidWithOutline(r, over ? Color.Lerp(fill, Muted, .17f) : fill,
            disabled ? Edge : active ? highlight : over ? Muted : Edge);
        Label(r.ContractedBy(4f), label, disabled ? Color.gray : active ? highlight : Light,
            GameFont.Small, TextAnchor.MiddleCenter);
        return !disabled && Widgets.ButtonInvisible(r);
    }

    public override void DoWindowContents(Rect rect)
    {
        var font = Text.Font;
        var anchor = Text.Anchor;
        var color = GUI.color;
        var wrap = Text.WordWrap;
        try
        {
            Text.Font = GameFont.Small;
            Text.WordWrap = true;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            Refresh();
            float tabW = Mathf.Min(144f,(rect.width-16f)/4f);
            if (Button(new Rect(0,0,tabW,36),def.LabelCap,!showDecisions))
                ReturnToQuests();
            if (Button(new Rect(tabW+6,0,tabW,36),T("Decisions")+"   "+pending.Count,showDecisions) && !showDecisions)
                OpenDecisions(false);
            if (showDecisions) Render(rect);
            else
            {
                rect.yMin += 48;
                base.DoWindowContents(rect);
            }
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            GUI.color = color;
        }
    }

    private void Render(Rect rect)
    {
        var records = Decisions.History.Entries;
        float width = rect.width;
        float leftWidth = Mathf.Clamp(width*.33f, 190f, 324f);
        float rightTab = Mathf.Min(148f,(width-16f)/4f);
        if (Button(new Rect(width-rightTab*2-6,0,rightTab,36), T("Waiting"), !history) && history)
            SelectRecord(-1, false);
        if (Button(new Rect(width-rightTab,0,rightTab,36), T("History")+"   "+records.Count, history) && !history)
            SelectRecord(-1, true);

        var left = new Rect(0,50,leftWidth,rect.height-50);
        var right = new Rect(left.xMax+14,50,width-leftWidth-14,rect.height-50);
        int count = history ? records.Count : pending.Count;
        if (count == 0)
        {
            var empty = new Rect(0,50,width,rect.height-50);
            Widgets.DrawBoxSolidWithOutline(empty,Panel,Edge);
            Label(new Rect(12,empty.center.y-38,width-24,36),T(history?"NoHistory":"NoOffers"),
                Gold,GameFont.Medium,TextAnchor.MiddleCenter);
            Label(new Rect(18,empty.center.y,width-36,48),T(history?"NoHistoryInfo":"NoOffersInfo"),
                Muted,GameFont.Small,TextAnchor.UpperCenter);
            return;
        }
        int Id(int i) => history ? records[i].id : pending[i].ID;
        if (!Enumerable.Range(0,count).Any(i=>Id(i)==chosenId)) SelectRecord(Id(0),history);

        float listWidth = left.width - 18;
        Widgets.BeginScrollView(left,ref sidebar,new Rect(0,0,listWidth,67*count));
        try
        {
            for(int i=0; i<count; i++)
            {
                var row = new Rect(0,i*67,listWidth,62);
                bool selected = Id(i)==chosenId;
                bool urgent = !history && pending[i].TimeoutActive &&
                    pending[i].disappearAtTick - Find.TickManager.TicksGame < 2500;
                Widgets.DrawBoxSolid(row, selected ? Chosen : Mouse.IsOver(row) ? Edge : Panel);
                if (selected) Widgets.DrawBoxSolid(new Rect(0,row.y,3,62),Gold);
                string name = history ? records[i].title : pending[i].Label.Resolve();
                if (!history && name.NullOrEmpty()) name = Decisions.Name(pending[i]);
                string sub = history ? records[i].answer : TimeLeft(pending[i]);
                Label(new Rect(14,row.y+6,listWidth-24,25), name.Truncate(listWidth-26),Light);
                Label(new Rect(14,row.y+30,listWidth-24,24), sub.Truncate(listWidth-26),urgent ? Alert : Muted);
                TooltipHandler.TipRegion(row,name+"\n"+sub);
                if(Widgets.ButtonInvisible(row) && !selected) SelectRecord(Id(i),history);
            }
        }
        finally { Widgets.EndScrollView(); }

        Widgets.DrawBoxSolidWithOutline(right,Panel,Edge);
        if(history) Detail(right, null, records.First(r=>r.id==chosenId));
        else Detail(right,pending.First(l=>l.ID==chosenId),null);
    }

    internal static float DrawArt(Rect r, string scene)
    {
        if (r.height < 308f) return 0f;
        float h = Mathf.Min(Mathf.Floor((r.width-2)/3.8f), Mathf.Floor(r.height*.29f));
        EventArt.Draw(new Rect(r.x+1,r.y+1,r.width-2,h),scene);
        Widgets.DrawBoxSolid(new Rect(r.x+1,r.y+h+1,r.width-2,1),Edge);
        return h+2;
    }

    private void Detail(Rect r, ChoiceLetter letter, Decision record)
    {
        float banner = DrawArt(r,history ? record.scene : Decisions.Scene(letter));
        r.yMin += banner;
        r = r.ContractedBy(14);
        var options = history ? null : Decisions.Options(letter);
        string title = history ? record.title : Decisions.Name(letter);
        string body = history ? record.description : Decisions.Body(letter);
        string status = history ? Age(record) : TimeLeft(letter);
        string source = history ? T("Log") : letter.relatedFaction != null && !letter.relatedFaction.Hidden
            ? letter.relatedFaction.Name : T("Open");
        Label(new Rect(r.x,r.y,r.width*.53f,25),source.Truncate(r.width*.53f),Gold);
        Label(new Rect(r.x+r.width*.53f,r.y,r.width*.47f,25),status,Muted,GameFont.Small,TextAnchor.MiddleRight);
        Widgets.DrawBoxSolid(new Rect(r.x,r.y+33,r.width,1),Edge);
        float col = (r.width-28)/2;
        float[] heights = Array.Empty<float>();
        float total = 0;
        if(options != null)
        {
            heights = new float[(options.Length+1)/2];
            for(int i=0;i<options.Length;i++)
            {
                float h = Mathf.Max(39,Mathf.Ceil(Text.CalcHeight(Decisions.Label(options[i]),col-14))+16);
                heights[i/2] = Mathf.Max(heights[i/2],h);
            }
            total = heights.Sum()+8*(heights.Length-1);
        }

        float footer = history ? 66 : 42 + Math.Min(total,Math.Max(45,r.height*.42f));
        float bottom = r.yMax - footer;
        var content = new Rect(r.x,r.y+48,r.width,Math.Max(32,bottom-r.y-62));
        float w = content.width-20;
        Text.Font = GameFont.Medium;
        float headerH = Mathf.Ceil(Text.CalcHeight(title,w))+6;
        Text.Font = GameFont.Small;
        float bodyH = Mathf.Ceil(Text.CalcHeight(body,w))+8;
        Widgets.BeginScrollView(content,ref detail,new Rect(0,0,w,headerH+14+bodyH));
        try
        {
            Label(new Rect(0,0,w,headerH),title,Light,GameFont.Medium,TextAnchor.UpperLeft);
            Label(new Rect(0,headerH+14,w,bodyH),body,Light,GameFont.Small,TextAnchor.UpperLeft);
        }
        finally { Widgets.EndScrollView(); }

        Widgets.DrawBoxSolid(new Rect(r.x,bottom-5,r.width,1),Edge);
        if(history)
        {
            Label(new Rect(r.x,bottom+4,r.width,24),T("Answer"),Muted);
            Label(new Rect(r.x,bottom+30,r.width,30),record.answer.Truncate(r.width),Gold);
            TooltipHandler.TipRegion(new Rect(r.x,bottom,r.width,64),record.answer);
            return;
        }
        var original = new Rect(r.xMax-154,r.yMax-29,154,29);
        TooltipHandler.TipRegion(original,T("OriginalTip"));
        if (Button(original,T("Original")))
        {
            Close();
            Decisions.Native(letter);
            return;
        }
        if(options == null) return;
        int clicked = -1;
        var area = new Rect(r.x,bottom+6,r.width,footer-42);
        Widgets.BeginScrollView(area,ref actions,new Rect(0,0,r.width-18,total));
        try
        {
            float y=0;
            for(int i=0;i<options.Length;i++)
            {
                var opt = options[i];
                var b = new Rect((i%2)*(col+10),y,
                    i%2==0 && i==options.Length-1 ? 2*col+10 : col, heights[i/2]);
                if(opt.disabled && !opt.disabledReason.NullOrEmpty()) TooltipHandler.TipRegion(b,opt.disabledReason);
                if(Button(b,Decisions.Label(opt),i==0,opt.disabled)) clicked=i;
                if(i%2==1) y+=heights[i/2]+8;
            }
        }
        finally { Widgets.EndScrollView(); }
        if(clicked >= 0 && !Resolve(letter,clicked,Decisions.Label(options[clicked])))
            Messages.Message(T("Changed"),MessageTypeDefOf.RejectInput,false);
    }
}
