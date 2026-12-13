# Промт для следующего чата (инвентарь + HUD)

> Скопировать целиком в новый чат. Проект: `C:\Unity\Detective 2.5 d game`, ветка `feature_health`.

## Кто ты и что делаешь

Продолжаешь доводку UI инвентаря (Tab) и HUD по референсам пользователя. Работаешь медленно, по шагам, дизайн-решения молча не принимаешь: после каждого видимого шага отчёт «Сделано → Проверить в редакторе → Что дальше» + вопрос через инструмент `question`.

## Обязательные правила

- Прочитать `AGENTS.md` в корне проекта (формат отчётов, экономия контекста, запреты).
- Перед правкой Unity C# — скилл `unity-clean-code`; перед поиском по коду — `exploring-codebase`; визуал — `unity-visual-from-ref`.
- **Unity-редактор один.** Не запускать его (Hub, `Unity.exe`, batch). Работать только в уже открытом через MCP. Если не запущен — сказать пользователю и ждать.
- Не трогать: `Assets/Scenes/VisualTest/**`, `Assets/Shaders`, `Assets/Materials/Noir`, `Assets/Scripts/Visual`, `Assets/Graphics`.
- Референсы — только файлы из `_previews/refs_uploads/`, разбор картинок — только субагентом `vision`. Не спорить «похоже/не похоже» на глаз.
- Коммиты/пуши/теги/бэкапы — только по явной команде пользователя.

## Референсы

```
_previews/refs_uploads/ref_inventory_open.png   — инвентарь (главный)
_previews/refs_uploads/ref_hud_gameplay.png     — HUD в игре
_previews/ref_1920.png                          — полоса 1920×996 для эталона
```

Кадры для сравнения (свежие, 1920×1080): `Assets/Screenshots/ui_dim_final.png`, `ui_dim_live.png`, `ui_dim_b/c/d.png`.

## Что уже сделано (не переделывать)

| Блок | Состояние |
|---|---|
| Сетка 6×5 (30 ячеек, 16 рабочих, 14 декоративных) | собрана, геометрия совпала с рефом: панель ≈ x 1248–1668, y 186–536 |
| Затемнение под инвентарём | слой на шейдере `InventoryDimBlur`; **`_dimTint` = 0.80, `_dimBlackAlpha` = 0.72** (множитель ≈0.22). Размытая сцена угадывается, панель главная |
| HUD | 3 быстрых слота слева снизу, револьвер + патроны справа снизу; `SetOpen` гасит `_hudCanvas` |
| Кнопка «НАЗАД» + (B) | закрыта, `BackRightX = 0.9875f`, `BackY = 0.9551f`, 300×56 |
| Ступенчатые анимации | **отключены флагом** `_steppingEnabled = false` в `SteppedTimeProvider` (код НЕ удалён, переключается `SetSteppingEnabled`) |
| Отладочные оверлеи | удалены (`OnGUI` + хоткеи 5/7/8/9/0 в `SteppedTimeProvider`, `OnGUI` в `OutlineManager`) |
| Сцена `SampleScene` | очищена от застрявших `[InventoryUI]` и 2×`[Inventory]`, сохранена |

Ключевые константы (не менять без вопроса): CanvasScaler `ScaleWithScreenSize` + `matchWidthOrHeight = 0.5`, `Stage` с `AspectRatioFitter` FitInParent, аспект **1.9268**, калибровка **1920×996**. Game View: Play Maximized + Fixed 1920×1080.

## Замечено, но НЕ исправлено (баг-лист от пользователя)

1. **Иконки предметов больше своих ячеек.** Аптечка вылезает из ячейки и перекрывает Библию; ножи лежат по диагонали через границы ячеек, непонятно чьи. Причина: `DrawItemBlock` тянет иконку на весь блок предмета (`offsetMin/offsetMax` = ±4 по всему блоку), а блок на 2×1/1×2 ячейки рисует одну иконку с `preserveAspect`, из-за чего силуэт выходит за края. Решение по умолчанию — **временно убрать иконки совсем** (отключить отрисовку в `DrawItemBlock` / `ApplyContent`, генерацию в `ItemIconFactory` не удалять).
2. **Карточка здоровья наезжает на низ поляроида** и не совпадает с ним по левому краю. Сейчас: `PolaroidX = 0.0225`, `PolaroidY = 0.0948`, `PolaroidHeight = 374` → низ ≈ y 468; `HealthY = 0.4705` (+50 = 468) → стык вплотную, без зазора; `HealthX = 0.0369` против `0.0225` у поляроида → сдвиг ≈28 px вправо. Правится константами `HealthX/HealthY` в `InventoryUI.Build.cs`.
3. **Текст «Health» английский** и налезает на «Критическое состояние». Текст карточки — в `BuildHealthTicket`.
4. **Шестерёнка не выровнена по правому краю сетки.** `GearRight = 0.895`, а правый край сетки = `1 − 0.1313 = 0.8687` → шестерёнка выступает правее на ≈2.6% ширины (≈50 px). Выровнять до `0.8687`; размер по рефу ≈29×29 (сейчас 50×50).

## Где что лежит

```
Assets/Scripts/UI/InventoryUI.cs           — поля: _slotColor #050505, _slotSelectedColor #1C1C1C, _slotFrameColor #BDBDBD; Instance/Awake/Bootstrap
Assets/Scripts/UI/InventoryUI.Build.cs     — вся раскладка: BuildCanvas/BuildPanel/BuildHeader/BuildGearButton/BuildPortrait/BuildPaperClip/BuildHealthTicket/BuildGrid/BuildQuickSlots + константы X/Y/Width/Height
Assets/Scripts/UI/InventoryUI.Draw.cs      — DrawItemBlock (иконки/блоки предметов), ApplyContent
Assets/Scripts/UI/InventoryUI.Keyboard.cs  — Update, клавиши, drag, RefreshHud
Assets/Scripts/UI/InventoryUI.Drag.cs      — перетаскивание
Assets/Scripts/UI/InventoryUI.Dim.cs       — слой затемнения/размытия, ApplyDimLook
Assets/Scripts/UI/InventoryUI.State.cs     — SetOpen, включение/отключение затемнения
Assets/Scripts/UI/InventoryUI.Hud.cs       — быстрые слоты, револьвер, патроны
Assets/Scripts/UI/ItemIconFactory.cs       — генерация иконок (сейчас не используется)
Assets/Resources/Shaders/InventoryDimBlur.shader — два прохода гаусса + кламп
Assets/Scripts/Visual/Animation/SteppedTimeProvider.cs — флаг _steppingEnabled (отключён)
```

Палитра сетки, согласованная ранее: заливка **#0C0C0C**, линии **#2E2E2E**, внешняя обводка **#2E2E2E**, занятая **#0A0A0A**, выделенная **#1C1C1C**. В коде заливка пока `#050505`. `vision` рекомендовал линии **#3C3C3C**. Пользователь решил: **сначала закончить с фоном, потом сетка**.

## Первый вопрос, который ты задаёшь (обязательно через `question`)

Три варианта следующего шага — попросить пользователя выбрать порядок:

1. **Убрать иконки предметов из инвентаря (временно)** — ячейки станут чистыми, сетка читается, конфликт «аптечка/библия/ножи» уходит до момента, когда иконки будут нарисованы в правильном масштабе.
2. **Осветлить сетку** — заливка `#0C0C0C`, линии `#3C3C3C` (рекомендация `vision`), обводка `#2E2E2E`.
3. **Поляроид** — зазор под карточкой здоровья, выровнять по левому краю, убрать английский «Health», текстура бумаги и скрепка; плюс выровнять шестерёнку по правому краю сетки.

## Рабочий цикл Unity (проверено)

1. Unity игнорирует правки скриптов без ручного рефреша: `manage_editor stop` → `AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate)` → `read_console types:["error"]` → `play`.
2. `save_scene` в Play Mode падает — сохранять только после `stop`.
3. Скриншот: `Application.runInBackground = true` + `GameView.Repaint()` + `ScreenCapture.CaptureScreenshot("Assets/Screenshots/....png")`, файл появляется через ~2–3 с (пауза только через shell `Start-Sleep`, в `execute` нет `setTimeout`).
4. `execute_code` — C# 6: локальные функции запрещены, для повторов массивы + цикл. `UnityEngine.Object` без `gameObject` (нужен каст), у `Component` нет `.enabled` (каст к `Behaviour`). Поля UI менять через рефлексию + `ApplyDimLook()`.
5. Замер PNG в PowerShell: `Add-Type -AssemblyName System.Drawing` + `GetPixel`.
6. EditMode-тесты были **108/108**; после правок HUD/иконок/сетки не прогонялись — прогнать перед завершением этапа.

## Открытые хвосты на потом

- В конце проекта **спросить пользователя**, удалять ли `SteppedTimeProvider` (сейчас отключён флагом) — пользователь просил напомнить.
- Бэкап после этапа: `powershell -ExecutionPolicy Bypass -File .\Tools\Backup-UnityProject.ps1 -ProjectPath "C:\Unity\Detective 2.5 d game" -Description "<задача>" -Keep 5` (храним максимум 5).
- Изменения не закоммичены; untracked: `Assets/Resources/Fonts/`, `Assets/Resources/Shaders/`. Последний бэкап: `C:\Unity\_backups\Detective 2.5 d game\2026-12-10_2338_release_v0_8`.
- В кадрах HUD `vision` замечал неопознанные элементы: стрелки ◄ ► на y≈937, мелкий `+` на (170,855), бежевая полоса x 760–1157 y 998–1018 — природу не выясняли.
