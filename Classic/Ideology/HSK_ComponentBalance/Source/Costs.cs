namespace Hsk.Components;

internal static partial class Costs
{
    internal static void Apply()
    {
        // Предмет, примитивные компоненты, обычные компоненты, механизмы.
        // Основной материал и все остальные затраты сохраняются, кроме явно заданных.
        Item("FabricationBench", 8, 0, 0);

        // Гигиена
        Item("BiosolidsComposter", 6, 0, 0);
        Item("SewageOutlet", 3, 1, 0);

        // Досуг
        Item("CardTable", 4, 0, 0);
        Item("PokerTable", 6, 0, 0);
        Item("ReversiTable", 3, 0, 0);
        Item("ToyBox", 6, 0, 0);

        // Мебель
        Item("AnimalBed", 2, 0, 0);
        Item("AnimalPillow", 0, 0, 0);
        Item("Armchair", 5, 0, 0);
        Item("Bed_Industrial_Double", 0, 8, 0);
        Item("Bed_Industrial_Loft", 0, 4, 0);
        Item("Bed_Industrial_Single", 0, 4, 0);
        Item("Bed_Prison_Single_Left", 0, 3, 0);
        Item("Bed_Prison_Single_Right", 0, 3, 0);
        Item("Couch", 8, 0, 0);
        Item("DiningChair", 4, 0, 0);
        Item("Drape", 4, 0, 0);
        Item("FoldingStool", 2, 1, 0);
        Item("HSK_Crib_Industrial", 0, 3, 0);
        Item("JournalTable", 4, 0, 0);
        Item("RusticCouch", 5, 0, 0);
        Item("ScratchingPole", 2, 0, 0);
        Item("StoolBackrest", 3, 0, 0);
        Item("TeaTable", 3, 0, 0);

        // Оборона
        Item("TrapSpike", 4, 0, 0, ("Wire", 0));

        // Производство
        Item("Agrarian", 3, 2, 0);
        Item("FueledSmithy", 10, 2, 1);
        Item("FueledStove", 6, 2, 0);
        Item("HSK_FishingSpot", 3, 0, 0, ("Wire", 0), ("Leather_Patch", 2));
        Item("HandTailoringBench", 8, 0, 0);
        Item("Kurin_Tailoring_Bench", 8, 1, 1);
        Item("PrimitiveHydroponic", 2, 0, 0);
        Item("RK_FueledSmithy", 8, 2, 1);
        Item("RK_HandTailoringBench", 6, 0, 0);
        Item("TableButcher", 4, 0, 0);
        Item("TableKitchen", 10, 0, 0);
        Item("TableLoom", 10, 2, 2);
        Item("TableSculpting", 8, 0, 0);
        Item("TableStonecutter", 8, 2, 0);

        // Прочие постройки
        Item("PunchingBag", 2, 0, 0);
        Item("SimpleResearchBench", 10, 0, 0);

        // Склады
        Item("BinRack", 2, 1, 0);
        Item("ClothingRack", 4, 0, 0);
        Item("Commode", 4, 0, 0);
        Item("FeedingBowl", 0, 0, 0);
        Item("JDSMetal_Shelf_A_Full", 4, 0, 0);
        Item("JDSMetal_Shelf_B_Full", 4, 0, 0);
        Item("JDSShelf_A_Empty", 4, 0, 0);
        Item("JDSShelf_A_Full", 4, 0, 0);
        Item("JDS_File_Shelf", 4, 0, 0);
        Item("SK_Meat_Hook", 2, 2, 0);
        Item("TextileRack", 4, 0, 0);
        Item("TrayRackSingle", 3, 0, 0);

        // Здания кииро
        Item("Kiiro_FueledSmithy", 10, 2, 1);
        Item("Kiiro_HandleTailoringBench", 8, 1, 1);
        Item("Kiiro_PaperMakingBench", 8, 0, 0);

        // Идеология
        Item("KneelPillow", 0, 0, 0);
        Item("KneelSheet", 0, 0, 0);
        Item("SacrificialFlag", 3, 0, 0);

        // Конструкции
        Item("AnimalFlap", 2, 0, 0);

        // Свет и декор
        Item("Brazier", 4, 0, 0);
        Item("DarklightBrazier", 4, 0, 0);

        // Защита и снаряжение
        Item("Apparel_BrocadeVest", 2, 0, 0);
        Item("Apparel_ClothMask", 0, 0, 0);
        Item("Apparello_HornedHead", 4, 1, 0);
        Item("Apparello_MojoFeather", 4, 1, 0);
        Item("Apparello_Slughood", 4, 0, 0);
        Item("Armor_Brigandine", 8, 3, 0);
        Item("Gloves_Chef", 0, 0, 0);
        Item("Helmet_FeralGrinder", 4, 0, 0);
        Item("Kurin_OnSkin_Work_Jumpsuit", 2, 1, 0);
        Item("MedievalArmor_PlateArmor", 8, 2, 0);
        Item("MedievalTimes_Hauberk", 8, 0, 0);
        Item("MedievalTimes_Helmet_Domed", 4, 0, 0);
        Item("MedievalTimes_Helmet_Sallet", 4, 1, 0);
        Item("MedievalTimes_Plates_Full_Cloaked", 8, 3, 0);
        Item("MedievalTimes_Plates_Steel_Middle", 6, 2, 0);
        Item("ViTech_RoyalPlateArmor", 8, 2, 0);
        Item("ViTech_TatamiArmor", 8, 5, 0);
        Item("ViTech_WhitePlateArmor", 8, 2, 0);
        Item("Vile_FrogmouthHelmet", 5, 0, 0);
        Item("Vile_MunitionHalfPlate", 6, 0, 0);

        // Инструменты
        Item("PEMC_Tool_Agriculture", 0, 6, 4);
        Item("PEMC_Tool_AngleGrinder", 0, 5, 3);
        Item("PEMC_Tool_Chainsaw", 0, 6, 4);
        Item("PEMC_Tool_Jackhammer", 0, 8, 5);
        Item("PEMC_Tool_LeafBlower", 0, 4, 2);
        Item("PEMC_Tool_SolderingIron", 0, 3, 0, ("Wire", 2));
        Item("PEMC_Tool_ToolBox", 0, 10, 3);
        Item("Tool_ChefKnife", 2, 0, 0);

        // Одежда и аксессуары
        Item("Apparel_Bandolier", 3, 1, 0);
        Item("Apparel_BasicShirt", 0, 0, 0);
        Item("Apparel_Blazer", 3, 0, 0);
        Item("Apparel_BowlerHat", 1, 0, 0);
        Item("Apparel_Cassie", 3, 0, 0);
        Item("Apparel_ChefJacket", 2, 0, 0);
        Item("Apparel_CollarShirt", 2, 0, 0);
        Item("Apparel_CookApron", 1, 0, 0);
        Item("Apparel_MarineShirt", 0, 0, 0);
        Item("Apparel_MedicUniform", 2, 0, 0);
        Item("Apparel_MedicalApron", 2, 0, 0);
        Item("Apparel_Pants", 2, 0, 0);
        Item("Apparel_ParkaB", 3, 0, 0);
        Item("Apparel_QuiltedJacket", 3, 0, 0);
        Item("Apparel_SmithApron", 2, 0, 0);
        Item("Apparel_TraderCoat", 4, 0, 0);
        Item("Apparel_UrbanShirt", 0, 0, 0);
        Item("Apparel_VicScullery", 2, 0, 0);
        Item("Apparello_Brocade", 4, 0, 0);
        Item("Apparello_MetalBoots", 4, 1, 0);
        Item("Apparello_Syndicatellorare", 6, 0, 0);
        Item("Bottoms_Fancy", 2, 0, 0);
        Item("Bottoms_Holstered", 2, 1, 0);
        Item("Bottoms_Jeans", 2, 1, 0);
        Item("Bottoms_LeatherPants", 2, 0, 0);
        Item("Bottoms_Loincloth", 0, 0, 0);
        Item("Bottoms_SuspendersModern", 2, 1, 0);
        Item("Hat_BanditScarf", 0, 0, 0);
        Item("Hat_BeanieCat", 1, 0, 0);
        Item("Hat_Beret", 0, 0, 0);
        Item("Hat_Caravaneer", 1, 0, 0);
        Item("Hat_Chef", 0, 0, 0);
        Item("Hat_ChefImproved", 1, 2, 0);
        Item("Hat_Fedora", 1, 0, 0);
        Item("Hat_MedicBandana", 1, 0, 0);
        Item("Hat_Officer", 1, 0, 0);
        Item("Hat_Ushanka", 1, 0, 0);
        Item("MedievalTimes_Gauntlets", 4, 1, 0);
        Item("RB_Apron", 1, 0, 0);
        Item("RB_Blazer", 3, 0, 0);
        Item("RB_Camisole", 0, 0, 0);
        Item("RB_CasualTshirt", 0, 0, 0);
        Item("RB_Casualribbonshirt", 2, 0, 0);
        Item("RB_Casualtieshirt", 2, 0, 0);
        Item("RB_Cookhat", 0, 0, 0);
        Item("RB_Cookwear", 2, 0, 0);
        Item("RB_Earjacket", 3, 0, 0);
        Item("RB_Fashionhat", 1, 0, 0);
        Item("RB_Handygirl", 2, 1, 0);
        Item("RB_Headribbon", 0, 0, 0);
        Item("RB_Neckscarf", 0, 0, 0);
        Item("RB_Starjacket", 3, 0, 0);
        Item("RB_Summerfit", 2, 0, 0);
        Item("RB_Summerhat", 1, 0, 0);
        Item("RB_Summerouter", 3, 0, 0);
        Item("RB_Technician", 2, 1, 0);
        Item("RB_Winterhat", 1, 0, 0);
        Item("RB_Winterknit", 2, 0, 0);
        Item("RB_Winterouter", 5, 0, 0);

        // Холодное оружие
        Item("MeleeWeapon_Glaive", 5, 0, 0);
        Item("MeleeWeapon_Halberd", 6, 0, 0);
        Item("MeleeWeapon_Ikwa", 4, 0, 0);
        Item("MeleeWeapon_Mace", 4, 0, 0);
        Item("MeleeWeapon_Partisan", 5, 0, 0);
        Item("MeleeWeapon_Spear", 4, 0, 0);

        // Аномалии
        Item("HoldingSpot", 10, 0, 0);

        // Луки и арбалеты
        Item("RK_Crossbow", 6, 2, 0);
        Item("RK_Weapon_Arbalest", 6, 2, 0);
        Item("Vile_HeavyArbalest", 10, 2, 0);
        Item("Vile_RepeatingCrossbow", 8, 3, 0);

        // Медицина
        Item("Denture", 4, 0, 0);
        Item("HookHand", 5, 0, 0);

        // Цена одной клетки
        Tile("PavedTile", "ConcreteResource", 4);
        Tile("MetalTile", "Steel", 3);
        Tile("MetalTileTwo", "Steel", 3);
        Tile("MetalTileThree", "Steel", 3);
        Tile("MetalTileFour", "Steel", 3);

        Salvage("Gun_Pistolet");
        Salvage("Gun_Charleville");

        // Корпус уже даёт сталь из costList. Из двух комплектов на пять гранат
        // нельзя извлечь по целому комплекту с каждой. Остальной лом сохраняем.
        var tox = Verse.DefDatabase<Verse.ThingDef>.GetNamedSilentFail("Weapon_GrenadeTox");
        if (tox?.smeltProducts != null)
            tox.smeltProducts = tox.smeltProducts.FindAll(entry =>
                entry.thingDef?.defName != "Steel" && entry.thingDef?.defName != Precision);
    }
}
