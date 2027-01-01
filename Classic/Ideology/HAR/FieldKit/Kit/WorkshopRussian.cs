using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace HskWorkshop;
[StaticConstructorOnStartup]
internal static class WorkshopRussian {
    static WorkshopRussian(){
        if(LanguageDatabase.activeLanguage?.folderName?.StartsWith("Russian",StringComparison.OrdinalIgnoreCase)!=true)return;
        var tab=DefDatabase<ResearchTabDef>.GetNamedSilentFail("Kiiro_ResearchTab");
        if(tab!=null)tab.label="Кииро";
        foreach(var pair in new Dictionary<string,string>{
            {"Apparel_I","одежда кииро I · основы шитья"},{"Apparel_II","одежда кииро II · повседневные наряды"},
            {"Apparel_III","одежда кииро III · тонкая работа"},{"Apparel_IV","одежда кииро IV · боевая форма"},
            {"Apparel_Maid","форма горничных кииро"},{"Apparel_CosSuit","сценические костюмы кииро"},
            {"EnvenomTech","ядовитые составы кииро"},{"Process","точная обработка деталей кииро"},
            {"Amamech","самозарядные арбалеты кииро"},{"AutoLauncher","автоматические гранатомёты кииро"},
            {"TRGun","опытное стрелковое оружие кииро"},{"PrototypeGun","оружейные прототипы кииро"},
            {"Machining","оружейное производство кииро"},{"Food","кухня кииро"},
            {"NepetalactoneExtract","выделение непеталактона"}
        }){
            var project=DefDatabase<ResearchProjectDef>.GetNamed("Kiiro_"+pair.Key);
            project.label=pair.Value;
            if(project.Techprint!=null)project.Techprint.label="техпринт «"+project.label+"»";
        }
        foreach(var pair in new Dictionary<string,string>{
            {"AutoCrossBowPack","переносной автоарбалет кииро «Сквозь облака»"},
            {"AutoCrossBowIIPack","переносной автоарбалет кииро «Летящая звезда»"},
            {"AutoEMPLauncherPack","переносной ЭМИ-гранатомёт кииро"},
            {"AutoHE_FRAGLauncherPack","переносной осколочный гранатомёт кииро"},
            {"AutoSmokeLauncherPack","переносной дымовой гранатомёт кииро"},
            {"Apparel_GrenadeFlash","пояс со светошумовыми гранатами кииро"},
            {"Apparel_GrenadeFrag","пояс с осколочными гранатами кииро"},
            {"TRWeapon_SMG","опытный пистолет-пулемёт кииро"},{"PTWeapon_SniperRifle","прототип снайперской винтовки кииро"},
            {"PTWeapon_GrenadeLauncher","прототип гранатомёта кииро"},{"PT_HMGAmmo","патронный ящик кииро · 100 патронов .50 BMG"},
            {"TailoringBench","электрический швейный стол кииро"},{"MachiningBench","оружейный станок кииро"},
            {"LowShieldPack","переносной барьерный проектор кииро"},{"Stealth","маскировочный костюм кииро"},
            {"Paper","мастерская бумага кииро"},{"RecurveBow","изогнутый лук кииро"},
            {"Apparel_PoisonBottleParalytic","флакон паралитического яда кииро"},
            {"Apparel_PoisonBottleDeadly","флакон смертельного яда кииро"}
        }){
            var def=DefDatabase<ThingDef>.GetNamed("Kiiro_"+pair.Key);
            def.label=pair.Value;
            if(pair.Key.StartsWith("Apparel_PoisonBottle"))
                def.description="На поясе помещается десять доз. Включите нанесение яда, чтобы покрывать им стрелы, арбалетные болты и дротики ручного оружия кииро. Расходуется одна доза за выстрел. Яд действует при ранении живой цели. Для заправки нужен порошок непеталактона.";
        }
        foreach(var r in DefDatabase<RecipeDef>.AllDefs){
            if(r.products==null||r.products.Count!=1)continue;
            var p=r.products[0];
            var mult=p.count>1?" ×"+p.count:"";
            if(r.defName.StartsWith("Make_Kiiro")&&p.thingDef.defName.StartsWith("Kiiro"))
                r.label=p.thingDef.label+mult;
            if(r.defName.StartsWith("Kiiro_CookCannedCatMintedFood"))r.label="добавить мяту в кошачьи консервы"+mult;
            if(r.defName.StartsWith("Kiiro_CookCannedCatFood"))r.label="приготовить кошачьи консервы"+mult;
            if(r.defName.StartsWith("Kiiro_Make_BabyCatTreat"))r.label="приготовить лакомство для котят"+mult;
            if(r.defName.StartsWith("Kiiro_Make_")&&r.defName.EndsWith("Penoxycyline"))r.label="пеноксицилин с шизонепетой"+mult;
        }
    }
}

