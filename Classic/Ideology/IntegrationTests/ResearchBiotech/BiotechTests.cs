using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace ResearchBiotechQA;

[StaticConstructorOnStartup]
internal static class LoadFixture
{
    static bool loading;
    static LoadFixture()
    {
        string path = Path.Combine(GenFilePaths.SaveDataFolderPath,"biotech-qa.txt");
        if (File.Exists(path) && File.ReadAllText(path).Trim() == "reload")
            new Harmony("local.researchbiotech.reload").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),
                postfix: new HarmonyMethod(typeof(LoadFixture),nameof(Load)));
    }
    static void Load()
    {
        if (loading || LongEventHandler.ShouldWaitForEvent) return;
        loading = true;
        GameDataSaveLoader.LoadGame("BiotechQA");
    }
}

public sealed partial class Probe
{
    static readonly string[] Four = { "Mech_Agrihand","Mech_Constructoid","Mech_Fabricor","Mech_Paramedic" };
    void Levels(int expected, string label)
    {
        int[] levels = Four.Select(id => Thing(id).race.mechFixedSkillLevel).ToArray();
        Check(levels.All(n => n == expected),label + " навыки " + string.Join(",",levels));
    }
    void AI(bool reload)
    {
        var weak = Project("Mechs_E1");
        var strong = Project("Mechs_E2");
        if (reload)
        {
            Check(!weak.IsFinished && strong.IsFinished, "загрузка E2 без E1");
            Levels(16, "после загрузки");
            Set("Mechs_E1");
            weak.ReapplyAllMods();
            Levels(16, "последующее исследование E1");
            return;
        }
        int other = Thing("Mech_Lifter").race.mechFixedSkillLevel;
        Prepare("Mechs_E2");
        Set("Mechs_E1",false);
        Check(!strong.PrerequisitesCompleted && Project("UltraMechtech").IsFinished, "ультратехнологии без E1");
        Set("Mechs_E1");
        Check(strong.PrerequisitesCompleted,"E2 после E1");
        weak.ReapplyAllMods();
        Levels(12,"E1");
        Set("Mechs_E2");
        strong.ReapplyAllMods();
        Levels(16,"E2");
        Set("Mechs_E1",false);
        weak.ReapplyAllMods();
        Levels(16,"E2 без E1, проверка обратного порядка");
        Check(!weak.IsFinished && strong.IsFinished && other == Thing("Mech_Lifter").race.mechFixedSkillLevel,
            "знания и навык грузчика сохранены");
        var role = Thing(Four[0]).race;
        role.mechFixedSkillLevel = 19;
        strong.ReapplyAllMods();
        weak.ReapplyAllMods();
        Check(role.mechFixedSkillLevel == 19,"сторонний уровень 19");
        role.mechFixedSkillLevel = 16;
        GameDataSaveLoader.SaveGame("BiotechQA");
        Check(File.Exists(GenFilePaths.FilePathForSavedGame("BiotechQA")),"сохранение E2 без E1");
    }

    void Equipment(ResearchProjectDef p)
    {
        if (p.requiredResearchBuilding == null) return;
        var bench = (Building_ResearchBench)Spawn(p.requiredResearchBuilding.defName);
        var links = bench.TryGetComp<CompAffectedByFacilities>();
        foreach (var def in p.requiredResearchFacilities?.Distinct() ?? Enumerable.Empty<ThingDef>())
        {
            var facility = Spawn(def.defName,bench.Position);
            if (!links.LinkedFacilitiesListForReading.Contains(facility)) links.Notify_NewLink(facility);
        }
        foreach (var def in p.requiredResearchFacilities?.Distinct() ?? Enumerable.Empty<ThingDef>())
        {
            var facility = tables[def.defName];
            links.Notify_LinkRemoved(facility);
            bool closed = !p.CanBeResearchedAt(bench,false);
            links.Notify_NewLink(facility);
            Check(closed && p.CanBeResearchedAt(bench,false),p.defName + " подключение " + def.defName);
        }
    }

    void Research(string id,string chip = null)
    {
        Prepare(id);
        var p = Project(id);
        Equipment(p);
        if (chip != null)
        {
            var item = GenSpawn.Spawn(Thing(chip),worker.Position,Map);
            var analysis = item.TryGetComp<CompAnalyzableUnlockResearch>();
            bool closed = !p.AnalyzedThingsRequirementsMet && !p.CanStartNow;
            var canStudy = analysis.CanInteract(worker);
            analysis.OnAnalyzed(worker);
            Check(closed && canStudy.Accepted && p.AnalyzedThingsRequirementsMet,
                id + " " + chip + " доступ=" + canStudy.Accepted + " " + canStudy.Reason + " анализов=" + p.AnalyzedThingsCompleted);
        }
        Check(!Project("Fabrication").IsFinished && p.CanStartNow,
            id + " без пошива, CanStartNow=" + p.CanStartNow + " стол=" + p.PlayerHasAnyAppropriateResearchBench +
            " предки=" + p.PrerequisitesCompleted + " механитор=" + p.PlayerMechanitorRequirementMet);
        foreach (var req in p.prerequisites)
        {
            Set(req.defName,false);
            Check(!p.CanStartNow,id + " закрыто без " + req.defName);
            Set(req.defName);
        }
        Set(id);
    }

    void Mechanitor()
    {
        Prepare("BasicMechtech");
        var basic = Project("BasicMechtech");
        Equipment(basic);
        var coreBill = Recipe("Make_SubcoreBasic").MakeNewBill();
        Check(!basic.PlayerMechanitorRequirementMet && !basic.CanStartNow && !coreBill.PawnAllowedToStartAnew(worker),
            "нет механитора: проект и изготовление субъядра закрыты");
        coreBill.SetPawnRestriction(worker);
        Check(!coreBill.PawnAllowedToStartAnew(worker),"персональный заказ без механитора");
        worker.health.AddHediff(HediffDefOf.MechlinkImplant,worker.health.hediffSet.GetBrain());
        Check(MechanitorUtility.IsMechanitor(worker) && basic.PlayerMechanitorRequirementMet,"мехлинк");
        Research("BasicMechtech");
        Check(!Project("SolarPanels").IsFinished && !Project("Machining").IsFinished,"гражданский путь");
        foreach (var id in new[] {"SubcoreEncoder","MechGestator","BasicRecharger"})
            Check(Thing(id).researchPrerequisites.All(p => p.IsFinished),id + " открыт");
    }

    void Mech()
    {
        Prepare("BasicMechtech");
        var core = Produce("Make_SubcoreBasic","SubcoreEncoder");
        var gestator = (Building_MechGestator)Spawn("MechGestator");
        var bill = (Bill_ProductionMech)Recipe("Agrihand").MakeNewBill();
        gestator.BillStack.AddBill(bill);
        Check(!Project("Machining").IsFinished && !Project("SolarPanels").IsFinished && bill.recipe.AvailableNow &&
            gestator.PoweredOn && bill.PawnAllowedToStartAnew(worker) && gestator.CanBeUsedNowBy(worker), "выращивание агромеха");
        bill.Notify_DoBillStarted(worker);
        foreach (var resource in Inputs(bill,core))
        {
            gestator.GetDirectlyHeldThings().TryAdd(resource);
            gestator.Notify_HauledTo(worker,resource,resource.stackCount);
        }
        bill.Notify_BillWorkFinished(worker);
        for (int i=0; i<bill.recipe.gestationCycles; i++)
        {
            AccessTools.Field(typeof(Bill_Autonomous),"formingTicks").SetValue(bill,0.01f);
            bill.BillTick();
            if (bill.State == FormingState.Preparing) bill.Notify_BillWorkFinished(worker);
        }
        var mech = gestator.GestatingMech;
        Check(mech?.def.defName == "Mech_Agrihand" && core.Destroyed && bill.GestationCyclesCompleted == bill.recipe.gestationCycles,
            "гестатор израсходовал субъядро и создал агромеха, циклов " + bill.GestationCyclesCompleted);
        if (mech == null) return;
        gestator.GetDirectlyHeldThings().Remove(mech);
        var charger = (Building_MechCharger)Spawn("BasicRecharger");
        GenSpawn.Spawn(mech,charger.InteractionCell,Map);
        // Лабораторный источник питания. Обычная проверка зарядника требует подключённой сети.
        var net = new PowerNet(Array.Empty<CompPower>()) { powerNetManager = Map.powerNetManager };
        charger.Power.transNet = net;
        charger.Power.PowerOn = true;
        mech.needs.energy.CurLevelPercentage = 0.1f;
        float before = mech.needs.energy.CurLevel;
        Check(charger.CanPawnChargeCurrently(mech),"зарядник совместим");
        mech.jobs.StartJob(JobMaker.MakeJob(JobDefOf.MechCharge,charger),JobCondition.InterruptForced);
        if (charger.CurrentlyChargingMech == null) charger.StartCharging(mech);
        AccessTools.Method(typeof(Building_MechCharger),"Tick").Invoke(charger,null);
        Check(mech.needs.energy.CurLevel > before, "заряд " + before + " -> " + mech.needs.energy.CurLevel);
        charger.StopCharging();
    }

    void Combat()
    {
        var ranged = "Militor Pikeman Scorcher Lancer CentipedeGunner CentipedeBurner Diabolus CentipedeBlaster Legionary Tesseron Centurion Warqueen".Split(' ');
        foreach (var name in ranged.Concat("Tunneler Scyther Constructoid Agrihand Fabricor Paramedic Lifter Cleansweeper".Split(' ')))
        {
            var r = Recipe(name);
            var stage = Gates(r).Single(x => x.defName.EndsWith("Mechtech",StringComparison.Ordinal));
            Set(stage.defName);
            Set("Machining",false);
            var civil = r.AvailableNow;
            Set("Machining");
            var armed = r.AvailableNow;
            Set(stage.defName,false);
            Check(civil != ranged.Contains(name) && armed && !r.AvailableNow,name + " без/с оружием " + civil + "/" + armed);
        }
    }

    void Genetics()
    {
        Research("Archogenetics");
        var lab = (Building_GeneAssembler)Spawn("GeneAssembler");
        var bank = Spawn("GeneBank",lab.Position);
        var comp = bank.TryGetComp<CompGenepackContainer>();
        var pack = (Genepack)ThingMaker.MakeThing(ThingDefOf.Genepack);
        var gene = DefDatabase<GeneDef>.AllDefs.First(x => x.biostatArc > 0 && x.prerequisite == null &&
            x.biostatCpx <= 6 && Math.Abs(x.biostatMet) <= 5 && !x.RandomChosen);
        pack.Initialize(new List<GeneDef> { gene });
        comp.innerContainer.TryAdd(pack);
        if (!lab.ConnectedFacilities.Contains(bank)) lab.TryGetComp<CompAffectedByFacilities>().Notify_NewLink(bank);
        var capsule = ThingMaker.MakeThing(ThingDefOf.ArchiteCapsule);
        capsule.stackCount = gene.biostatArc;
        GenSpawn.Spawn(capsule,worker.Position,Map);
        var dialog = new Dialog_CreateXenogerm(lab);
        var type = dialog.GetType();
        ((List<Genepack>)AccessTools.Field(type,"selectedGenepacks").GetValue(dialog)).Add(pack);
        AccessTools.Method(type,"OnGenesChanged").Invoke(dialog,null);
        AccessTools.Field(type,"xenotypeName").SetValue(dialog,"Тест");
        bool CanAccept() => (bool)AccessTools.Method(type,"CanAccept").Invoke(dialog,null);
        Set("Archogenetics",false);
        var closed = !CanAccept();
        Set("Archogenetics");
        Check(closed && CanAccept(), "архокапсула " + gene.defName + " диалог до и после");
        lab.Start(new List<Genepack>{pack},gene.biostatArc,"Тест",null);
        bool waiting = !lab.CanBeWorkedOnNow.Accepted;
        capsule.DeSpawn();
        lab.innerContainer.TryAdd(capsule);
        Check(waiting && lab.CanBeWorkedOnNow.Accepted,"архокапсула загружена");
        int count = Map.listerThings.ThingsOfDef(ThingDefOf.Xenogerm).Count;
        lab.DoWork(1000000);
        lab.Finish();
        Check(capsule.Destroyed && Map.listerThings.ThingsOfDef(ThingDefOf.Xenogerm).Count > count,"капсула израсходована");
    }

    partial void Advanced()
    {
        if (File.ReadAllText(Path.Combine(folder,"biotech-qa.txt")).Trim() == "reload")
        {
            AI(true);
            return;
        }
        Run("More Injuries",MoreInjuries);
        Run("Действия врача",Methods);
        Run("Инсульт",() => Operation("RemoveHemorrhagicStroke_Ultratech","Brain","Neurosurgery"));
        Run("Лёгкое",() => Operation("RepairCollapsedLung_Ultratech","Lung","AdvancedThoracicSurgery"));
        Run("Слух",() => Operation("RestoreHearing","Ear","CellularRegeneration"));
        Run("Механитор",Mechanitor);
        Run("Рабочий мех",Mech);
        Run("Боевые мехи",Combat);
        Run("Чип 1",() => Research("StandardMechtech","SignalChip"));
        Run("Чип 2",() => Research("HighMechtech","PowerfocusChip"));
        Run("Компоненты",() => Produce("Make_ComponentUltra","RobAssem"));
        Run("Чип 3",() => Research("UltraMechtech","NanostructuringChip"));
        Run("Нейрохирургия",() => Research("Neurosurgery"));
        Run("Торакальная хирургия",() => Research("AdvancedThoracicSurgery"));
        Run("Регенерация",() => Research("CellularRegeneration"));
        Run("Архогенетика",Genetics);
    }
}
