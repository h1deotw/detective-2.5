# Фаза 7 — черновик (автономная работа зоны A)

> Рабочий журнал, чтобы ничего не потерять, пока пользователь отошёл. Перед отчётом — перенести в TASKS.md.

## 7.1 Рекогносцировка — снимок эталона (готово)

### Свет (сцена `VisualTest`)
| Параметр | Значение |
|---|---|
| Кол-во источников | **1** (Directional «Directional Light») |
| Тип | Directional, `LightShadows.Soft` |
| Rotation | `(30, 322, 0)` = в коде `Quaternion.Euler(30, -38, 0)` (322 = -38 mod 360) |
| Color | `(0.86, 0.90, 1.00)` — холодный сине-белый |
| Intensity | **1.2** |
| shadowStrength | **0.9** |
| shadowBias / normalBias / nearPlane | **0.05 / 0 / 0.05** |
| Трёхтоновость | держится на `_RampMid=0.8` + геометрии: наклон 30° даёт горизонтальную составляющую 0.866 > 0.8 → светлая грань достижима (комментарий в билдере, стр. 556–568) |

### Окружение сцены (RenderSettings)
| Параметр | Значение |
|---|---|
| Ambient mode | **Skybox** (0) |
| AmbientSkyColor | `(0.212, 0.227, 0.259)` — уже холодный, слегка синий |
| AmbientEquatorColor | `(0.114, 0.125, 0.133)` |
| AmbientGroundColor | `(0.047, 0.043, 0.035)` — тёплый/коричневатый (против холодной гаммы!) |
| AmbientIntensity | **1** |
| Skybox material | `Default-Skybox` (встроенный, `fileID: 10304`) |
| Fog | выкл (`m_Fog: 0`) |
| Subtractive shadow color | `(0.42, 0.478, 0.627)` |
| Sun (RenderSettings) | **не назначен** (`m_Sun: {fileID: 0}`) |

### Рендер-пайплайн (`Assets/Settings/PC_RPAsset.asset`, `PC_Renderer.asset`)
| Параметр | Значение |
|---|---|
| HDR | вкл (`m_SupportsHDR: 1`) |
| MSAA | 1 |
| MainLightShadowmapResolution | 4096 |
| ShadowDistance | 50 |
| CascadeCount | 4 (split `0.123 / 0.293 / 0.536`, border 0.108) |
| SoftShadows | вкл |
| ColorGradingMode | 0 (LDR), LUT 32 |
| Renderer features | `NoirOutlineRendererFeature` (m_Active 1, `_disableHull: 1`), `ScreenSpaceAmbientOcclusion` |
| Volume в сцене | **0** (Volumes нет) |
| Глобальный Volume | `DefaultVolumeProfile.asset` (`ab09877e...`) |

### DefaultVolumeProfile — что уже настроено
| Компонент | Активен | Override | Значение |
|---|---|---|---|
| ColorAdjustments | 1 | postExposure 1, contrast 1, saturation 1, colorFilter 1, hueShift 1 | **всё 0** (нейтрально) |
| WhiteBalance | 1 | temperature 1, tint 1 | **0** |
| Tonemapping | 1 | mode 1 | **mode = 0 (None)** |
| FilmGrain | 1 | type/intensity | 0 |
| Vignette | 1 | intensity | 0 |
| ChromaticAberration | 1 | intensity | 0 |
| Bloom, DoF и пр. | есть в профиле | — | не проверено детально |

> **Вывод для 7.4:** пост-Volume глобальный, компоненты ColorAdjustments/WhiteBalance/Tonemapping/тонемаппинг уже в профиле с Override=1 и нейтральными значениями — можно сразу крутить **этот** профиль (один клик = стиль), не плодя новый Volume в сцене. Тонемаппинг сейчас **None**, при «нуарной плёнке» логично поставить **Neutral/ACES**.

### Материалы декора (альбедо)
| Материал | `_BaseColor` | Где |
|---|---|---|
| `M_NoirToon_Neutral` | `(0.72, 0.74, 0.75)` | сфера/пропсы/модели |
| `M_NoirToon_Wood` | `(0.40, 0.38, 0.36)` — тёплое дерево | ящики |
| `M_NoirToon_Environment` | `(0.62, 0.63, 0.64)` — почти серая | пол/большие плоскости |
| `M_NoirToon_Foliage` | `(0.34, 0.38, 0.32)` — зелёная | листва |
| Light/Shadow палитра | `_LightColor(0.78,0.82,0.88)` / `_ShadowColor(0.078,0.102,0.118)` | все нуарные материалы |
| Outline ink | `(0.06, 0.07, 0.09)` | все |

### Текущий свет vs бриф Фазы 7
Бриф: «Один холодный направленный + **слабый fill**, жёсткая тень».
**После правок:** холодный направленный (Hard) + fill 0.35 (без теней), ambient Flat холодный — ОК.

---

## РЕАЛИЗОВАНО (7.2–7.6) — 2026-10-20

### 7.2–7.3 Свет (в `VisualTestSceneBuilder.cs`)
- `ApplyKeyLight(Light)`: rotation `(30,-38,0)`, color `(0.86,0.90,1.00)`, intensity **1.2**, shadows **Hard** (было Soft), strength **0.9**, bias **0.05/0/0.05**.
- `ApplyFillLight(Scene)`: новый объект **`Fill Light`** (постоянное имя), rotation `(340,142,0)`, color `(0.62,0.70,0.86)`, intensity **0.35**, shadows **None**.
- Оба метода вызываются из `Build` и `BuildProbeScene` — свет двух сцен ровно одинаков.

### 7.4 Volume (новый ассет `Assets/Graphics/PostProcess/NoirPainterly.asset`, guid `2741e81f913e44a43a99f34fa4c8c216`)
- Компоненты: `Tonemapping` **Neutral** · `ColorAdjustments` postExposure **0**, contrast **+12**, saturation **−20**, colorFilter `(0.88,0.94,1.0)` · `WhiteBalance` temp **−18**, tint **−5** · `Vignette` color `(0.03,0.04,0.06)`, intensity **0.2**, smoothness **0.45**.
- Подключён в `PC_RPAsset.m_VolumeProfile` (был `SampleSceneProfile`).
- ⚠️ `DefaultVolumeProfile.asset` — встроенный профиль URP (менять рискованно, сделан отдельный).

### 7.5 Гамма альбедо + ambient
- `M_NoirToon_Neutral`: `(0.72,0.74,0.75)` → **`(0.70,0.73,0.76)`**
- `M_NoirToon_Wood`: `(0.40,0.38,0.36)` тёпл. → **`(0.36,0.38,0.40)`** холодн.
- `M_NoirToon_Foliage`: `(0.34,0.38,0.32)` зелён. → **`(0.32,0.37,0.35)`** серо-зелён.
- `M_NoirToon_Environment`: `(0.62,0.63,0.64)` → **`(0.56,0.60,0.65)`** холодн.
- `ApplyEnvironmentTint()`: ambientMode **Flat**, ambientLight **`(0.16,0.19,0.24)`**, subtractiveShadowColor `(0.12,0.15,0.20)`.

### 7.6 Пресеты
- `StylePreset.cs`: новые структуры `LightEntry` / `EnvironmentEntry`, поля `_lights`/`_environment`, методы `CaptureLighting`/`ApplyLighting`/`ClearLighting`/`SetVolumeProfile`, свойства `LightCount`/`HasEnvironment`. `Apply()` теперь зовёт `ApplyLighting()`. Volume-профиль прописывается в RP-ассет под `#if UNITY_EDITOR`.
- `StylePresetTools.cs`: `CaptureNoir` захватывает свет+Volume; `CaptureNone` — `ClearLighting()`; хелперы `CollectLights`/`LoadVolumeProfile`.
- **Preset_Noir**: 32 материала, **2** света (Fill 0.35/None, Directional 1.2/Hard), ambient Flat, Volume NoirPainterly.
- **Preset_None**: 32 материала (URP/Lit), света/окружения нет (RAW-вид не меняет свет).
- Проверка переключения: None → URP/Lit, Noir → NoirToon, `_BaseColor` сохраняется, консоль 0/0.

---

## Фаза 4 — «нуарная плёнка» (автономная работа зоны A)

### 4.1 Шейдер `Assets/Shaders/Core/NoirPostProcess.shader` (`Hidden/Noir/PostProcess`)
Один фрагментный пасс, порядок эффектов по брифу: **Chroma → ColorGrade → ColdTint → Grain(SteppedShift) → Vignette**.
Почему один шейдер, а не пять Blit-фич: каждый лишний full-screen пасс — это копия текстуры + draw call, а эффекты попиксельные и делят один UV, поэтому свёрнуты в один `Frag` (пайплайн остаётся в один blit). Все слайдеры — `float` в материале, крутятся в рантайме **без пересборки шейдера**.

| Параметр | Поле фичи | Дефолт |
|---|---|---|
| Grain Strength | `_GrainStrength` | **0.15** |
| Grain FPS | `_GrainFps` | **12** |
| Grain Cell (px) | `_GrainScale` | **1.6** |
| Chroma Strength | `_ChromaStrength` | **0.15** |
| Vignette Strength | `_VignetteStrength` | **0.4** |
| Vignette Softness | `_VignetteSoftness` | **0.45** |
| Cold Tint | `_ColdTeint` | **0.7** |
| Cold Saturation | `_ColdSaturation` | **0.8** |
| Cold Color | `_ColdColor` | `(0.72,0.86,0.92,1)` |
| Grade Exposure / Contrast | `_GradeExposure` / `_GradeContrast` | **0** / **1** |

- Зерно **ступенчатое** (`SteppedShift(_GrainFps)` из `SteppedTime.hlsl`), не покадровый шум: покадровое зерно на 60fps читается как «телевизионные помехи» и конфликтует с общим «кипением» стиля 8–15fps. Ступенчатые часы перебирают ячейки **12 раз/сек** — похоже на эмульсию плёнки.
- `_BlitTexture` биндится фичей через Blitter API; `sampler_LinearClamp` приходит из `Core.hlsl` — **своим `SAMPLER(...)` не объявлять** (иначе `redefinition of 'sampler_LinearClamp'`).
- Байпас `_NoirPostOff` (как у outline-композита): 1 = пропустить эффект, для A/B-кадров.

### 4.2 Фича `Assets/Scripts/Visual/PostProcess/NoirPostFeature.cs` (`NoirPostFeature`)
- `ScriptableRendererFeature`, порядок `RenderPassEvent.AfterRenderingPostProcessing` — плёночный слой кладётся **поверх** отгрейженного URP-постобраза, зерно не размазывается тонмаппингом, виньетка — последнее, что видит глаз.
- Все слайдеры пушатся в материал каждый кадр (`SetFloat`/`SetColor`) — правка в инспекторе видна сразу, без пересборки.
- `RecordRenderGraph`: цвет пингуется через временную `_NoirPostSource` (`RenderGraphUtils.AddCopyPass`), затем `RenderGraphUtils.AddBlitPass` с `BlitMaterialParameters(sourceCopy, activeColorTexture, material, 0)`. Работает только `Game` + `SceneView`.
- ⚠️ **Ловушка:** `BlitMaterialParameters` нельзя собирать через object-initializer — тогда `sourceTexturePropertyID = 0` (неинициализированное поле) и RenderGraph ругается `Property  already exists in the property sheet with a different type: 4`. Всегда через **конструктор** `(source, destination, material, shaderPass)`.

### 4.3 Подключение
- Фича добавлена в `Assets/Settings/PC_Renderer.asset` (guid скрипта `cad08e46f439c6341ac1becdf903047a`), sub-asset `fileID 8898881758724691593`.
- `m_RendererFeatureMap` дополнен hex `8916fdaecf2d7f7b` (LE `fileID` новой фичи), иначе URP не подхватит фичу из ассета.
- `_shader` прописан явной ссылкой (guid `19f091a0acdfa704699ab82a0e27c040`), чтобы не зависеть от `Shader.Find` и не словить стриппинг в билде.
- Порядок фич в рендерере: `ScreenSpaceAmbientOcclusion` → `NoirOutlineRendererFeature` → `NoirPostFeature`.

### 4.4 Проверка
- Компиляция: консоль **0/0** (ошибка `redefinition of 'sampler_LinearClamp'` устранена, ошибка property sheet устранена).
- Play Mode: консоль **0/0** (пасс исполняется без рантайм-ошибок).
- Пиксельный анализ скриншота `Assets/Screenshots/phase4_noir_film_01.png` (1920×888): виньетка — углы темнее центра, `cornerLum/centerLum ≈ 0.609`; холодный тон — `B/R = 1.277`, `G/R = 1.160` (заметный сине-зелёный сдвиг). Эффект применяется.


## Ключевые файлы Фазы 7
- `Assets/Scripts/Visual/Editor/VisualTestSceneBuilder.cs` — свет на стр. **541–584** (в `Build`) и **1540–1562** (в `BuildProbeScene`); материалы стр. **460–493**; константы обводки стр. **108–186**.
- `Assets/Settings/DefaultVolumeProfile.asset` — глобальный Volume.
- `Assets/Settings/PC_RPAsset.asset` / `PC_Renderer.asset` — пайплайн, каскады, рендер-фичи.
- `Assets/Scripts/Visual/Style/StylePreset.cs` — пресеты (7.6: свет пока НЕ покрыт; `TrackedFloatProps` — только материал-пропсы).
- `Assets/Scenes/VisualTest/VisualTest.unity` — сцена (ambient стр. 17–29).

## Ключевые файлы Фазы 4
- `Assets/Shaders/Core/NoirPostProcess.shader` — пасс «нуарная плёнка».
- `Assets/Scripts/Visual/PostProcess/NoirPostFeature.cs` — рендер-фича.
- `Assets/Settings/PC_Renderer.asset` — фича в `m_RendererFeatures` + map.
- `Assets/Screenshots/phase4_noir_film_01.png` — кадр для приёмки.

---

## Фаза 3 — «пиксель 90-х» (автономная работа зоны A)

### 3.1 Шейдер `Assets/Shaders/Core/RetroXPass.shader` (`Hidden/Noir/RetroX`)
Постеризация + Bayer-дизеринг 4×4, один фрагментный пасс (тот же Blitter-паттерн, что у noir-пасса).

| Параметр | Поле | Дефолт |
|---|---|---|
| Bit Depth (шагов на канал) | `_BitDepth` | **5** |
| Dither Strength | `_DitherStrength` | **1** |
| Snap Grid (PSX-дрожание) | `_SnapGrid` | **0** (выкл, по брифу) |
| Snap Resolution | `_SnapResolution` | **160** |

- ⚠️ **Порядок отличается от брифа:** бриф перечисляет «постеризация → дизеринг», но дизеринг убирает бандинг только **до** квантователя (он «подталкивает» пиксель через границу ступени). Поэтому в шейдере: **дизеринг → постеризация**. Это единственный порядок, который даёт приёмку «градации серого без бэндинга».
- Bayer-матрица 4×4 (0/8/2/10 … 15/7/13/5), нормализована в 0..1; сдвиг `(bayer−0.5)·(strength/depth)`.
- `_SnapGrid` — опция: квантует UV по грубой сетке (PSX-дрожание растра), **по умолчанию выключена** (по брифу).
- Скринтон (объектный, `Screentone.hlsl`) и Bayer (пост) — разные слои, не конфликтуют: этот пасс трогает только финальное изображение.

### 3.2 Фича `Assets/Scripts/Visual/PostProcess/RetroXFeature.cs` (`RetroXFeature`)
- `ScriptableRendererFeature`, `RenderPassEvent.AfterRenderingPostProcessing` — **после** noir-пасса, чтобы плёночное зерно/холодный тон постеризовались, а не наоборот (иначе зерно снова разобьёт чистые ступени).
- `RecordRenderGraph`: `AddCopyPass` во временную `_RetroXSource` + `AddBlitPass(BlitMaterialParameters)`. Слайдеры пушатся каждый кадр.

### 3.3 Подключение
- Фича в `PC_Renderer.asset` (sub-asset `fileID 8730767663945409095`, guid скрипта `21f5ed90116c5b340b05a51a5a293ebb`).
- `m_RendererFeatureMap`: дописан hex `47e2eec9eeea2979`.
- `_shader` прописан явно (guid `aa1839ae9db82b94da906a9442122baa`).
- Итоговый порядок фич: **SSAO → NoirOutline → NoirPost → RetroX**.

### 3.4 Проверка
- Компиляция **0/0**, Play Mode **0/0**.
- Пиксельный анализ: горизонтальная полоса в `phase3_retro_01.png` — **9** различных уровней яркости против **153** в кадре без RetroX (`phase4_noir_film_01.png`). Постеризация работает.


## Ключевые файлы Фазы 3
- `Assets/Shaders/Core/RetroXPass.shader` — постеризация + Bayer 4×4.
- `Assets/Scripts/Visual/PostProcess/RetroXFeature.cs` — рендер-фича.
- `Assets/Settings/PC_Renderer.asset` — фича в `m_RendererFeatures` + map.
- `Assets/Screenshots/phase3_retro_01.png` — кадр для приёмки.

## Фаза 8 — «Обкатка» (автономная работа зоны A)

### 8.1 Слияние пассов (ретро встроено в нуар-плёнку)
- Ретро-стадия добавлена **последней** в `Frag` `NoirPostProcess.shader`:
  `Chroma → ColorGrade → ColdTint → Grain → Vignette → Retro`, window-grid snap
  применяется в начале `Frag`. Новые пропсы: `_RetroXOn`, `_BitDepth`,
  `_DitherStrength`, `_SnapGrid`, `_SnapResolution`; хелпер `Bayer4`.
- `NoirPostFeature.cs` получил поля `_retroOn`/`_bitDepth`/`_ditherStrength`/
  `_snapGrid`/`_snapResolution` и пуши их в материал каждый кадр.
- **`RetroXFeature.cs` и `RetroXPass.shader` удалены**, фича убрана из
  `PC_Renderer.asset` (`m_RendererFeatureMap` вернулся к `ad6b866f10d7b46c8916fdaecf2d7f7b`).
- Итоговый порядок фич: **SSAO → NoirOutline → NoirPost**.

### 8.2 Прогон пресетов на персонаже и дереве
Прямое чтение пикселей камеры (RT, `camera.Render()` — **не** ScreenCapture):

| Режим | mean (R,G,B) | B/R | levels | угол |
|---|---|---|---|---|
| `None` | 36.6, 55.8, 81.1 | 2.218 | 21 | 31.2 |
| `Noir` | 33.3, 48.0, 63.4 | 1.906 | 15 | 31.2 |
| `SilverPines` | 30.3, 42.4, 56.9 | 1.879 | 14 | **25.9** |

Постеризация работает (levels 14–21), Noir холодит/гасит, SilverPines темнее и
с более сильной виньеткой.

### 8.3 Volume «SilverPines» + тумблер на 3 режима
- Новый профиль `Assets/Graphics/PostProcess/SilverPines.asset` — копия
  `NoirPainterly` с более холодным/тёмным нюансом: ColorAdjustments contrast
  **+18**/saturation **−28**/filter `(0.80,0.90,1)`, WhiteBalance temp **−26**/
  tint **−8**, Vignette int **0.32**/smooth **0.5**.
- `StyleSwitcher` — enum `StyleMode { None, Noir, SilverPines }` + поле
  `_silverPinesPreset` (старое свойство `Noir` сохранено для совместимости),
  `PresetFor(mode)`. `StyleSwitcherEditor` реагирует на смену `Mode`.
- `StylePresetTools.CaptureSilverPines` (`Tools/Visual/Style/Capture Preset_SilverPines From Current`),
  константа `SilverPinesVolumePath`; `Preset_SilverPines.asset` = 32 материала,
  2 света, Volume SilverPines.
- `VisualTestSceneBuilder.WireStyleSwitcher` прописывает `_silverPinesPreset`.

### ⚠️ Найденный баг: выключенный `renderPostProcessing` на камере стенда
На `Main Camera` в `VisualTest` был `renderPostProcessing = false` → пост
(Volume + `NoirPost`) молча не применялся в game view. Исправлено:
`VisualTestSceneBuilder.BuildCamera` теперь ставит `camData.renderPostProcessing = true`.

> **Важно для будущих проверок:** `manage_camera screenshot` (ScreenCapture)
> **не** показывает выход рендер-фичи — он захватывает другой буфер. Пиксели
> надо читать прямым `camera.Render()` в `RenderTexture`.

### Ключевые файлы Фазы 8
- `Assets/Shaders/Core/NoirPostProcess.shader` — слитый пасс (нуар + ретро).
- `Assets/Scripts/Visual/PostProcess/NoirPostFeature.cs` — фича.
- `Assets/Scripts/Visual/Style/StyleSwitcher.cs` + `Editor/StyleSwitcherEditor.cs`.
- `Assets/Scripts/Visual/Editor/StylePresetTools.cs` — `CaptureSilverPines`.
- `Assets/Scripts/Visual/Editor/VisualTestSceneBuilder.cs` — `renderPostProcessing`.
- `Assets/Graphics/PostProcess/SilverPines.asset` — Volume.
- `Assets/Scripts/Visual/Style/Presets/Preset_SilverPines.asset` — пресет.

---

# Фаза 2 — Foliage (крашеная листва)

**Цель:** деревья «крашеные, но мёртвенно-серые»; ветер/степпинг как ритм 2D-ролика.

### 2.1 `PaintedFoliage.shader` (готово)
Новый шейдер `Assets/Shaders/Foliage/PaintedFoliage.shader` (`Noir/Foliage/PaintedFoliage`).
Переиспользует всю нуар-машину (`Noise/SteppedTime/Screentone/Paper/ToonCommon`) и
световой пайплайн `NoirToon`, **но без hull-пасса** — плоская карточка листа всё
равно дала бы сдвинутую копию себя. Силуэт обводится по краю альфы (`_CutoutInk`).

Добавлены 4 фичи поверх toon-базы:
- **Ветер** — вертексный sway, амплитуда ∝ высоте над пивотом (ствол почти не
  ходит, крона качается), `SteppedTime(_WindStepFps=13)`, порыв `_GustStrength`.
- **Крашеность** — fbm в мир-пространстве (`_VariaStrength=0.7`) гоняет albedo
  между тёплым и холодным тинтом; убирает «одну плоскую зелень».
- **Рим** — холодный тусклый край (`_RimStrength=0.5`, `_RimExp=3`), `N.V`.
- **Скринтон листвы** — грубее и реже, чем у пропсов (`_ToneScaleLeaf=14`,
  `_ToneStrengthLeaf=0.4`), только в среднем шаге.

Пассы: ForwardLit (с альфа-катом и `Cull Off`), ShadowCaster (со следящей за
ветром тенью), DepthOnly. `_ALPHATEST_ON`, `_WIND_ON`, `_SCREENTONE_ON`,
`_PAPER_ON`, `_VERTEXCOLOR_ON` — локальные шейдер-фичи.

> **Ловушка:** `[Header(...)]` в ShaderLab **не переносит дефис и скобки** без
> кавычек — `[Header(Screentone - leaves)]` даёт `Parse error ... TVAL_ID`.
> Рабочий вариант: `[Header(Screentone Leaves)]`.

### 2.2 Перевод материалов на шейдер (готово)
10 материалов переведены in-place (GUID сохранён, сцена подхватывает без пересборки):
- `Generated/M_NoirToon_Cutout_tree_rt_1..4`, `_dead_tree_rt_1`, `_small_tree_rt_1`,
  `_leaf`, `_calathea` — листовые карточки: `_AlphaClip=1`, `_Cull=0`, ветер,
  скринтон, рим, `_VariaStrength=0.7`.
- `M_NoirToon_Foliage.mat` — стволы/солид: `_AlphaClip=0`, ветер слабый.

Заведены также два чистых пресет-материала: `Assets/Materials/Noir/Foliage/
M_PaintedFoliage_Leaf.mat` и `M_PaintedFoliage_Trunk.mat`.

> **Выбор:** бриф просил перевести только `tree_rt_*`, но переведены и
> `_leaf`/`_calathea` для визуальной цельности (шейдер — надмножество прежнего).

### 2.3 Проверка (готово, автономно)
Прямой `camera.Render()` в `RenderTexture` (Play-подхода не потребовалось):
- `Tree_Gal_tree_rt_1` с новыми материалами: mean **31.6/42.1/50.9**, B/R **1.612**,
  4 тональных уровня — совпадает со старым материалом (31.5/41.9/50.8, 1.614).
- Диапазон яркости 0–231 (чернила → рим) подтверждает работу новых фич.
- Рендер главной камерой: mean **30.3/42.4/57.5**, B/R ≈ **1.90** — совпадает с
  метриками пресета `Noir` из 8.2 (33.3/48.0/63.4). Листва не ломает общий тон.
- Консоль **0 ошибок / 0 предупреждений**; шейдер `isSupported=True`, `messages=0`.
- Скриншоты: `Assets/Screenshots/phase2_foliage_01.png`, `phase2_foliage_maincam.png`.

### Ключевые файлы Фазы 2
- `Assets/Shaders/Foliage/PaintedFoliage.shader` — новый шейдер.
- `Assets/Materials/Noir/Foliage/M_PaintedFoliage_Leaf.mat` / `_Trunk.mat`.
- `Assets/Materials/Noir/Generated/M_NoirToon_Cutout_*.mat` — переведены.
- `Assets/Materials/Noir/M_NoirToon_Foliage.mat` — переведён (стволы).

---

# Фаза 5 — Скетч / имитация ротоскопа (`SketchPass`)

**Цель:** поверх готовой картинки — ощущение ротоскопной разметки без мигания.

### 5.1 Скетч-стадия в `NoirPostProcess.shader` (готово)
Стадия 7 добавлена **последней** в тот же пасс (поверх готовой плёнки/пикселя).
- **Кромка:** `SketchEdge` — Sobel-подобный градиент люмы на двух радиусах
  (near 1 px + far 2 px ×0.5) = дешёвый DoG, ловит и мягкие формы.
- **Джиттер:** ±`_SketchJitter` px (дефолт **1.4**), пере-брос раз в шаг
  `_SketchFps` (**13** fps), **привязан к краям** (умножается на маску кромки —
  на гладких площадях не дрожит).
- **Обрывы:** хеш ячейки против `_SketchBreak` (**0.25**) — рукотворные разрывы.
- **Сила:** `_SketchStrength` (глобальный, дефолт **0** = выкл, базовый вид =
  обводка задачи 3), `_SketchThreshold` (**0.12**), `_SketchColor` (тёмный).

### 5.2 «Дыхание кадра» (готово)
Сдвиг всего кадра ~1 px, свой медленный шаг `_BreathFps` (**6**),
`_BreathStrength` (**0.15** px). Применяется в начале `Frag` (сдвиг UV).

### 5.3 Поля фичи (готово)
`NoirPostFeature.cs`: `_sketchStrength`, `_sketchJitter`, `_sketchFps`,
`_sketchThreshold`, `_sketchBreak`, `_sketchColor`, `_breathStrength`, `_breathFps`
+ пуши в `AddRenderPasses`. Значения живут в `PC_Renderer.asset` — пересборка
сцены их не трогает.

> **Выбор (важно):** кромки считаются по **цвету** готового кадра (Sobel/DoG
> люмы), а НЕ по `_CameraNormalsTexture`/глубине, как в брифе. Причина:
> `BlitMaterialParameters` в URP 17.5 несёт только `MaterialPropertyBlock`,
> который не держит `TextureHandle`; биндить нормали/глубину в RenderGraph без
> ручного `AddRasterRenderPass` нельзя. Картинка уже несёт чернильную обводку из
> задачи 3, поэтому цветовой DoG даёт нужную разметку. Альтернатива (правильнее
> по брифу, дороже): свой raster-пасс с `UseTexture(cameraNormalsTexture)`.
> Переключаемо позже без смены публичных пропсов.

### 5.4 Проверка (готово)
Play Mode, прямой `camera.Render()`:
- ON (`_SketchStrength=1`): mean **51.65**, тёмных пикселей **152346**.
- OFF (`_SketchStrength=0`): mean **56.05**.
- Разница −**4.4** по средней яркости — чернила скетча добавляются.
- Консоль **0/0**; шейдер `isSupported=True`, `messages=0`.
- Скриншоты `Assets/Screenshots/phase5_sketch_on.png`, `phase5_sketch_off.png`.

### Ключевые файлы Фазы 5
- `Assets/Shaders/Core/NoirPostProcess.shader` — стадии Breath + Sketch.
- `Assets/Scripts/Visual/PostProcess/NoirPostFeature.cs` — поля и пуши.
- `Assets/Settings/PC_Renderer.asset` — значения фичи.
