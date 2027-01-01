using System;
using System.Text.RegularExpressions;
using System.Xml;
using Verse;
using Lex = HskLocal.RussianNameLexicon;

namespace HskLocal;

internal static class RussianNameHistory
{
    // One untranslated sentence in the VVE faith generator otherwise surrounds
    // the translated deity with English text. Keep its dynamic name or token.
    private static readonly Regex Engines = new(
        @"(?<god><color=[^>]+>[^<]+</color>|%%deity0_name%%|\(\*Name\).*?\(/Name\)) cared only for the roar of the engines\. [^.]+? ordered all the faithful to hit the road\.",
        RegexOptions.IgnoreCase);
    internal static string Lore(string value)
    {
        if(string.IsNullOrEmpty(value))return value;
        if(value.Contains("cared only for the roar of the engines"))
            value=Engines.Replace(value,"Для божества по имени ${god} не было ничего милее рёва моторов. Всем верующим было велено отправиться в путь.");
        return Lex.Text(value);
    }

    private static void Fields(XmlNode root,string path,Func<string,string> translate)
    {
        foreach(XmlNode n in root.SelectNodes(path))
        {
            if(n.FirstChild?.NodeType!=XmlNodeType.Text || n.FirstChild.NextSibling!=null)continue;
            string original=n.InnerText;
            if(!Lex.Needs(original))continue;
            string result=translate(original);
            if(result!=original)n.InnerText=result;
        }
    }

    // Only named, human-readable fields of the in-memory save document.
    // In particular "Major", "Ally" and "Rare" are also serialized enum values.
    internal static void LoadHistory(ScribeLoader __instance)
    {
        XmlNode root=__instance.curXmlParent;
        if(root?.Name!="savegame" || root["game"]==null)return;
        var g=root["game"];
        var world=g["world"];
        if(world==null)return;
        Fields(world,"info/name | features/features/li/name | landmarks/landmarks/values/li/name",s=>Lex.Name(s,true));
        foreach(XmlNode faction in world.SelectNodes("factionManager/allFactions/li"))
        {
            string def=faction["def"]?.InnerText;
            if(def==null || DefDatabase<RimWorld.FactionDef>.GetNamedSilentFail(def)?.isPlayer==true)continue;
            Fields(faction,"name",s=>Lex.Name(s,true));
        }
        Fields(world,"worldObjects/worldObjects/li[not(namedByPlayer='True') and (def='Settlement' or @Class='Settlement')]/nameInt",s=>Lex.Name(s,true));
        foreach(XmlNode ideo in world.SelectNodes("ideoManager/ideos/li"))
        {
            if(ideo["initialPlayerIdeo"]?.InnerText!="True")
                Fields(ideo,"name | adjective | memberName | foundation/deities/li/name",s=>Lex.Name(s));
            Fields(ideo,"description | descriptionTemplate",Lore);
        }
        Fields(g,"relationshipRecords/records/values/li/name",s=>Lex.Name(s));
        Fields(g,"maps/li/visitorManager/passingShips/li/name",s=>Lex.Name(s,true));
        Fields(g,"maps/li/things/thing/authorName | maps/li/things/thing/inventory/innerContainer/innerList/li/authorName | maps/li/things/thing/equipment/equipment/innerList/li/authorName",Lex.Text);
        Fields(g,"maps/li/things/thing/filth/carriedFilth/li/sources/li",Lex.Text);
        var quests=g["questManager"]?["quests"];
        if(quests!=null)
        {
            Fields(quests,"li[not(hidden='True') and not(hiddenInUI='True')]/name | li/description | li/parts/li/message",Lex.Text);
            Fields(quests,"li/parts/li/letter/*[self::label or self::title or self::text]",Lex.Text);
        }
        Fields(g,"history/archive/archivables/li/*[self::title or self::text or self::label] | letterStack/letters/li/*[self::title or self::text or self::label]",Lex.Text);
        Fields(g,"letterStack/letterQueue/li/*[self::title or self::text or self::label]",Lex.Text);
        RussianNameContext.Restore(g);
        Fields(g,"taleManager/tales/li/*/relationInfo",Lex.Text);
        Fields(g,"components/li/*[self::dailySnapshots or self::quadrumSnapshots or self::yearlySnapshots]/li/pawns/li/*[self::pawnName or self::label]",Lex.Text);
        Fields(g,"components/li/*[self::dailySnapshots or self::quadrumSnapshots or self::yearlySnapshots]/li/items/li[contains(label,'(мертв')]/label",Lex.Text);
        Fields(g,"world/worldPawns/*/li/healthTracker/hediffSet/hediffs/li/combatLogText | maps/li/things/thing/healthTracker/hediffSet/hediffs/li/combatLogText",Lex.Text);
    }
}
