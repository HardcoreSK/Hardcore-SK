# Hardcore SK Classic • RimWorld 1.7

Для Classic достаточно базовой игры. Установленные дополнения можно оставить на диске. Начните новую колонию и держите сохранения с DLC отдельно.

## Постоянная установка с «Идеологией» и русификацией

Локальная игра находится в `G:\Games\HSK`. Ярлык **HSK** на рабочем столе открывает `Start-HSK.cmd`. Сохранения и настройки находятся в `IdeologyData`. Инструкции для [Ideology](Ideology/README.md) описывают игровой профиль.

Для точечных изменений используйте `python -B Classic/update.py` из корня репозитория. Перечислите только нужные файлы в `Mods`. Например, для проверки и установки перевода выполните по порядку

```powershell
python -B Classic/update.py Mods/Core_SK_ModsModule/Classic/Languages/Russian/Keyed/GeneratedRussian.xml
python -B Classic/update.py --apply Mods/Core_SK_ModsModule/Classic/Languages/Russian/Keyed/GeneratedRussian.xml
```

Первая команда покажет, какие файлы изменятся. Перед второй сверьте изменения с установленной версией мода. Она может отличаться от ветки разработки. Утилита фильтрует русский перевод для Ideology, сохраняет заменяемые файлы в соседней папке `HSK-Classic-Backups/Updates` и обновляет выбранные файлы в действующей игре. Список модов, настройки и сохранения остаются на месте. Новые тексты и определения загрузятся при следующем запуске.

Для проверки состава используйте `python -B Classic/build.py --ideology`. Параметр `--zip` нужен только для переносимого пакета. Вариант без DLC доступен в исходниках через `python -B Classic/build.py`.

## Раскол

Выберите **«Новое поселение» → «Раскол» → «Далее»**. Сценарий находится в основном списке рядом с «Последним рубежом». После выбора места появятся шесть соплеменников. Оставьте их на экране подготовки без случайной замены. Оружие уже в руках, инструменты и стрелы в инвентарях.

Бубен и Финика придут вместе с людьми. Пока Тай занят верблюдами, уберите под крышу пеммикан. Семена картофеля можно разделить между первым посевом и запасом на случай неурожая. Старт племенной, все сыты и здоровы. Дальше еда расходуется как обычно.

## Последний рубеж

Выберите **«Новое поселение» → «Последний рубеж» → «Далее»**. После выбора места высадки на экране подготовки появятся Беркут, Буран, Сова, Крот и Искра. Кнопка случайной генерации заменит выбранного бойца. Чтобы сохранить состав, оставьте пятерых на своих местах.

Оба сценария добавляет мод `HSK Custom Scenarios`. Оставьте его включённым при загрузке этих колоний. Остальные сценарии сохраняют свою обычную генерацию.

## Готовый ZIP для Windows

1. Подготовьте отдельную копию RimWorld 1.7 с пустой папкой `Mods`. Распакуйте архив Classic рядом с `RimWorld.exe`.
2. Откройте `Start-Classic.cmd`. Настройки и сохранения этой копии находятся в `ClassicData`. Обычный запуск через Steam использует основной профиль.
3. При обновлении сохраните резервную копию `ClassicData` и переместите старую папку `Mods` за пределы игры. Распакуйте обновление без замены своей папки `ClassicData`. Если устанавливаете сборку в новую папку, перенесите свои сохранения в `ClassicData/Saves`.

## Преднастройки HSK

При запуске `Start-Classic.cmd` копирует из `ClassicDefaults` в `ClassicData` только недостающие файлы. Там находятся преднастройки модов из `Config`, сочетания клавиш, настройки Character Editor и список модов Classic без DLC. Файлы для отсутствующих модов остаются неактивными. Ваши настройки и сохранения сохраняются.

Чтобы вернуть преднастройку одного мода, закройте игру и переместите его файл `Mod_*.xml` из `ClassicData/Config` в резервную папку. При следующем запуске игра получит исходную настройку HSK. Команда `Start-Classic.cmd --prepare-only` восстанавливает недостающие файлы без запуска игры.

## Установка из исходников

Используйте ветку `development`. Из корня репозитория выполните `python Classic/build.py --zip HSK-Classic-1.7.zip`, затем распакуйте архив по инструкции выше. Сборщик подбирает файлы русского перевода под состав Classic. Простое копирование общей папки `Mods` вернёт в игру переводы для отсутствующего контента.

В Linux и macOS передайте игре `-savedatafolder=/полный/путь/к/ClassicData`. Другой вариант для всех систем — установить файлы профиля в стандартную папку пользовательских данных после резервного копирования.

## Manual installation

Use the `development` branch with a separate RimWorld 1.7 installation. Extract the Classic ZIP beside the executable and run `Start-Classic.cmd` on Windows. On other platforms, launch with `-savedatafolder=/absolute/path/to/ClassicData`. Start a new colony.

From source, build the ZIP as described below, then follow the same installation instructions. The launcher fills in missing files in `ClassicData` on each start. Back up your profile before updates, move the previous Mods directory outside the game and skip the ZIP's `ClassicData` directory to keep your settings.

Choose **New colony → The Schism** for six members of a divided tribe and two tame camels, or **New colony → Last Stand** for the five survivors of the military transport. Keep the scenario mod enabled when loading their saves.

## Profile maintenance

The root manifest and load order are for the full pack. The Classic ZIP is for manual installation. Updating through the standard HSK launcher can restore the full profile.

Keep the five expansions in `knownExpansions` so RimWorld knows they have already been seen. Only `activeMods` enables them. Keep Core SK – DLC Module active to load the fallback definitions. The Classic profile omits the following mods.

| Expansion | Mods |
| --- | --- |
| Royalty | Simple Monument Quest |
| Ideology | Cybranian – Ideology Virtues |
| Biotech | Childhood Backstories, WVC – Work Modes |
| Odyssey | Layered Atmosphere and Orbit, Outfit Stands Plus |

Run `python Classic/build.py` from the repository root to verify the profile. To create a mod-only archive from a clean checkout, run `python Classic/build.py --zip HSK-Classic-1.7.zip`. For in-place Ideology updates use `Classic/update.py` as described above.

## Compatibility with RimWorld 1.7.5041

The Classic ZIP includes both the ready-to-play profile and a clean copy of its defaults. The Interaction Bubbles 4.2 preset uses the current mod class and settings version. Its legacy preset stays available for older versions.

The Russian edition shares its sources with the full pack. `Localization/Content.json` groups unavailable definitions by their owner and type. The Ideology group is included with `--ideology`. The Expansions group is used in the full profile. The Optional group covers content from other mod versions, unused integrations and definitions replaced by HSK. `Localization/Fields.json` migrates fields to CE and omits obsolete, duplicate and DLC-only fields when the ZIP is created. Recheck these lists against all profiles when updating mods.

The Core and Ideology language archives belong to the game. The Classic compatibility module converts their Russian XML in memory before RimWorld reads it, using the paths in `Classic/LanguagesCompat/Russian.tsv` inside Core SK – Mods Module. The original archives stay unchanged. Check all translation errors and compare the set of successfully localized fields before and after updates.

The module also handles mineral selection for partial enumeration, the first animated wallpaper frame, structural body tags in Medical Tab and pre-existing wounds on ancient pod occupants. Combat Extended releases the temporary pixel arrays owned by its bounds calculation once their colors have been copied to the cache. Shrine generation checks sites around natural rocks if random sampling fails. It keeps the original placement rules and tries the smallest permitted footprint if the initial size cannot fit.

To rebuild after modifying C# code, use PowerShell 7 and run `./Classic/Compatibility/Build.ps1 -GamePath 'G:\Games\HSK'` with your own game path. Run `python -B -m unittest discover -s Classic` for packaging tests.
