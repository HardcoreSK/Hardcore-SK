using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using HarmonyLib;
using Verse;

namespace HskLocal;

// Conversions apply in memory only. Do not edit the header or change the file on disk.
internal static class RetiredFaction
{
    internal const string Id = "skyarkhangel.skynet";
    private static readonly HashSet<string> filterEntries = new(StringComparer.Ordinal)
    {
        "Armor_SkynetCloak","Corpse_SkynetInfiltrator","Corpse_SkynetAgent",
        "Corpse_SkynetCovert","Corpse_SkynetPrototypeTX"
    };
    private static Dictionary<(string,int),(int,string)> keys;
    private static string source;
    private static List<string> previousHeader;
    private static bool removed;

    internal static void Install(string folder)
    {
        if(ModsConfig.IsActive(Id))return;
        source=Path.Combine(folder,"Source","RetiredKeys.tsv");
        new Harmony("hsk.custom.retiredfaction").Patch(AccessTools.Method(typeof(ScribeLoader),"InitLoading",new[]{typeof(string)}),
            postfix:new HarmonyMethod(typeof(RetiredFaction),nameof(OnLoad)));
    }

    internal static void Remap(ThinkTreeDef tree, List<string> ids, ref int key)
    {
        if(source==null || ids==null || key==-1)return;
        if(!ReferenceEquals(previousHeader,ids))
        {
            previousHeader=ids;
            removed=ids.Contains(Id,StringComparer.OrdinalIgnoreCase);
        }
        if(!removed)return;
        if(keys==null)
        {
            keys=new Dictionary<(string,int),(int,string)>();
            foreach(string line in File.ReadLines(source))
            {
                string[] f=line.Split('\t');
                keys.Add((f[0],int.Parse(f[1])),(int.Parse(f[2]),f[3]));
            }
        }
        if(keys.TryGetValue((tree.defName,key),out var next) &&
            tree.thinkRoot.ThisAndChildrenRecursive.Any(n=>n.UniqueSaveKey==next.Item1 && n.GetType().FullName==next.Item2))
            key=next.Item1;
    }

    private static void Remove(XmlNode n) => n?.ParentNode?.RemoveChild(n);
    private static void Drop(XmlNode n,string path)
    {
        foreach(var item in n.SelectNodes(path).Cast<XmlNode>().ToArray()) Remove(item);
    }

    private static void OnLoad(ScribeLoader __instance)
    {
        var root=__instance.curXmlParent;
        if(root?.Name!="savegame" || root.SelectSingleNode("meta/modIds/li[.='"+Id+"']")==null)return;
        var game=root["game"];
        if(game==null)return;
        var ids=new HashSet<string>();
        var all=game.SelectNodes("world/factionManager/allFactions/li[def='HumanResistance' or def='SkynetHumanlike']");
        foreach(XmlNode f in all)
        {
            string num=f["loadID"]?.InnerText;
            if(int.TryParse(num,out int ignored))ids.Add("Faction_"+num);
        }
        foreach(string id in ids)
        {
            Drop(game,"world/factionManager/allFactions/li/relations/li[other='"+id+"']");
            Drop(game,"world/components/li[@Class='CombatExtended.WorldStrengthTracker']/trackers/li[faction='"+id+"']");
        }
        foreach(var faction in all.Cast<XmlNode>().ToArray())Remove(faction);
        Drop(game,"world/info/factions/li[.='HumanResistance' or .='SkynetHumanlike']");
        Drop(game,"world/components/li[@Class='VEF.Factions.NewFactionSpawningState']/ignoredFactions/li[.='HumanResistance' or .='SkynetHumanlike']");
        Drop(game,"components/li[@Class='WorkTab.PriorityManager']/Priorities/values/li/Priorities/li[Workgiver='ExecuteSkynet' or Workgiver='RechargeSkynet']");
        foreach(XmlNode map in game.SelectNodes("maps/li"))
        {
            Drop(map,"components/li[starts-with(@Class,'Skynet.')]");
            var dest=map.SelectSingleNode("pawnDestinationReservationManager/reservedDestinations");
            if(dest?["keys"]!=null && dest["values"]!=null)
            {
                var k=dest["keys"].ChildNodes.Cast<XmlNode>().ToArray();
                var v=dest["values"].ChildNodes.Cast<XmlNode>().ToArray();
                if(k.Length==v.Length)
                    for(int i=k.Length-1;i>=0;i--)
                        if(ids.Contains(k[i].InnerText)){Remove(k[i]);Remove(v[i]);}
            }
        }
        int count=0;
        foreach(XmlNode allowed in game.SelectNodes(".//allowedDefs"))
            for(var item=allowed.LastChild;item!=null;)
            {
                var prev=item.PreviousSibling;
                if(item.Name=="li" && filterEntries.Contains(item.InnerText)){Remove(item);count++;}
                item=prev;
            }
        Log.Message($"[HSK] Retired factions {ids.Count}, obsolete filter entries {count}. Original save file unchanged.");
    }
}
