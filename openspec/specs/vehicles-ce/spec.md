# Транспорт ХСК и Combat Extended

## Purpose

Транспорт Vanilla Vehicles Expanded участвует в производстве и бою по правилам ХСК. Совместимость с Combat Extended распространяется на вооружение, броню и экипаж.

Реализация `smashphil.vehicleframework`, `oskarpotocki.vanillavehiclesexpanded`, `blakil.vehiclesceoverhaul`, `blakil.hsk.vehiclesbridge` описана в [отчёте интеграции](../../../HSK_INTEGRATION_REPORT.md). Исходные пакеты проверяются в рабочей установке. Сценарии воспроизводятся через [Cars.cs](../../../Classic/Ideology/IntegrationTests/Cars.cs).

## Requirements

### Requirement: Порядок обработки транспорта

Профиль ДОЛЖЕН (SHALL) загружать Vehicle Framework до Combat Extended, а за Vanilla Vehicles Expanded подключать Vehicles CE Overhaul и HSK Vehicles Bridge в этом порядке.

#### Scenario: Модели столкновения

- **WHEN** Игра загружает адаптированную машину и наборы боеприпасов её турелей.
- **THEN** За попадания и боеприпасы отвечает Vehicles CE Overhaul. Параллельная штатная обработка VehiclesCompat CE не включается.

### Requirement: Компоненты и экипаж

Транспорт ДОЛЖЕН (SHALL) использовать профильные требования моста к деталям и сохранять привязку водителя к машине.

#### Scenario: Производство тяжёлой машины

- **WHEN** Игрок проверяет условия постройки «Бульдога».
- **THEN** Для сборки среди прочего требуются дизельный двигатель, трансмиссия, гусеничные шасси, тяжёлая и лёгкая броня.

#### Scenario: Водитель после загрузки

- **WHEN** Колония с машиной и водителем сохранена и открыта снова. Игрок пытается переместить автомобиль в неподдерживаемую шахту.
- **THEN** Переход отклонён, водитель остаётся в машине.
