using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;

namespace HskLegends;

public static class Balance
{
    public const int FirstDay = 90, QuietDays = 120, Handling = 16;
    public const float TamingMultiplier = 0.1f, Degrees = 30f;
    public const float StopAt = 0.20f, FoodPerDay = 1.5f, RestPerDay = 1f;
    public const float HeatPerSecond = 50f, WarmRoomLimit = 30f;
}

public sealed class Arrivals : MapComponent
{
    public int nextAllowed;
    public Arrivals(Map map) : base(map) {}
    public override void ExposeData() => Scribe_Values.Look(ref nextAllowed,"hskNextLegend");
}

public sealed class Arrival : IncidentWorker
{
    [ThreadStatic] internal static Arrival ritual;
    private bool Summoned => ritual == this;
    protected override bool CanFireNowSub(IncidentParms parms)
    {
        if (parms.target is not Map map) return false;
        return Summoned || (GenDate.DaysPassedSinceSettle >= Balance.FirstDay &&
            Find.TickManager.TicksGame >= map.GetComponent<Arrivals>().nextAllowed);
    }

    protected override bool TryExecuteWorker(IncidentParms parms)
    {
        if (!CanFireNowSub(parms)) return false;
        var map = (Map)parms.target;
        var animal = def.defName switch {
            "EclipseFeral" => "Barghest", "IcicatPasses" => "Kirin", "FeenixPasses" => "Feenix",
            _ => throw new InvalidOperationException(def.defName)
        };
        if (!RCellFinder.TryFindRandomPawnEntryCell(out var edge,map,animal=="Barghest" ? 0f : 0.1f)) return false;
        var goal = IntVec3.Invalid;
        if (animal != "Barghest" && !RCellFinder.TryFindRandomCellOutsideColonyNearTheCenterOfTheMap(edge,map,10f,out goal))
            goal = IntVec3.Invalid;
        var pawn = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(animal));
        var entry = CellFinder.RandomClosewalkCellNear(edge,map,10);
        GenSpawn.Spawn(pawn,entry,map,Rot4.Random);
        if (goal.IsValid) pawn.mindState.forcedGotoPosition = CellFinder.RandomClosewalkCellNear(goal,map,10);
        pawn.mindState.exitMapAfterTick = -99999;
        if (animal == "Barghest")
        {
            DefDatabase<SoundDef>.GetNamedSilentFail("FeralEvent")?.PlayOneShotOnCamera(map);
            pawn.needs.food.CurLevel = 0.21f;
            var memory = DefDatabase<ThoughtDef>.GetNamedSilentFail("EclipseSubEventAFeral");
            if (memory != null)
                foreach (var colonist in map.mapPawns.FreeColonists)
                    colonist.needs?.mood?.thoughts.memories.TryGainMemory(memory);
        }
        // A successful PEMC ritual causes the same storm. It has its own
        // restrictions in Storyteller.TryFire and never resets the random gate.
        if (!Summoned)
            map.GetComponent<Arrivals>().nextAllowed = Find.TickManager.TicksGame + Balance.QuietDays * GenDate.TicksPerDay;
        Storm.Add(pawn, Bond.WildName(animal));
        Find.LetterStack.ReceiveLetter(("HSKLegend_"+animal).Translate(),("HSKLegend_"+animal+"_Text").Translate(),
            LetterDefOf.NegativeEvent,pawn);
        return true;
    }
}

public class Storm : GameCondition
{
    public List<Pawn> sources = new();
    public bool Manual => def.defName == "HSKLegend_Winter" || def.defName == "HSKLegend_Summer";
    public static Storm FindOn(Map map,string name)
    {
        if(map != null)
            foreach(var condition in map.gameConditionManager.ActiveConditions)
                if(condition is Storm storm && storm.def.defName == name) return storm;
        return null;
    }
    public static void Add(Pawn pawn,string name)
    {
        var storm = FindOn(pawn.Map,name);
        if (storm == null)
        {
            storm = (Storm)GameConditionMaker.MakeConditionPermanent(GameConditionDef.Named(name));
            storm.sources.Add(pawn);
            pawn.Map.gameConditionManager.RegisterCondition(storm);
        }
        else if(!storm.sources.Contains(pawn)) storm.sources.Add(pawn);
    }
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref sources,"hskLegendAnimals",LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) sources ??= new List<Pawn>();
    }
    public override void GameConditionTick()
    {
        if (Find.TickManager.TicksGame % 30 != 0) return;
        var map = SingleMap;
        for(int i=sources.Count-1;i>=0;i--)
        {
            var pawn = sources[i];
            if(pawn == null || pawn.Dead || pawn.Destroyed || pawn.MapHeld != map ||
                (Manual ? !Bond.CanSustain(pawn) : pawn.Faction != null))
            {
                sources.RemoveAt(i);
                if (Manual && pawn?.Spawned == true && !pawn.Dead)
                    Messages.Message("HSKLegend_Stopped".Translate(pawn.LabelShortCap),pawn,MessageTypeDefOf.NeutralEvent);
                continue;
            }
            if (!Manual) continue;
            pawn.needs.food.CurLevelPercentage -= Balance.FoodPerDay * 30f / GenDate.TicksPerDay;
            pawn.needs.rest.CurLevelPercentage -= Balance.RestPerDay * 30f / GenDate.TicksPerDay;
        }
        if(sources.Count == 0) End();
    }
    public override float TemperatureOffset() => def.defName switch {
        "HSKLegend_Cold" or "HSKLegend_Winter" => -Balance.Degrees,
        "HSKLegend_Heat" or "HSKLegend_Summer" => Balance.Degrees,
        _ => 0f
    };
}

public sealed class WildEclipse : Storm
{
    public override float SkyTargetLerpFactor(Map map) => 1f;
    public override SkyTarget? SkyTarget(Map map) => new SkyTarget(0f,WeatherDefOf.Clear.skyColorsNightMid,1f,0f);
}

public sealed class Shelter : GameCondition
{
    public int flareId;
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref flareId,"hskProtectedFlare",-1);
    }
    public override float SkyTargetLerpFactor(Map map) => 1f;
    public override SkyTarget? SkyTarget(Map map) => new SkyTarget(0f,WeatherDefOf.Clear.skyColorsNightMid,1f,0f);
    public static bool Covers(Map map,GameCondition flare)
    {
        if(flare?.def?.defName != "SolarFlare" || map?.gameConditionManager == null) return false;
        foreach(var c in map.gameConditionManager.ActiveConditions)
            if(c is Shelter s && s.flareId == flare.uniqueID && !s.Expired) return true;
        return false;
    }
}

