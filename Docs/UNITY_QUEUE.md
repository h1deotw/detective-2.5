# Очередь запросов в Unity-канал

> Сюда дописывают строки чаты, которым нужен открытый редактор. Обрабатывает основной
> чат (Unity-канал) пакетом раз в 10–15 минут: один рефреш → проверка консоли →
> один Play Mode → все скриншоты сразу.
> Правила каналов — [`Docs/PARALLEL_PLAN.md`](PARALLEL_PLAN.md).

## Формат

```
- [ ] refresh + проверка консоли   · чат-2 · CaseModel, CodeDoor
      → результат: 0 ошибок
- [x] EditMode тесты CaseTests     · чат-2 · 12 тестов
      → результат: 12/12 зелёные
- [ ] скриншот меню                · чат-3 · PauseMenu
      → результат: Assets/Screenshots/ui_pause.png
```

Обязательно: тип запроса, кто просит, какие файлы/сцены затронуты. Скриншоты всегда
падают в `Assets/Screenshots/` — их можно открыть файлом с любого чата.

## В работе

- [x] refresh + проверка консоли · Unity-канал · сетка инвентаря (`_slotColor`, линии)
      → результат: 0 ошибок, кадр `Assets/Screenshots/ui_grid_light.png`
- [x] скриншот инвентаря (без иконок) · Unity-канал · `_showItemIcons = false`
      → результат: `Assets/Screenshots/ui_no_icons.png`

## Ожидают

- [ ] refresh + скриншот инвентаря · чат-UI · новый ассет `Assets/Resources/UI/Inventory/back_hint.png`
      + `InventoryUI.Build.cs` (`BuildEscButton`: `Image` **48×48**, `preserveAspect`, тинт `UiTheme.TextDim`,
      текст «НАЗАД» со сдвигом `offsetMax.x = -62`)
      → нужен кадр `Assets/Screenshots/ui_back_icon.png` (видно «…ESC НАЗАД» справа снизу)
- [ ] refresh + проверка консоли · чат-3 · `PauseMenu.cs`, `PauseMenu.Build.cs`, `PauseMenu.Settings.cs`
      → результат: 0 ошибок (нужно, чтобы войти в Play Mode)
- [ ] скриншот главного меню паузы · чат-3 · Play Mode → `Esc` (3 кнопки: Продолжить / Настройки / Выход,
      панель обтянута по кнопкам, пустого блока под ними нет)
      → результат: `Assets/Screenshots/ui_pause.png`
- [ ] скриншот настроек паузы · чат-3 · Play Mode → `Esc` → «Настройки» (3 ползунка: Общая / Музыка / Звуки)
      → результат: `Assets/Screenshots/ui_pause_settings.png`
- [ ] проверка ползунков · чат-3 · клик и перетаскивание по всей строке меняют проценты,
      на отпускании слышен клик (общая/звуки влияют на фон улицы; музыка молчит — в игре её никто не запускает)
      → результат: «работает / что именно не так»
- [ ] refresh + скриншот инвентаря · чат-UI · `InventoryUI.Build.cs` (`QuickColumnX` **0.2573**, `BackRightX` **0.9733**,
      кегли подписей **22 / 18 / 15 / 18**, `QuickCaptionHeight` **24**, `QuickLabelHeight` **34**, `QuickRowStep` **117**)
      → колонка быстрых слотов сдвинута на **+12 px**, «НАЗАД» на **+14 px** вправо, подписи крупнее;
      нужен кадр `Assets/Screenshots/ui_quick_shift.png`
- [ ] проверка блокировки ввода на паузе · чат-3 · `UiInputLock.cs` + 7 скриптов (`InventoryUI.Keyboard`,
      `WeaponController`, `PlayerInteractor`, `QuestLogHint`, `InventoryService`, `DialogueUI`, `ReloadMinigameUI`, `DodgeController`, `CrouchController`)
      → Play Mode → `Esc`: `Tab` инвентарь не открывает, мышь не стреляет, `Z`/`C`/`E`/`Space` не срабатывают, враги стоят;
      `Esc` снова — всё возвращается
      → результат: «работает / что именно не так»
- [ ] refresh + скриншот меню предмета · чат-UI · `InventoryContextMenu.cs` (полоса по правому краю = левая грань
      ячейки, строки 30 + зазор 4, панель 184)
      → Play Mode → `Tab` → ПКМ по ячейке с `pills`: строки не выходят за белую полосу, полоса = продолжение рамки
      выделенной ячейки, зазоры между строками; кадр `Assets/Screenshots/ui_context_menu.png`
