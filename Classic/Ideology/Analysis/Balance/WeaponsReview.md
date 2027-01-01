# Оружие, защита, боеприпасы и техника HSK 1.7

Срез HAR + Ideology от 27.12.2026 до корректировки назначений. Проверены назначения из [Recipes.tsv](G:/MyPrograms/HSK-Integration17/CoherenceAudit/balance/Recipes.tsv), исследования станков из [Buildings.tsv](G:/MyPrograms/HSK-Integration17/CoherenceAudit/balance/Buildings.tsv) и зависимости из [Research.csv](Research.csv). В общей выгрузке 1 667 рецептов и 92 разных рабочих места. Здесь разобраны военные цепочки. Рекомендации основаны на составе изделия, роли станка, технологиях и наличии альтернативы. Сохранения и выстрелы на карте в рамках этой проверки не проверялись.

## В первую очередь

В HSK `TableMachining` называется «Стол резчика» и открывается `Stones_C1`. Там обрабатывают блоки, щебень и песок. Из-за ссылок на тот же идентификатор игрок неожиданно находит там бинокль, электронику и боеприпасы. В первую очередь нужно переназначить следующие задания.

| Рецепт | Предлагаемое место | Как сохранить доступность |
| --- | --- | --- |
| `VCEO_MakeAPSCharge` | `TableHeavyAmmunition` и `AdvWeaponCraftingWorkTable` | Сталь, порох и компонент дают два заряда активной защиты. Сам модуль `VCEO_MakeModuleAPS` уже на улучшенном оружейном станке. У `HSKV_MainBattleTank` есть предок `Range_C2`, но нет `Grenade_C1`. Единственный тяжёлый верстак добавил бы условие. |
| `Make_Gun_BinocularsRadio` | `WeaponCraftingWorkTable` и `AdvWeaponCraftingWorkTable` | Стекло и компоненты. `Gunsmithing` уже требует `Machining`. |
| `Make_Apparel_ShieldBelt` | Оставить существующий `TableElectronics` | Убрать только второе назначение на резчике. |
| `Make_CE_Apparel_RadioPack` | Добавить `TableElectronics`, сохранить `HyperTailoringBench` | Радио и тканевая подвеска. `MicroelectronicsBasics` уже открывает мастерскую электроники. |
| `Make_Apparel_FirefoampopPack` | `FabricationBench`, дополнительно `TableElectronics` | Ранец состоит из стали, компонента, электроники и ПАВ. У `Firefoam` есть `Craft_B1`, но нет обязательной `MicroelectronicsBasics`. |
| `MakeLubricant` | `DrugLab` с возможностью дублирования на `TableChemlab` | Смазка WD-400 числится как `PEMC_Grenade_Lubricant`. Жир, топливо и тара. Первая лаборатория открывается той же `Chemistry_C2`, вторая только с `Oil_Industry_C5`. |

### Химзащита с двумя разными правилами

| Изделие | Вариант на `ElectricSmithy` | Вариант на `ElectricTailoringBench` и `TableRimatomicsMachining` |
| --- | --- | --- |
| `Apparel_HazardVest` | `MakeCPS` требует 8 продвинутых компонентов и 25 резины | `Make_Apparel_HazardVest` требует 8 промышленных компонентов, 15 свинца и 40 резины |
| `Apparel_HazardHelmet` | `MakeCPH` требует 5 продвинутых компонентов и 17 резины | `Make_Apparel_HazardHelmet` требует 5 промышленных компонентов, 5 свинца и 15 резины |

Кузнечные варианты не имеют собственной технологии и требуют ремесло 16. Швейные требуют `Apparel_C5` и ремесло 9. Дополнительные компоненты и навык ограничивают раннее производство, но при наличии добытых деталей можно обойти исследование и свинец. Предпочтителен единый путь через `Apparel_C5`. Сначала выровнять требования к технологии, проверить старые задания и только затем скрывать устаревшие рецепты для новых заказов без удаления их идентификаторов.

## До индустриализации

| Рецепты | Наблюдение и решение |
| --- | --- |
| `Make_MeleeWeapon_BreachAxe`, `Make_MeleeWeapon_Mace`, `Make_MeleeWeapon_Ikwa`, `Make_MeleeWeapon_Spear` | Доступны только на `CraftingSpot`. Первые три требуют `Smithing`, копьё требует `LongBlades`. В обеих цепочках уже есть `Craft_B1`. Добавить `FueledSmithy` и `ElectricSmithy`. Металлический штурмовой топор полностью перенести. Для остальных до снятия задания с простого места проверить вариант с `IronWoodPlankHMC`. Если нужны примитивные деревянные версии, явно отделить их фильтром от ковки. |
| `Make_MeleeWeapon_Knife`, `Make_MeleeWeapon_Schiv`, `Make_MeleeWeapon_Club` | Сохранить возможность простого изготовления для дерева или стекла. При ограничении ковки металлического ножа сохранить деревянную альтернативу. |
| `Make_Shield_Kite`, `Make_Shield_Viking` | Первый из досок, достаточно `CraftingSpot`, топливная кузня избыточна. Второй с металлом, досками и 10 `Leather_Plain`, добавить электрокузню и отдельно проверить разрешение обычных категорий кожи. |
| `MakeAmmo_Dart`, `MakeAmmo_Dart_Stone`, `MakeAmmo_Dart_Metal` | Все три на простом месте и обеих кузнях. Добавить стол лучника `HSK_BowyerTable`, который уже открывается той же `Bow_A1`. Ядовитым и каменным дротикам кузня не нужна. У металлических сохранить её как альтернативу. |
| `MakeAmmo_DartBio` | Партия 250, сталь, хитин, травы, медицина 7 и ремесло 12. Оставить на электрокузне с `PEMC_BioWeapons`. |
| `MakeStickBomb`, `MakeMolotov` | Назначаются на простом месте и тяжёлом верстаке. Первое доступно по `RecurveBow`, второе по `Bow_B2`. Привязка взрывчатки к лукам слабо объяснима. Для гранаты рассмотреть `Grenade_C1`, для зажигательной смеси оставить простую сборку при наличии стекла и топлива. Сначала проверить роль трофейных ресурсов на старте. |
| `MakeAmmo_Arrow_Explosive`, `MakeAmmo_BalistaBolt_Explosive`, `MakeAmmo_ExplosiveBall` | Зависимости от `RecurveBow` либо `Ballista_B1` допускают раннее применение добытого пороха или FSX. Если это игровая награда, сохранить. Иначе добавить знание взрывчатки только для взрывных вариантов. |

Оставить короткий лук `Make_Bow_Short` на простом месте. У стола лучника сохранить `Make_Bow_Recurve`, `Make_Bow_Great`, `Make_NorbalBow_Grape`, `Make_Norbal_Scorpion`, `Make_Arbalest`, `Make_Crossbow`, стрелы и болты. Для `MakeAmmo_Arrow_Stone` оставить ранний путь. После пересмотра `Make_Bow_Compound` и `Make_Crossbow_Compound` перенесены со сборочных столов на оружейный станок `WeaponCraftingWorkTable`. Сохранены `Bow_C1` и требование ремесла 9.

## Индустриальная защита и гранаты

- `Make_Helmet_Welding` расходует 50 металла и 5 компонентов без ткани. Сейчас это только швейная машинка. Добавить `ElectricSmithy`. У `Apparel_C2` нет обязательной `Metals_C1`, поэтому единственная электрокузня сдвинет доступ.
- `Make_CE_Apparel_SimpleNightVision` и `Make_CE_Apparel_AdvancedNightVision` удобнее искать в `TableElectronics`. Сохранить швейную машинку альтернативой до проверки перехода, так как `FlakArmor` и `Apparel_C2` не гарантируют `MicroelectronicsBasics`. У обычных шлемов, бронежилетов, разгрузок и кожаной `Make_Apparel_WandererPlate` текстильная операция объяснима.
- `MakeFlashbangGrenades`, `MakeHighExplosiveGrenades`, `MakeIncendiaryGrenade`, `MakeEMPGrenades` перенести с `WeaponCraftingWorkTable` на `TableHeavyAmmunition`, как уже сделано для `MakeFragGrenades`, `MakeSmokeGrenade`, `MakeFirefoamGrenade`. Первые два требуют `Grenade_C1`, следующие два — `Grenade_C2`. Тяжёлый верстак открывается на первой ступени. Стоимость постройки верстака остаётся отдельным условием.
- `MakeGrenadeChargedFrag`, `MakeFusionGrenades` и `MakePlasmaGrenades` оставить на `MechWeaponCraftingWorkTable`. Напалм и прометий для огнемётов сохранить в `DrugLab`, позднюю `TableChemlab` можно добавить как альтернативу.

## Транспорт

Проверены все 32 записи с префиксами `HSKV_` и `VCEO_`. Явно выбивается заряд КАЗ из первой таблицы. Для `HSKV_Make_VVE_CarWheel` можно добавить `VVE_GarageBench` к `TableChemlab`. Колесо собирается из уже готовых 5 резины и 8 металла. `VVE_BasicVehicles` включает `Oil_Industry_C5` в зависимостях. Получение резины и исследования сохраняются, сама лаборатория для сборки колеса станет необязательной.

Остальные назначения согласуются с операциями.

| Операция | Оставить |
| --- | --- |
| Блок двигателя, выхлоп, подвеска, бак, радиатор и лёгкие плиты | `ElectricSmithy` |
| Тяжёлая плита `HSKV_Make_Armor_Heavy` с вольфрамом, керамикой и сплавами | `EAF` |
| Генератор, аккумулятор, проводка, бортовые приборы, управление огнём и двигателем, авионика | `TableElectronics` |
| Коробка передач, турбина и импульсный блок | `FabricationBench` для коробки, `AdvToolBench` для двигателей |
| Дизель, шасси, кузов, планер, ремкомплект и разбор деталей | `VVE_GarageBench` |
| Пулемётная и ракетная установки, модуль КАЗ | `AdvWeaponCraftingWorkTable` |
| Автопушка, миномёт и танковая пушка | `HeavyArmsBench` |

## Боеприпасы CE

166 записей с префиксами `MakeAmmo_`, `MakeShell_`, `MakeHSKV_Ammo`. Из них 63 на `AmmoBench`, 49 на `TableHeavyAmmunition`, 9 на столе лучника (включая одну с простым местом), 10 на простом месте с кузнями, 2 в медицинской лаборатории, 1 только на электрокузне. У 32 список станков пуст. Группы учтены однократно.

| Семейство без станка, звёздочка означает любой суффикс | Число |
| --- | ---: |
| `MakeAmmo_ChargedRocket*`, `MakeAmmo_Nail`, `MakeAmmo_80mmRocket*`, `MakeAmmo_BGM71_HEAT` | 8 |
| `MakeShell_120mmMortar*` | 6 |
| `MakeHSKV_Ammo_LascannonPack`, `MakeHSKV_Ammo_MultilaserCell`, `MakeHSKV_Ammo_PlasmaCanisterHeavy` | 3 |
| `MakeAmmo_Bolter75*`, `MakeAmmo_Bolter998*`, `MakeAmmo_MeltaGun` | 7 |
| `MakeAmmo_57x438mmBofors*`, `MakeAmmo_CannonBall*`, `MakeAmmo_30x173mm_Sabot` | 8 |

CE меняет списки станков через `AmmoInjector.ToggleRecipeOnBench` и `CE_AutoEnableCrafting`. Сначала проверить активного потребителя, набор боеприпасов и видимость конкретного рецепта после инициализации карты. Начать с `MakeAmmo_30x173mm_Sabot`. У того же калибра FMJ, HE и Incendiary есть на тяжёлом верстаке. При наличии действующего орудия и отсутствии других источников для его подкалиберного выстрела проверять именно эту связку. Не назначать вслепую все 32 записи.

У некоторых автоматических рецептов оружия без рабочего места есть действующие аналоги. Перед восстановлением `Make_Gun_Revolver`, `Make_Gun_Autopistol`, `Make_Gun_IncendiaryLauncher`, `Make_Gun_PumpShotgun`, `Make_CE_FlareGun` проверить соответственно `BuildHandGun`, `BuildParaOrdnancePFourteenFortyfive`, `BuildIncendiaryLauncher`, `BuildPumpShotgun`, `BuildFlareGun`. Лишнее назначение создаст второй путь производства.

### Размер партии в русском интерфейсе

В 21 названии число расходится с выходом по `products`. Исправлять текст с учётом фактического количества после применения патчей. Менять экономику партий на основании перевода нельзя.

| Префикс | Варианты | Подпись | Выход |
| --- | ---: | ---: | ---: |
| `MakeAmmo_40x46mmGrenade_` | 5 | 20 | 40 |
| `MakeAmmo_145x114mm_` | 3 | 60 | 180 |
| `MakeAmmo_50BMG_` | 4 | 60 | 120 |
| `MakeAmmo_762x51mmNATO_` | 3 | 60 | 120 |
| `MakeAmmo_20x102mm_` кроме Sabot | 3 | 40 | 180 |
| `MakeAmmo_30x173mm_` кроме Sabot | 3 | 30 | 150 |

## Приёмка переносов

На копии партии сохранить старое активное задание, задание с паузой и «до X» с назначенным хранилищем. Проверить загрузку, наличие старых заданий, доступность новых на целевых станках и отсутствие двойного производства. Проверить по одному изделию с минимальными технологиями. Для CE дополнительно сверить число единиц на складе после одной партии, совместимость с конкретным оружием и повторную загрузку после смены карты. Если перенос мешает завершению уже начатой работы, на переходный период оставить старое назначение и закрыть только создание новых заданий на нём.
