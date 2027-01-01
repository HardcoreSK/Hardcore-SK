## ADDED Requirements

### Requirement: Оружие и электроника

Система ДОЛЖНА (SHALL) назначать списки станков на уровне рецепта предмета, исключая ошибочное наследование камнерезного стола `TableMachining`.

#### Scenario: Оружие ближнего боя

- **WHEN** у `MeleeWeapon_BreachAxe`, `MeleeWeapon_Mace`, `MeleeWeapon_Spear` или `MeleeWeapon_Ikwa` нет своего списка станков
- **THEN** рецепт назначается топливной и электрической кузням.

#### Scenario: Радиоснаряжение и щиты

- **WHEN** игрок выбирает производство `Apparel_ShieldBelt` или `CE_Apparel_RadioPack`
- **THEN** оба рецепта доступны в мастерской электроники, а радиорюкзак также на `HyperTailoringBench`.

#### Scenario: Бинокль с радиосвязью

- **WHEN** у `Gun_BinocularsRadio` отсутствует собственный список станков
- **THEN** выбраны `WeaponCraftingWorkTable` и `AdvWeaponCraftingWorkTable`.

### Requirement: Инструменты и расходники

Система ДОЛЖНА (SHALL) распределять поддерживаемые рецепты по назначению оборудования при наличии соответствующих определений.

#### Scenario: Инструменты Pacas

- **WHEN** загружены рецепты бензопилы, отбойного молотка, сельскохозяйственного инструмента, воздуходувки, шлифмашины, ящика с инструментами и скальпеля
- **THEN** каждый закреплён за электрокузней и `AdvToolBench`, сковорода только за `AdvToolBench`, паяльник только за `TableElectronics`.

#### Scenario: Составы и лекарства

- **WHEN** загружены рецепты изоленты, смазки, `MakeCompaste` и двух травяных лекарств
- **THEN** первые три закреплены за `TableChemlab`, а `MakeHerbmedicine` и `MakeHerbmedicineMix` доступны на `meditable`, `DrugLab` и `TablePrimitiveProsthetic`.

#### Scenario: Распределение компонентов

- **WHEN** загружены `ChjAndroidBattery`, `ChjAndroid_ChemfuelGenerator`, `Apparel_FirefoampopPack` и `Make_BatteryGeneratorAssemblyKit`
- **THEN** батарея и генератор доступны в мастерской электроники, генератор также на `AdvToolBench` и `RobAssem`, а последние два изделия на `FabricationBench` и `AdvToolBench`.

### Requirement: Автодетали и защита транспорта

Система ДОЛЖНА (SHALL) ограничивать перенос в гараж десятью видами деталей с префиксом рецепта `HSKV_Make_VVE_` при наличии `VVE_GarageBench`.

#### Scenario: Изготовление автодетали

- **WHEN** продуктом служит блок двигателя, генератор, выхлопная система, подвеска, колесо, аккумулятор, бак, трансмиссия, радиатор или проводка VVE
- **THEN** единственный станок для такого рецепта — гараж, прежние станции прочих `HSKV_VehicleParts` сохраняются.

#### Scenario: Заряд активной защиты

- **WHEN** загружен `VCEO_MakeAPSCharge`
- **THEN** его можно изготовить на `TableHeavyAmmunition` и `AdvWeaponCraftingWorkTable`.

### Requirement: Дополнительные рецепты

Система ДОЛЖНА (SHALL) сохранять технологические ограничения защитной одежды и назначать профильный стол моделям городских руин.

#### Scenario: Защитная одежда

- **WHEN** у `MakeCPS` или `MakeCPH` нет требования исследования
- **THEN** добавляется `Apparel_C5`, уже заданное требование не перезаписывается.

#### Scenario: Наборы моделей

- **WHEN** определение `AM_LEGO` содержит список станков
- **THEN** рецепт получает только `TableSculpting`.
