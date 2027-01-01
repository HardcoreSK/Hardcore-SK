# Адаптация Simple Ogre Race Continued

## Purpose

Пакет согласует огров и полуогров с экипировкой ХСК, Combat Extended и Humanoid Alien Races. Исходная раса поставляется отдельно.

Реализация — `hsk.local.ogrebridge`, [Scope.xml](../../../Classic/Ideology/HSK_OgreBridge/Ogre/Patches/Scope.xml). Включена вместе с подготовленной версией Ogre17 в [наборе HAR](../../../Classic/Ideology/HAR/README.md). Папка `Ogre` загружается при наличии `zal.simpleogrerace`. Вариант `WGFLASH55.SimpleOgreRace` условию не соответствует. Требуются HAR и Combat Extended.

## Requirements

### Requirement: Изоляция изменений расы

Система ДОЛЖНА (SHALL) сохранять обычные боевые группы ХСК и общие параметры еды при подключении Continued.

#### Scenario: Генерация налёта

- **WHEN** составляется боевая группа базовых племён или пиратов
- **THEN** добавленные Continued варианты берсерков исключены из автоматического состава, но их определения доступны для явного вызова.

#### Scenario: Общие правила

- **WHEN** применены патчи Continued версии 1.0.9
- **THEN** лимит порций `MealBaseIngredientless` возвращён к 20, питательность `MealLavishBase` к 1. Специальная мысль о тесноте ограничена полным огром и не дублирует обычную.

### Requirement: Экипировка и производство

Система ДОЛЖНА (SHALL) применять [ограничения экипировки](../../../Classic/Ideology/HSK_OgreBridge/Ogre/Patches/Equipment.xml) по роли и доступным пакетам.

#### Scenario: Берсерки

- **WHEN** явно созданы племенной и пиратский берсерки огров
- **THEN** оба способны к насилию и получают `Apparel_TribalA`.

#### Scenario: Одежда и инструменты

- **WHEN** собирается список разрешённых вещей полного огра
- **THEN** разрешены примитивные кирка, топорик, молоток и серп. Нож добавляется только при активном `hsk.local.primitivetools`, детские туника и пуховик требуют Biotech.

#### Scenario: Метательный камень

- **WHEN** создаётся заказ `Make_FP_OGRE_rock`
- **THEN** фильтры ингредиента и заказа исключают `CollapsedReinforcedConcrete`, `ChunkClaystone`, `ZF_ChunkMudstone`, `ZF_ChunkPegmatite` и `ZF_ChunkDunite`.

### Requirement: Сохранение после броска

Система ДОЛЖНА (SHALL) применять [особое поведение броска](../../../Classic/Ideology/HSK_OgreBridge/Source/OgreStone.cs) только к камню `FPOGRE_Rock`.

#### Scenario: Камень уничтожен выстрелом

- **WHEN** текущее восстановление ещё ссылается на атаку израсходованного камня
- **THEN** очищается только ссылка на эту атаку. Оставшееся время восстановления, цель и выбор следующего оружия CE сохраняются.

#### Scenario: Прицеливание без броска

- **WHEN** камень сохранился после фазы подготовки
- **THEN** ссылка на его атаку не очищается.
