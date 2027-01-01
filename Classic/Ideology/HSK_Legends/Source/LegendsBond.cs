using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLegends;

public sealed class Bond : ThingComp
{
    public int readyAt;
    public Pawn Animal => (Pawn)parent;
    public bool Eclipse => parent.def.defName == "Barghest";
    public int Remaining => Math.Max(0,readyAt - Find.TickManager.TicksGame);
    public string Name => Eclipse ? "HSKLegend_Shade" :
        parent.def.defName == "Kirin" ? "HSKLegend_Winter" : "HSKLegend_Summer";
    public static string WildName(string name) => name == "Barghest" ? "HSKLegend_Eclipse" :
        name == "Kirin" ? "HSKLegend_Cold" : "HSKLegend_Heat";
    public bool Running => !Eclipse && Storm.FindOn(parent.Map,Name)?.sources.Contains(Animal) == true;
    public override void PostExposeData() => Scribe_Values.Look(ref readyAt,"hskLegendReadyAt");

    public override void CompTick()
    {
        if(!parent.Spawned || Animal.Dead || !parent.IsHashIntervalTick(60)) return;
        // The wild Barghest always casts a shadow. Other species need an
        // actual arrival. Never infer one from a race in an existing save.
        if (Eclipse && parent.Faction == null)
        {
            var name = WildName("Barghest");
            if (Storm.FindOn(parent.Map,name)?.sources.Contains(Animal) != true)
            {
                Storm.Add(Animal,name);
                Find.LetterStack.ReceiveLetter("HSKLegend_Barghest".Translate(),"HSKLegend_Barghest_Text".Translate(),
                    LetterDefOf.NegativeEvent,Animal);
            }
        }
        else if(parent.def.defName == "Feenix" && parent.Faction == Faction.OfPlayer && !Animal.Downed)
        {
            var room = parent.GetRoom();
            if(room != null && !room.UsesOutdoorTemperature && room.Temperature < Balance.WarmRoomLimit)
                GenTemperature.PushHeat(parent.Position,parent.Map,Balance.HeatPerSecond);
        }
    }

    private static bool Together(Pawn animal,Pawn master) =>
        animal?.Spawned == true && !animal.Dead && !animal.Downed && !animal.InMentalState &&
        animal.Faction == Faction.OfPlayer && master?.Spawned == true && !master.Dead && !master.Downed &&
        master.Faction == Faction.OfPlayer && animal.Map == master.Map && animal.playerSettings?.Master == master;

    public static bool CanSustain(Pawn animal) =>
        Together(animal,animal.playerSettings?.Master) && animal.needs?.food?.CurLevelPercentage > Balance.StopAt &&
        animal.needs?.rest?.CurLevelPercentage > Balance.StopAt;

    public GameCondition Flare()
    {
        if(!parent.Spawned) return null;
        for(var manager=parent.Map.gameConditionManager; manager!=null;manager=manager.Parent)
            foreach(var flare in manager.ActiveConditions)
                if(flare.def.defName=="SolarFlare" && !flare.Permanent && flare.TicksLeft>0 &&
                   flare.CanApplyOnMap(parent.Map) && !flare.HiddenByOtherCondition(parent.Map)) return flare;
        return null;
    }
    public string State => Eclipse
        ? Remaining>0 ? "HSKLegend_Wait".Translate(Remaining.ToStringTicksToPeriod()).ToString() : "HSKLegend_Ready".Translate().ToString()
        : (Running?"HSKLegend_On":"HSKLegend_Off").Translate().ToString();
    public string Reason(Pawn master)
    {
        if (!Together(Animal,master)) return "HSKLegend_Apart".Translate();
        if (Running) return null;
        if(!Eclipse) return CanSustain(Animal) ? null : "HSKLegend_Tired".Translate().ToString();
        if (Remaining > 0) return State;
        if (Animal.health.summaryHealth.SummaryHealthPercent < 0.8f) return "HSKLegend_Wounded".Translate();
        return Flare() == null ? "HSKLegend_NoFlare".Translate().ToString() : null;
    }

    public void Use(Pawn master)
    {
        if (Reason(master) != null) return;
        var map = parent.Map;
        if (Eclipse)
        {
            var flare=Flare();
            if(flare==null) return;
            var shield=(Shelter)GameConditionMaker.MakeCondition(GameConditionDef.Named(Name),flare.TicksLeft);
            shield.flareId=flare.uniqueID;
            map.gameConditionManager.RegisterCondition(shield);
            readyAt = Find.TickManager.TicksGame + GenDate.TicksPerYear;
            Messages.Message("HSKLegend_Protected".Translate(parent.LabelShortCap),parent,MessageTypeDefOf.PositiveEvent);
        }
        else if(Running)
        {
            var storm = Storm.FindOn(map,Name);
            storm.sources.Remove(Animal);
            if(storm.sources.Count==0) storm.End();
        }
        else Storm.Add(Animal,Name);
    }

    public Command Button(Pawn master)
    {
        var cmd=new Command_Action {
            defaultLabel = Name.Translate(),
            defaultDesc = parent.LabelShortCap + "\n" + State + "\n\n" + (Name+"_Desc").Translate(),
            icon = Animal.kindDef.lifeStages.Last().bodyGraphicData.Graphic.MatSouth.mainTexture as Texture2D,
            action = () => Use(master),
            groupKey = parent.thingIDNumber
        };
        if(!Eclipse && Running) cmd.defaultLabel = "HSKLegend_TurnOff".Translate(Name.Translate());
        var reason = Reason(master);
        if(reason!=null)cmd.Disable(reason);
        return cmd;
    }
    public override string CompInspectStringExtra() =>
        parent.Faction == Faction.OfPlayer ? Name.Translate()+" — "+State : null;
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        if(parent.Faction == Faction.OfPlayer)
            yield return new StatDrawEntry(StatCategoryDefOf.Animals,Name.Translate(),State,(Name+"_Desc").Translate(),4999);
    }
}
