# Проверка исследований ХСК

Кандидат, 257 пакетов. Раскол, Rough, тик 0. Выданы Craft_0,Food_0,Food_00,HSK_BasicWeapons.
Ошибок в stdout по уровню журнала 0. Статус расчёта — проверки выгрузки пройдены.

## Граф

В итоговом XML 601 проектов и 904 связей. В игре 601 проектов и 904 связей, из них скрытых 0. Симметрическая разность списков узлов 0, рёбер 0.
Проекты относительно XML из раздела Context. Добавлены 0, исчезли Droids_D2,Droids_D3,Droids_E1,Droids_E2,Droids_E3,Droids_E4,Droids_E5,Droids_E6,Droids_E7. Добавлено рёбер 21, снято 17.
Знания Anomaly учитываются отдельно у 40 проектов. Для 40 проектов XML не задаёт эпоху. Пустая эпоха читается как Undefined.
Изменили эпоху 12. Сравнение со старшим прямым предком приведено ниже. Момент измерения — загруженная карта после инициализации ResearchGraph, если этот тип присутствует. Данные не определяют, какая конкретно DLL изменила поле.

|Проект|XML|Игра|Предки итоговой эпохи|
|---|---|---|---|
|AntyMachining|Medieval|Industrial|Machining,MicroelectronicsBasics|
|AntyMassiveButchering|Medieval|Industrial|Metals_C1,MicroelectronicsBasics|
|Antycomposite_B|Spacer|Ultra|PoweredArmor|
|HSKV_Aviation2|Industrial|Spacer|Components_D1,Metals_D1|
|HSKV_MainBattleTank|Industrial|Spacer|Artillery_C2,Electronics_D1|
|HSKV_OrbitalAssault|Industrial|Spacer|Artillery_C2,HSKV_OrbitalPods|
|HSKV_OrbitalPods|Industrial|Spacer|Components_D1,Electronics_D1,TransportPod|
|Kiiro_EnvenomTech|Medieval|Industrial|Kiiro_NepetalactoneExtract|
|Kiiro_NepetalactoneExtract|Medieval|Industrial|Chemistry_C2|
|Kiiro_PrototypeGun|Industrial|Spacer|Components_D1|
|Kurin_ApparelT4|Spacer|Ultra|PoweredArmor|
|Largecolony|Industrial|Spacer|Components_D1,Electronics_D1|

Исключено из расчёта 0. Путь знаний найден у 601, без пути 0. Пропущено ссылок 0.

## Производство

|Категория|Строк|
|---|---:|
|Рецепты|2707|
|Продукты|2251|
|Позиции ингредиентов|7042|
|Исполнители|521|
|Связи с процессами UF|106|
|Переработчики Rimefeller|10|
|Растения|134|
|Операции|429|
|Чертежи|1769|
|Наборы CE|111|

|Срез|Выборка|Разрывы|Из них один станок|
|---|---:|---:|---:|
|Архив|1851|225|172|
|Контроль|1871|239|186|
|Текущий|1893|61|29|

Дополнительные пакеты к архиву — brrainz.achtung,dhultgren.smarterconstruction,hsk.local.appareldecay,hsk.local.researchprogression,hsk.local.wallintegrity,m00nl1ght.geologicallandforms.biometransitions,mlie.smarterdeconstructionandmining,th3fr3d.extendedinjuries,tk421storm.psychologyresurrected. Новые определения с разрывом по модам — нет.
В decisions.tsv 492 строк, из них 0 ждут проверки владельцем. Предлагаемые решения не являются подтверждением изготовления. В ledger.tsv видны все переходы.

## Стоимость от «Раскола»

Число достижимых проектов по модели раздела 9 — 601. Расчёт в памяти не меняет игру. Стоимость в базовых очках с объединением общих предков. Специальные знания, техпринты, анализ, механитор и предметы требуют отдельного допуска.

|Цель|Контроль|Модель §9|Измеренный граф|
|---|---:|---:|---:|
|Electricity|2600|4200|4200|
|Research_table_C1|6000|7600|7600|
|Machining|10550|9500|9500|
|VVE_BasicVehicles|20000|20400|20400|
|Research_table_C2|19600|21200|21200|
|BasicMechtech|32450|24900|24900|
|Neurosurgery|30600|37500|37500|
|Archogenetics|41300|41100|41100|
|UltraMechtech|65750|58800|58800|
|Mechs_E2|73750|70800|70800|
|ShipBasics|49200|49600|49600|
|Stargate_F1|67200|67600|67600|
|HSKV_MainBattleTank|70250|71650|71650|
|ShipComputerCore|52200|52600|52600|
|ShipSensorCluster|52200|52600|52600|
|ShipReactor|52200|52600|52600|
|ShipEngine|52200|52600|52600|
|ShipCryptosleep|52200|52600|52600|
|пять систем|64200|64600|64600|
|танк и три узла|85750|87150|87150|

## Снабжение

С учётом материалов условно достижимы 601 проектов. При закупке Glass,Plastic,Rubber — 601. Разница с графом знаний — нет.

|Цель|Внешняя поставка|Знания|Путь с производством|Не хватает|
|---|---|---:|---:|---|
|танк|нет|71650|92050||
|корабль|нет|64600|нет пути|B/Ship_ComputerCore|
|корабль|AIPersonaCore|64600|86100||

Считается одна копия каждого типа узла, включая балку и пять систем. Указан воспроизводимый маршрут, глобальный минимум по материалам не установлен. Материалы в components.tsv, источники и порядок в routes.tsv. Расчёт допускает месторождения и биомы, семена, навыки, исправные сети и внешние условия исследований. Не моделирует фактическую карту, расход сырья во времени, запасы, подход к станку и боевое применение.

## Воспроизведение

Сценарий и журнал находятся в каталоге пробы. Для запуска используются Run.ps1 из Classic/Ideology/IntegrationTests/ResearchAudit и audit.py из Classic/Ideology/Analysis/ResearchProgression. Параметры и проверки описаны в README.md рядом с audit.py. Контрольные хеши приведены в inputs.tsv.

Проверки выгрузки пройдены
