# Значки грибных культур

## Purpose

В меню посева грибные культуры различаются по рисункам и имеют сопоставимый визуальный масштаб. Урожай нутригриба получает собственное изображение мешка.

Реализация в модуле `hsk.local.fungusicons` описана в [HSK_FungusCropIcons.xml](../../../Classic/Ideology/HSK_FungusIcons/Patches/HSK_FungusCropIcons.xml).

## Requirements

### Requirement: Значки в меню посева

Система ДОЛЖНА (SHALL) задавать `uiIconPath` для трёх пещерных культур отдельно от их графики роста на карте.

#### Scenario: Выбор культуры

- **WHEN** открыто обычное меню посева или Nice Plants Menu
- **THEN** для `Agarilux` отображается `Gleamcap`, для `Bryolux` — `Shimmershroom`, для `Glowstool` — `Glowbulb` из `UI/HSK_FungusCrops`. Значок шампиньона остаётся исходным.

### Requirement: Нутригриб и собранный урожай

Система ДОЛЖНА (SHALL) применять отдельные изображения для посева нутригриба и складируемого `RawFungus`.

#### Scenario: Культура присутствует

- **WHEN** игрок выбирает `Plant_Nutrifungus` и затем осматривает собранный урожай
- **THEN** в меню используется `UI/HSK_FungusCrops/Nutrifungus`, у урожая `Things/Food/Raw/HSK_NutrifungusSack`. Мешок шампиньонов не меняется.

#### Scenario: Нет определения посевной культуры

- **WHEN** в профиле отсутствует `Plant_Nutrifungus`, но присутствует `RawFungus`
- **THEN** назначение значка посева пропускается, а у `RawFungus` сохраняется собственное изображение.
