# Hardcore SK · Память проекта

Порядок модов и пути сверены 1 января 2027 года после установки обновления исследований. Сведения о ранних изменениях относятся к состоянию на 27 декабря. Перед продолжением проверьте действующие файлы.

## Какой сборкой пользуемся

Пользователь просил держать одну игровую папку с «Идеологией» и русификацией. Обновляй её точечно. Отдельные копии нужны для испытаний. Старые пути `HSK-Classic-1.7` и `HSK-Ideology-1.7` в ранних отчётах относятся к периоду до объединения.

| Что проверить | Где смотреть |
|---|---|
| Исходники | `G:\MyPrograms\Hardcore-SK`, ветка `development`, база `23cd8187f5` с местными изменениями |
| Игра | `G:\Games\HSK\Start-HSK.cmd`, RimWorld 1.7.5041 rev1065 по `Version.txt` |
| Данные игрока | `IdeologyData/Config` и `IdeologyData/Saves` внутри игры. При запуске из `IdeologyDefaults` копируются только отсутствующие файлы |
| Порядок загрузки | В IdeologyData включены 257 пакетов, в IdeologyDefaults — 253. Активны Core, Royalty, Ideology, Biotech и Anomaly. Четыре музыкальных пакета есть только у игрока. Состав сверяй по `activeMods`. В `knownExpansions` есть и отключённые DLC. Базовый [профиль проекта](Classic/Ideology/ModsConfig.xml) отличается |
| Испытания и откат | Рабочие стенды в `G:\MyPrograms\HSK-Integration17`, резервные копии в `G:\Games\HSK-Classic-Backups\Updates` |

Между `hsk.custom.integration17` и `hsk.logistics` расположены 52 [локальных мода](Classic/Ideology/LocalModules/README.md). Последние два в этом блоке — ComponentBalance и ResearchProgression. В конце списка остаётся Ratkin Bridge. При изменении состава сверяй и рабочий список, и шаблон `IdeologyDefaults`. Старые отчёты и `Analysis/Balance/ActiveMods.xml` отражают состав на момент отдельных проверок.

## Исследования и сохранения от 01.01.2027

Установлены [развитие технологий](Classic/Ideology/HSK_ResearchProgression/README.md), обновлённые подсказки и русские названия. На полном составе 601 проект и 904 прямых связи. Первой робототехникой владеет Core SK. Остальные девять проектов принадлежат Androids и без него отсутствуют. Отдельного скрытия в дереве нет. [Стоимость веток](Classic/Ideology/Analysis/ResearchIntegration/Costs.md) · [Мастерские](Classic/Ideology/Analysis/ResearchIntegration/Tables/README.md) · [Сочетания DLC](Classic/Ideology/Analysis/ResearchIntegration/Matrix/README.md) · [Установка и откат](Classic/Ideology/Analysis/ResearchIntegration/Installation.md).

В старой колонии недостающие предки электричества не выдаются автоматически. Заказы с недостающими условиями ожидают. Сохраняй исходную копию мира, особенно при ранее отключённом Androids. В [контрольной промышленной партии](Classic/Ideology/Analysis/ResearchIntegration/Saves.md) игра случайно заменяла отсутствующие биографии и теряла термоповязку уже до обновления исследований.

## Что сделали и где искать детали

| Область | Решения и материалы |
|---|---|
| Основа | Подготовили [Classic без DLC](Classic/README.md), профиль с Ideology, преднастройки и русификацию. В [HSK Last Stand](Mods/HSK%20Last%20Stand/README.md) добавили «Последний рубеж» и «Седьмую миску» с готовыми персонажами и снаряжением. Сохранили стандартные сценарии. |
| Обновления | Проверили 191 мод, в первом проходе обновили 53. Исправили прогрессию гигиены, массу и переноску отходов, операции андроидов. См. [обновление](UPDATE-1.7.md), [обзор модов](REVIEW-1.7.md) и [игровые проверки](PLAYTEST-1.7.md). |
| Расы и вера | В текущей установке HAR работает с Biotech. Отношение к рабству, каннибализму и межрасовым связям зависит от расы и убеждений конкретной пешки. [HMC Beliefs и «Баланс веры»](Classic/Ideology/LocalModules/FaithStorage.md) отключены в обоих профилях. Ideology и Ideology Virtues активны. Идеи из `TestLogs/Ideology-Guide-1.7.5041/Предложения.md` в папке игры требуют отдельного решения. |
| Баланс | [Аудит рас, складов и технологий](Classic/Ideology/Analysis/Balance/README.md) и [справочник станков и рецептов](Classic/Ideology/Analysis/Balance/Workshop.html) помогают проверить назначение производства. Добавили стол лучника, режим очага «Только для готовки», грибной субстрат. Пересмотрели [крыши и солнечные панели Stratum](Classic/Ideology/HSK_Stratum/Stratum.md). |
| Интеграции | Подключили [Tactical AI, аванпосты, транспорт с CE и Ancient Urban Ruins HSK](HSK_INTEGRATION_REPORT.md). **Руины оставили** по последнему решению пользователя. Строительство этажей перенесли на поздние исследования, [переработали добычу, задания и лифты, исправили статус резервного питания](Classic/Ideology/Analysis/GridRuins/README.md). Проводили [замеры крупных рейдов](Classic/Ideology/HSK_RaidPerformance/RaidPerformance.md). |
| Склады | Пользователь сортирует ресурсы по именованным ящикам. При проверке различай место подсчёта запасов, место доставки и группу. Переименование одного ящика сохраняет его привязки и не создаёт группу. Резерв ингредиентов включается у конкретного задания. [HSK Logistics](Classic/Ideology/HSK_Logistics/README.md) управляет пополнением, уплотнением и статистикой. Проверяй вместе с Kebab Limits, Adaptive Storage и Pick Up And Haul. |
| Навыки и интерфейс | [Адаптация Mad Skills](Classic/Ideology/MadSkills/README.md) сохраняет дневные лимиты HSK. Потеря опыта по умолчанию отключена. Исправляли [интерфейс колонии](Classic/Ideology/HSK_ColonyUI/ColonyUI.md), [перевод предметов и дерево исследований](Classic/Ideology/Analysis/UrbanAudit/README.md), [русские имена и падежи](Classic/Ideology/Analysis/RussianNames.md). |

## Совместимость с сохранениями

- Skynet и терминаторов убрали из профиля Ideology по просьбе пользователя. Служебная схема тела нужна `Core_SK.dll`. Сохраняй `HSKLoadOrder.dll`. Игра читает из `HSK_Custom_Compatibility/Source/` таблицы `JobKeys.tsv`, `RetiredKeys.tsv` и другие данные совместимости. Словарь `RussianPersonalNames.tsv` находится в `HSK_RussianNames/Source/`. При смене состава сверяй короткие идентификаторы предметов и покрытий, ключи ThinkTree, старые заказы и склады.
- На копиях «Серой Лиги» проверяли загрузку с текущим списком модов и повторное сохранение в другой слот. Список из старого сейва может вернуть Skynet. Русские имена и тексты заданий записываются при сохранении. Для отката нужна исходная копия.
- Перенос миров с живыми терминаторами, полный маршрут каравана с транспортом и длительное прохождение всей нынешней сборки остаются непроверенными.

## Проверки и ограничения

- На момент сверки `python -B Classic/build.py` проходит. Валидатор `python -B Classic/build.py --ideology` ожидает исключённый `skyarkhangel.skynet`. Из-за этого 3 из 12 тестов завершаются ошибкой, блокируется и `Classic/update.py`. При исправлении учти исключение Skynet именно для Ideology. В полном профиле и Classic без DLC мод остался.
- `Classic/update.py` рассчитан на пути `Mods/…`. Локальные модули из `Classic/Ideology/` собираются отдельно. Например, `& .\Classic\Ideology\HSK_Logistics\Source\Build.ps1 -GamePath 'G:\Games\HSK' -CheckOnly` проверяет компиляцию без записи DLL. У [общего компилятора](Classic/Ideology/LocalModules/Build.ps1) есть выборочные ключи, например `-FungalBedsOnly`. Собранные DLL остаются в каталоге мода в репозитории. Сохраняй структуру [LoadFolders.xml](Classic/Ideology/HSK_Custom_Compatibility/LoadFolders.xml) при переносе в игру.
- Проверяй `git status --short --untracked-files=all -- <путь>` и `git check-ignore -v <путь>`. В частности, правило `Source/` скрывает исходники Mad Skills. Диагностические моды из `*Tests` и `RaidBench` оставляй на стенде.
- При смене состава архива или поддерживаемых версий проверь `python update_gitattribute.py` в отдельной копии и изучи `git diff -- .gitattributes`. Скрипт читает устаревшую 1.6 из `version_hsk.txt`. Сверяй целевую версию с [манифестом](hsk_manifest.xml), чтобы избежать лишних исключений.
