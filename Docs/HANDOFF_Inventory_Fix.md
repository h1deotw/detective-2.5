# HANDOFF — починка инвентаря и цепочки «предмет → оружие → стрельба»

> Этот файл — единственный, что нужно прочитать новому чату. Плюс `TASKS.md` (только строки 11–28).
> Цель: **быстро найти и починить сломанные звенья**, не перечитывая весь проект.

---

## 1. Правила работы (жёстко)

- Токены дорогие: сначала `grep` по имени, потом `read` с `offset`/`limit`. **Не более 2–3 файлов за раз.**
- Никакого «полного ресерча» и пересказа файлов в ответе — только изменённые участки.
- Unity-редактор **уже открыт**. Новый **не запускать**, `Unity.exe`/`-batchmode` не вызывать.
- Не править сцены, префабы, `.meta`, `ProjectSettings`. UI инвентаря строится в рантайме.
- Ветка `feature_health`. Коммиты/теги — только по команде пользователя.
- Ответы — короткие, Markdown, ключевые числа жирным.

---

## 2. Ground truth (проверено, не перепроверять)

**Сетка:** `Inventory.DefaultCapacity = 16`, `DefaultColumns = 4` → **4×4**. Цифры **1–9 убраны**, управление только мышью. Открытие — **Tab**.

**Предметы** (`Assets/Resources/Items/*.asset`):

| id | тип (`ItemType`) | размер | лечение/стак |
|---|---|---|---|
| `medkit` | `Heal` (2) | **2×2** | 35 HP, не стакается |
| `revolver` | `Weapon` (0) | **2×2** | — |
| `shotgun` | `Weapon` (0) | **3×2** | — |
| `kitchen_knife`, `meyers_knife` | `Weapon` (0) | 1×2 | — |
| `ammo_9mm`, `ammo_12ga` | `Ammo` (1) | 1×1 | стак 4 |
| `bible`, `newspaper` | `Weapon` (0) | 2×2 | — (мусор, не стреляет) |
| `vhs_tape` | `Weapon` (0) | 1×1 | — (мусор) |

> ⚠️ `bible`, `newspaper`, `vhs_tape` имеют тип **Weapon** — это ошибка данных: они не оружие.
> Пока не поправлены, они будут пытаться экипироваться. Вариант фикса — добавить `ItemType.Misc` или выставить им `Heal`? Нельзя — начнут лечить. Нужен нейтральный тип.

**Перезарядка:** `revolver` → `ammo_9mm`, `shotgun` → `ammo_12ga` (привязка в `WeaponData`).

**Ключевые файлы:**

| Файл | Ответственность |
|---|---|
| `Assets/Scripts/Inventory/Inventory.cs` | модель 4×4, `Add/Remove/Use/TryMove/CanAdd`, поиск цельной зоны |
| `Assets/Scripts/Inventory/InventoryService.cs` | `AddItem` (+ «Инвентарь заполнен»), `UseSlot` (ветка оружия → `WeaponController.EquipWeapon`) |
| `Assets/Scripts/Inventory/ItemData.cs` | `IsUsable`, `Size`, `MaxStack` |
| `Assets/Scripts/UI/InventoryUI.cs` | сетка, selection, drag&drop, подсветка, кнопка «Использовать», курсор, иконки |
| `Assets/Scripts/UI/ItemIconFactory.cs` | процедурные SDF-иконки (id → силуэт) |
| `Assets/Scripts/Combat/WeaponController.cs` | `_equippedWeaponId`, `EquipWeapon`, ЛКМ-огонь, `R`, `1` |
| `Assets/Tests/Editor/InventoryTests.cs` | EditMode-тесты модели |

---

## 3. Что уже найдено как причина «всё коряво»

1. **`ItemData.IsUsable` не включал оружие** → у револьвера/дробовика **не появлялась кнопка «Использовать»**, значит экипировать было нечем, значит не проверить стрельбу, `R`, `1`. **Уже исправлено** в этой сессии:
   `IsUsable => (_type == ItemType.Heal && _healAmount > 0f) || _type == ItemType.Weapon;`
2. **`InventoryUI.CanPlaceAt` упрощён** — всегда `true` после проверки границ. Подсветка врёт: показывает «можно» там, где модель откажет. Строгая проверка живёт в `Inventory.TryMove`. → подсветку надо считать через `Inventory.CanPlaceAt(slotIndex, size, ignoreIndex)` (добавить метод в модель, если нет).
3. **Иконки зависят от id.** ~~Для `bible/newspaper/kitchen_knife/meyers_knife/vhs_tape` силуэта может не быть → серые плашки.~~ **Исправлено (Шаг 5):** формы есть для всех 10 id.
4. **Оружия в руках нет физически** — `_equippedWeaponId` только логика. Модель на `hand_r` и анимации walk/fire **не сделаны** (задача B6). Поэтому «оружие ушло в слот руки» проверяется **только по факту стрельбы**, визуально ничего не появится.
5. **Документы устарели:** `CHAT_COORDINATION.md` пишет «3×3, цифры 1-9»; `_bypass` у `NoirPostFeature` в `PC_Renderer.asset` — **0**, хотя в координации записано «выключено глобально». `STATE.md` — пустой шаблон.

---

## 4. Порядок починки (сверху вниз, каждое звено разблокирует следующее)

- [x] **Шаг 1. Данные.** Нейтральный тип `ItemType.Misc = 3` (в конец enum, чтобы не сдвинуть сериализованные Weapon=0/Ammo=1/Heal=2). `bible/newspaper/vhs_tape` → `Misc`, оружие = ровно `revolver/shotgun/kitchen_knife/meyers_knife`. Проверено через `execute_code` (`Resources.Load`).
- [x] **Шаг 2. Модель.** `Inventory` — 16 слотов, отказ при переполнении, цельная зона 2×2, `TryMove` не оставляет дублей. Добавлен строгий `Inventory.CanPlaceAt(cellIndex, size, ignore)` для подсветки drag&drop. `InventoryTests` — **37/37** зелёные, консоль пуста.
- [x] **Шаг 3. Сервис.** `AddItem` → плашка «Инвентарь заполнен» показывается независимо от `_logActions`. `UseSlot` → `Heal` лечит и тратится, `Weapon` экипируется (без `WeaponController` — отказ, предмет не съедается), `Ammo`/`Misc` — отказ.
- [x] **Шаг 4. UI.** Кнопка «Использовать» по `IsUsable`; курсор `Cursor.lockState` в `SetOpen`; выделение непустого слота; drag&drop + честная подсветка через модель. Проверка: `Inventory.CanMoveTo` (без мутации) вместо `TryMove` в подсветке; drag стартует после сдвига мыши на **8 px** (`DragThreshold`), короткий клик остаётся кликом; `ПКМ` — отмена. EditMode: **81/81** passed, консоль пуста.
- [x] **Шаг 5. Иконки.** `ItemIconFactory` рисует SDF-силуэты для всех **10** id: `revolver/shotgun/kitchen_knife/meyers_knife/medkit/ammo_9mm/ammo_12ga/newspaper/bible/vhs_tape`. В `ApplyContent` иконка приоритетнее спрайта ассета и 3D-превью. `ItemIconTests` — покрытие силуэтов **0.03–0.80**, кэш работает. EditMode: **81/81** passed.
- [ ] **Шаг 6. Оружие.** Экипировка → `ЛКМ` стреляет, `R` списывает патроны, `1` поднимает. Визуал в руках — задача B6, отдельно. Самоурон при выстреле исправлен: `WeaponController.FireRaycast` → `RaycastNonAlloc` + `IsOwnCollider` (луч из камеры за спиной игрока попадал в собственный коллайдер с `Health`).

---

## 5. Как диагностировать без кликов (дешево)

В Play Mode через MCP `execute_code` (C#) дампить состояние:

```csharp
var inv = Object.FindFirstObjectByType<InventoryService>();
// вывести: capacity, columns, каждый слот (index, item?.Id, item?.Size, count)
var wc = Object.FindFirstObjectByType<WeaponController>();
// вывести: EquippedWeaponId, патроны
```

Это заменяет 10 минут ручного тыканья и показывает, где именно рвётся цепочка (данные / модель / UI / ввод).

**Проверка компиляции:** `refresh_unity` → `read_console(types:["error"])` → `run_tests(EditMode)`.

---

## 6. Как проверять руками (в этом порядке, иначе не сходится)

1. `Tab` → сетка **4×4**, курсор **свободен**.
2. Подобрать аптечку → слот **2×2** занят, иконка крест/аптечка.
3. Клик по ней → описание + кнопка **«Использовать»** → HP **+35**, слот пуст.
4. Подобрать `revolver` → «Использовать» → закрыть инвентарь → **ЛКМ стреляет**.
5. `R` → патроны `9mm` убывают на **6**.
6. Подобрать `shotgun` → «Использовать» → миниигра перезарядки (только у него).
7. Нажать **`1`** → оружие снова в руках (если было убрано).
8. Drag&drop: зажать ЛКМ → подсветка **только цельной зоны**; отпустить вне сетки/ПКМ → отмена.
9. Тесная сетка: занять **крестом** 4 слота → перетаскивание 2×2 в центр **запрещено**.
10. Забить 16 слотов → подобрать предмет → **«Инвентарь заполнен»**.
11. Сменить сцену → инвентарь сохраняется.

---

## 7. Производительность при тестах

`Assets/Settings/PC_Renderer.asset` → снять галочки `NoirOutlineRendererFeature` и `ScreenSpaceAmbientOcclusion`, у `NoirPostFeature` включить `Bypass`. После теста вернуть.

Style Switcher (`None/Noir/SilverPines`) есть **только** в `Assets/Scenes/VisualTest/VisualTest.unity` → объект **`OutlineSystem`**. Пост он не выключает.
