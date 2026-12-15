# CODE_MAP.md — карта кода проекта

> Файл **сгенерирован** скриптом `Tools/Update-CodeMap.ps1`. Руками не править.
> Обновлять после создания / переименования / удаления любого `.cs`:
> `powershell -ExecutionPolicy Bypass -File .\Tools\Update-CodeMap.ps1`
> Роль берётся из первой строки `//` в файле. Нет комментария → `—`.

**Игровых типов:** 123 · **без описания:** 0 · **пути от Assets/**

## Editor

| Тип | Файл | Роль |
|---|---|---|
| `BuildGame` | `Editor/BuildGame.cs` | Сборка Windows-версии игры из редактора: меню Build → Windows Build или вызов BuildWindows(). |
| `BuildPlayerAutoRig` | `Editor/BuildPlayerAutoRig.cs` | Завершениецель AutoRig-игрока: |
| `InteractionSceneSetup` | `Editor/InteractionSceneSetup.cs` | Автоматическая настройка сцены для системы взаимодействия (Этап 2): |
| `ItemMaterialSetup` | `Editor/ItemMaterialSetup.cs` | Приводит материалы импортированных FBX к URP Lit с правильными текстурами. |
| `ItemModelPreviewRenderer` | `Editor/ItemModelPreviewRenderer.cs` | Рендерит 3D-модели всех ItemData в PNG-превью (изолированно, без правки открытой сцены). |
| `ObjPlayerSetup` | `Editor/ObjPlayerSetup.cs` | Сборка игрока из Character.obj: |
| `PrepareAutoRig` | `Editor/PrepareAutoRig.cs` | Подготовка Character.obj к AutoRig: |
| `TempProportionBake` | `Editor/TempProportionBake.cs` | Временная утилита: перенос пропорций (из IdleGeneric.anim) на сырые mixamo-клипы подбора и смерти. |

## Items/Editor

| Тип | Файл | Роль |
|---|---|---|
| `ItemAssetBuilder` | `Items/Editor/ItemAssetBuilder.cs` | Создаёт ассеты ItemData с моделями, иконками и описаниями по брифу задачи 4 (хвост). |
| `ItemPrefabBuilder` | `Items/Editor/ItemPrefabBuilder.cs` | Создаёт префабы pickup-предметов в Assets/Prefabs/Items. |
| `PickupClipBuilder` | `Items/Editor/PickupClipBuilder.cs` | Готовит клип подбора для аниматора игрока: Mixamo-клип (кости mixamorig:*) переносится |

## Scripts

| Тип | Файл | Роль |
|---|---|---|
| `PlayerController` | `Scripts/PlayerController.cs` | Скрипт управления игроком: отвечает за передвижение (ходьба/бег), |
| `PlayerModelSwitcher` | `Scripts/PlayerModelSwitcher.cs` | Скрипт переключения модели игрока. |
| `PlayerScaler` | `Scripts/PlayerScaler.cs` | Позволяет менять размер игрока в инспекторе, масштабируя весь объект от ног. |
| `ThirdPersonCamera` | `Scripts/ThirdPersonCamera.cs` | Скрипт следящей камеры от третьего лица: камера всегда держит одну и ту же |

## Scripts/Audio

| Тип | Файл | Роль |
|---|---|---|
| `AudioBootstrap` | `Scripts/Audio/AudioBootstrap.cs` | Автозапуск звуковой системы: создаёт AudioManager при старте игры, поэтому |
| `AudioCatalog` | `Scripts/Audio/AudioCatalog.cs` | Таблица «SoundId -> путь внутри Resources» для всех звуков проекта. |
| `AudioManager` | `Scripts/Audio/AudioManager.cs` | Центральный звук игры: музыка с кроссфейдом, пул SFX-источников и три шины громкости (мастер/музыка/SFX). |
| `AudioMix` | `Scripts/Audio/AudioMix.cs` | Расчёт итоговой громкости звука: клип -> шина (музыка/SFX) -> мастер. |
| `SoundId (enum)` | `Scripts/Audio/SoundId.cs` | Идентификаторы всех звуков игры; путь к файлу для каждого значения лежит в AudioCatalog. |
| `StreetAmbience` | `Scripts/Audio/StreetAmbience.cs` | Тихий эмбиент улицы на фоне игры: петля amb_street под дождём и музыку. |

## Scripts/Combat

| Тип | Файл | Роль |
|---|---|---|
| `DamageDealer` | `Scripts/Combat/DamageDealer.cs` | Переиспользуемые буферы: FixedUpdate не должен аллоцировать каждый тик. |
| `ReloadMinigameLogic` | `Scripts/Combat/ReloadMinigameLogic.cs` | Чистая логика миниигры перезарядки (как в Silver Pine): бегунок ходит по кольцу 0..1, |
| `WeaponController` | `Scripts/Combat/WeaponController.cs` | Оружие игрока: хитскан из центра камеры по ЛКМ, перезарядка по R; оружие достаётся |
| `WeaponData` | `Scripts/Combat/WeaponData.cs` | Настройки оружия как данные. Создаётся через Create > Combat > Weapon Data. |
| `WeaponLogic` | `Scripts/Combat/WeaponLogic.cs` | Чистая логика оружия без MonoBehaviour: очередь выстрелов по fire rate, магазин, |

## Scripts/Dialogue

| Тип | Файл | Роль |
|---|---|---|
| `DialogueChoice` | `Scripts/Dialogue/DialogueChoice.cs` | Вариант ответа в диалоге: текст кнопки и id следующей ноды графа. |
| `DialogueGraph` | `Scripts/Dialogue/DialogueGraph.cs` | Состояние прохождения диалога: хранит текущий узел и продвигает его по выбору игрока. |
| `DialogueInteractable` | `Scripts/Dialogue/DialogueInteractable.cs` | Интерактивный NPC: регистрируется в InteractableEvent и по взаимодействию |
| `DialogueNode` | `Scripts/Dialogue/DialogueNode.cs` | Узел диалога: реплика NPC и список вариантов ответа игрока. |
| `DialogueNPC` | `Scripts/Dialogue/DialogueNPC.cs` | NPC: подсказку «E» и вход-триггер даёт система EndlessExistence (EE_Object + |
| `DialoguePresenter` | `Scripts/Dialogue/DialoguePresenter.cs` | Связывает DialogueRunner (логика) с DialogueUI (вид). |
| `DialogueRunner` | `Scripts/Dialogue/DialogueRunner.cs` | Проигрывание диалога по графу DialogueSO: текущая нода, выбор игрока, события начала и конца. |
| `DialogueSO` | `Scripts/Dialogue/DialogueSO.cs` | ScriptableObject диалога: имя, стартовая нода и список узлов с вариантами ответа. |

## Scripts/Enemies

| Тип | Файл | Роль |
|---|---|---|
| `EnemyAI` | `Scripts/Enemies/EnemyAI.cs` | Враг-заражённый: не видит игрока, а слышит шум (NoiseEvent). Состояния: |
| `EnemyHearingLogic` | `Scripts/Enemies/EnemyHearingLogic.cs` | Чистая логика слуха врага без MonoBehaviour. Проверяет, попадает ли шум в радиус |
| `EnemySpawner` | `Scripts/Enemies/EnemySpawner.cs` | Спавнер врагов-заражённых. Вешается на объект в сцене; в инспекторе задаются точки |
| `NoiseEvent` | `Scripts/Enemies/NoiseEvent.cs` | Шина «шума»: любые громкие события в мире (выстрел, шаги, удар) публикуются сюда, |

## Scripts/Game

| Тип | Файл | Роль |
|---|---|---|
| `RestartFlow` | `Scripts/Game/RestartFlow.cs` | Экран смерти и перезапуск сцены: при гибели игрока показывает «Вы погибли», по любой |
| `RestartSequence` | `Scripts/Game/RestartSequence.cs` | Логика рестарта после смерти: экран смерти -> затемнение -> загрузка сцены -> проявление. |

## Scripts/Interaction

| Тип | Файл | Роль |
|---|---|---|
| `HealPickup` | `Scripts/Interaction/HealPickup.cs` | Подбираемый предмет-аптечка на базе ассета EndlessExistence Item Interaction. |
| `IInteractable (interface)` | `Scripts/Interaction/IInteractable.cs` | Интерфейс интерактивного объекта: с ним может взаимодействовать игрок по клавише E. |
| `InteractableEvent` | `Scripts/Interaction/InteractableEvent.cs` | Реестр и события интерактивных объектов. Объекты сами регистрируются при |
| `InteractableObject` | `Scripts/Interaction/InteractableObject.cs` | Адаптер: переводит предметы EndlessExistence (ObjectContainer) на общую систему |
| `InventoryPickup` | `Scripts/Interaction/InventoryPickup.cs` | Предмет, который подбирается на E и кладётся в инвентарь игрока. |
| `MinigameEvent` | `Scripts/Interaction/MinigameObject.cs` | Шина событий запуска мини-игры. Конкретные мини-игры подписываются сами, |
| `PickupAnimator` | `Scripts/Interaction/PickupAnimator.cs` | Проигрывает разовую анимацию подбора (Lifting) поверх локомоции игрока. |
| `PlayerInteractor` | `Scripts/Interaction/PlayerInteractor.cs` | Ищет ближайший интерактивный объект в радиусе игрока, рисует ЕДИНУЮ подсказку над объектом |
| `WorldItemPickup` | `Scripts/Interaction/WorldItemPickup.cs` | Подбираемый предмет, выброшенный из инвентаря: лежит в мире и возвращается в инвентарь по E. |

## Scripts/Inventory

| Тип | Файл | Роль |
|---|---|---|
| `ContextAction (enum)` | `Scripts/Inventory/ContextMenuLogic.cs` | Логика контекстного меню предмета в инвентаре: какие строки показывать и какая выбрана. |
| `DemoItemFactory` | `Scripts/Inventory/DemoItemFactory.cs` | Источник предметов для инвентаря. В первую очередь подхватывает ассеты ItemData из |
| `InventoryService` | `Scripts/Inventory/InventoryService.cs` | Единственная точка входа в инвентарь: создаётся сама при загрузке сцены, чтобы не |
| `InventorySlot` | `Scripts/Inventory/Inventory.cs` | Одно размещение предмета в сетке инвентаря: предмет, количество и левый верхний угол |
| `ItemType (enum)` | `Scripts/Inventory/ItemData.cs` | Тип предмета. Определяет, что предмет делает при использовании. |
| `PickupEvent` | `Scripts/Inventory/PickupEvent.cs` | Шина событий подбора предмета. Публикует InventoryPickup (наследник ObjectContainer |

## Scripts/Lighting

| Тип | Файл | Роль |
|---|---|---|
| `SceneLampLights` | `Scripts/Lighting/SceneLampLights.cs` | Передаёт лампы сцены (лампы навеса, витрины) в NoirToon. |

## Scripts/Player

| Тип | Файл | Роль |
|---|---|---|
| `CrouchController` | `Scripts/Player/CrouchController.cs` | Присед по удержанию левого Ctrl: плавно меняет высоту капсулы CharacterController |
| `DodgeController` | `Scripts/Player/DodgeController.cs` | Уворот игрока: по Space — резкий рывок влево/вправо относительно камеры. |
| `DodgeLogic` | `Scripts/Player/DodgeLogic.cs` | Чистая логика уворота: решает, можно ли уворот, и считает кривую рывка. |
| `PlayerHealth` | `Scripts/Player/PlayerHealth.cs` | Здоровье игрока: текущее HP, урон, лечение, смерть и события для UI. |
| `PlayerStamina` | `Scripts/Player/PlayerStamina.cs` | Компонент выносливости игрока: тикает чистой логикой и публикует изменения. |
| `PlayerStaminaLogic` | `Scripts/Player/PlayerStaminaLogic.cs` | Чистая логика выносливости: расход на бег/рывок, регенерация после паузы, |

## Scripts/Rain

| Тип | Файл | Роль |
|---|---|---|
| `RainController` | `Scripts/Rain/RainController.cs` | Погода в кадре: выключено / лёгкая морось / тяжёлый ливень. |

## Scripts/UI

| Тип | Файл | Роль |
|---|---|---|
| `DialogueUI` | `Scripts/UI/DialogueUI.cs` | Окно диалога: реплика NPC и кнопки-ответы внизу по центру экрана. |
| `HealthTicketKind (enum)` | `Scripts/UI/HealthTicketState.cs` | Вид бумажки здоровья: зелёная (норма), жёлтая (тяжело), красная (критично). |
| `InventoryContextMenu` | `Scripts/UI/InventoryContextMenu.cs` | Контекстное меню предмета в инвентаре (ПКМ по ячейке): только доступные строки, |
| `InventoryUI` | `Scripts/UI/InventoryUI.Build.cs` | InventoryUI, часть построения UI: полноэкранный оверлей, шапка, поляроид, быстрые слоты, сетка. |
| `InventoryUI` | `Scripts/UI/InventoryUI.cs` | Панель инвентаря. Создаётся целиком в рантайме, поэтому сцену и префабы править не нужно. |
| `InventoryUI` | `Scripts/UI/InventoryUI.Dim.cs` | InventoryUI, часть затемнение: под открытым инвентарём живёт РАЗМЫТАЯ сцена. |
| `InventoryUI` | `Scripts/UI/InventoryUI.Drag.cs` | InventoryUI, часть drag&drop: захват предмета, призрак под курсором, подсветка сетки, отмена. |
| `InventoryUI` | `Scripts/UI/InventoryUI.Draw.cs` | InventoryUI, часть отрисовка: слоты, иконки, превью 3D, тексты, цвета типов. |
| `InventoryUI` | `Scripts/UI/InventoryUI.Hud.cs` | InventoryUI, часть HUD: слева внизу слот «в руках» со стрелками смены оружия, |
| `InventoryUI` | `Scripts/UI/InventoryUI.Keyboard.cs` | InventoryUI, часть клавиатура/мышь: Update, Tab, 1-9, Q, рамка выбора, поворот и бросок. |
| `InventoryUI` | `Scripts/UI/InventoryUI.State.cs` | InventoryUI, часть состояние: открытие/закрытие, курсор, подписки на Inventory, Refresh. |
| `ItemIconFactory` | `Scripts/UI/ItemIconFactory.cs` | Иконки предметов рисуются процедурно: SDF-силуэт в низком разрешении (64 px), три тона |
| `MainMenu` | `Scripts/UI/MainMenu.Build.cs` | Сборка главного меню кодом в рантайме: канвас, затемнение, панель, кнопки. |
| `MainMenu` | `Scripts/UI/MainMenu.cs` | Главное меню при запуске игры: оверлей «Продолжить / Настройки / Выход» в стиле паузы. |
| `MainMenu` | `Scripts/UI/MainMenu.Settings.cs` | Блок настроек главного меню: три ползунка громкости — общая, музыка, SFX. |
| `PauseMenu` | `Scripts/UI/PauseMenu.Build.cs` | Сборка меню-паузы кодом в рантайме: канвас, затемнение, панель, кнопки. |
| `PauseMenu` | `Scripts/UI/PauseMenu.cs` | Меню-пауза (Д5.1): оверлей поверх кадра с пунктами «Продолжить / Настройки / Выход». |
| `PauseMenu` | `Scripts/UI/PauseMenu.Settings.cs` | Блок настроек паузы: три ползунка громкости — общая, музыка, SFX. |
| `PickupHintUI` | `Scripts/UI/PickupHintUI.cs` | Всплывающие подсказки о поднятых предметах в правом верхнем углу. |
| `PlayerHealthUI` | `Scripts/UI/PlayerHealthUI.cs` | Индикатор здоровья на экране: полоса и текст, слушает события PlayerHealth. |
| `QuestLogHint` | `Scripts/UI/QuestLogHint.cs` | Просмотр текущей задачи по C. Тексты задач — короткий список в коде (правка только |
| `ReloadMinigameUI` | `Scripts/UI/ReloadMinigameUI.cs` | Миниигра перезарядки: кольцо с зелёной зоной и бегунком. Строится в рантайме |
| `StaminaUI` | `Scripts/UI/StaminaUI.cs` | Полоска выносливости внизу по центру: при полной выносливости приглушена, |
| `UiInputLock` | `Scripts/UI/UiInputLock.cs` | Глобальный замок ввода при модальных экранах (пауза). Пока замок занят, |
| `UiTheme` | `Scripts/UI/UiTheme.cs` | Единые настройки масштаба, шрифта и палитры для всего UI (нуар-ротоскоп). |

## Scripts/Visual

| Тип | Файл | Роль |
|---|---|---|
| `VisualTestCameraFollow` | `Scripts/Visual/VisualTestCameraFollow.cs` | Камера тестовой сцены VisualTest едет за игроком на фиксированном смещении. |

## Scripts/Visual/Animation

| Тип | Файл | Роль |
|---|---|---|
| `SteppedAnimator` | `Scripts/Visual/Animation/SteppedAnimator.cs` | Ступенчатый Animator: вместо плавного Update используем квантованный тик. |
| `SteppedTimeProvider` | `Scripts/Visual/Animation/SteppedTimeProvider.cs` | Глобальный провайдер ступенчатого времени для всей визуальной части. |

## Scripts/Visual/Editor

| Тип | Файл | Роль |
|---|---|---|
| `DinerSceneBuilder` | `Scripts/Visual/Editor/DinerSceneBuilder.cs` | Сборка локации "забегаловка" в SampleScene из DinerDiorama.fbx и diner_manifest.json: |
| `HumanoidContactSheet` | `Scripts/Visual/Editor/HumanoidContactSheet.cs` | Просмотр гуманоидов: каждой модели NPC-пака и игрока рендерит 4 ракурса |
| `ImersaMaterialFactory` | `Scripts/Visual/Editor/ImersaMaterialFactory.cs` | Материалы Imersa: FBX отдаёт пустые URP/Lit с именами M_BK_*, |
| `ModelAuditBaker` | `Scripts/Visual/Editor/ModelAuditBaker.cs` | Аудит моделей: пакетно рендерит все FBX из папки в сетку-скриншот и пишет отчёт. |
| `ModelOrientationProbe` | `Scripts/Visual/Editor/ModelOrientationProbe.cs` | Разовый инструмент разведки: рендерит модель с четырёх сторон, |
| `NoirTexturedMaterialConverter` | `Scripts/Visual/Editor/NoirTexturedMaterialConverter.cs` | Конвертер текстурных PSX-материалов в нуарный шейдер. |
| `PackBoundsLog` | `Scripts/Visual/Editor/PackBoundsLog.cs` | Разовый инструмент: пишет в консоль габариты и центр моделей паков. |
| `RetroTreeMaterialSetup` | `Scripts/Visual/Editor/RetroTreeMaterialSetup.cs` | Подключение текстур к деревьям Retro Tree Pack и перевод листвы в cutout. |
| `SmallTownProbe` | `Scripts/Visual/Editor/SmallTownProbe.cs` | Разовый инструмент разведки пака Imersa Small Town: раскладка, габариты, |
| `StreetSceneBuilder` | `Scripts/Visual/Editor/StreetSceneBuilder.cs` | Сборка демонстрационной улицы (2.5D нуар) из пака PSX_Packs. |
| `StylePresetTools` | `Scripts/Visual/Editor/StylePresetTools.cs` | Редакторный инструмент для пресетов стиля. |
| `StyleSwitcherEditor` | `Scripts/Visual/Editor/StyleSwitcherEditor.cs` | Инспектор StyleSwitcher: тумблер стиля + кнопки Apply / Revert. |
| `VisualTestSceneBuilder` | `Scripts/Visual/Editor/VisualTestSceneBuilder.cs` | Сборка тестовой сцены VisualTest (фаза 1 нуарного стиля). |

## Scripts/Visual/Outline

| Тип | Файл | Роль |
|---|---|---|
| `NoirOutlineRendererFeature` | `Scripts/Visual/Outline/NoirOutlineRendererFeature.cs` | Экранная обводка вместо инвертированного хулла. |
| `OutlineManager` | `Scripts/Visual/Outline/OutlineManager.cs` | Централизованное управление тёмной обводкой. |
| `OutlineTarget` | `Scripts/Visual/Outline/OutlineTarget.cs` | Помечает конкретные рендереры, которым нужна тёмная обводка. |

## Scripts/Visual/PostProcess

| Тип | Файл | Роль |
|---|---|---|
| `NoirPostFeature` | `Scripts/Visual/PostProcess/NoirPostFeature.cs` | Phase 4 - "Noir film" renderer feature. |
| `NoirPostSceneToggle` | `Scripts/Visual/PostProcess/NoirPostSceneToggle.cs` | Сценарный «включатель» нуар-фильма (зерно/битые пиксели/винъетка) для стенда визуального |
| `NoirTonalSceneProfile` | `Scripts/Visual/PostProcess/NoirTonalSceneProfile.cs` | Настройки тонального прохода для конкретной сцены (визуальный тест). Включает проход только пока |
| `NoirTonalState` | `Scripts/Visual/PostProcess/NoirTonalFeature.cs` | Состояние тонального прохода. Пишется компонентом сцены (NoirTonalSceneProfile), |

## Scripts/Visual/Style

| Тип | Файл | Роль |
|---|---|---|
| `StylePreset` | `Scripts/Visual/Style/StylePreset.cs` | Пресет стиля "Нуар-ротоскоп". |
| `StyleSwitcher` | `Scripts/Visual/Style/StyleSwitcher.cs` | Тумблер стиля "Нуар-ротоскоп". |

## Tests/Editor

| Тип | Файл | Роль |
|---|---|---|
| `AudioTests` | `Tests/Editor/AudioTests.cs` | EditMode-тесты звуковой подсистемы: полнота каталога, наличие клипов в Resources, расчёт громкости. |
| `CombatTests` | `Tests/Editor/CombatTests.cs` | EditMode-тесты боевой логики (магазин/темп/перезарядка и миниигра кольца). |
| `ContextMenuLogicTests` | `Tests/Editor/ContextMenuLogicTests.cs` | EditMode-тесты логики контекстного меню: набор строк для предмета и навигация по индексу. |
| `DialogueTests` | `Tests/Editor/DialogueTests.cs` | EditMode-тесты логики диалога. Запускаются без запуска игры. |
| `EnemyTests` | `Tests/Editor/EnemyTests.cs` | EditMode-тесты слуха врагов-заражённых и шины шума. asmdef нет намеренно: |
| `HealthTicketTests` | `Tests/Editor/HealthTicketTests.cs` | EditMode-тесты выбора бумажки здоровья по доле HP (пороги 75% и 50%). |
| `InventoryTests` | `Tests/Editor/InventoryTests.cs` | EditMode-тесты модели инвентаря. Запускаются без запуска игры. |
| `ItemIconTests` | `Tests/Editor/ItemIconTests.cs` | EditMode-тесты процедурных иконок: проверяют, что для каждого id предмета |
| `RestartSequenceTests` | `Tests/Editor/RestartSequenceTests.cs` | EditMode-тесты логики рестарта: переходы фаз, тайминги затемнения и приём клавиши. |
| `StaminaTests` | `Tests/Editor/StaminaTests.cs` | EditMode-тесты логики выносливости (расход на бег, пауза регенерации, истощение). |

## Сторонние ассеты (в карту не включены)

> Стор-ассеты: не читать и не сканировать. Нужен класс оттуда — точечный `grep` по имени.
> Всего: **140** файлов с типами (**140** типов).

| Папка | Файлов |
|---|---|
| `Ash Assets` | 2 |
| `BK` | 3 |
| `CopyRig` | 1 |
| `EndlessExistence` | 37 |
| `LushkinR` | 1 |
| `Mirza` | 18 |
| `Mono Limbo` | 6 |
| `Plugins` | 3 |
| `Skog` | 1 |
| `Stylized Trees Pack` | 32 |
| `TextMesh Pro` | 34 |
| `TutorialInfo` | 2 |

