# OpenSpec для Hardcore SK

**[Основная спецификация](specs/main/spec.md)** · [Снимок состава](baseline/active-mods.txt) · [Архив](changes/archive/) · [Правило ведения изменений](changes/archive/2026-12-31-adopt-openspec/proposal.md)

Любая правка проекта проходит через изменение OpenSpec. Действующие требования находятся в папке `specs`. Перед правкой откройте нужный раздел ниже. Примеры в каждой спецификации описывают проверяемые условия и результат. В начале файла указаны источники.

Переходы между биомами описаны в [генерации пограничных карт](specs/boundary-biomes/spec.md). Правила осквернения одежды, автоматической стройки, работы под горой и защиты стен собраны в разделе [изменения игрового процесса](specs/curated-gameplay/spec.md).

01.01.2027 в русскую ХСК установлено обновление исследований. В профиле игрока 257 пакетов, в шаблоне 253. [Результаты проверки](../Classic/Ideology/Analysis/ResearchIntegration/Acceptance.md) · [Старые колонии](../Classic/Ideology/Analysis/ResearchIntegration/Saves.md) · [Манифест, резерв и откат](../Classic/Ideology/Analysis/ResearchIntegration/Installation.md).

## Как провести изменение

Для командной строки используется пакет `@fission-ai/openspec`. В этой рабочей среде проверена версия 1.17.0. Настройки проекта находятся в [config.yaml](config.yaml). Для Codex в репозитории есть [локальные навыки](../.agents/skills/).

1. Из корня репозитория выполните `git status --short --branch`, `openspec list` и `openspec list --specs`. Проверьте незавершённые работы и текущее поведение.
2. Продолжите подходящее изменение или создайте новое командой `openspec new change <имя>`. Выберите короткое имя латиницей через дефис. В Codex можно начать с `$openspec-propose`.
3. Опишите причину и границы в `proposal.md`, решение в `design.md`, шаги и проверки в `tasks.md`. В каталоге изменения поместите разницу в `specs/<функция>/spec.md`. Для изменяемых требований сохраняйте их заголовки и приводите весь новый текст со сценариями. Команда `openspec status --change <имя>` показывает готовность материалов.
4. Если поведение не меняется, в `.openspec.yaml` изменения задайте `skip_specs: true` и объясните причину в `proposal.md`. Само изменение остаётся обязательным даже при правке одной строки документации.
5. Проверьте формат командой `openspec validate <имя> --strict`. Реализуйте изменение, выполните проверки по [AGENTS.md](../AGENTS.md) и отметьте завершённые задачи. Повторите валидацию и выполните `openspec archive <имя>` для переноса требований в общий набор.
6. Проверьте `openspec validate --all --strict`, `openspec validate --archived --strict` и `git diff --check`. При появлении новой функции обновите указатель. Запись об установке делайте только после сверки рабочей игры.

## Что зафиксировано

Контрольная точка от 31.12.2026 — рабочая русская ХСК 1.7.5041 rev1065. Списки IdeologyData и IdeologyDefaults совпали по всем 223 позициям. В [каталоге локальных модов](../Classic/Ideology/LocalModules/modules.json) 44 пакета, 42 активны. Логистика и отдельный экспериментальный рой находятся вне этого каталога. Для новой проверки используйте действующие файлы игры. Контрольный снимок служит для сравнения и не предназначен для установки.

Первые 33 записи архива группируют прежние работы по функциям. Дата в имени каталога показывает день импорта. Задачи в них подтверждают перенос требований и описание приёмки. Сами сценарии показывают, что проверять, и не означают повторного запуска всех игровых тестов. Правило перехода на OpenSpec оформлено отдельным изменением `adopt-openspec`.

## Anomaly в рабочем профиле

При установке 31.12.2026 к профилю игрока из 227 записей и шаблону из 223 записей добавили по три пакета. В рабочем списке стало 230, в шаблоне 226. После Biotech загружается Anomaly, после Outfitted идут [технологии и баланс](specs/anomaly-balance/spec.md) и [оформление](specs/anomaly-styles/spec.md). Логистика сохраняет свою позицию после локальных пакетов. Четыре музыкальных пакета остались только у игрока. [Изменение и проверка](changes/archive/2026-12-31-integrate-anomaly/proposal.md) также охватывают [русскую локализацию](specs/classic-localization/spec.md). Исходный снимок остался прежним.

## Баланс Ideology

31.12.2026 в рабочий профиль и шаблон добавили [технологии и производство Ideology](specs/ideology-balance/spec.md). Пакет `hsk.local.ideologybalance` загружается после оформления Anomaly и до логистики. На момент проверки в профиле игрока 231 запись, в шаблоне 227. Оформление Ideology остаётся в отдельном моде.

В [обновлении праздников](changes/archive/2026-12-31-modernize-ritual-fire/proposal.md) для вечеринки с барабанами добавлена возможность выбрать работающий дискошар вместо костра. Русские подсказки для барабанов и небесных фонариков поясняют условия запуска. Состав профилей сохранён.

## Расширение набора рас HAR

31.12.2026 к профилям с Ratkin и HSK Events добавлены Rabbie, Simple Ogre Race Continued, Anty и Kurin HAR. В рабочем составе 241 позиция, в шаблоне 237. Проверены перенос старой колонии и повторный запуск нового мира. Kiiro осталась на стенде. [Состав и сборка](../Classic/Ideology/HAR/README.md) · [Результаты](../Classic/Ideology/HAR/Verification.md).

## Раткины в основной ХСК

31.12.2026 установлены `Ratkin17` и `HSK_RatkinBridge`. В рабочем составе стало 233 пакета, в шаблоне 229. Четыре музыкальных дополнения остались только у игрока. [Активация](changes/archive/2026-12-31-enable-ratkin-17/proposal.md) · [Проверка переноса и установки](../Classic/Ideology/HSK_RatkinBridge/Activation.md).

## HSK Events

01.01.2027 в рабочей сборке 247 пакетов, в шаблоне 243. Добавлены [двусторонний шкаф для раздачи еды](../Classic/Ideology/HSK_AdditionalStorage/README.md) и [пошив из ткани](../Classic/Ideology/HSK_RecipeAdjustments/README.md). [HSK Events](../Classic/Ideology/HSK_Events/README.md) показывает 21 тематическую панораму в письмах, уведомлениях и заданиях. Отчёт, снимки и резерв в `G:\Games\HSK-Classic-Backups\Updates\20270101-093841-StorageClothingEvents`.

31.12.2026 установлен [HSK Events](../Classic/Ideology/HSK_Events/README.md). Пакет `hsk.local.events` добавлен перед логистикой. В рабочем составе 234 записи, в шаблоне 230. Срочные вопросы открываются с паузой, остальные поддерживаемые предложения доступны в «Заданиях». Отчёт и снимки в `G:\Games\HSK-Classic-Backups\Updates\20261231-181922-HSKEvents`.

## Указатель спецификаций

### Поставка, язык и совместимость

| Спецификация | Состояние на 31.12.2026 | Исходное изменение |
|---|---|---|
| [Hardcore SK · Основная спецификация](specs/main/spec.md) | Правила сборки и ведения изменений | [Профили ХСК 1.7](changes/archive/2026-12-31-establish-hsk-profiles/proposal.md) |
| [Профили Classic и инструменты поставки](specs/classic-build/spec.md) | Базовые шаблоны | [Профили ХСК 1.7](changes/archive/2026-12-31-establish-hsk-profiles/proposal.md) |
| [Совместимость модов и сохранённых идентификаторов](specs/custom-compatibility/spec.md) | Включён · `HSK_Custom_Compatibility` | [Разделение локальных модов](changes/archive/2026-12-31-split-local-modules/proposal.md) |
| [Русский язык и подсказки базовой игры](specs/classic-localization/spec.md) | Встроено в Classic | [Русская локализация](changes/archive/2026-12-31-localize-hsk/proposal.md) |
| [Тексты технологий, рецептов и предметов](specs/russian-research/spec.md) | Включён · `HSK_RussianResearch` | [Русская локализация](changes/archive/2026-12-31-localize-hsk/proposal.md) · [Названия и партии CE](../Classic/Ideology/Analysis/ResearchIntegration/README.md) |
| [Имена, названия и падежи](specs/russian-names/spec.md) | Включён · `HSK_RussianNames` | [Русская локализация](changes/archive/2026-12-31-localize-hsk/proposal.md) |
| [Расы, убеждения и Biotech](specs/har-biotech/spec.md) | HAR и Biotech | [Совместимость HAR с Biotech](changes/archive/2026-12-31-integrate-har-biotech/proposal.md) |
| [Сборка без Androids](specs/androids-exclusion/spec.md) | Исключён из поставки | [Исключение Androids из поставки](changes/archive/2026-12-31-remove-androids-from-profile/proposal.md) |
| [Гигиена и перенос отходов](specs/hygiene-integration/spec.md) | Адаптер только в исходниках | [Гигиена и перенос отходов](changes/archive/2026-12-31-integrate-hygiene/proposal.md) |
| [Сезонный баланс веры](specs/faith-balance/spec.md) | Отключён вместе с HMC Beliefs · `HSK_FaithBalance` | [Отключение сезонного баланса веры](changes/archive/2026-12-31-disable-seasonal-faith/proposal.md) |

### Сценарии, исследования и экипировка

| Спецификация | Состояние | Исходное изменение |
|---|---|---|
| [Сценарии «Раскол» и «Последний рубеж»](specs/last-stand/spec.md) | Включён | [Сценарии и стартовые знания](changes/archive/2026-12-31-add-tribal-campaign/proposal.md) |
| [Развитие технологий и перенос состояния](specs/research-progression/spec.md) | Включён 01.01.2027 · `HSK_ResearchProgression` | [План изменения](changes/archive/2027-01-01-rework-research-progression/proposal.md) · [Стоимость путей](../Classic/Ideology/Analysis/ResearchIntegration/Costs.md) |
| [Развитие оружия и боеприпасов CE](specs/ammunition-progression/spec.md) | Включён 01.01.2027 · `HSK_ResearchProgression` | [Испытания](../Classic/Ideology/IntegrationTests/ResearchCombat/README.md) |
| [Исследования «Раскола» и подсказки древа](specs/research-ui/spec.md) | Включён · `HSK_ResearchUI` | [Сценарии и стартовые знания](changes/archive/2026-12-31-add-tribal-campaign/proposal.md) · [Условия изготовления](../Classic/Ideology/Analysis/ResearchIntegration/README.md) |
| [Технологии и снаряжение раннего поселения](specs/tribal-unlocks/spec.md) | Включён · `HSK_TribalUnlocks` | [Ранние технологии и инструменты](changes/archive/2026-12-31-balance-early-crafting/proposal.md) |
| [Компоненты и металлургия](specs/component-balance/spec.md) | Включён 01.01.2027 · `HSK_ComponentBalance` | [Производство и баланс](changes/archive/2027-01-01-balance-basic-components/proposal.md) · [Проверка и откат](changes/archive/2027-01-01-balance-basic-components/checks.md) |
| [Примитивные инструменты](specs/primitive-tools/spec.md) | Включён · `HSK_PrimitiveTools` | [Ранние технологии и инструменты](changes/archive/2026-12-31-balance-early-crafting/proposal.md) |
| [Стоимость и технология обычного ножа](specs/knife-balance/spec.md) | Включён · `HSK_KnifeBalance` | [Ранние технологии и инструменты](changes/archive/2026-12-31-balance-early-crafting/proposal.md) |
| [Подбор рабочих инструментов по профессиям](specs/tool-policies/spec.md) | Включён · `HSK_ToolPolicies` | [Профессиональные наборы](changes/archive/2026-12-31-automate-work-tools/proposal.md) |
| [Приоритеты одежды по характеристикам](specs/outfitted/spec.md) | Включён · `HSK_Outfitted` | [Приоритеты гардероба](changes/archive/2026-12-31-prioritize-outfits/proposal.md) |
| [Обучение и потеря опыта](specs/mad-skills/spec.md) | Включён | [Настройка опыта](changes/archive/2026-12-31-port-mad-skills/proposal.md) |
| [Детские кровати](specs/cribs/spec.md) | Включён · `HSK_Cribs` | [Детские спальные места и одежда](changes/archive/2026-12-31-align-child-items/proposal.md) |
| [Исследования детской одежды](specs/child-apparel/spec.md) | Включён · `HSK_ChildApparel` | [Детские спальные места и одежда](changes/archive/2026-12-31-align-child-items/proposal.md) |
| [Ткань для ранней одежды](specs/recipe-adjustments/spec.md) | Включён · `HSK_RecipeAdjustments` | [Ранний пошив](changes/archive/2027-01-01-extend-hsk-storage-clothing-and-events/proposal.md) |

### Производство, еда и грибоводство

| Спецификация | Состояние на 31.12.2026 | Исходное изменение |
|---|---|---|
| [Доиндустриальные технологии и металлургия Vile](specs/vile-pair/spec.md) | Оба мода включены | [Металлургия и стрелковое оружие](changes/archive/2026-12-31-integrate-preindustrial-crafting/proposal.md) |
| [Стол лучника](specs/bowyer/spec.md) | Включён · `HSK_Bowyer` | [Металлургия и стрелковое оружие](changes/archive/2026-12-31-integrate-preindustrial-crafting/proposal.md) |
| [Распределение рецептов по мастерским](specs/workshop-roles/spec.md) | Включён · `HSK_WorkshopRoles` | [Назначение станков и перенос оборудования](changes/archive/2026-12-31-organize-workshops/proposal.md) · [Допуски к производству](../Classic/Ideology/Analysis/ResearchIntegration/Tables/README.md) |
| [Перенос заказов в гараж](specs/garage/spec.md) | Включён · `HSK_Garage` | [Назначение станков и перенос оборудования](changes/archive/2026-12-31-organize-workshops/proposal.md) |
| [Допустимые ингредиенты заказов](specs/ingredient-roles/spec.md) | Включён · `HSK_IngredientRoles` | [Резервы и перевозка материалов](changes/archive/2026-12-31-reserve-and-route-materials/proposal.md) |
| [Открытый очаг для готовки](specs/hearth/spec.md) | Включён · `HSK_Hearth` | [Очаг и травяной чай](changes/archive/2026-12-31-enable-early-cooking/proposal.md) |
| [Травяной чай](specs/herbal-tea/spec.md) | Включён · `HSK_HerbalTea` | [Очаг и травяной чай](changes/archive/2026-12-31-enable-early-cooking/proposal.md) |
| [Грибные грядки](specs/fungal-beds/spec.md) | Включён · `HSK_FungalBeds` | [Грибные грядки и стойки](changes/archive/2026-12-31-add-fungal-growing/proposal.md) |
| [Фунгопонные стойки](specs/fungoponics/spec.md) | Включён · `HSK_Fungoponics` | [Грибные грядки и стойки](changes/archive/2026-12-31-add-fungal-growing/proposal.md) |
| [Значки грибных культур](specs/fungus-icons/spec.md) | Включён · `HSK_FungusIcons` | [Грибные грядки и стойки](changes/archive/2026-12-31-add-fungal-growing/proposal.md) |
| [Перенос электрического крематория](specs/movable-crematorium/spec.md) | Включён · `HSK_MovableCrematorium` | [Назначение станков и перенос оборудования](changes/archive/2026-12-31-organize-workshops/proposal.md) |
| [Перенос переработчика биотоплива](specs/movable-refinery/spec.md) | Включён · `HSK_MovableRefinery` | [Назначение станков и перенос оборудования](changes/archive/2026-12-31-organize-workshops/proposal.md) |

### Склад, логистика и энергетика

| Спецификация | Состояние на 31.12.2026 | Исходное изменение |
|---|---|---|
| [Склады в производственных заказах](specs/bill-storage/spec.md) | Включён · `HSK_BillStorage` | [Именованные склады и их вид](changes/archive/2026-12-31-refine-storage-targets/proposal.md) |
| [Вид и стоимость складов](specs/compact-storage/spec.md) | Включён · `HSK_CompactStorage` | [Именованные склады и их вид](changes/archive/2026-12-31-refine-storage-targets/proposal.md) |
| [Встроенные хранилища](specs/additional-storage/spec.md) | Включён · `HSK_AdditionalStorage` | [Двусторонний доступ](changes/archive/2027-01-01-extend-hsk-storage-clothing-and-events/proposal.md) · [Монтаж на готовой стене](changes/archive/2027-01-01-mount-storage-on-existing-walls/proposal.md) · [Дверцы на двух сторонах стены](changes/archive/2027-01-01-show-storage-doors-on-wall-faces/proposal.md) |
| [Резерв ингредиентов для заказов](specs/ingredient-reserve/spec.md) | Включён · `HSK_IngredientReserve` | [Резервы и перевозка материалов](changes/archive/2026-12-31-reserve-and-route-materials/proposal.md) |
| [Складская логистика](specs/logistics/spec.md) | Включён после локальных модов | [Резервы и перевозка материалов](changes/archive/2026-12-31-reserve-and-route-materials/proposal.md) |
| [Крыши и солнечная энергия Stratum](specs/stratum/spec.md) | Включён · `HSK_Stratum` | [Крыши и резервное питание](changes/archive/2026-12-31-balance-roofs-and-power/proposal.md) |
| [Индикатор резервного генератора](specs/backup-status/spec.md) | Включён · `HSK_BackupStatus` | [Крыши и резервное питание](changes/archive/2026-12-31-balance-roofs-and-power/proposal.md) |

### Карты, события и противники

| Спецификация | Состояние на 31.12.2026 | Исходное изменение |
|---|---|---|
| [Чистые карты](specs/clean-maps/spec.md) | Включён · `HSK_CleanMaps` | [Удаление фонового мусора](changes/archive/2026-12-31-clean-map-background/proposal.md) |
| [Корабельные обломки по сценарию](specs/scenario-wrecks/spec.md) | Включён · `HSK_ScenarioWrecks` | [Корабельные обломки по сценарию](changes/archive/2026-12-31-restrict-wrecks-to-scenarios/proposal.md) |
| [«Нечто» в запечатанной капсуле](specs/sealed-wreck/spec.md) | Включён, новые падения запрещены · `HSK_SealedWreck` | [Закрытая капсула с «Нечто»](changes/archive/2026-12-31-seal-mysterious-cargo/proposal.md) |
| [Отображение залежей руды](specs/ore-faces/spec.md) | Включён · `HSK_OreFaces` | [Видимость залежей](changes/archive/2026-12-31-adjust-ore-appearance/proposal.md) |
| [Древние города и подземные этажи](specs/urban/spec.md) | Включён · `HSK_Urban` | [Аванпосты и древние города](changes/archive/2026-12-31-adapt-outposts-and-cities/proposal.md) |
| [Защита и снабжение аванпостов](specs/outpost-rules/spec.md) | Включён · `HSK_OutpostRules` | [Аванпосты и древние города](changes/archive/2026-12-31-adapt-outposts-and-cities/proposal.md) |
| [Транспорт ХСК и Combat Extended](specs/vehicles-ce/spec.md) | Включено | [Транспорт и Combat Extended](changes/archive/2026-12-31-integrate-vehicles-ce/proposal.md) |
| [Тактический ИИ рейдов](specs/tactical-ai/spec.md) | Включён | [Тактический ИИ и расчёт крупных боёв](changes/archive/2026-12-31-integrate-tactical-raids/proposal.md) |
| [Производительность крупных рейдов](specs/raid-performance/spec.md) | Включён · `HSK_RaidPerformance` | [Тактический ИИ и расчёт крупных боёв](changes/archive/2026-12-31-integrate-tactical-raids/proposal.md) |
| [Групповая охота при загрузке мира](specs/party-hunt/spec.md) | Включён · `HSK_PartyHunt` | [Легендарные животные и охота](changes/archive/2026-12-31-add-legendary-animals/proposal.md) |
| [Баргест, Кирин и Феникс](specs/legends/spec.md) | Включён · `HSK_Legends` | [Легендарные животные и охота](changes/archive/2026-12-31-add-legendary-animals/proposal.md) |
| [Адаптация Simple Ogre Race Continued](specs/ogre-bridge/spec.md) | Включена · `Ogre17` и `HSK_OgreBridge` | [Результаты](../Classic/Ideology/HAR/Verification.md) |
| [Расширение рас HAR](specs/har-pack/spec.md) | Включено · четыре расы и три модуля совместимости | [Поставка](../Classic/Ideology/HAR/README.md) |
| [Адаптация NewRatkinPlus](specs/ratkin-bridge/spec.md) | Включена · `Ratkin17` и `HSK_RatkinBridge` | [Решения](changes/archive/2026-12-31-integrate-ratkin-17/proposal.md) и [установка](../Classic/Ideology/HSK_RatkinBridge/Activation.md) |
| [Боевые касты роя](specs/insectoid-swarm/spec.md) | Отдельный пакет, не установлен | [Отдельные пакеты огров и роя](changes/archive/2026-12-31-prepare-optional-races/proposal.md) |

### Интерфейс и графика

| Спецификация | Состояние на 31.12.2026 | Исходное изменение |
|---|---|---|
| [Миникарта и видимость планов](specs/startup-minimap/spec.md) | Включён · `HSK_StartupMinimap` | [Панели и управление колонией](changes/archive/2026-12-31-improve-colony-controls/proposal.md) |
| [Приказы, диапазоны и окна колонии](specs/colony-ui/spec.md) | Включён · `HSK_ColonyUI` и [Achtung!](../Classic/Ideology/Achtung/README.md) | [Панели и управление колонией](changes/archive/2026-12-31-improve-colony-controls/proposal.md) |
| [Решения по событиям](specs/event-decisions/spec.md) | Включён · `HSK_Events` | [Срочные и отложенные решения](changes/archive/2026-12-31-add-hsk-events/proposal.md) · [Иллюстрации для заданий и сообщений](changes/archive/2027-01-01-extend-hsk-storage-clothing-and-events/proposal.md) |
| [Стоимость колонии и запас еды](specs/colony-stats/spec.md) | Включён · `HSK_ColonyStats` | [Панели и управление колонией](changes/archive/2026-12-31-improve-colony-controls/proposal.md) |
| [Оформление предметов Ideology](specs/ideo-styles/spec.md) | Включён · `HSK_IdeoStyles` | [Оформление Ideology](changes/archive/2026-12-31-style-ideology/proposal.md) |
| [Технологии и производство Ideology](specs/ideology-balance/spec.md) | Включён · `HSK_IdeologyBalance` | [Баланс Ideology](changes/archive/2026-12-31-balance-ideology-progression/proposal.md) |
| [Оформление Royalty](specs/royalty-styles/spec.md) | Включён · `HSK_RoyaltyStyles` | [Оформление Royalty](changes/archive/2026-12-31-style-royalty/proposal.md) |
| [Оформление Biotech](specs/biotech-styles/spec.md) | Включён · `HSK_BiotechStyles` | [Оформление Biotech](changes/archive/2026-12-31-style-biotech/proposal.md) |
| [Технологии и производство Anomaly](specs/anomaly-balance/spec.md) | Включён · `HSK_AnomalyBalance` | [Интеграция Anomaly](changes/archive/2026-12-31-integrate-anomaly/proposal.md) |
| [Оформление Anomaly](specs/anomaly-styles/spec.md) | Включён · `HSK_AnomalyStyles` | [Интеграция Anomaly](changes/archive/2026-12-31-integrate-anomaly/proposal.md) |
