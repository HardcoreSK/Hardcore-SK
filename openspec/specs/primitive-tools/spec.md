# Примитивные инструменты

## Purpose

Племя изготавливает каменный нож и мотыгу на стартовом рабочем столе. Мотыга отвечает за посев, а нож помогает при приготовлении пищи, разделке и операциях.

Реализация в модуле `hsk.local.primitivetools` описана в [Defs/HSK_PrimitiveHoe.xml](../../../Classic/Ideology/HSK_PrimitiveTools/Defs/HSK_PrimitiveHoe.xml), [Defs/HSK_PrimitiveKnife.xml](../../../Classic/Ideology/HSK_PrimitiveTools/Defs/HSK_PrimitiveKnife.xml), [Patches/HSK_PrimitiveHoe.xml](../../../Classic/Ideology/HSK_PrimitiveTools/Patches/HSK_PrimitiveHoe.xml) и [Patches/HSK_PrimitiveKnife.xml](../../../Classic/Ideology/HSK_PrimitiveTools/Patches/HSK_PrimitiveKnife.xml).

## Requirements

### Requirement: Изготовление двух инструментов

Система ДОЛЖНА (SHALL) давать на рабочем столе `CraftingSpot` по одному рецепту ножа и мотыги без исследования. На один предмет требуется 2 единицы древесины, 1 обломок камня и 2 000 единиц работы.

#### Scenario: Смешанная древесина

- **WHEN** работник выполняет `Make_PrimitiveKnife` или `HSK_MakePrimitiveHoe` с двумя разрешёнными брёвнами разных пород и обломком гранита
- **THEN** заказ даёт один выбранный предмет категории `SurvivalToolsPrimitive` без второго автоматически созданного рецепта.

#### Scenario: Недопустимый камень

- **WHEN** игрок настраивает любой из двух заказов
- **THEN** фильтры ингредиента и рецепта исключают `CollapsedReinforcedConcrete`, `ChunkClaystone`, `ZF_ChunkMudstone`, `ZF_ChunkPegmatite` и `ZF_ChunkDunite`.

### Requirement: Разделение работ в Survival Tools Lite

Система ДОЛЖНА (SHALL) оставлять множитель посева `PlantWorkSpeed` из трёх примитивных инструментов только у мотыги.

#### Scenario: Посев и сбор

- **WHEN** игра загружает определения мотыги, примитивной кирки и примитивного серпа с Survival Tools Lite
- **THEN** базовый множитель мотыги для посева равен 1,0, у кирки и серпа такой записи нет. Их свойства для горных работ и сбора сохраняются.

### Requirement: Работы примитивным ножом

Система ДОЛЖНА (SHALL) регистрировать нож в Survival Tools Lite для готовки и медицинских работ с коэффициентом износа 3.

#### Scenario: Расчёт рабочих характеристик

- **WHEN** игра запрашивает базовые множители `HSK_PrimitiveKnife`
- **THEN** для готовки действует 1,0, для скорости разделки 0,95, для выхода мяса 0,90, для скорости операции 0,90 и для шанса её успеха 0,95.
