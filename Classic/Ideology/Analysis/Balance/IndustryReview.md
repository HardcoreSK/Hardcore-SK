# Мастерские, материалы и одежда

Срез Classic 1.7 с HAR и Ideology до изменений. В выгрузке [BalanceProbe](Audit/BalanceProbe.cs) есть 1667 RecipeDef, из них 1299 связаны хотя бы с одним из 92 рабочих мест. Остальные 368 включают операции над пешками и служебные действия. Это не список сломанных рецептов. Разбор охватывает хозяйство, обработку ресурсов, электронику, текстиль и обычную одежду. Вооружение и броня здесь упомянуты только при пересечении с работой этих станков.

Использованы фактические связи AllRecipes из Recipes.tsv, исследования рабочих мест из Buildings.tsv и [дерево исследований](Research.csv). Условие доступа складывается из технологии рецепта, доступности хотя бы одного станка, навыков и материалов. Пустое поле технологии само по себе не означает стартовый доступ. Для автоматически сформированных рецептов значение работы −1 нельзя считать нулевой трудоёмкостью. Ниже приведены рекомендации до игрового теста.

## Стол резчика

**У TableMachining 39 заданий. Только 15 относятся к обработке камня.** В HSK это электрический резчик за Stones_C1. Назначение, привычное другим модам по исходному идентификатору, здесь приводит к сборке радиостанций и бензопил на камнерезном столе. У 16 посторонних рецептов вообще нет другого станка.

| Рецепт или суффиксы после указанного префикса | Предлагаемый станок | Почему |
|---|---|---|
| MakeLubricant, Make_PEMC_Tool_DuckTape | TableChemlab | Смазка и изолента. Chemistry_C2 уже требует Oil_Industry_C5, которое открывает лабораторию |
| VCEO_MakeAPSCharge | TableHeavyAmmunition | Заряды активной защиты. Сохранить HSKV_MainBattleTank |
| Make_Apparel_FirefoampopPack | FabricationBench, AdvToolBench | Механическая сборка пожарного ранца. Сохранить Firefoam |
| Make_Gun_BinocularsRadio | WeaponCraftingWorkTable | Четыре стекла и три компонента. Gunsmithing уже требует Machining |
| Make_ChjAndroidBattery | TableElectronics | Электронные компоненты и Droids_D2 |
| Make_ChjAndroid_ChemfuelGenerator | AdvToolBench, RobAssem | Механизм и детали роботов. Сохранить Droids_E1 |
| Make_PEMC_Tool_ + Chainsaw, Jackhammer, Agriculture, LeafBlower, AngleGrinder, ToolBox | ElectricSmithy, AdvToolBench | Индустриальный инструмент. Сохранить индивидуальные технологии в том числе Ergonomics_C1 и Electrical_engineering_C2 |
| Make_PEMC_Tool_SolderingIron | TableElectronics | Паяльник за Electronics_C2 |
| Make_PEMC_Tool_Scalpel | ElectricSmithy | Точная обработка металла с сохранением MedicineProduction |
| Make_PEMC_Tool_Pan | AdvToolBench | Умная сковорода с микросхемой. Components_D1 открывает и сам стол |

Ещё у восьми есть альтернатива. Make_Apparel_ShieldBelt уже доступен в TableElectronics. Make_CE_Apparel_RadioPack есть в HyperTailoringBench, добавить TableElectronics за MicroelectronicsBasics. Шесть моделей Make_LEGO_*_Accomplish (GiantRockExcavator, HeavyCrane, LandmarkBuilding, LightCrane, MediumCrane, Palace) можно собрать в CraftingSpot и TableSculpting. Каждая расходует один соответствующий закрытый набор AM_LEGO_*_NotOpen. Ограничение уже задаёт находка. Для разгрузки меню достаточно исключить резчик.

Оставить семь вариантов Make_StoneBlocks, два MakeSand_Electric, два MakeCrushedStone_Electric, ExtractSoftClay, ProcessBlocklessChunks, CutHardStoneBlocks и CutUltraHardStoneBlocks. В сумме 15.

## Одежда и ткани

| Наблюдение | Решение |
|---|---|
| HandTailoringBench за Apparel_B1 даёт 67 заданий, ElectricTailoringBench за Fabrication даёт 98, HyperTailoringBench за Apparel_D1 даёт 60. У 42, 72 и 59 соответственно нет второго станка. Здесь и далее числа относятся к полным меню | Не переносить все младшие рецепты на старшие станки без разбора. Сохранить разные ремёсла и добавить адресные альтернативы |
| Make_Apparel_Tuque, Make_Hat_WoolCap, Make_Hat_SimpleCap, Make_Hat_Tricorn, Make_Hat_Sombrero требуют швейную машинку при расходе 30–45 текстиля и двух примитивных компонентов | Разрешить также HandTailoringBench при Apparel_C2 и ремесле 9. Это осознанное снятие требования электричества |
| Make_Hat_Fur, Make_Bottoms_LeatherPants есть только у машинки | Добавить LeatherworkerTable с сохранением Apparel_C2, навыка и компонентов. У кожевника самого по себе нет прямого исследования |
| Make_Hat_Fedora требует 10 Compaste сверх двух компонентов и материала. Make_Apparel_Aviators требует 12 Compaste. Обычная шляпа так зависит от AdvancedFabrication | Убрать пасту у фетровой шляпы. Для Make_Apparel_Aviators и Make_Apparel_Sunshades ввести по два стекла на пару и GlassworkTable. Сейчас обе пары шьются без стекла. Согласовать срок появления с Glass_C1 |
| MakeCompaste доступен только на TableLoom. За 3200 работы смешиваются 10 топлива, 5 резины и 2 парафина в 20 пасты | Перенести в TableChemlab с сохранением AdvancedFabrication. Оставить на ткацком станке MakeChitinPlating, где паста связывает хитин и синтетические волокна, и MakeKevlar |
| MakeCPS, MakeCPH в ElectricSmithy дают те же изделия химзащиты, что Make_Apparel_HazardVest и Make_Apparel_HazardHelmet на ElectricTailoringBench и TableRimatomicsMachining | Предпочтителен путь Apparel_C5 с ремеслом 9, свинцом и 8 либо 5 обычными компонентами. У кузницы нет прямого требования Apparel_C5, зато требуются ремесло 16 и 8 либо 5 продвинутых компонентов. Сначала добавить Apparel_C5 к старым рецептам. Удалять их из нового меню только после проверки сохранённых заданий |

Оставить общие пути переработки ткани и кожи, комплекты бинтов и переносные палатки. Малые палатки допускают ручную сборку на рабочем столе, большая уже требует портняжной мастерской. Make_Hat_Straw из 35 сена и Make_PEMC_Apparel_StrawHat из 50 сена и 5 кожи дают разные головные уборы.

В HolyBasin два разных процесса. У HSK_WashApparel есть HSKMoreHardcore.JobDriver_WashApparel и исключение HSK_AllowUnmarkedApparel. У BasinWashApparel другой обработчик SK.HollyWasherRecipeWorker и исключение AllowNonDeadmansApparel. Развести названия по назначению «Очистить ношеную одежду» и «Отстирать одежду с мертвеца». Не объединять по одному только названию. Проверить на вещи с обеими отметками.

## Производственные цепочки

- **Детали.** Make_ComponentMedieval превращает 20 досок в 10 простых компонентов и закономерно доступен у плотников, на рабочем и сборочных столах. Make_ComponentMedievalBronze использует металл и исключает пилорамы. Make_ComponentIndustrial с Craft_0 требует как минимум сборочного стола за Craft_B1. Make_ComponentAdvanced дополнительно требует Components_D1. Make_ComponentSpacer закреплён за AdvToolBench, Make_ComponentUltra за RobAssem. Сохранить ступени.
- **Электроника.** Провода MakeWires_Hand и MakeWires_Electric дают 20 и 40 за одинаковые 800 работы с удвоением сырья. У TableElectronics за MicroelectronicsBasics 28 заданий. MakeElectronicComponents, MakeIntegratedCircuits и MakeMicrochipIntegratedCircuits требуют ремесло 8, 12 и 16. Первые два требуют Electronics_C2, последнее Electronics_D1. Оправданное усложнение.
- **Кузни и печи.** Make_PEMC_Tool_Trowel и Make_PEMC_Tool_Shovel уже используют 2 и 5 простых компонентов. MakeSteelBars_Hand расходует 15 железа и 13 угля на 20 стали за 1300 работы, электрический вариант расходует 15 и 7 за 900 работы. Экономия обоснована инфраструктурой. MakeGlass и MakeGlassBatch доступны в TableFurnace и GlassworkTable. Сохранить раннюю выплавку стекла.
- **Дерево.** MakeWoodPlanks_Hand и электрический аналог дают 15 из 10 и 30 из 20 за 1200 работы. MakeKindling удваивает партию с тем же соотношением сырья. У MakeIronWoodPlanks_Hand_HMC и MakeIronWoodPlanks_Electric_HMC нет прямого исследования. Проверить доступность исходной древесины у молодой колонии перед введением отдельного ограничения.
- **Нефтехимия.** MakeRubber требует 30 полимеров и 3 сульфата для 10 резины. VulcanizeRubber использует натуральный каучук и допускает горн. Это разные ресурсные маршруты. Не закрывать натуральную резину за нефтехимией.
- **Камень.** Из одного обломка ручное и электрическое дробление дают 80 песка за 3000 и 1500 работы. Щебня выходит по 32, у дробилки 35. Небольшая прибавка допустима. В фильтр Make_StoneBlocksAny попадают CollapsedReinforcedConcrete, ZF_ChunkPegmatite и ZF_ChunkDunite. Для двух последних есть профильные рецепты за ZF_HardStoneCuttingI и II. Проверить выход на примитивном станке до изменения фильтра. Статический список ингредиентов не доказывает обход технологии, результат рассчитывается при выполнении.
- **Прочее хозяйство.** MakeFertilizer, MakeChemfuel, CremateCorpseCampfire и Make_Drum не связаны со станками в этом срезе. Не включать их автоматически. Удобрения обслуживают Make_Fertilizer и Make_Fertilizer_x5 на CompostBarrel, топливо из древесины и органики производится на BiofuelRefinery. Для барабана отдельно проверить строительство и ритуалы.

## Проверка после переноса

Повторить выгрузку и проверить по ID, что у каждого из 16 одиночных рецептов появился новый станок, а у всех 24 сохранился хотя бы один путь. Проверять отдельно рецепты из ThingDef.recipeMaker и явные RecipeDef. Сравнить доступ до и после исследования, включая сценарий покупки сложного сырья. Не заменять весь список recipes у станка. На копии сохранения проверить активное и приостановленное задания с фильтрами и лимитами. При несовместимости оставить старые заказы работающими и ограничить только создание новых. Данный обзор сам по себе не меняет игровые файлы.
