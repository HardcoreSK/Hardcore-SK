using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Lex = HskLocal.RussianNameLexicon;
using static HskLocal.RussianNameCases;
using static HskLocal.NameCase;

namespace HskLocal;

// A short-lived index per load, quest or letter. No fields are added to the save.
// The same name can occur in two roles (asker and victim) with different genders.
internal sealed class RussianNameContext
{
    private const string Prison="OpportunitySite_PrisonerWillingToJoin", Aid="OpportunitySite_DownedRefugee",
        Stash="OpportunitySite_ItemStash", Talks="OpportunitySite_PeaceTalks";
    private static readonly Regex Rescue=new(
        @"^(?<verb>Спасение|Вызволение|Освобождение|Спасти|Спасая|Освободить|Вызволить|Помощь|Помогая)\s+(?<n>.+)$",RegexOptions.IgnoreCase);
    private static readonly Regex Treasure=new(
        @"^(?:Схрон|Тайник|Склад|Хранилище|Клад) с(?:о)? \S+ (?<n>.+)$",RegexOptions.IgnoreCase);
    private static readonly Regex Meeting=new(
        @"^(?<verb>Встреча|Переговоры|Собрание)(?: с(?:о)?)? (?<n>.+)$",RegexOptions.IgnoreCase);
    // RimWorld stores both resolved colour and unresolved semantic tags.
    private static readonly Regex Person=new(
        @"(?<a><color=#D09B61(?:FF)?>|\(\*Name\))(?<n>[^<()\r\n]+)(?<b></color>|\(/Name\))",RegexOptions.IgnoreCase);
    private static readonly Regex Relations=new(
        @"(?<list>Для (?<role>аборигенка|абориген) )(?<n>[^<\r\n—]+?)(?=\s+— )|(?<kin>— (?:мать|отец|дочь|сын|брат|сестра|муж|жена) )(?<n>[^<\r\n.]+?)(?=\. Если )");
    private static readonly Regex Before=new(
        @"(?<![\p{L}-])(?:(?<gen>у|от|для|до|без|после|ради|вместо|против|около|спасение|освобождение|вызволение|смерть|смерти|гибель|гибели|похороны|лучший навык|брат|сестра|мать|отец|сын|дочь|муж|жена|друг|подруга)|(?<dat>к|ко|помогите|помочь|помощь|помогая|говорит|сказал|сказала|благодаря)|(?<acc>увидеть|спасти|спасите|спасая|освободить|вызволить|зовёт|зовет|похитили|убили|атакует|атаковать|пригласить|защитить)|(?<ins>с|со|между|перед|рядом с)|(?<prep>о|об|при))\s+$",
        RegexOptions.IgnoreCase|RegexOptions.RightToLeft);
    private readonly Dictionary<string,Gender> people=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> titles=new(StringComparer.Ordinal);

    private void Add(string name,Gender gender)
    {
        if(string.IsNullOrEmpty(name))return;
        if(people.TryGetValue(name,out var prev) && prev!=gender)gender=Gender.None;
        people[name]=gender;
    }
    private void Add(Pawn pawn)
    {
        if(pawn?.Name is NameTriple t)
        {
            if(t.NickSet)Add(t.Nick,pawn.gender);
            else {Add(t.First,pawn.gender);Add(t.Last,pawn.gender);}
            Add(t.ToStringFull,pawn.gender);
        }
    }

    private static string Title(string root,string title,string who,Gender gender)
    {
        if(string.IsNullOrEmpty(title) || string.IsNullOrEmpty(who))return title;
        Match m;
        NameCase form;
        if(root is Prison or Aid)
        {
            m=Rescue.Match(title);
            form=m.Groups["verb"].Value.ToLowerInvariant() switch
            {
                "спасение" or "освобождение" or "вызволение"=>Genitive,
                "помогая" or "помощь"=>Dative,
                _=>Accusative
            };
        }
        else if(root==Stash){m=Treasure.Match(title);form=Genitive;}
        else if(root==Talks){m=Meeting.Match(title);form=Instrumental;}
        else return title;
        // Exact nominative anchor prevents adding another ending on a later load.
        if(!m.Success || !string.Equals(m.Groups["n"].Value,who,StringComparison.OrdinalIgnoreCase))return title;
        string prefix=root==Talks?m.Groups["verb"].Value+" с ":title.Substring(0,m.Groups["n"].Index);
        return prefix+Form(who,gender,form);
    }

    // NameGenerator compares candidate names before the quest is added. Use the same
    // spelling in that comparison and the resulting resolvedQuestName in the slate.
    internal static string GeneratedTitle(string value)
    {
        string root=QuestGen.Root?.defName;
        Pawn p=root switch
        {
            Prison=>QuestGen.slate.Get<Pawn>("prisoner"),
            Aid=>QuestGen.slate.Get<Pawn>("refugee"),
            Stash=>QuestGen.slate.Get<Pawn>("asker"),
            Talks=>QuestGen.slate.Get<Faction>("faction")?.leader,
            _=>null
        };
        return p?.Name==null?value:Title(root,value?.StripTags(),p.Name.ToStringShort,p.gender);
    }

    private static Gender Clue(string text,string female,string male,Gender fallback)
    {
        if(text.Contains(female))return Gender.Female;
        if(text.Contains(male))return Gender.Male;
        return fallback;
    }

    private string QuestText(string root,ref string title,string desc)
    {
        if(string.IsNullOrEmpty(desc) || string.IsNullOrEmpty(title) || root is not (Prison or Aid or Stash or Talks))
            return desc;
        var marked=Person.Matches(desc);
        if(marked.Count==0)return desc;
        string first=marked[0].Groups["n"].Value;
        string who=first;
        if(root==Talks)
        {
            var match=Meeting.Match(title);
            if(!match.Success)return desc;
            who=match.Groups["n"].Value;
            // The description has the full name, the title uses a short name.
            if(!(" "+first.Replace('\'',' ')+" ").Contains(" "+who+" "))return desc;
        }
        if(root==Aid && marked.Count>1 && desc.Contains("Жертва"))
            who=marked[1].Groups["n"].Value;
        people.TryGetValue(who,out var gender);
        if(root==Prison)
        {
            gender=Clue(desc,"Спасите её","Спасите его",gender);
            // Keep one nominative reference even for expired quests with no surviving pawn.
            desc=desc.Replace(" держат в лагере неподалёку от "," в плену. Лагерь находится неподалёку от ");
        }
        if(root==Aid)
        {
            gender=Clue(desc,"оказать ей помощь","оказать ему помощь",Clue(desc,"Ей нанесли","Ему нанесли",gender));
            if(first!=who)
            {
                people.TryGetValue(first,out var asker);
                Add(first,Clue(desc,"что её друга","что его друга",asker));
            }
        }
        if(root==Stash)gender=Clue(desc,"По её словам","По его словам",gender);
        Add(who,gender);
        string previous=title;
        title=Title(root,title,who,gender);
        if(previous!=title)
        {
            if(titles.TryGetValue(previous,out string existing) && existing!=title)titles[previous]=null;
            else titles[previous]=title;
        }
        if(root is Prison or Aid)
            desc=Relations.Replace(desc,m=>{
                string n=m.Groups["n"].Value;
                if(!people.TryGetValue(n,out var g) || IsForm(n,Genitive))return m.Value;
                string prefix=m.Groups["list"].Success
                    ?(m.Groups["role"].Value=="абориген"?"Для аборигена ":"Для аборигенки ")
                    :m.Groups["kin"].Value;
                return prefix+Form(n,g,Genitive);
            });
        return Mentions(desc,who,gender,first);
    }

    // Both «Лис» and «Лиса» can be real names. In an ambiguous archived
    // sentence leave a potential genitive alone instead of producing «Лисы».
    private bool IsForm(string name,NameCase form)
    {
        foreach(var pair in people)
        {
            string other=pair.Key;
            if(other!=name && other[0]==name[0] && Form(other,pair.Value,form)==name)return true;
        }
        return false;
    }

    private string Mentions(string text,string focus=null,Gender sex=Gender.None,string other=null)
    {
        if(string.IsNullOrEmpty(text))return text;
        return Person.Replace(text,m=>{
            if(m.Index==0)return m.Value;
            var context=Before.Match(text,0,m.Index);
            if(!context.Success)return m.Value;
            string name=m.Groups["n"].Value;
            var form=context.Groups["gen"].Success?Genitive:context.Groups["dat"].Success?Dative:
                context.Groups["acc"].Success?Accusative:context.Groups["ins"].Success?Instrumental:Prepositional;
            Gender gender;
            if(name==focus)gender=sex;
            else if(focus!=null && name!=other)return m.Value;
            else if(IsForm(name,form))return m.Value;
            else if(!people.TryGetValue(name,out gender))
            {
                if(!text.Contains("по имени "+m.Value))return m.Value;
                gender=Gender.None;
            }
            return m.Groups["a"].Value+Form(name,gender,form)+m.Groups["b"].Value;
        });
    }

    private string Notice(string text)
    {
        if(string.IsNullOrEmpty(text))return text;
        if(titles.Count>0 && (text.Contains("задани") || text.Contains("Задани") || titles.ContainsKey(text)))
        {
            foreach(var pair in titles)
            {
                if(pair.Value==null)continue;
                int at=text.IndexOf(pair.Key,StringComparison.Ordinal);
                if(at<0)continue;
                int end=at+pair.Key.Length;
                if((at==0 || !char.IsLetterOrDigit(text[at-1])) && (end==text.Length || !char.IsLetterOrDigit(text[end])))
                    text=text.Substring(0,at)+pair.Value+text.Substring(end);
            }
        }
        return Mentions(text);
    }

    private void Letter(Letter letter)
    {
        if(letter==null)return;
        string original=letter.Label.RawText;
        string adjusted=Notice(original);
        if(original!=adjusted)letter.Label=adjusted;
        if(letter is not ChoiceLetter choice)return;
        choice.title=Notice(choice.title);
        original=choice.Text.RawText;
        adjusted=Notice(original);
        if(original!=adjusted)choice.Text=adjusted;
    }

    private static bool HasContext(string text)
    {
        if(string.IsNullOrEmpty(text) || (!text.Contains("<color=") && !text.Contains("(*Name)")))return false;
        foreach(Match m in Person.Matches(text))
            if(m.Index>0 && Before.Match(text,0,m.Index).Success)return true;
        return false;
    }

    private void OnMaps()
    {
        foreach(var map in Find.Maps)
            foreach(var pawn in map.mapPawns.AllPawnsSpawned)Add(pawn);
    }

    private static RussianNameContext Live(LookTargets targets)
    {
        var ctx=new RussianNameContext();
        if(targets?.targets!=null)
            foreach(var t in targets.targets)
                if(t.Thing is Pawn pawn)ctx.Add(pawn);
        ctx.OnMaps();
        if(Find.FactionManager!=null)
            foreach(var f in Find.FactionManager.AllFactionsListForReading)ctx.Add(f.leader);
        return ctx;
    }

    internal static void Received(Letter __0)
    {
        if(__0 is ChoiceLetter letter && Current.Game!=null &&
           (HasContext(letter.Text.RawText) || HasContext(letter.Label.RawText) || HasContext(letter.title)))
            Live(letter.lookTargets).Letter(letter);
    }

    internal static void MessageSent(Message __0)
    {
        if(Current.Game!=null && HasContext(__0?.text))__0.text=Live(__0.lookTargets).Mentions(__0.text);
    }

    internal static void NewQuest(Quest quest)
    {
        var root=quest.root?.defName;
        if(root is not (Prison or Aid or Stash or Talks))return;
        var ctx=new RussianNameContext();
        if(root==Talks)
            foreach(var f in Find.FactionManager.AllFactionsListForReading)ctx.Add(f.leader);
        var original=quest.description.RawText;
        if(original!=null && Relations.IsMatch(original))ctx.OnMaps();
        var desc=ctx.QuestText(root,ref quest.name,original);
        if(original!=desc)quest.description=desc;
        foreach(var part in quest.PartsListForReading)
            if(part is QuestPart_Letter letter)ctx.Letter(letter.letter);
    }

    // Only the in-memory XML document is touched, after the Latin names were localized.
    internal static void Restore(XmlNode game)
    {
        var ctx=new RussianNameContext();
        foreach(XmlNode n in game.SelectNodes("maps/li/things/thing/name[@Class='NameTriple'] | world/worldPawns/*/li/name[@Class='NameTriple'] | world/worldObjects/worldObjects/li/parts/li/things/innerList/li/name[@Class='NameTriple']"))
        {
            var first=n["first"]?.InnerText??"";
            var last=n["last"]?.InnerText??"";
            if(first.Length==0 && last.Length==0)continue;
            var original=new NameTriple(first,n["nick"]?.InnerText,last);
            var gender=n.ParentNode["gender"]?.InnerText=="Female"?Gender.Female:Gender.Male;
            // An implicit nickname can be either half. GetHashCode changes across processes.
            var shortName=Lex.Name(original.Nick);
            if(original.NickSet)ctx.Add(shortName,gender);
            else {ctx.Add(Lex.Name(first),gender);ctx.Add(Lex.Name(last),gender);}
            ctx.Add(new NameTriple(Lex.Name(first),shortName,Lex.Name(last)).ToStringFull,gender);
        }
        foreach(XmlNode q in game.SelectNodes("questManager/quests/li[not(hidden='True') and not(hiddenInUI='True')]"))
        {
            var name=q["name"];
            var desc=q["description"];
            if(name==null || desc==null)continue;
            string title=name.InnerText;
            string adjusted=ctx.QuestText(q["root"]?.InnerText,ref title,desc.InnerText);
            if(title!=name.InnerText)name.InnerText=title;
            if(adjusted!=desc.InnerText)desc.InnerText=adjusted;
        }
        foreach(XmlNode n in game.SelectNodes(
            "questManager/quests/li/parts/li/message | questManager/quests/li/parts/li/letter/*[self::label or self::title or self::text] | "+
            "history/archive/archivables/li/*[self::title or self::text or self::label] | letterStack/letters/li/*[self::title or self::text or self::label] | "+
            "letterStack/letterQueue/li/*[self::title or self::text or self::label]"))
        {
            if(n.FirstChild?.NodeType!=XmlNodeType.Text || n.FirstChild.NextSibling!=null)continue;
            var updated=ctx.Notice(n.InnerText);
            if(updated!=n.InnerText)n.InnerText=updated;
        }
    }
}
