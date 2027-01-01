# Интеграция HSK 1.7 с Ideology

Проверка 24 декабря 2026 года. Игровая папка `G:\Games\HSK`, запуск через `Start-HSK.cmd`. Установлено 176 модов плюс базовая игра и Ideology. Основные сохранения не использовались.

## Решение для игрока

* Для новой кампании доступны Tactical AI, аванпосты, транспорт и городские руины. Другие DLC не требуются. Предпочтителен новый мир. Для старого мира сначала сделайте отдельное сохранение и не перезаписывайте исходный файл.
* Для основания аванпоста отделите пеший караван от транспорта. Подготовьте материалы и специалистов. Рецепт материалов открывает `Construction_B2`. Шахта отдаёт руду, буровая — сырую нефть в бочках. Доставка идёт с вьючными животными. Для артиллерии заранее доставьте 81-мм фугасные мины на склад аванпоста.
* В случае нападения откройте карту аванпоста. После боя заберите нужное в инвентарь, выведите транспорт и выберите «Завершить оборону» на карте мира. Брошенные на земле вещи пропадут. Работники на время обороны перестают производить ресурсы.
* По улицам проезжает наземная техника. Перед лестницей оставьте машину на поверхности. Испытана пересадка пешки между картами. Механики перемещения техники по лестницам в этой интеграции нет.

## Версии и состав

RimWorld `1.7.5041 rev1065`, HSK `development` на `23cd8187f5b1b81e3e0c9001b5eb2275c17d5b1f` с ранее внесёнными локальными изменениями. Сборка Core_SK.dll имеет версию 1.7.1215.5. В метаданных CE указано 16.7.0.0, у реальной CombatExtended.dll версия 15.6.3.1 и SHA-256 `0ac46956f6406892588614e6f2bd95d8da6fef4544fa8d52505e66ab5a224dbd`. DLL CE совпала с рабочим деревом. Версия игры, ветка, системные настройки и сторонние DLC не менялись.

* [HSK Tactical AI и HSK Outposts](https://github.com/MikeMyMan/Sonsalt-HSK-Mods/tree/854918178de4ca5a0580d8a1a15d0539f3f80775) · `854918178de4ca5a0580d8a1a15d0539f3f80775`
* [Vanilla Expanded Framework с Outposts.dll](https://github.com/Vanilla-Expanded/VanillaExpandedFramework/tree/2251da06f36eadd7177f02585458dd280cb0c8d6) · `2251da06f36eadd7177f02585458dd280cb0c8d6`
* [VanillaOutpostsExpanded](https://github.com/Vanilla-Expanded/VanillaOutpostsExpanded/tree/2b4d6869398719fd071f1e6186473b3433dd95b1) · `2b4d6869398719fd071f1e6186473b3433dd95b1`
* [Vehicle Framework 1.7.2537 rev31438](https://github.com/SmashPhil/Vehicle-Framework/tree/026420b564328bf25106b96cb9427330319158b5) · `026420b564328bf25106b96cb9427330319158b5`
* [VanillaVehiclesExpanded](https://github.com/Vanilla-Expanded/VanillaVehiclesExpanded/tree/66452f358f511943be720d652ab42043dbb99f73) · `66452f358f511943be720d652ab42043dbb99f73`
* [Vehicles CE Overhaul 1.3.0 и HSK Vehicles Bridge 1.1.1](https://github.com/Blakil/HSK-Vehicles-Bridge/tree/5bdde6fe7e54d553b15fb9eff34f24f836d420c3) · `5bdde6fe7e54d553b15fb9eff34f24f836d420c3`
* [Только HSK-AncientUrbanRuins](https://github.com/carbineact1on/HSK-Ancient-Collection/tree/a5fc3556f6b069a436c54b8d6d3bce7a9be60d7b) · `a5fc3556f6b069a436c54b8d6d3bce7a9be60d7b`
* [Vanilla Russian Expanded](https://github.com/OneCodeUnit/VanillaRussianExpanded/tree/99cf808fcc03048067636caabb058d4b2a9fbd2f) · `99cf808fcc03048067636caabb058d4b2a9fbd2f`

Код получен из GitHub по SSH. Ревизии пяти уже установленных модулей транспорта и VEF проверены по предыдущему манифесту. Их файлы сохранены. Для VEF, VVE, моста и ветки release/1.7 VF сверены головные ревизии. Для русификации использован проверенный пакет 99cf808. Обновление eed1abf не меняло проверенные папки перевода. У городов исходник C# в репозитории отсутствует. Для проверки использован разбор локальных DLL, включая фактический код VF, CE, VOE и сборок игры.

До расширения в игровой папке находился 171 мод, все активны. Проверены 192 каталога репозитория (40 вне исходного профиля), 185 в Steam (35 вне профиля), 0 локальных модов Workshop. Исходная инвентаризация с идентификаторами и хешами About.xml хранится в `G:\Games\HSK-Classic-Backups\Updates\20261224-Integration/inventory.json`. Никаких модов из Steam в рабочую папку не копировали. Оригинальный `XMB.AncientUrbanrUins.MO`, CAI и Raid Tactics отсутствуют.

В текущий профиль и его шаблон добавлены только пять записей в конце. № 9 Vehicle Framework предшествует № 11 Combat Extended, VEF стоит на позиции 10. № 165–167 идут VVE, Vehicles CE Overhaul и HSK Vehicles Bridge. Tactical AI находится после Smarter Raid AI и Enemy Self Preservation. Полная последовательность приведена в конце. Четыре старые декларации зависимостей указывают на более поздние позиции. Это Assorted Tweaks → WorkTab, Core SK → Quarry и Minerals → BWM, Survival Tools Lite. Все они присутствуют. Старый порядок сохранён. Новых нарушений порядка зависимостей нет.

## Исправления и ограничения баланса

Код и документация в `Classic/Ideology/HSK_Custom_Compatibility` и `Mods/HSK_Custom_Compatibility` в игре. Изменения сторонних файлов ограничены локальным подключением каталога 1.6 и ветви CE для руин и отметкой проверенной версии 1.7. Номер сам по себе не решал несовместимость. Обязательны все исправления ниже.

### Рейды

* Тактический мод включил 82 класса Harmony без пропусков. Все 49 обращений к CE разрешились. Общие с pogo.ai методы — `JobGiver_AIBreaching.TryGiveJob` и `LordToil_AssaultColonyBreaching.UpdateAllDuties`. Общие с CE точки включают Verb, осады и подавление. VOE и CE обрабатывают `IncidentWorker_RaidEnemy.TryExecuteWorker`. Исходные моды сохранены.
* В журналах есть планирование и продолжение штурма после загрузки. У автора предусмотрены разведка, прорывы, обходы, фланги, организованный отход, память и защита баз. Отдельно воспроизвести все ветви решений, накопление опыта фракции и осаду чужого поселения не удалось. На открытой контрольной карте выбран обычный подход.

### Аванпосты

* Сохранены 12 базовых типов VOE с затратами Sonsalt. Материалы требуют в том числе 10 примитивных компонентов на партию из 50 комплектов, а также древесину, камень и металл. Научный лагерь требует комплектов лаборатории и энергоснабжения, артиллерия — снаряжения `Artillery_C2`. Шахта не выдаёт промышленные компоненты. Серебро, золото и уран в HSK являются рудой.
* Бурение требует `Oil_Industry_C2`, вместо химтоплива выдаёт `OilBarrel` с коэффициентом 3 на навык. Для торговли коэффициент серебра снижен с 15 до 5. Вместо случайной награды за 750–2000 сборщики получают железную, медную или оловянную руду либо уголь, максимум 45 единиц за цикл. Учитываются работники и строительство.
* VOE хранит сведения о рейде, но в испытанных DLL нет законченного боя гарнизона на отдельной карте. Добавлено происшествие `HSKRemoteAttack` категории ThreatBig с весом 0,9 и паузой 16 дней. Нужны два свободных работника и доступный противник. Бой проходит на временной карте 120×120 со штатным рейдом. Сила ограничена 55% очков события, минимумом 200 и потолком 120 + 125 на работника. Гарнизон хранится только на одной карте. Вторая параллельная оборона не создаётся. Карта отображает местность, постоянной застройки аванпоста на ней нет.
* Родная артиллерия VOE вызывала ванильный снаряд без расхода боеприпасов. Теперь расчёт тратит по одной фугасной мине на способного бойца. Работают мировые снаряды и траектории CE, разброс зависит от навыков, радиус 10 клеток мира. Перезарядка по умолчанию 60 000 тактов.
* VEF вызывает отсутствующий в VF 1.7 RemoveAllPawns. Добавлена проверка создания лагеря и перевода бойцов из автокаравана, машины и их пассажиры не становятся рабочими. См. [VEF #57](https://github.com/Vanilla-Expanded/VanillaExpandedFramework/issues/57) и [VOE #1](https://github.com/Vanilla-Expanded/VanillaOutpostsExpanded/issues/1). Полный естественный цикл работы буровой остаётся непроверенным.

### Транспорт и руины

* В этой HSK адаптацию столкновений и боеприпасов выполняет Vehicles CE Overhaul. Штатный VehiclesCompat CE не загружается. Обнаружено 23 машины VVE, для 17 турелей разрешились наборы боеприпасов. Оставлены исследования, ремонт и комплектующие моста. Например, «Бульдог» требует дизельный двигатель, трансмиссию, гусеничные шасси, тяжёлую и лёгкую броню, сплав и другие материалы. Множитель стоимости интегрированных машин в рейде равен 1, неадаптированных — 6. Племена исключены из списка моторизованных фракций.
* При загрузке движущегося вражеского транспорта преждевременно запрашивались отношения фракций и свойства брони. Два исходных расчёта VF перенесены на завершение загрузки. Убрано повторное назначение той же фракции при постройке. Если под машиной нет подходящей области маршрута, VF использует существующий поиск по восьми соседям. Это устраняет передачу пустой области в очередь. См. [VF #401](https://github.com/SmashPhil/Vehicle-Framework/issues/401) и [VF #403](https://github.com/SmashPhil/Vehicle-Framework/issues/403). Причины всех сторонних сообщений не установлены.
* В руинах было 23 ошибки старта. Парные замены магазина и пули ограничены оружием AM. Для 9×39 применён 7,62×39 FMJ, для .338 и 7,62×54R — 7,62×51 AP, для 9×18 — 9×19 FMJ, для 5,7×28 — 9×19 AP. Это игровые аналоги для доступных боеприпасов HSK. В добыче используются M79, LAW, бронежилет, противогаз и респиратор HSK. Нижняя граница бюджета оружия бродяги поднята с 60 до 105. F9 оставлена истории, расписание этажей доступно через интерфейс. У двух входов исправлена дробная целочисленная стоимость пути.
* Сохранён авторский режим добычи оружия и брони в экспедициях. Вычислительный центр перестал выдавать генераторы торнадо, техноядра и другие ценные предметы. За 900 000 тактов он даёт зацепку для экспедиции. Высокотехнологичные постройки используют стальные слитки, электронику, механизмы и исследования. Не проводилась статистическая оценка распределения ценностей по всем вариантам городов.

## Проверки

Временный мод Dev Mode использовался только в лаборатории. Тестовые папки, отчёты `proof.txt`, выгрузки `trees.txt`, `hashes.txt` и журналы движка `Run.txt` сохранены в `G:\MyPrograms\HSK-Integration17`. Для этой сборки Waylith журнал перенаправлялся из stdout, обычный пользовательский Player.log не использовался для опытов. Исходники проверок в `Classic/Ideology/IntegrationTests`. Лабораторный мод исключён из игровых профилей.

| Сценарий | Результат |
|---|---|
| 1. Загрузка | 282 XML прошли парсер. В совместном прогоне 7 666 XML-операций, 0 сбоев. Дубликатов активных packageId и ошибок повторных определений или пропавших ссылок нет. |
| 2. Мир и колония | Новые миры и карты 175×175 в baseline, city3 и combined2. Инициализация и повторное чтение с диска прошли. |
| 3. Рейды | Проверены 700 и 3900 очков. В combined4 после второго нападения на карте 36 участников вражеской фракции, включая оставшихся после первого. |
| 4. Шахта | Четыре работника, навыки, выбор Iron, принудительное завершение цикла, PackAnimal, сохранение и загрузка. Проверен вызов доставки. Полный путь вьючного каравана до разгрузки не отслеживался. |
| 5. Оборона | В defense2 два вооружённых нападающих против четырёх работников. Бой записан и загружен, затем нападающие убраны через Dev Mode. Четыре защитника вернулись в аванпост. Реальная победа и поражение без вмешательства не проверены. |
| 6. Производство | Материалы помещены в каркас, вызван Frame.CompleteConstruction и создан «Бульдог». В mech3 моторка размещена на глубокой воде и создан «Москит» с модулем запуска. Плавание, взлёт и посадка не пройдены. |
| 7. Броня и рейды | Проверены вызовы модели урона CE с низким и высоким пробитием, повреждения компонентов и ранения экипажа. В mech3 из 14 000 запрошенных очков мост обработал 12 000. На карте 53 участника фракции, две Tango с экипажем. В replay1 обе двигались после повторной загрузки, 134 прежних предупреждения очереди не повторились. В mech3 две 81-мм мины списаны и прибыли. Без боеприпасов залпа нет. |
| 8. Караван | Через штатный CaravanHelper создан караван с Mule и водителем. Сохранение и возврат из файла прошли. Перевод автомобиля в шахту отклонён, водитель остался на месте. |
| 9. Руины | Через SiteMaker и GetOrGenerateMap открыта AM_Street_A. В combined4 на улице 47 пешек, 33 с оружием, 10 с CompAmmoUser. Сгенерирован бункер 50×50. Проверены ссылки порталов и перенос пешки с вызовами OnEntered в обе стороны. Переход через пользовательское меню и все макеты ТЦ не проверены. |
| 10. Техника в городе | Машина построена на поверхности руин. Отдан приказ движения, проверено изменение координат и бронепробитие. Доставка машины в руины через полный маршрут каравана не проверялась. |
| 11. Сериализация | В одном файле одновременно сохранились колония, аванпост в бою, улица, подземелье, транспорт и караван. Загрузка прошла, временная карта защиты удалена после боя. |
| 12. Журналы | В combined2–4, replay1 и final1 нет ERROR, FATAL или EXCEPTION. Контрольный игровой прогон `final1`. Игра из рабочей папки с отдельным каталогом данных прошла инициализацию без лабораторного мода. В журнале 0 ошибок. |

Журнал сохраняет прежние предупреждения Windows, Vulkan и установленных модов, в том числе служебные записи MapDebugLog о загрузке дополнительных карт. В одном новом мире генератор древних механоидов не нашёл подходящую клетку. В final1 аналогичная запись была у генератора пещерного мусора ScatterCaveDebris. Фильтры вывода ошибок не применялись. Промежуточные журналы включают намеренно воспроизведённые неисправности до исправлений.

### Производительность

Повторяемый стенд использует одну карту `113886,0`, зерно «индастриз», 100 тактов прогрева, 600 спокойных и по 300 после рейдов. Измерена скорость прямого вызова DoSingleTick без отрисовки между тактами. Значения не отражают скорость обычной игры.

| Условия | Спокойно, TPS | После 700 | После 3900 |
|---|---:|---:|---:|
| Исходная сборка | 996 | 840 | 445 |
| Совместный тест 1 | 913 | 1090 | 649 |
| Совместный тест 2 | 1113 | 1299 | 789 |
| Контрольный прогон | 992 | 1106 | 641 |

Первый прогон мог включать дополнительный прогрев и компиляцию. Число бойцов, состояние кешей и сборка мусора варьировались. Данных для вывода об ускорении нет. В combined4 при четырёх картах и двух боях отрезок из 145 тактов дал 233 TPS. После возврата гарнизона число карт уменьшилось с четырёх до трёх. В replay1 при продолжении моторизованного рейда измерено 551 TPS на 610 тактах. Короткие замеры управляемой памяти не доказывают отсутствия утечек. Длительное прохождение и нагрузка от десятков аванпостов не проверялись.

## Русский язык и сохранения

В совместимостном моде 1769 русских записей, в том числе 77 совпавших строк Vanilla Russian Expanded. Использованы авторские переводы, локальная модель и ручная редактура названий, предупреждений и настроек. Сохранены подстановки, английские файлы и технические идентификаторы. В игре русский язык загрузился с нулём ошибок инъекций. Качество каждого описания, встроенные строки DLL и все элементы экранов вручную не проверены.

При первом чтении старой тестовой карты изменились 62 коротких идентификатора, включая SolidOreTin, который стал интерпретироваться как Bullet_9AP. После исправления все 7 916 исходных пар имени и номера совпали. В расширенной базе 8 496 записей. Таблица из 6 125 соответствий восстанавливает ссылки на прежние узлы ThinkTree при загрузке исходного профиля. Учитываются имя дерева и класс действия. Чужие порядки модов этой миграцией не обслуживаются. Старую колонию пользователя не открывали. Обратная совместимость расширенных сохранений со старым набором модов не предполагается.

## Обновление и откат

1. Закройте игру. Скопируйте Config, Saves и изменяемые модули. Текущая резервная копия `G:\Games\HSK-Classic-Backups\Updates\20261224-Integration` включает оба прежних каталога Config, манифест, запускатор и Unified.xml. Личные сохранения в неё не копировались.
2. Зафиксированные версии и контрольные суммы установленных файлов находятся в `integration.json` в этой копии. Получайте исходники по SSH. Обновляйте по одному модулю. Из Sonsalt берите только два указанных каталога, из Ancient Collection только HSK-AncientUrbanRuins. Для текущей версии последнего подключения в LoadFolders.xml v1.7 повторяют v1.6, включая CE. Не ставьте Steam-оригинал поверх него.
3. Проверьте согласованность зависимостей и порядка, пересоберите локальный патч по README мода. После обновления VF или VCEO перепроверьте сигнатуры и IL. При изменении состава повторите сравнение идентификаторов и узлов. Проверьте новое поселение и отдельную копию контрольного сохранения. Храните предыдущую версию до завершения проверки.
4. Для возврата к исходному профилю запустите в PowerShell 7 `& 'G:\Games\HSK-Classic-Backups\Updates\20261224-Integration\Rollback.ps1'`. Сценарий проверяет хеши, восстанавливает оба ModsConfig.xml и перемещает новые каталоги в резервную папку, сохраняя изменённые настройки. При последующей ручной правке порядка скрипт остановится. Тогда отключите пять последних модулей через менеджер, сверяясь со старым профилем. Загружайте только сохранения, сделанные до расширения.

## Дополнительные модули

* [VOE Additional Outposts](https://github.com/MrHydralisk/VOE-Additional-Outposts/tree/a47975c2a6aed574a41c4b2a0d1c0b449db89fde) · `a47975c2a6aed574a41c4b2a0d1c0b449db89fde` оставлен вне игровой установки. Проверка plus1 выявила четыре сообщения об ошибках операций для образовательного центра и рыбалки и шесть ошибок перевода. Есть отдельные экономические источники лекарств, наркотиков и доходов. Для допуска нужен пересмотр производства и стоимости.
* [VVE Upgrades](https://github.com/Vanilla-Expanded/VanillaVehiclesExpanded-Upgrades/tree/844bef5b3a199b302e782e468dc7432c3b389628) · `844bef5b3a199b302e782e468dc7432c3b389628` рекомендую испытывать первым. Мост содержит условные патчи и цены Upgrades_VVE. Отдельно проверить стоимость модулей, доступность боеприпасов и суммирование брони. В текущий профиль не включён.
* [VVE Tier 3](https://github.com/Vanilla-Expanded/VanillaVehiclesExpanded-Tier3/tree/e9d6a547a2f75ba6c7aac05a35b9ad56297baafa) · `e9d6a547a2f75ba6c7aac05a35b9ad56297baafa` имеет отдельные ветви Tier3 и экономики. Оставить на позднюю игру после проверки исследований, цены двигателей, тяжёлого вооружения и ремонтопригодности. Для комбинации нужен также Upgrades_T3. Наличие патчей не заменяет игровые испытания.

## Контроль поставки

`git diff --check` прошёл. В изолированной копии метаданных выполнен `python update_gitattribute.py`. Старый version_hsk.txt указывает 1.6. Генератор предложил единственное постороннее изменение для HMC Vile’s Pre-Industrial. Исходный .gitattributes сохранён. Основные ModsConfig.xml в исходном репозитории описывают другой профиль раздачи. Порядок для этой установки обновлён в игровых IdeologyData и IdeologyDefaults. Журналы исходного и тестовых запусков, снимки идентификаторов и вспомогательные программы находятся вне игровой папки. Для отката проверены синтаксис сценария и совпадение исходных и новых хешей. На настоящей установке откат не запускался.

## Итоговый порядок

```
  1  brrainz.harmony
  2  ludeon.rimworld
  3  ludeon.rimworld.ideology
  4  ccl.patchoperation.highlander
  5  unlimitedhugs.hugslib
  6  unlimitedhugs.allowtool
  7  adaptive.storage.framework
  8  imranfish.xmlextensions
  9  smashphil.vehicleframework
 10  oskarpotocki.vanillafactionsexpanded.core
 11  ceteam.combatextended
 12  owlchemist.toggleableoverlays
 13  erdelf.humanoidalienraces
 14  sbz.neatstoragefridge
 15  colossalfossil.animalsarefuncontinued
 16  mlie.flickablestorage
 17  oblitus.mylittleplanet
 18  noquiem.coordread
 19  jamaicancastle.rf.fertilefields
 20  notfood.mendandrecycle
 21  solarweb.stratum
 22  skyarkhangel.rimthemeslite
 23  skyarkhangel.hsk
 24  skyarkhangel.hsk.core
 25  skyarkhangel.hsk.dlc
 26  hsk.inspiration
 27  battlemage64.peoplecanchange
 28  doug.conn
 29  chjees.androids
 30  dimonsever000.modindicator.specific
 31  multilangcolorfultraits.pirateby
 32  ogliss.thewhitecrayon.quarry
 33  dubwise.rimefeller
 34  dubwise.rimatomics
 35  nachotoast.rimatomicsplusplus
 36  zacharyfoster.minerals
 37  hsk.extensions.storage
 38  thelonetec.assortedtweaks
 39  arpomo6.hmc.biomes
 40  automatic.autolinks
 41  antaioz.modmedicinepatch
 42  fed1splay.pawntargetfix
 43  ghxx.techadvancing
 44  dubwise.dubsbadhygiene
 45  dubwise.dubsmintmenus
 46  dubwise.dubsmintminimap
 47  chippedchap.blueprinttotalstooltip
 48  void.charactereditor
 49  jaxe.bubbles
 50  falconne.bwm
 51  skyarkhangel.degradation
 52  skyarkhangel.survivaltoolslite
 53  unlimitedhugs.defensivepositions
 54  mersid.backuppowerupdated
 55  ratys.rtfuse
 56  ratys.rtsolarflareshield
 57  skyarkhangel.caa
 58  haplo.miscellaneous.trainingnotask
 59  haplo.miscellaneous.beesnhoney
 60  name.krypt.rimworld.rwlayout.alpha2
 61  mehni.numbers
 62  scherub.planningextended
 63  skyarkhangel.skynet
 64  nals.dynamicportraits
 65  nals.customportraits
 66  owlchemist.doorclearance
 67  avilmask.nonunopinata
 68  orion.hospitality
 69  moretraitslots.kv.rw
 70  owlchemist.moonlight
 71  xeonovadan.rimworldfavourites
 72  nimebeer.florareskin
 73  rooboid.paintings.ex
 74  owlchemist.scatteredflames
 75  qwerty19106.researchtreesk
 76  owlchemist.toggleablereadouts
 77  com.bymarcin.architecticons
 78  brrainz.cameraplus
 79  fluffy.followme
 80  amch.needbaroverflow
 81  avilmask.commonsense
 82  mehni.pickupandhaul
 83  likeafox.haulexplicitly
 84  dame.ignorance
 85  captainmuscles.categorizedbills
 86  avius.locks
 87  syrus.hmschoice
 88  sensiblebedownership.1trickpwnyta
 89  mlie.xndrenameeverything
 90  pirateby.vanillaoptimizations
 91  glucocorticoid.hskmoreinfo
 92  hmc.w.a.mr
 93  skyarkhangel.darkestnight
 94  sr.modrimworld.raidextension
 95  sr.modrimworld.factionalwarcontinued
 96  dimonsever000.events.specific
 97  dimonsever000.diseasesplus.specific
 98  dimonsever000.backstoriesplus.specific
 99  dimonsever000.elderhoodbackstory
100  dimonsever000.ideologyvirtues
101  dimonsever000.factioninterface.specific
102  dimonsever000.socialinterface.specific
103  pirateby.ce.extendedloadout
104  nonnonstop.resizearchitectinfo
105  nonnonstop.resizecharacterinfo
106  nonnonstop.resizefiltertab
107  skyarkhangel.asarirace
108  crashm.colorcodedmoodbar.11
109  sandy.rpgstyleinventory.avilmask.revamped
110  fluffy.worktab
111  zeracronius.dynamictradeinterface
112  telardo.dragselect
113  andromeda.usefulmarks
114  mlie.customprisonerinteractions
115  memegoddess.medicaltab
116  fluffy.animaltab
117  avilmask.animalcontrols
118  oblitus.animalslogic
119  aelanna.betterpyromania
120  alfie.betterrelationshipvaluecontinued
121  grimoireofalice.colonistsarenotzergling
122  mlie.cleaningpriority
123  andromeda.packablecontainers
124  revolus.whatsmissing
125  co.uk.epicguru.whatsthatmod
126  name.krypt.rimworld.moddiff
127  kopp.chooseyourmedicine
128  m00nl1ght.mappreview
129  m00nl1ght.geologicallandforms
130  alias.setupcamp
131  puremj.mjrimmods.whileyouarenearby
132  zal.wmbp
133  doug.nojobauthors
134  glucocorticoid.energytab
135  weilbyte.snapout
136  memegoddess.tdsbugfixes
137  memegoddess.tdfindlib
138  memegoddess.ctrlf
139  notfood.seedsplease
140  mlie.areaunlocker
141  glucocorticoid.timebombs
142  m00nl1ght.unofficialupdates.preparelanding
143  andromeda.niceplantsmenu
144  petetimessix.simplesidearms
145  maxzicode.dws.zitools
146  name.krypt.rimworld.unifiedxmlexport
147  pogo.ai
148  ninagoblin.nooneleftbehind
149  mlie.enemyselfpreservation
150  dra.stylechangeanytime
151  hsk.extendedresearchrequirements
152  savestoragesettings.kv.rw.fishtmp
153  hsk.module.mods
154  mlie.wikirim
155  jangodsoul.simplestorage
156  elldar.tweaks
157  linya.hskfoodtracker
158  linya.hskdiettracker
159  linya.hskfaith
160  linya.cequickloadout
161  linya.hskwealthdelta
162  linya.hskmorebalance.quests
163  linya.hskmorebalance.core
164  hmc.pacas.evenmorecontent
165  oskarpotocki.vanillavehiclesexpanded
166  blakil.vehiclesceoverhaul
167  blakil.hsk.vehiclesbridge
168  kebabebak.hsk.kebab.limits
169  taranchuk.performanceoptimizer
170  vr.missilegirl
171  linya.hsktpsbooster
172  kebabebak.hsk.kebab.tweaks
173  hskclassic.laststand
174  sonsalt.hsk.tacticalai
175  vanillaexpanded.outposts
176  sonsalt.hsk.outposts
177  carbineaction.ancienturbanruins.hsk
178  hsk.custom.integration17
```
