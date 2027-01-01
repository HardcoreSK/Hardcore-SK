# Repository Guidelines

## Обязательный порядок изменений

**Любые изменения репозитория проводи через [OpenSpec](openspec/README.md)**, включая исправления, документацию, переводы, ресурсы, конфигурацию и состав модов. Сначала прочитай [основную спецификацию](openspec/specs/main/spec.md) и связанные требования. Проверь `openspec list`. До правки найди подходящее изменение или создай новое командой `openspec new change <имя>`.

Оформи цель и задачи. При изменении поведения опиши разницу в требованиях и проверяемые сценарии. Если требования остаются прежними, укажи причину и `skip_specs: true` в `.openspec.yaml` изменения. После реализации и проверок отметь выполненные задачи, выполни `openspec validate <имя> --strict`, `openspec archive <имя>` и `openspec validate --all --strict`.

## С чего начать

Hardcore SK — модпак RimWorld. Здесь адаптировали HSK под 1.7, сделали Classic без DLC и отдельный профиль с Ideology, добавили свои сценарии, русификацию, транспорт и складскую логистику. [Память проекта](PROJECT_MEMORY.md) содержит принятые решения, ссылки на отчёты и известные ограничения.

1. Выполни `git status --short --branch`. Рабочая ветка — `development`. Здесь много местных правок и неотслеживаемых исходников. Сохраняй чужие изменения.
2. По умолчанию работай с единой русской сборкой `G:\Games\HSK`. Запуск через `Start-HSK.cmd`. Версию смотри в `Version.txt`, состав и порядок — в `IdeologyData/Config/ModsConfig.xml` → `activeMods`. В [исходном составе OpenSpec](openspec/baseline/active-mods.txt) активны Core, Royalty, Ideology, Biotech, HAR и Combat Extended. Перед правкой проверяй фактический состав.
3. Сверь исходники с установленным модом. Корневой `ModsConfig.xml` рассчитан на пять DLC. Файлы в [Classic](Classic/README.md) и [Classic/Ideology](Classic/Ideology/README.md) описывают базовые профили. Копирование любого из этих списков поверх рабочего уберёт местные дополнения.

## Где вносить изменения

- В `Mods/<мод>/About/About.xml` проверь `packageId` и зависимости, в `LoadFolders.xml` — активные каталоги. В `Mods/Core_SK/` находятся `Defs`, `Patches`, `Languages`, `Textures`, `Sounds` и `Assemblies`. Модули `Core_SK_CoreModule`, `Core_SK_DLCModule` и `Core_SK_ModsModule` отвечают за базовую игру, DLC и интеграции соответственно.
- Общие правки Classic ищи в `Classic/Compatibility`, `Classic/Hygiene` и `Mods/Core_SK_ModsModule/Classic`. По [правилам загрузки 1.7](Mods/Core_SK_ModsModule/LoadFolders.xml) последний каталог подключается при отключённом Biotech или при совместной работе Biotech, Ideology и `hsk.custom.integration17`. Преднастройки лежат в `Config/` и `CharacterEditor/`.
- Локальные патчи совместимости размещай в [HSK_Custom_Compatibility](Classic/Ideology/HSK_Custom_Compatibility/README.md). Рядом лежат `HSK_Logistics` и `MadSkills`. Сохраняй C# в `Source/`, собирай нужную DLL через `Source/Build.ps1` в PowerShell 7.
- Учитывай `.editorconfig`, сохраняй UTF-8, отступы соседних файлов, `defName`, ключи перевода и оригинальные английские строки. Проверяй русские названия в игре. Сверяй доступность исследований, материалов, станков и боеприпасов CE с этапом развития колонии.

## Проверка и установка

Из корня репозитория запускай подходящие проверки. Подставь путь каждого изменённого XML.

```powershell
python -B -c "import xml.etree.ElementTree as ET; ET.parse('Classic/Ideology/ModsConfig.xml')"
python -B Classic/build.py
python -B -m unittest discover -s Classic
git diff --check
```

Для `--ideology`, `Classic/update.py` и генерации `.gitattributes` сначала проверь [известные расхождения](PROJECT_MEMORY.md#проверки-и-ограничения).

Игровые проверки проводи на копии колонии с отдельными `-savedatafolder` и `-logfile`. Воспроизведи сценарий, пересохрани копию, загрузи её снова и сравни журнал с исходным запуском. Не прерывай игру пользователя, не меняй установку Steam и оригиналы сохранений.

При установке сохрани заменяемые файлы в `G:\Games\HSK-Classic-Backups\Updates\<дата-задача>`. Переноси только нужные файлы, сверяй SHA-256. В ответе на русском укажи, что изменено в проекте, что установлено, что проверено и нужен ли перезапуск.

## Git

Один коммит — одна задача с коротким заголовком. В PR перечисли моды, изменения поведения и результаты проверок. Добавь ссылки на задачи и скриншоты интерфейса, если применимо.
