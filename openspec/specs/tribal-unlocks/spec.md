# Технологии и снаряжение раннего поселения

## Purpose

Мод согласует требования к строительству и инструментам с развитием племени. Маска-череп занимает штатное место лицевой защиты.

Реализация в модуле `hsk.local.tribalunlocks` описана в [TribalUnlocks.xml](../../../Classic/Ideology/HSK_TribalUnlocks/Patches/TribalUnlocks.xml), [PacasMedievalTools.xml](../../../Classic/Ideology/HSK_TribalUnlocks/Patches/PacasMedievalTools.xml) и [SkullMask.xml](../../../Classic/Ideology/HSK_TribalUnlocks/Patches/SkullMask.xml).

## Requirements

### Requirement: Постройки и исследования

Система ДОЛЖНА (SHALL) открывать `FabricationBench` после `Craft_B1` и назначать `AirConditioning` крышному вентилятору Stratum, если в его определении нет списка исследований.

#### Scenario: Раздельное открытие

- **WHEN** изучены `Craft_B1` и `Temperature_control_B1`, но не `AirConditioning`
- **THEN** кнопка строительства сборочного стола компонентов доступна. Крышная турбина без собственных прежних требований остаётся закрытой до `AirConditioning`, как и настенная вентиляция.

#### Scenario: Другой вариант Stratum

- **WHEN** `SolarWeb-Stratum-RotaryTurbineVent` отсутствует или уже имеет `researchPrerequisites`
- **THEN** мод пропускает изменение турбины и сохраняет остальные правила.

### Requirement: Компоненты лопаты и мастерка

Система ДОЛЖНА (SHALL) менять `ComponentIndustrial` на `ComponentMedieval` только в затратах на `PEMC_Tool_Shovel` и `PEMC_Tool_Trowel`, сохраняя количества и прочие ингредиенты.

#### Scenario: Оба инструмента Pacas доступны

- **WHEN** игрок смотрит затраты на изготовление
- **THEN** лопате нужно 5 средневековых компонентов, мастерку 2. У мастерка сохраняется расход 5 досок.

### Requirement: Слой маски-черепа

Система ДОЛЖНА (SHALL) относить `Apparel_WarMask` к слою `StrappedHead` вместо `Overhead`.

#### Scenario: Совместимость головных уборов

- **WHEN** колонист носит маску-череп
- **THEN** он может одновременно носить `Apparel_TribalHeaddress`. Совместное ношение с `Hat_GasMask` исключено.
