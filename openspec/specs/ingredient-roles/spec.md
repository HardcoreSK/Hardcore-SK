# Допустимые ингредиенты заказов

## Purpose

Фильтры рецептов отделяют пригодное сырьё от других материалов той же складской категории. Для салатов и травяной смеси согласованы доступные альтернативы.

Реализация в моде `hsk.local.ingredientroles` описана в [IngredientRoles.xml](../../../Classic/Ideology/HSK_IngredientRoles/Patches/IngredientRoles.xml).

## Requirements

### Requirement: Породы камня

Система ДОЛЖНА (SHALL) исключать `CollapsedReinforcedConcrete`, `ChunkClaystone`, `ZF_ChunkMudstone`, `ZF_ChunkPegmatite` и `ZF_ChunkDunite` из фильтров камня у заданных рецептов.

#### Scenario: Каменные изделия и боеприпасы

- **WHEN** для `Make_StoneBlocksAny`, `MakeAmmo_Arrow_Stone`, `PrimitiveToolRecipeBase`, `MakeAmmo_StoneBall`, `MakeAmmo_ExplosiveBall` или `MakeAmmo_SlingBall_Stone` применяется фильтр `StoneChunks`
- **THEN** исключения действуют в слоте ингредиента и фиксированном фильтре заказа, включая случай сохранённой широкой настройки.

#### Scenario: Обычное хранение

- **WHEN** игрок включает на складе категорию `StoneChunks`
- **THEN** производственные ограничения не удаляют пять видов обломков из категории.

### Requirement: Салаты

Система ДОЛЖНА (SHALL) согласовывать фильтры одиночного и массового приготовления, сохраняя пользовательский выбор в уже созданных заказах.

#### Scenario: Массовый заказ

- **WHEN** в `CookMealSimpleBulk` отсутствует `WildRose`
- **THEN** шиповник добавляется в перечень ингредиентов и фиксированный фильтр без повторов.

#### Scenario: Одиночный заказ

- **WHEN** игрок создаёт новый `CookMealSimple`
- **THEN** начальный фильтр включает категорию `ExtraPlantFoodRaw`.

### Requirement: Травяная смесь

Система ДОЛЖНА (SHALL) разрешать `aloe` в фиксированном фильтре `MakeHerbmedicineMix`.

#### Scenario: Замена мяты

- **WHEN** в третьем слоте выбран допустимый алоэ
- **THEN** фиксированный фильтр пропускает этот выбор без добавления повторной записи.
