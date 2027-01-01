using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace InterfaceLab;

public sealed partial class Probe
{
    // Показывает длинные строки в лабораторном окне, не обрезая их шириной дерева.
    // Данные те же, что возвращают рабочая подсказка и меню ITab_Bills.
    sealed class Sample : Window
    {
        readonly string title, body;
        public Sample(string title, string body) { this.title = title; this.body = body; }
        public override Vector2 InitialSize => new(900,690);
        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0,0,rect.width,40),title);
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0,50,rect.width,rect.height-50),body);
        }
    }

    static int step;
    static Sample sample;
    bool Capture()
    {
        if (stage != 1 || Tree == null || Captures.Count == 0) return false;
        int i = step / 14;
        int frame = step++ % 14;
        if (i >= Captures.Count) return false;
        var (name, body) = Captures[i];
        if (i == 0 && frame == 0)
        {
            Find.MainTabsRoot.SetCurrentTab(Button, false);
            return true;
        }
        if ((i == 0 && frame == 4) || (i != 0 && frame == 0))
        {
            if (i == 0)
            {

                var screen = AccessTools.Field(Button.TabWindow.GetType(),"screen").GetValue(Button.TabWindow);
                if (screen == null)
                {
                    if (frames > 240) throw new Exception("Не открылось дерево");
                    Find.MainTabsRoot.EscapeCurrentTab(false);
                    step = 0;
                    return true;
                }
                var model = AccessTools.Field(screen.GetType(),"Model").GetValue(screen);
                var sidebar = AccessTools.Field(screen.GetType(),"Sidebar").GetValue(screen);
                var p = Project("Research_table_C2");
                var node = AccessTools.Method(model.GetType(),"NodeFor").Invoke(model, new object[]{p});
                AccessTools.Method(sidebar.GetType(),"Select").Invoke(sidebar, new object[]{node});
                AccessTools.Method(screen.GetType(),"CenterOn",new[]{typeof(ResearchProjectDef)}).Invoke(screen,new object[]{p});
            }
            else
            {
                sample = new Sample(name,body);
                Find.WindowStack.Add(sample);
            }
        }
        if (frame == 9)
        {
            AccessTools.Field(typeof(ScreenshotTaker),"suppressMessage").SetValue(null,true);
            ScreenshotTaker.TakeNonSteamShot("Interface-" + i);
        }
        if (frame == 13 && sample != null) { sample.Close(false); sample = null; }
        return true;
    }
}
