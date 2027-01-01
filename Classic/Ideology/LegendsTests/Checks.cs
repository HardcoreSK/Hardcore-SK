using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI.Group;
using HarmonyLib;
using HskLegends;

namespace LegendsLab;
public partial class Runner
{
    static Map m;
    static int now => Find.TickManager.TicksGame;
    static GameConditionManager manager => m.gameConditionManager;

    static Storm StormOf(string n) => Storm.FindOn(m, "HSKLegend_" + n);
    static float Degrees() => (float)AccessTools.Method(typeof(GameConditionManager), "AggregateTemperatureOffset").Invoke(manager, null);
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.02;
    static void Tick(int n)
    {
        for (int i = 0; i < n; i++)
            Find.TickManager.DoSingleTick();
    }

    static Pawn NewPawn(string kind)
    {
        var p = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(kind));
        GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(m.Center, m, 8), m, Rot4.Random);
        return p;
    }

    static Pawn Ritual(string kind, bool success = true, bool repeat = false)
    {
        var reward = DefDatabase<RitualAttachableOutcomeEffectDef>.GetNamed("Summon" + kind);
        Check(reward.effectDesc.Contains("30 °C") && reward.letterInfoText.Contains("три недели"), "ritual warning " + kind);
        var seen = m.mapPawns.AllPawnsSpawned.ToList();
        var gate = m.GetComponent<Arrivals>().nextAllowed;
        var job = new LordJob_Ritual();
        job.lord = new Lord
        {
            lordManager = m.lordManager
        };
        var args = new object[]
        {
            new Dictionary<Pawn, int>(),
            job,
            success ? new RitualOutcomePossibility() : null,
            null,
            null
        };
        AccessTools.Method(reward.Worker.GetType(), "Apply").Invoke(reward.Worker, args);
        S("REWARD " + kind + " " + args[3]);
        Check(m.GetComponent<Arrivals>().nextAllowed == gate, "no ritual gate " + kind);
        var found = m.mapPawns.AllPawnsSpawned.Where(p => !seen.Contains(p) && p.def.defName == kind).ToList();
        if (!success || repeat)
        {
            Check(found.Count == 0 && args[3].ToString().Contains("не удался"), "ritual refused " + kind + " repeat=" + repeat);
            return null;
        }

        Check(found.Count == 1 && args[3].ToString() == reward.letterInfoText, "ritual success " + kind);
        var pawn = found.Single();
        var storm = Storm.FindOn(m, Bond.WildName(kind));
        Check(pawn.Faction == null && pawn.mindState.exitMapAfterTick < 0 && storm.Permanent && storm.sources.Contains(pawn), "ritual source " + kind);
        return pawn;
    }

    static Pawn ArrivalTest(string key, string animal)
    {
        var inc = DefDatabase<IncidentDef>.GetNamed(key);
        Check(inc.workerClass == typeof(Arrival) && Near(inc.baseChance * 100f, 1.5f), "incident " + key + " weight " + inc.baseChance);
        var list = m.mapPawns.AllPawnsSpawned.ToList();
        var gate = m.GetComponent<Arrivals>();
        gate.nextAllowed = 0;
        var parms = new IncidentParms
        {
            target = m,
            points = 1000
        };
        Check(inc.Worker.TryExecute(parms), "fired " + key);
        var pawn = m.mapPawns.AllPawnsSpawned.First(p => !list.Contains(p) && p.def.defName == animal);
        int min = TrainableUtility.MinimumHandlingSkill(pawn);
        Check(min == 16 && Near(Hooks.TameChance(0.5f, pawn), 0.05f), "handling " + min + " " + animal);
        {
            Check(gate.nextAllowed == now + 120 * GenDate.TicksPerDay, "refire " + animal);
            Check(pawn.mindState.exitMapAfterTick < 0, "no timeout " + animal);
            var s = Storm.FindOn(m, Bond.WildName(animal));
            Check(s != null && s.Permanent && s.sources.Contains(pawn), "permanent " + s?.Label);
        }

        return pawn;
    }

    static void Tame(Pawn animal, Pawn master)
    {
        InteractionWorker_RecruitAttempt.DoRecruit(master, animal, false);
        animal.training.Train(TrainableDefOf.Obedience, master, true);
        animal.training.Train(TrainableDefOf.Release, master, true);
        animal.playerSettings.Master = master;
        animal.needs.food.CurLevelPercentage = 1;
        animal.needs.rest.CurLevelPercentage = 1;
        Check(animal.Faction == Faction.OfPlayer && animal.playerSettings.Master == master, "tame " + animal.ThingID);
    }

    static Command_Action Cmd(Pawn owner, Bond b)
    {
        var items = owner.GetGizmos().OfType<Command_Action>().ToList();
        var c = items.FirstOrDefault(x => x.groupKey == b.parent.thingIDNumber);
        S("COMMAND " + c?.Label + " " + c?.Desc?.Replace("\n", " ") + " disabled=" + c?.Disabled);
        Check(c != null && c.icon != null && c.Label != b.Name, "owner button " + b.Name);
        return c;
    }

    static void Status(Pawn p)
    {
        var b = p.TryGetComp<Bond>();
        var info = p.SpecialDisplayStats().FirstOrDefault(x => x.LabelCap == "Вызвать затмение");
        S("CARD " + info?.LabelCap + " " + info?.ValueString + " " + b.CompInspectStringExtra());
        Check(info != null && info.ValueString == b.State, "info card");
    }

    static GameCondition Make(string def, int duration, bool world = false)
    {
        var c = GameConditionMaker.MakeCondition(GameConditionDef.Named(def), duration);
        (world ? Find.World.gameConditionManager : manager).RegisterCondition(c);
        return c;
    }

    static void SecondMap(GameCondition flare)
    {
        var other = new Map
        {
            generatorDef = m.generatorDef
        };
        other.gameConditionManager = new GameConditionManager(other);
        Check(flare.CanApplyOnMap(other) && other.gameConditionManager.ElectricityDisabled(other) && other.gameConditionManager.ConditionIsActive(flare.def), "separate map has real flare");
    }

    static void RoomTest(Pawn p, bool cooling = false)
    {
        var cell = m.mapPawns.FreeColonistsSpawned.Select(x => x.Position).First(x => x.GetRoom(m)?.UsesOutdoorTemperature == false);
        var room = cell.GetRoom(m);
        p.Position = cell;
        p.Notify_Teleported();
        float before = room.Temperature = 17f;
        int t = now;
        for (int j = 0; j < 60; j++)
        {
            Find.TickManager.DebugSetTicksGame(t + j);
            if (cooling)
                p.AllComps.First(c => c.GetType().Name == "CompSnow").CompTick();
            else
                p.TryGetComp<Bond>().CompTick();
        }

        Find.TickManager.DebugSetTicksGame(t);
        Check(cooling ? room.Temperature < before : room.Temperature > before, "local " + p.def.defName + " " + room.Temperature);
    }

    partial void RunChecks(Map map)
    {
        m = map;
        S("STATE " + now + " day=" + GenDate.DaysPassedSinceSettle + " maps=" + Find.Maps.Count + " loc=" + string.Join(",", manager.ActiveConditions.Select(c => c.def.defName)) + " world=" + string.Join(",", Find.World.gameConditionManager.ActiveConditions.Select(c => c.def.defName)));
        var flag = AccessTools.Field(AccessTools.TypeByName("SK.Controller"), "Settings").GetValue(null);
        Check((bool)AccessTools.Field(flag.GetType(), "disableBarghestEclipse").GetValue(flag), "old checkbox saved true");
        var layout = PatchProcessor.GetCurrentInstructions(AccessTools.Method("SK.ProjectSettings:DoMainTab"));
        Check(!layout.Any(c => c.operand as string == "disableBarghestEclipseLabel") && layout.Any(c => c.operand as string == "shipOrStargateFrenzyLabel"), "checkbox removed with next option retained");
        var human = m.mapPawns.FreeColonistsSpawned.Where(p => p.IsColonistPlayerControlled && !p.Downed && !p.Dead).Take(2).ToList();
        if (Start.Mode == "new")
        {
            Start.Summary();
            var parms = new IncidentParms
            {
                target = map,
                points = 1000
            };
            foreach (var key in new[]
            {
                "IcicatPasses",
                "FeenixPasses",
                "EclipseFeral"
            }

            )
            {
                var inc = DefDatabase<IncidentDef>.GetNamed(key);
                Check(!inc.Worker.CanFireNow(parms) && !inc.Worker.TryExecute(parms), "early block " + key);
            }

            Check(map.gameConditionManager.ActiveConditions.All(c => c is not Storm), "no early storm");
            Check(GenDate.DaysPassedSinceSettle < 90, "new settlement");
            var before = Degrees();
            Ritual("Kirin", false);
            var fire = Ritual("Feenix");
            Check(Near(Degrees(), before + 30), "ritual heat");
            var ice = Ritual("Kirin");
            Check(Near(Degrees(), before), "ritual counters heat");
            Tick(60);
            Ritual("Kirin", true, true);
            Ritual("Feenix", true, true);
            var tamer = human.FirstOrDefault();
            if (tamer == null)
            {
                tamer = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                GenSpawn.Spawn(tamer, m.Center, m);
            }

            Tame(ice, tamer);
            Tick(45);
            Check(StormOf("Cold") == null && Near(Degrees(), before + 30), "ritual tame restores heat");
            Tame(fire, tamer);
            Tick(45);
            Check(StormOf("Heat") == null && Near(Degrees(), before), "ritual tame restores baseline");
            var oldWolf = NewPawn("Barghest");
            Tick(90);
            Check(StormOf("Eclipse")?.sources.Contains(oldWolf) == true, "wild barghest flag true");
            oldWolf.DeSpawn();
            Tick(45);
            Check(StormOf("Eclipse") == null, "wild left");
            return;
        }

        if (Start.Mode == "reload")
        {
            Reload();
            return;
        }

        var master = human[0];
        var next = human[1];
        if (Start.Mode == "edge")
        {
            var field = AccessTools.Field(flag.GetType(), "disableBarghestEclipse");
            field.SetValue(flag, false);
            var t = now;
            Find.TickManager.DebugSetTicksGame((now / 18000 + 1) * 18000 - 1);
            Tick(2);
            Check(!manager.ConditionIsActive(GameConditionDefOf.Eclipse) && StormOf("Eclipse") == null, "legacy tame inert on old tick with false");
            field.SetValue(flag, true);
            Find.TickManager.DebugSetTicksGame(t);
            float Glow() => ((SkyTarget)AccessTools.Method(typeof(SkyManager), "CurrentSkyTarget").Invoke(m.skyManager, null)).glow;
            var wolf3 = ArrivalTest("EclipseFeral", "Barghest");
            Check(Glow() == 0, "wild darkens sky");
            Check(!DefDatabase<IncidentDef>.GetNamed("FeenixPasses").Worker.TryExecute(new IncidentParms { target = m }), "quiet period blocks other random species");
            Tame(wolf3, master);
            Tick(45);
            var power = wolf3.TryGetComp<Bond>();
            var pulse = Make("SolarFlare", 80, true);
            var hp = wolf3.health.summaryHealth;
            var original = hp.SummaryHealthPercent;
            var cache = AccessTools.Field(hp.GetType(), "cachedSummaryHealthPercent");
            cache.SetValue(hp, 0.79f);
            power.Use(master);
            Check(Cmd(master, power).Disabled && power.Remaining == 0 && manager.ElectricityDisabled(m), "79 percent health rejects protection");
            cache.SetValue(hp, 0.80f);
            power.Use(master);
            cache.SetValue(hp, original);
            Check(Glow() == 0 && !manager.ElectricityDisabled(m) && power.Remaining == GenDate.TicksPerYear, "80 percent health allows protection");
            Tick(90);
            Check(!manager.ActiveConditions.OfType<Shelter>().Any() && !manager.ConditionIsActive(pulse.def) && !manager.ElectricityDisabled(m), "protection expires with flare by normal ticks");
            var pulse2 = Make("SolarFlare", 8000, true);
            Check(manager.ElectricityDisabled(m) && Cmd(master, power).Disabled, "next flare and cooldown");
            var str = PatchProcessor.GetCurrentInstructions(AccessTools.Method(typeof(InteractionWorker_RecruitAttempt), "Interacted"));
            Check(str.Count(c => c.operand is MethodInfo method && method.DeclaringType == typeof(Hooks) && method.Name == "TameChance") == 1, "exactly one taming modifier");
            return;
        }

        Tick(90);
        var old = m.mapPawns.AllPawnsSpawned.First(x => x.def.defName == "Barghest" && x.Faction == Faction.OfPlayer);
        Check(old.TryGetComp<Bond>() != null && manager.ActiveConditions.All(c => c is not Storm), "legacy tame barghest and wild kirin inert");
        Check(DefDatabase<IncidentDef>.GetNamed("RaptorPasses").baseChance == 2 && Near(Hooks.TameChance(0.5f, master), 0.5f), "off-target unchanged");
        float basic = Degrees();
        var cold = ArrivalTest("IcicatPasses", "Kirin");
        Check(Near(Degrees(), basic - 30), "cold");
        var heat = ArrivalTest("FeenixPasses", "Feenix");
        Check(Near(Degrees(), basic), "opposite anomalies");
        var wolf = ArrivalTest("EclipseFeral", "Barghest");
        var wolf2 = NewPawn("Barghest");
        var ordinary = Make("Eclipse", 120000, true);
        Tick(90);
        Check(StormOf("Eclipse")?.sources.Count == 2 && StormOf("Eclipse").SkyTargetLerpFactor(m) == 1, "two wild barghests");
        wolf2.Kill(null);
        Tick(45);
        Check(StormOf("Eclipse")?.sources.Count == 1, "death keeps second source");
        Tame(wolf, master);
        Tame(cold, master);
        Tick(60);
        Check(StormOf("Cold") == null && StormOf("Eclipse") == null && manager.ConditionIsActive(ordinary.def), "taming does not cancel natural eclipse");
        Check(Near(Degrees(), basic + 30), "heat stays");
        var winter = cold.TryGetComp<Bond>();
        var summer = heat.TryGetComp<Bond>();
        var eclipse = wolf.TryGetComp<Bond>();
        Status(wolf);
        var button = Cmd(master, winter);
        Check(!button.Disabled, "winter available undrafted");
        button.action();
        Check(Near(Degrees(), basic) && winter.Running, "counters wild heat");
        float rest = cold.needs.rest.CurLevelPercentage, food = cold.needs.food.CurLevelPercentage;
        Tick(90);
        Check(cold.needs.rest.CurLevelPercentage < rest && cold.needs.food.CurLevelPercentage < food, "cost");
        Cmd(master, winter).action();
        Check(Near(Degrees(), basic + 30) && !winter.Running, "heat returns");
        winter.Use(master);
        cold.needs.food.CurLevelPercentage = 0.1f;
        Tick(35);
        Check(!winter.Running, "low food stops");
        cold.needs.food.CurLevelPercentage = 1;
        winter.Use(master);
        cold.playerSettings.Master = null;
        Tick(35);
        Check(!winter.Running, "master loss stops");
        cold.playerSettings.Master = master;
        Tame(heat, master);
        Tick(45);
        Check(Near(Degrees(), basic), "tame removes heat");
        RoomTest(heat);
        RoomTest(cold, true);
        Cmd(master, summer).action();
        Check(Near(Degrees(), basic + 30), "summer");
        summer.Use(master);
        Check(Near(Degrees(), basic), "summer off");
        var wave = Make("HeatWave", 30000);
        var warm = Degrees();
        winter.Use(master);
        Check(Near(Degrees(), warm - 30) && manager.ActiveConditions.Contains(wave), "natural heat remains");
        winter.Use(master);
        Check(Near(Degrees(), warm) && manager.ActiveConditions.Contains(wave), "natural heat restored");
        wave.End();
        var visitor = ArrivalTest("FeenixPasses", "Feenix");
        visitor.DeSpawn();
        Tick(40);
        Check(StormOf("Heat") == null, "exit");
        Check(Cmd(master, eclipse).Disabled, "requires flare");
        var flare = Make("SolarFlare", 17000, true);
        Check(manager.ElectricityDisabled(m), "flare active");
        master.drafter.Drafted = true;
        var shade = Cmd(master, eclipse);
        var commands = master.playerSettings.GetGizmos().OfType<Command>().ToList();
        S("LAYOUT " + string.Join(" | ", commands.Select(c => c.Label)));
        Check(commands.Any(c => c.Label.Contains("Натравить")) && commands.Any(c => c.Label == "Вызвать затмение"), "release plus eclipse");
        Check(!shade.Disabled, "eclipse available drafted");
        shade.action();
        Check(eclipse.Remaining == GenDate.TicksPerYear, "one year");
        Check(!manager.ElectricityDisabled(m) && !manager.ConditionIsActive(flare.def) && !flare.CanApplyOnMap(m), "local protection");
        Check(manager.ActiveConditions.OfType<Shelter>().Single().TicksLeft == flare.TicksLeft, "length");
        SecondMap(flare);
        Status(wolf);
        var extra = Make("SolarFlare", 5000, true);
        Check(manager.ElectricityDisabled(m) && manager.GetActiveCondition(extra.def) == extra, "independent second flare");
        extra.End();
        wolf.playerSettings.Master = next;
        Check(Cmd(next, eclipse).Disabled && eclipse.Remaining == GenDate.TicksPerYear, "master change keeps cooldown");
        cold.needs.rest.CurLevelPercentage = 1;
        winter.Use(master);
        var newHeat = Ritual("Feenix");
        // The actual copied save has an IcicatPasses arrival 6.62 days ago.
        Ritual("Kirin", true, true);
        var recent = (Dictionary<IncidentDef, int>)AccessTools.Field(typeof(StoryState), "lastFireTicks").GetValue(((IIncidentTarget)m).StoryState);
        var keyK = DefDatabase<IncidentDef>.GetNamed("IcicatPasses");
        Check(now - recent[keyK] < 21 * 60000 && keyK.minRefireDays == 21, "recent in copied colony");
        recent[keyK] = now - 21 * 60000;
        var newCold = Ritual("Kirin");
        Check(Near(Degrees(), basic - 30), "both ritual storms and manual winter");
        var secondCold = ArrivalTest("IcicatPasses", "Kirin");
        Check(StormOf("Cold").sources.Count == 2 && Near(Degrees(), basic - 30), "ritual and random kirin share one offset");
        secondCold.DeSpawn();
        Tick(40);
        Check(StormOf("Cold").sources.Count == 1 && StormOf("Cold").sources.Single() == newCold, "only ritual kirin remains");
        var wild = ArrivalTest("EclipseFeral", "Barghest");
        Tick(45);
        GameDataSaveLoader.SaveGame("Legends");
        S("SAVED " + eclipse.readyAt + " " + eclipse.Remaining + " " + now);
    }

    void Reload()
    {
        Tick(60);
        var shield = manager.ActiveConditions.OfType<Shelter>().Single();
        var flare = Find.World.gameConditionManager.ActiveConditions.First(c => c.def.defName == "SolarFlare");
        var wolf = m.mapPawns.AllPawnsSpawned.Select(p => p.TryGetComp<Bond>()).First(b => b != null && b.Remaining > 0);
        Check(wolf.Remaining > GenDate.TicksPerYear - 1000 && wolf.Remaining < GenDate.TicksPerYear, "year persists " + wolf.Remaining);
        Status(wolf.Animal);
        Check(!manager.ElectricityDisabled(m) && shield.TicksLeft == flare.TicksLeft, "shield persisted " + shield.TicksLeft);
        SecondMap(flare);
        Check(StormOf("Winter")?.sources.Count == 1 && StormOf("Heat")?.sources.Count == 1 && StormOf("Eclipse")?.sources.Count == 1, "active sources persisted");
        Check(StormOf("Cold")?.sources.Count == 1 && Near(Degrees(), -30f), "ritual pair persisted");
        var kirin = StormOf("Winter").sources.Single();
        kirin.needs.rest.CurLevelPercentage = 0.1f;
        Tick(40);
        Check(StormOf("Winter") == null && StormOf("Heat") != null, "low rest stops after reload");
        var orig = now;
        Find.TickManager.DebugSetTicksGame(orig + 180000);
        Check(!StormOf("Heat").Expired && !StormOf("Eclipse").Expired && shield.Expired && flare.Expired, "no automatic storm timeout after 3 days");
        Find.TickManager.DebugSetTicksGame(wolf.readyAt - 1);
        Check(wolf.Remaining == 1, "last tick recovery");
        Find.TickManager.DebugSetTicksGame(wolf.readyAt);
        Check(wolf.Remaining == 0, "year ready");
        Find.TickManager.DebugSetTicksGame(orig);
        StormOf("Heat").sources.Single().Kill(null);
        Tick(40);
        Check(StormOf("Heat") == null, "last source killed");
        Check(Near(Degrees(), -30f), "ritual cold remains");
        Tame(StormOf("Cold").sources.Single(), wolf.Animal.playerSettings.Master);
        Tick(45);
        Check(StormOf("Cold") == null && Near(Degrees(), 0f), "tame ritual kirin after reload");
        GameDataSaveLoader.SaveGame("Rechecked");
    }
}
