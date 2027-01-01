# Чистые карты

## Purpose

При создании карт ХСК убирает случайные руины и заброшенную технику. На дорогах остаются покрытие, фонари и бетонные заграждения.

Реализация — `hsk.local.cleanmaps`, [BackgroundRuins.xml](../../../Classic/Ideology/HSK_CleanMaps/Patches/BackgroundRuins.xml). Мод включён в рабочем профиле. Действие распространяется на генераторы, наследующие `MapCommonBase`.

## Requirements

### Requirement: Исключение фоновых шагов

Система ДОЛЖНА (SHALL) удалять из `genSteps` общего генератора только двенадцать фоновых шагов.

#### Scenario: Руины и обломки

- **WHEN** создаётся карта с общими этапами генерации
- **THEN** в списке унаследованных этапов отсутствуют `ScatterRuinsSimple`, `ScatterRoadDebris`, `ScatterCaveDebris`, `AncientUtilityBuilding`, `MechanoidRemains` и `AncientTurret`.

#### Scenario: Остатки древней техники

- **WHEN** генератор наследует список `MapCommonBase`
- **THEN** в этом списке отсутствуют `AncientMechs`, `AncientLandingPad`, `AncientFences`, `AncientPipelineSection`, `AncientJunkClusters` и `AncientPollutionJunk`.

### Requirement: Границы очистки

Система ДОЛЖНА (SHALL) сохранять самостоятельные определения шагов, размещение по заданию и правила настоящих дорог.

#### Scenario: Дорога через поселение

- **WHEN** участок пересекает древняя асфальтовая дорога
- **THEN** генератор дороги сохраняет правила укладки асфальта, установки `AncientLamppost` и `AncientConcreteBarrier`.

#### Scenario: Сюжетная генерация

- **WHEN** задание явно запрашивает исключённый из фона шаг через дополнительные этапы
- **THEN** определение шага остаётся доступным для выполнения.

#### Scenario: Уже созданная карта

- **WHEN** игрок загружает карту с ранее размещёнными руинами
- **THEN** мод не удаляет здания, покрытия и предметы с этой карты.
