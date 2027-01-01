using System;
using System.Linq;
using System.Collections;
using HarmonyLib;
using HSK.Logistics;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLogisticsLab;

public partial class Trial
{
    SupplyWindow editor;
    int uiFrames;
    void BeginDrawing()
    {
        if(map.GetComponent<LogisticsMap>().Routes.Count==0) throw new Exception("No test links");
        var dst=map.GetComponent<LogisticsMap>().FindStore(map.GetComponent<LogisticsMap>().Routes[0].To);
        editor=new SupplyWindow(dst);
        Find.WindowStack.Add(editor);
    }

    public override void GameComponentOnGUI()
    {
        if(editor==null || Event.current?.type!=EventType.Repaint || ++uiFrames%5 != 0)return;
        try
        {
            void Invoke(string method, params object[] args) =>
                AccessTools.Method(editor.GetType(),method).Invoke(editor,args);
            int Match() => ((IList)AccessTools.Field(editor.GetType(),"matches").GetValue(editor)).Count;
            switch(uiFrames/5)
            {
                case 1:
                    AssertLog(editor.IsOpen,"rendered overview");
                    Invoke("Edit",map.GetComponent<LogisticsMap>().Routes[0]);
                    break;
                case 2: Invoke("SelectSource");break;
                case 3:
                    AssertLog(Match()>0,"filtered source stores "+Match());
                    Invoke("SelectItem");
                    break;
                case 4:
                    AssertLog(Match()==1,"only the compatible item offered");
                    editor.Close(false);
                    Analytics.Open(map);
                    break;
                case 5:
                    var stats=Find.WindowStack.Windows.First(w=>w.GetType().Name=="DeliveryWindow");
                    AccessTools.Field(stats.GetType(),"routes").SetValue(stats,true);
                    break;
                case 6:
                    AssertLog(Find.WindowStack.Windows.Any(w=>w.GetType().Name=="DeliveryWindow"),"rendered stats and routes");
                    foreach(var err in LanguageDatabase.activeLanguage.loadErrors) S("RU "+err);
                    editor=null;
                    if(System.IO.File.Exists(System.IO.Path.Combine(Probe.root,"days.txt")))
                    {
                        Find.WindowStack.Windows.First(w=>w.GetType().Name=="DeliveryWindow").Close(false);
                        Probe.mode="daily";
                        S("OK starting fresh daily run from original snapshot");
                        LongEventHandler.ExecuteWhenFinished(()=>GameDataSaveLoader.LoadGame("Benchmark"));
                    }
                    else S("DONE logistics");
                    break;
            }
        }
        catch(Exception ex){editor=null;S("FAIL UI "+ex);S("DONE failure");}
    }
}
