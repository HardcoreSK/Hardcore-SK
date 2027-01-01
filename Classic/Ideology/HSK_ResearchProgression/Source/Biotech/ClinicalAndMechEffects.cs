using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using HarmonyLib;
using Verse;

namespace HSK.ResearchProgression.Biotech;

// Родитель меха, генератор партий или поздний патч Anty оставляют одиночное
// требование вместе со списком. Объединяем только собственные дополнения после
// генерации RecipeDef и до построения таблицы открытий ResearchTreeSK.
public sealed class BiotechRecipeGates : Mod
{
    public BiotechRecipeGates(ModContentPack content) : base(content)
    {
        LongEventHandler.ExecuteWhenFinished(Consolidate);
    }

    private static void Consolidate()
    {
        Merge("Machining", "Militor Pikeman Scorcher Lancer CentipedeGunner CentipedeBurner Diabolus " +
            "CentipedeBlaster Legionary Tesseron Centurion Warqueen");
        Merge("Apparel_D1", "Make_Apparel_ArmorHelmetMechCommander Make_Apparel_ArmorHelmetMechlordHelmet " +
            "Make_Apparel_MechlordSuit Make_Apparel_IntegratorHeadset");
        Merge("Prosthesis_making_D3", "Make_ControlSublink Make_ControlSublinkHigh Make_RemoteRepairer " +
            "Make_MechFormfeeder Make_RemoteShielder Make_RepairProbe");
        Merge("Prosthesis_making_E1", "Make_CONN_Lionheart Make_CONN_FlashLight");
        Merge("DrugProduction", "Make_PEMC_Tool_Medbag");
        Merge("MedicineProduction", "Make_VoidsightSerum Make_MetalbloodSerum Make_JuggernautSerum " +
            "Make_MindNumbSerum Make_GhoulResurrectionSerum");
        Merge("AntyMachining", "Make_AT_ExoProstheticArm Make_AT_ExoProstheticLeg");
        Merge("Chemistry_C2", "Make_Antypheromone_Charge_Fix Make_Antypheromone_Charge_FixBulk " +
            "Make_Antypheromone_Shooting Make_Antypheromone_ShootingBulk");
        Merge("Stones_C1", "Make_SuctionDevice");
    }

    private static void Merge(string gate, string names)
    {
        foreach (var name in names.Split(' '))
        {
            var r = DefDatabase<RecipeDef>.GetNamedSilentFail(name);
            if (r?.researchPrerequisite == null || r.researchPrerequisites?.Any(p => p?.defName == gate) != true) continue;
            // Не менять общий список исходного recipeMaker и других вариантов партии.
            var all = new List<ResearchProjectDef>(r.researchPrerequisites);
            if (!all.Contains(r.researchPrerequisite)) all.Insert(0, r.researchPrerequisite);
            r.researchPrerequisites = all;
            r.researchPrerequisite = null;
        }
    }
}

// Не требует ссылок компилятора на More Injuries или конкретную сборку Core SK.
[StaticConstructorOnStartup]
internal static class ClinicalAndMechEffects
{
    private static readonly Harmony Hooks = new Harmony("hsk.local.researchprogression.biotech");
    private static readonly Dictionary<ResearchMod, ThingDef[]> Effects = new();
    private static ResearchProjectDef strong;
    private static ResearchProjectDef anatomy;
    private static ResearchProjectDef firstAid;

    static ClinicalAndMechEffects()
    {
        if (ModsConfig.BiotechActive)
        {
            InstallMechEffects();
            Hooks.Patch(AccessTools.DeclaredMethod(typeof(Bill), nameof(Bill.PawnAllowedToStartAnew)),
                prefix: Hook(nameof(CheckAssignedMechanitor)));
        }
        if (ModsConfig.IsActive("th3fr3d.extendedinjuries")) InstallMedicalActions();
    }

    private static ResearchProjectDef Project(string id) =>
        DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id);

    private static void Mismatch(string name) =>
        Log.Error("[HSK ResearchProgression] Изменилось определение или обработчик " + name);

    // В 1.7 Bill сразу возвращает совпадение назначенного работника, пропуская
    // проверку mechanitorOnlyRecipe. В частности, у старого исполнителя мог исчезнуть мехлинк.
    private static bool CheckAssignedMechanitor(Bill __instance, Pawn __0, ref bool __result)
    {
        if (__instance.recipe?.mechanitorOnlyRecipe != true || __instance.PawnRestriction == null ||
            __instance.PawnRestriction != __0 || MechanitorUtility.IsMechanitor(__0)) return true;
        Verse.AI.JobFailReason.Is("NotAMechanitor".Translate());
        __result = false;
        return false;
    }

    private static void InstallMechEffects()
    {
        strong = Project("Mechs_E2");
        var weak = Project("Mechs_E1");
        var type = AccessTools.TypeByName("SK.ResearchMod_IncreaseMechSkill");
        var mods = AccessTools.Field(typeof(ResearchProjectDef), "researchMods");
        string[] names = { "Mech_Agrihand", "Mech_Constructoid", "Mech_Fabricor", "Mech_Paramedic" };
        if (strong == null || weak == null || type == null || mods == null)
        {
            Mismatch("Mechs_E1 / Mechs_E2");
            return;
        }

        foreach (var project in new[] { weak, strong })
        {
            var effect = (mods.GetValue(project) as IEnumerable<ResearchMod>)?.FirstOrDefault(x => x.GetType() == type);
            if (effect == null ||
                AccessTools.Field(type, "setLevelTo")?.GetValue(effect) is not int level ||
                level != (project == weak ? 12 : 16) ||
                AccessTools.Field(type, "mechRaces")?.GetValue(effect) is not List<ThingDef> races ||
                !new HashSet<string>(names).SetEquals(races.Select(r => r.defName)))
            {
                Mismatch(project.defName);
                return;
            }
            Effects[effect] = races.ToArray();
        }
        var apply = AccessTools.DeclaredMethod(type, "Apply");
        if (apply == null) { Mismatch(type.FullName); return; }
        Hooks.Patch(apply, prefix: Hook(nameof(BeforeSkill)), postfix: Hook(nameof(AfterSkill)));
    }

    private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(ClinicalAndMechEffects), name);

    // Исходный Apply нужен Core SK для сброса рас при переключении партий.
    // Снимок живёт только на стеке вызова, не переносится между сохранениями.
    private static void BeforeSkill(ResearchMod __instance, out int[] __state)
    {
        __state = Effects.TryGetValue(__instance, out var races)
            ? Array.ConvertAll(races, d => d.race.mechFixedSkillLevel) : null;
    }

    private static void AfterSkill(ResearchMod __instance, int[] __state)
    {
        if (__state == null) return;
        var races = Effects[__instance];
        int floor = strong.IsFinished ? 16 : 12;
        for (int i = 0; i < races.Length; i++)
        {
            var race = races[i].race;
            race.mechFixedSkillLevel = Math.Max(race.mechFixedSkillLevel, Math.Max(__state[i], floor));
        }
    }

    private static void InstallMedicalActions()
    {
        anatomy = Project("BasicAnatomy");
        firstAid = Project("BasicFirstAid");
        var helper = AccessTools.TypeByName("MoreInjuries.Things.MedicalDeviceHelper");
        var find = helper == null ? null : AccessTools.DeclaredMethod(helper, "FindMedicalDevice",
            new[] { typeof(Pawn), typeof(Pawn), typeof(ThingDef), typeof(Func<Pawn, int>), typeof(bool) });
        if (anatomy == null || firstAid == null || find == null || find.ReturnType != typeof(Thing))
        {
            Mismatch("More Injuries / FindMedicalDevice");
            return;
        }
        Hooks.Patch(find, prefix: Hook(nameof(CanUseDevice)));
        InstallMenu("HeavyBleeding.Bandages.BandageFloatOptionProvider");
        InstallMenu("Fractures.FractureWorker");
    }

    private static void InstallMenu(string owner)
    {
        var type = AccessTools.TypeByName("MoreInjuries.HealthConditions." + owner);
        var menu = type == null ? null : AccessTools.DeclaredMethod(type, "AddFloatMenuOptions");
        if (menu == null) { Mismatch(owner); return; }
        Hooks.Patch(menu, prefix: Hook(nameof(CanTreat)));
    }

    private static bool CanTreat() => anatomy.IsFinished;

    // Обе команды жгута позволяют снять уже наложенный жгут без нового расходника.
    // Проверяем лишь поиск устройства для наложения, включая самолечение и автопомощь.
    private static bool CanUseDevice(ThingDef __2, ref Thing __result)
    {
        if (__2 == null) return true;
        bool allowed = __2.defName switch
        {
            "Bandage" or "Splint" => anatomy.IsFinished,
            "Tourniquet" => firstAid.IsFinished,
            _ => true
        };
        if (!allowed) __result = null;
        return allowed;
    }
}
