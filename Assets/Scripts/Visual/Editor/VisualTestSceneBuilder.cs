using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Сборка тестовой сцены VisualTest (фаза 1 нуарного стиля).
// Зачем отдельным меню: сцену в проекте нельзя править руками (AGENTS.md),
// а наш стиль живёт в шейдере - смотреть его надо на реальных моделях при реальном свете.
//
// Tools/Visual/Build VisualTest Scene:
//   - создаёт материалы NoirToon (нейтральный/дерево/листва) в Assets/Materials/Noir;
//   - собирает сцену: камера, следящая за игроком, ключевой свет, пол, ящики;
//   - ставит ИГРОВОЙ ПРЕФАБ персонажа (Assets/Prefabs/Player_Old.prefab) со всеми
//     скриптами управления - по нему можно ходить WASD и осматривать стиль;
//   - ставит три варианта дерева/растительности, выбрать из них пользователь;
//   - все рендереры моделей переводит на NoirToon (текстуры FBX не мешают оценке стиля);
//   - нормализует модели по высоте, кроме префаба игрока (его масштаб не трогаем);
//   - сохраняет сцену в Assets/Scenes/VisualTest/VisualTest.unity и открывает её.
//
// Сцену создаёт ADDITIVELY и обязательно делает её активной: иначе декор уезжает
// в открытую у тебя сцену. Твоя сцена и её несохранённые правки не страдают.
//
// Tools/Visual/Clean VisualTest Leftovers - подчищает объекты сборщика, если они
// оказались в другой сцене (удаляет только по имени И наличию материала NoirToon).
public static class VisualTestSceneBuilder
{
    const string ScenePath = "Assets/Scenes/VisualTest/VisualTest.unity";
    const string MaterialFolder = "Assets/Materials/Noir";
    const string StylePresetFolder = "Assets/Scripts/Visual/Style/Presets";
    const string ShaderName = "Noir/Core/NoirToon";

    // Имя объекта fill-света. Ищем строго по нему: Fill ставится в сцену поверх
    // уже существующего key, и без имени повторная сборка создавала бы новый
    // источник каждый раз.
    const string FillLightName = "Fill Light";

    // Контейнер уличных фонарей (локальный тёплый свет + фейковый объёмный луч).
    // Одна общая группа: пересборка чистит её целиком, отдельные фонари не плодятся.
    const string StreetLightRootName = "Street Lights";
    // Готовый префаб фонаря из ассета Mono Limbo Simple Fake Volume: модель столба,
    // Point Light и объёмный конус луча уже собраны вместе. Экземпляр берём как есть
    // и лишь подкручиваем свет под холодную нуарную сцену.
    const string StreetLampPrefabPath = "Assets/Mono Limbo/Simple Fake Volume/Bonus/Sample Models/Pole Light.prefab";

    // Модели для проверки стиля.
    // Игрок - ГОТОВЫЙ префаб из основной сцены: со всеми скриптами, CharacterController
    // и аниматором. PlayerController самодостаточен (WASD напрямую, камера через
    // Camera.main, границы площадки по объекту "Ground"), поэтому по нему можно ходить.
    // ВНИМАНИЕ: папка называется `Prefab` (без s). С `Prefabs` LoadAssetAtPath
    // возвращает null и игрок просто не появляется в сцене.
    const string PlayerPrefabPath = "Assets/Prefab/Player_Old.prefab";

    // Статичная моделька-манекен для оценки стиля крупно (остаётся в сцене рядом
    // с игроком, чтобы видеть ступени и тон на человеке в покое).
    const string ShowcasePath = "Assets/Models/Characters/NPC/Characters_psx/Characters_psx/Models/Female/Character_17_Female_Police.fbx";

    // Три кандидата на роль дерева: ретро-пак (плоские карточки), большой tree_pack
    // и house plants. Какой пойдёт в игру - решает пользователь, поэтому все три в сцене.
    const string RetroTreePath = "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/Models/Low Res/other-formats/FBX/tree_rt_2.fbx";
    const string TreePackPath = "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/Models/Low Res/other-formats/FBX/tree_rt_4.fbx";

    // Остальные деревья пака - выставлены отдельной шеренгой, чтобы сравнить вид
    // разных карточек и сухих деревьев (для нуара сухие нужнее живых).
    // Текстуры подхватываются автоматически по имени материала (FindTreeTexture).
    const string TreeGalleryFolder = "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/Models/Low Res/other-formats/FBX/";
    static readonly string[] GalleryTreeFiles =
    {
        "tree_rt_1", "tree_rt_2_1", "tree_rt_3", "dead_tree_rt_1", "small_tree_rt_1"
    };
    const string PlantsPath = "Assets/Models/Props/Nature/psx-style-house-plants/source/plants.fbx";

    // Текстуры пака. В .mtl пути ПРОПИСАНЫ АБСОЛЮТНЫМИ ("C:/tree_rt_4.png"), таких
    // файлов на машине нет, поэтому FBX импортируется с материалами БЕЗ текстур, а
    // листва рисуется сплошным прямоугольником. Сами PNG лежат в паке, и имя файла
    // совпадает с именем материала ("tree_rt_4" -> "tree_rt_4.png"), поэтому
    // подставляем текстуру по имени слота.
    const string TreeTextureFolder = "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/Textures/Low Res";

    // --- Тест PSX-текстур (Tools/Visual/Build Texture Probe Scene) --------------
    // Отдельная сцена-стенд: как PSX-текстуры и РЕАЛЬНЫЕ ассеты читаются под
    // NoirToon. Сцена ИЗОЛИРОВАНА от VisualTest и его файл не трогает.
    // Текстуры при сборке переводятся в Point без мипов (PSX-резкость, EnsurePointImport):
    // bilinear+mips размывали пиксель-арт в «мыло».
    const string ProbeScenePath = "Assets/Scenes/VisualTest/TextureProbe.unity";
    const string ProbeMaterialFolder = "Assets/Materials/Noir/Probes";
    static readonly string[] ProbeTextures =
    {
        "Assets/Models/Building/Street/Diners/6twelve/textures/Bricks.jpeg",
        "Assets/Models/Building/Street/Diners/6twelve/textures/Concrete.jpeg",
        "Assets/Models/Building/Street/Diners/6twelve/textures/Asphalt.jpeg",
        "Assets/Models/Building/Street/Diners/6twelve/textures/Door.jpeg",
        "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/Textures/Low Res/tree_bark_rt_a.png",
    };

    // Игрок и следящая камера стенда. Смещение камеры взято РОВНО как в основной
    // сцене: там камера (0, 1.12, -4.39) стоит при игроке (0, 0.089, 0.72), то есть
    // 5.11 м позади и 1.03 м выше, и смотрит почти горизонтально (pitch -0.54°).
    // Стенд повторяет этот ракурс, чтобы текстуры читались в кадре как в игре.
    static readonly Vector3 ProbePlayerSpawn = new Vector3(0f, 0f, -4f);
    static readonly Vector3 ProbeFollowOffset = new Vector3(0f, 1.031f, -5.11f);
    static readonly Vector3 ProbeFollowLookAt = new Vector3(0f, 0.983f, 0f);

    // Реальные ассеты для стенда (фидбек: мало абстрактных кубов, нужны настоящие
    // модели под нуаром). Пропы - готовые префабы с реальным масштабом;
    // дом - FBX диорамы, распакованный из .rar (см. DinerStripNames).
    const string PropBarrelPath = "Assets/BrokenVector/LowPolyStoragePack/Prefabs/Barrel_01.prefab";
    const string PropCratePath = "Assets/BrokenVector/LowPolyStoragePack/Prefabs/Crate_01.prefab";
    const string DinerModelPath = "Assets/Models/Building/Street/Diners/_imported/DINER/Models/DINER.fbx";

    // DINER - это целая диорама-левел (309 объектов: здание + интерьер + улица,
    // 122x48x122 ед.), а не домик. Эти узлы - задник/террейн/озеленение, которые
    // раздувают габарит до 122 м и в стенде не нужны: убираем по префиксу имени,
    // остаётся само здание и интерьер.
    static readonly string[] DinerStripNames =
    {
        "Background", "Bush", "Grass", "Asphalt", "Fences", "Trees",
        "Lines", "guard_rails", "Sewer", "Moss", "Trash", "Dumpster", "Garbage_bag",
    };

    // Базовая толщина обводки. Подобрана по замеру в кадре: персонаж высотой
    // ~393 px, и при W=1.5 разброс толщины давал лишь ±0.18 px - линия стояла
    // как вклеенная. Субпиксельная линия к тому же не выглядит тонкой, она
    // выглядит пропавшей: соседние пиксели просто не попадают в одно место дважды.
    // Толщина обводки в пикселях на опорной дистанции. Это тонкая чернильная
    // линия, а не «обводка-меш»: при приближении камеры её толщину поднимает
    // NoirOutlineProximity (до 2x), на расстоянии — опускает (до 0.6x).
    const float OutlineWidthDefault = 2.8f;

    // Цвет обводки. Он сериализуется в .mat и переживает пересборку сцены,
    // поэтому раньше отладочная правка цвета молча выживала пересборку и
    // перекрашивала всю сцену. Здесь он задаётся явно каждый раз.
    // Чернильный тёмно-синий, а не чёрный: на почти чёрной сцене 0.04 пропадал.
    static readonly Color OutlineInkColor = new Color(0.06f, 0.07f, 0.09f);

    // Амплитуда «дыхания» толщины. 0.5+1.4n раздувало линию пятнами вчетверо,
    // 0.90+0.20n убивало её совсем. Здесь линия живёт в узком коридоре и дрожит,
    // но никогда не прыгает между «толсто» и «тонко».
    const float OutlineThicknessBase = 0.88f;
    const float OutlineThicknessVariation = 0.24f;

    // Минимальная толщина в пикселях. ВАЖНО: субпиксельная линия не выглядит тонкой,
    // она выглядит пропавшей - соседние пиксели просто не попадают в одно место дважды.
    // Ниже 1,5 px контур начинает теряться на кистях и сгибах локтей, где
    // силуэт сам по себе шириной в пиксель-два.
    const float OutlineMinWidth = 1.8f;

    // Сдвиг hull к камере по view-space z, м. Нужен на сгибах суставов, где
    // оболочка одной части проваливается внутрь соседней и контур рвётся.
    // МАЛЕНЬКОЕ значение намеренно: это подъём «через собственную глубину меша»,
    // а НЕ вынос обводки вперёд. Большой сдвиг (0.15 м) выталкивал hull перед всей
    // моделью, и игрок читался как отдельная тёмная фигура рядом с телом.
    // ShaderLab Offset для этой задачи не годится: URP использует reversed-Z,
    // где отрицательный offset двигает hull ОТ камеры, и контур забивался
    // перекрывающей геометрией на стыках.
    // Сдвиг hull в метрах по оси взгляда. ДОЛЖЕН быть меньше пикселя на экране,
    // иначе линия уезжает от силуэта: 0,03 м на дистанции 4 м - это примерно
    // 5,5 пикселя, и концентрически перестаёт совпадать с моделью на сгибах.
    const float OutlineDepthBias = 0.0015f;

    // Метры, на которых обводка имеет базовую толщину. Ближе - толще, дальше - тоньше.
    const float OutlineReferenceDistance = 6f;

    // Амплитуда раскачки линии в пикселях. Главный параметр "живой" обводки:
    // шейдер двигает контур боком на это значение, поэтому шум виден глазом.
    // Держим её МАЛЕНЬКОЙ относительно толщины линии: при 1,8 px на линии
    // в 2,5 px размах съедал 70% её ширины, и контур рассыпался на куски -
    // читалось как «обводка то есть, то нет». Ниже ~0,3 - мёртвая линия,
    // выше ~0,9 - снова рвётся. Для живой туси берём верхнюю границу.
    const float OutlineJitter = 0.6f;

    // --- Анимация обводки (живая тушь) -----------------------------------------
    // Ширина дышит между Min и Max. ВАЖНО: при _PulseAmount = 1 шейдер берёт ширину
    // ИЗ ЭТОГО ДИАПАЗОНА, а _OutlineWidth перестаёт на неё влиять. Поэтому диапазон
    // задан относительно OutlineWidthDefault, иначе ширину нельзя настроить в одном
    // месте - уже было так: _OutlineWidth подняли до 2,8, а линия осталась 2,5 px.
    const float OutlinePulseMinWidth = OutlineWidthDefault * 0.82f;   // 2,3 px
    const float OutlinePulseMaxWidth = OutlineWidthDefault * 1.25f;   // 3,5 px
    const float OutlinePulseAmount = 1.0f;
    // Скорость пульса. Ниже 0.4 - статично, выше 1.5 - заметное «дрожание».
    const float OutlinePulseSpeed = 0.6f;
    // Плотность туси внутри линии. Теперь это ТОН краски, а не альфа: линия непрозрачна,
    // потому что при альфе 0.85 и смешивании сквозь неё просвечивал фон - контур
    // читался как «полупрозрачный», а не как чернила.
    const float OutlineFillOpacity = 1.0f;

    // Сила контура по краю альфы у плоских карточек листвы.
    const float FoliageCutoutInk = 0.6f;

    // «Усиление» листвы. Текстуры пака тёмные (средняя яркость ~0.21), поэтому при
    // обычном _BaseColor 0.36 итоговый albedo падал до 0.08 и деревья были чёрными.
    // _BaseColor - единственный множитель albedo, поэтому он выше единицы.
    static readonly Color FoliageCutoutGain = new Color(2.5f, 2.7f, 2.4f);

    // Целевая яркость albedo для cutout-листвы. Гейн подбирается ПОД неё, а не
    // жёстким множителем: тёмные листья пака остаются на своём усилении, а светлые
    // (комнатные calathea/leaf, luma 0.25-0.29) придавливаются - иначе фиксированный
    // ×2.5 поднимал их albedo до ~0.7 и зелень выжигалась в пересвет.
    const float FoliageTargetLuma = 0.30f;

    // Кэш найденных текстур: один и тот же bark.png ищется для каждого слота и
    // каждой пересборки, а LoadAssetAtPath ходит на диск.
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> TreeTextureCache = new System.Collections.Generic.Dictionary<string, Texture2D>();

    [MenuItem("Tools/Visual/Build VisualTest Scene", false, 10)]
    static void BuildFromMenu()
    {
        Build(true);
    }

    // Тот же билдер без диалогов. Нужен, когда обычный вариант молча отменился
    // на вопросе "пересобрать?" - из-за этого сцена оставалась старой.
    [MenuItem("Tools/Visual/Rebuild VisualTest Scene (no questions)", false, 12)]
    static void RebuildFromMenu()
    {
        Build(false);
    }

    // Показывает ЧТО РЕАЛЬНО лежит в сцене: игрок, манекен, деревья.
    // Отвечает на вопрос "игрока нет" одной кнопкой, без догадок.
    [MenuItem("Tools/Visual/Check VisualTest Scene", false, 13)]
    static void CheckFromMenu()
    {
        Scene scene = FindLoadedScene(ScenePath);
        if (!scene.IsValid())
        {
            Debug.LogWarning("[VisualTest] Сцена " + ScenePath + " сейчас НЕ открыта. Открой её в Project или собери заново.");
            return;
        }

        System.Text.StringBuilder report = new System.Text.StringBuilder();
        report.AppendLine("[VisualTest] СОСТАВ сцены " + ScenePath + ":");
        int found = 0;

        foreach (string name in GeneratedNames)
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                count += CountByName(root, name);
            }
            report.AppendLine("    " + (count > 0 ? "OK  " : "НЕТ ") + " " + name + " x" + count);
            found += count;
        }

        // Скрипт управления: без него персонаж стоит как статуя.
        int controllers = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CharacterController cc in root.GetComponentsInChildren<CharacterController>())
            {
                controllers++;
            }
        }
        report.AppendLine("    " + (controllers > 0 ? "OK  " : "НЕТ ") + " CharacterController x" + controllers + " (это и есть ходьба)");

        Debug.LogWarning(report.ToString() + "    Всего объектов сборщика: " + found);
    }

    static int CountByName(GameObject root, string name)
    {
        int count = 0;
        if (root.name == name)
        {
            count++;
        }
        foreach (Transform child in root.transform)
        {
            count += CountByName(child.gameObject, name);
        }
        return count;
    }

    [MenuItem("Tools/Visual/Clean VisualTest Leftovers", false, 11)]
    static void CleanLeftovers()
    {
        Shader noirShader = Shader.Find(ShaderName);
        int removed = 0;

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene other = SceneManager.GetSceneAt(i);
            if (other.path == ScenePath)
            {
                continue;
            }

            foreach (GameObject go in other.GetRootGameObjects())
            {
                if (go.name == "VisualTest" || (System.Array.IndexOf(GeneratedNames, go.name) >= 0 && UsesNoirMaterial(go, noirShader)))
                {
                    Object.DestroyImmediate(go);
                    removed++;
                }
            }
        }

        Debug.Log(removed > 0
            ? "[VisualTest] Удалено объектов из других сцен: " + removed
            : "[VisualTest] Мусор в других сценах не найден.");
    }

    // Имена объектов, которые ставит сборщик. Нужны для чистки, если сборка
    // когда-то произошла не в той сцене (см. MoveToScene в Build).
    static readonly string[] GeneratedNames = { "Ground", "Crate_A", "Crate_B", "Sphere", "Player", "Character_Showcase", "Tree_Retro", "Tree_Pack", "Plant_House",
        "Tree_Gal_tree_rt_1", "Tree_Gal_tree_rt_2_1", "Tree_Gal_tree_rt_3", "Tree_Gal_dead_tree_rt_1", "Tree_Gal_small_tree_rt_1" };

    static bool UsesNoirMaterial(GameObject root, Shader noirShader)
    {
        if (noirShader == null)
        {
            return false;
        }

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader == noirShader)
            {
                return true;
            }
        }
        return false;
    }

    static Scene FindLoadedScene(string path)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene loaded = SceneManager.GetSceneAt(i);
            if (loaded.path == path)
            {
                return loaded;
            }
        }
        return default(Scene);
    }

    // Целевая сцена текущей сборки. static, потому что хелперы создания объектов
    // (примитивы, префабы, камера, свет) не должны тащить сцену параметром.
    static Scene s_Scene;

    // Переносит объект в целевую сцену. Только корни: Unity не даёт двигать
    // дочерние объекты между сценами ("Only root GameObjects can be moved").
    static void MoveToScene(GameObject go)
    {
        if (go != null && s_Scene.IsValid() && go.scene != s_Scene)
        {
            SceneManager.MoveGameObjectToScene(go, s_Scene);
        }
    }

    // Чистит сцену, не трогая keep (новый корень).
    static void ClearSceneExcept(Scene scene, GameObject keep)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go != keep)
            {
                Object.DestroyImmediate(go);
            }
        }
    }

    // Защита от потери ручных правок: перед очисткой сцены показываем, сколько
    // объектов будет удалено. Пересборка воссоздаёт сцену из кода, поэтому всё,
    // что добавлено вручную (модели, пропсы, свет), уходит безвозвратно.
    // false - пользователь отказался, сборку нужно прервать.
    static bool ConfirmSceneWipe(Scene scene, GameObject keep)
    {
        // Новая несохранённая сцена - очищать нечего ценного.
        if (string.IsNullOrEmpty(scene.path)) return true;

        GameObject[] roots = scene.GetRootGameObjects();
        int total = 0;
        string names = "";
        int shown = 0;
        foreach (GameObject r in roots)
        {
            if (r == keep) continue;
            total += r.GetComponentsInChildren<Transform>(true).Length;
            if (shown < 10)
            {
                names += (shown > 0 ? ", " : "") + r.name;
                shown++;
            }
        }
        if (total == 0) return true;

        return EditorUtility.DisplayDialog(
            "Пересборка сотрёт сцену",
            "Сцена будет очищена и пересобрана из кода: удалятся " + total +
            " объект(ов), включая всё, что добавлено вручную (модели, пропсы, свет).\n\n" +
            "Корневые объекты: " + names + (roots.Length - 1 > shown ? ", ..." : "") +
            "\n\nНезакоммиченные правки восстановить нельзя.",
            "Пересборать", "Отмена");
    }

    // Сборка сцены. ask = true - диалоги подтверждения, false - молча пересобрать.
    public static void Build()
    {
        Build(true);
    }

    public static void Build(bool ask)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[VisualTest] Сначала выйди из Play Mode.");
            return;
        }

        Shader noirShader = Shader.Find(ShaderName);
        if (noirShader == null)
        {
            Debug.LogError("[VisualTest] Шейдер " + ShaderName + " не найден. Проверь, что он импортирован без ошибок.");
            return;
        }

        // Если сцена уже открыта - пересобираем её на месте (Unity запрещает
        // сохранять в путь уже открытой сцены). Если просто лежит на диске - спрашиваем.
        Scene scene = FindLoadedScene(ScenePath);
        if (scene.IsValid())
        {
            if (ask && !EditorUtility.DisplayDialog(
                    "VisualTest уже открыта",
                    "Пересобрать сцену? Все её объекты будут удалены.",
                    "Пересобрать", "Отмена"))
            {
                return;
            }
        }
        else if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null && !EditorUtility.DisplayDialog(
                     "VisualTest уже существует",
                     "Перезаписать сцену " + ScenePath + "?",
                     "Перезаписать", "Отмена"))
        {
            return;
        }

        if (!scene.IsValid())
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
        }
        s_Scene = scene;

        // Корень создаём и переносим в целевую сцену ЯВНО, и только потом чистим.
        // Так сцена ни секунды не остаётся пустой: раньше при падении сборки
        // пользователь терял всё содержимое и не понимал почему.
        GameObject root = new GameObject("VisualTest");
        MoveToScene(root);

        if (!ConfirmSceneWipe(scene, root))
        {
            Object.DestroyImmediate(root);
            return;
        }

        // Старое содержимое удаляем, новый корень не трогаем.
        ClearSceneExcept(scene, root);

        // SetActiveScene - только удобство, чтобы CreatePrimitive сразу лёг куда надо.
        // В редакторе он может вернуть false, и это НЕ повод прерывать сборку:
        // каждый объект переносится в сцену руками (MoveToScene), а SetParent
        // сцену ребёнка не меняет - поэтому порядок "перенести, потом parenting".
        if (!SceneManager.SetActiveScene(scene))
        {
            Debug.LogWarning("[VisualTest] SetActiveScene вернул false - не критично, объекты переносятся в сцену явно.");
        }

        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialFolder);

        Material neutral = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Neutral.mat", new Color(0.70f, 0.73f, 0.76f));
        // Дерево: сдвинуто из ТЁПЛОГО коричневого (0.40,0.38,0.36) в холодный серо-
        // коричневый. Прежний цвет под холодным светом давал "согретую" середину
        // и спорил с синим key/fill - сцена распадалась на тёплый передний план и
        // холодный фон. Теперь канал B выше R: единая холодная гамма.
        Material wood = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Wood.mat", new Color(0.36f, 0.38f, 0.40f));
        // Листва: мёртвенно-серо-зелёная, холодная. Прежняя зелень (0.34,0.38,0.32)
        // читалась как живая трава; для нуара нужна "крашеная, но серо-зелёная".
        Material foliage = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Foliage.mat", new Color(0.32f, 0.37f, 0.35f));

        // ОКРУЖЕНИЕ БЕЗ ОБВОДКИ. Здания, полы, большие плоскости и реквизит обводятся
        // по-другому: их силуэт и так читается контрастом света, а hull-обводка на
        // больших поверхностях даёт двойной контур по стыкам панелей и «съедает»
        // углы. Поэтому для окружения hull выключен целиком, а форму держит тон,
        // бумага и свет. Обводка остаётся только на персонажах и на том, что должно
        // читаться как «нарисованный герой».
        // Пол/окружение: холодный серо-синий, канал B выше R и G - единая гамма
        // с key/fill. Прежний почти-нейтральный (0.62,0.63,0.64) под холодным
        // светом выглядел просто серым и не поддерживал общую синеву сцены.
        Material environment = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Environment.mat", new Color(0.56f, 0.60f, 0.65f));
        SetFloat(environment, "_OutlineOff", 1f);
        SetFloat(environment, "_InkStrength", 0.55f);
        SetFloat(environment, "_OutlineWidth", 1.0f);
        // На полу скринтон выключен общим дефолтом выше; зафиксировано явно,
        // потому что пол - одна большая плоскость, и даже слабый тон на ней
        // читается как грязь, а не как рисунок.
        SetFloat(environment, "_ScreentoneOn", 0f);

        // Листва и крона - двусторонняя геометрия. Внешняя обводка-оболочка на плоских
        // карточках даёт призрачный двойник, поэтому её выключаем: край рисует
        // внутренняя полоса чернил в NoirForwardLit.
        SetFloat(foliage, "_Cull", 0f);
        SetFloat(foliage, "_OutlineOff", 1f);
        SetFloat(foliage, "_OutlineWidth", 1.0f);
        SetFloat(foliage, "_InkStrength", 0.9f);
        SetFloat(foliage, "_ToneScale", 8.0f);
        foliage.enableInstancing = true;

        // Ящики - большие плоскости: тут контур виден сильнее всего, поэтому
        // толще линия и максимум внутренней половины обводки. Дырки в контуре
        // (_BreakThreshold) НЕ трогаем - обводка должна быть всегда.
        SetFloat(wood, "_OutlineWidth", 1.8f);
        SetFloat(wood, "_InkStrength", 1.0f);

        // Ящики - реквизит, не здание: оставляем обводку, она подчёркивает объём.
        // Если покажется лишней - переключается одной строкой на environment.

        // Ищем камеру/свет ТОЛЬКО в новой сцене: в проекте может быть открыта другая.
        Camera camera = null;
        foreach (Camera c in Object.FindObjectsByType<Camera>())
        {
            if (c.gameObject.scene == scene)
            {
                camera = c;
                break;
            }
        }
        if (camera == null)
        {
            camera = new GameObject("Main Camera").AddComponent<Camera>();
            MoveToScene(camera.gameObject);
        }

        // ТЕГ "MainCamera" - НЕ украшение, а условие работы игрока.
        // PlayerController в Start() делает cam = Camera.main.transform, а
        // Camera.main ищет ТОЛЬКО камеры с этим тегом. Без него:
        //   Start() падает с NullReferenceException на Camera.main.transform,
        //   и из-за падения Start() не доходит до конца - platformBounds остаётся
        //   пустым, границы площадки схлопываются в точку.
        //   Update() падает на cam.forward в GetCameraRelativeDirection, и потому
        //   НЕ ДОХОДИТ до cc.Move() - персонаж стоит колом.
        // Ставим тег и для найденной камеры: камера без тега в сцене - ровно та же
        // поломка. "MainCamera" - встроенный тег Unity, он есть всегда.
        camera.gameObject.tag = "MainCamera";
        camera.transform.position = new Vector3(-1.7f, 1.5f, -3.4f);
        camera.transform.LookAt(new Vector3(0f, 1.05f, 0f));
        camera.fieldOfView = 40f;
        // Небо - тёмный сине-серый, НЕ чёрный. Прежний 0.078 совпадал по тону с
        // _ShadowColor (0.078, 0.102, 0.118) и с контуром, поэтому верх кадра
        // выглядел залитой чернильной лужей, а не ночным небом. Пост-обработка
        // в тест-сцене выключена, HDR нет - фон рисуется ровно этим цветом.
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);

        // URP навешивает UniversalAdditionalCameraData сам, но в редакторе лучше явно.
        UniversalAdditionalCameraData camData = camera.GetComponent<UniversalAdditionalCameraData>();
        if (camData == null)
        {
            camData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        // Пост-обработка обязательна: без неё не работают ни глобальный Volume
        // (тонемап/контраст/виньетка), ни фича NoirPost в AfterRenderingPostProcessing
        // (нуарная плёнка + постеризация ретро). Раньше флаг не выставлялся - пост
        // молча не применялся в game view.
        camData.renderPostProcessing = true;

        Light key = null;
        foreach (Light l in Object.FindObjectsByType<Light>())
        {
            if (l.gameObject.scene == scene && l.type == LightType.Directional)
            {
                key = l;
                break;
            }
        }
        if (key == null)
        {
            key = new GameObject("Directional Light").AddComponent<Light>();
            key.type = LightType.Directional;
            MoveToScene(key.gameObject);
        }
        // Холодный свет из окна сверху-слева, жёсткая тень - база нуара.
        //
        // Наклон 30° вместо 42° - НЕ косметика, а условие появления третьего тона.
        // Ступени отсекаются по dot(N, направление НА свет). У поворота 42°
        // горизонтальная составляющая света = 0.743, а порог света _RampMid = 0.8.
        // У куба нет ни одной грани, которая смотрит выше 0.743 (все его нормали
        // лежат на осях, а верхняя грань смотрит вверх, а свет падает сверху),
        // поэтому СВЕТЛАЯ ступень на коробке была недостижима по геометрии:
        // ящики показывали ровно 2 тона, сколько ни крути пороги.
        // При 30° горизонтальная составляющая = 0.866 > 0.8, и наклонённая боковая
        // грань до неё дотягивается.
        // Земля при этом остаётся в средней ступени: её dot = sin(30°) = 0.5,
        // то есть внутри 0.22..0.8, скринтон на полу сохраняется.
        ApplyKeyLight(key);
        ApplyFillLight(scene);
        ApplyEnvironmentTint();

        // Пол: большая плоскость, чтобы судить скринтон и падающую тень.
        GameObject ground = CreatePrimitive(PrimitiveType.Cube, "Ground", root.transform, new Vector3(0f, -0.1f, 0f), new Vector3(16f, 0.2f, 16f));
        // Пол - окружение, обводки нет: большая плоскость под ногами только
        // забивается контуром по краям и портит читаемость сцены.
        ApplyMaterial(ground, environment);

        // Ящики: разные нормали под разными углами - видно, где ступени и скринтон ломаются.
        // Поворот вокруг Y не декоративный: у куба четыре боковые грани, и при
        // наклоне света 30° грань, повёрнутая на 30°, даёт dot = 0.866 и попадает
        // в СВЕТЛУЮ ступень, соседние уходят в тёмную, а верхняя (dot = 0.5)
        // остаётся в средней. Повёрнутые ящики показывают все три тона сразу,
        // неповёрнутый - только две.
        GameObject crateA = CreatePrimitive(PrimitiveType.Cube, "Crate_A", root.transform, new Vector3(-1.4f, 0.35f, 0.6f), new Vector3(0.7f, 0.7f, 0.7f));
        crateA.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
        ApplyMaterial(crateA, wood);

        GameObject crateB = CreatePrimitive(PrimitiveType.Cube, "Crate_B", root.transform, new Vector3(-0.7f, 0.25f, 1.0f), new Vector3(0.5f, 0.5f, 0.5f));
        crateB.transform.localRotation = Quaternion.Euler(0f, 210f, 0f);
        ApplyMaterial(crateB, wood);

        ApplyMaterial(CreatePrimitive(PrimitiveType.Sphere, "Sphere", root.transform, new Vector3(1.3f, 0.5f, 0.4f), Vector3.one), neutral);

        // Интерьерные пропсы для проверки стиля на бытовых предметах.
        GameObject Desk1 = InstantiateModel("Assets/Models/Interior/OFFICE/OFFICE/desks/desk1.fbx", "Desk1", root.transform, new Vector3(2.2f, 0f, 1.0f), 1.0f, neutral);
        GameObject OfficeChairBlack = InstantiateModel("Assets/Models/Interior/OFFICE/OFFICE/chairs/office_chair_black.fbx", "OfficeChairBlack", root.transform, new Vector3(2.4f, 0f, 0.3f), 1.0f, neutral);
        GameObject CouchBlue = InstantiateModel("Assets/Models/Interior/OFFICE/OFFICE/couches/couch_blue.fbx", "CouchBlue", root.transform, new Vector3(-2.8f, 0f, 0.8f), 1.0f, neutral);
        GameObject BookCase = InstantiateModel("Assets/Models/Interior/OFFICE/OFFICE/book_things/book_case.fbx", "BookCase", root.transform, new Vector3(-3.4f, 0f, 2.0f), 1.0f, neutral);
        GameObject CrtMonitor = InstantiateModel("Assets/Models/Props/Electronics/PSX Computer asset pack/PSX Computer asset pack/fbx/CrtMonitor.fbx", "CrtMonitor", root.transform, new Vector3(2.2f, 0.6f, 0.9f), 0.8f, neutral);
        GameObject WoodCrateInt = InstantiateModel("Assets/Models/Props/Clutter/psx-wood-box/source/psx wood crate.fbx", "WoodCrateInt", root.transform, new Vector3(-1.0f, 0f, -1.2f), 0.8f, neutral);
        GameObject Newspaper = InstantiateModel("Assets/Models/Props/Clutter/psx-style-newspaper/source/Newspaper.fbx", "Newspaper", root.transform, new Vector3(2.0f, 0.6f, 1.2f), 0.8f, neutral);

        // Игровой персонаж как ПРЕФАБ - со всеми скриптами и управлением.
        // targetHeight = 0: префаб не трогаем (у него своя анимация и физика).
        GameObject player = InstantiateModel(PlayerPrefabPath, "Player", root.transform, new Vector3(0f, 0f, 0f), 0f, neutral);

        // Манекен рядом: та же модель, но статичная - для сравнения с живым игроком.
        GameObject showcase = InstantiateModel(ShowcasePath, "Character_Showcase", root.transform, new Vector3(-1.7f, 0f, 1.4f), 1.8f, neutral);

        // Деревья и растения: три кандидата рядом, выбрать потом.
        // Листва - cutout: у слотов с альфой свой материал, остальные сплошные.
        GameObject treeRetro = InstantiateModel(RetroTreePath, "Tree_Retro", root.transform, new Vector3(3.2f, 0f, 1.6f), 4.2f, foliage, true);
        GameObject treePack = InstantiateModel(TreePackPath, "Tree_Pack", root.transform, new Vector3(5.6f, 0f, 0.2f), 4.6f, foliage, true);
        GameObject plantHouse = InstantiateModel(PlantsPath, "Plant_House", root.transform, new Vector3(-3.0f, 0f, 1.8f), 1.4f, foliage, true);

        // Шеренга остальных деревьев пака. Нужна, чтобы выбрать модель для игры:
        // одни и те же шум, контур и свет на всех сразу - видно, где карточка
        // ведёт себя лучше. Шаг 2.6 и высота 4.0, чтобы силуэты не слипались.
        //
        // Z = 5.2, а НЕ -4.2: камера стоит на z = -4.2 с обзором вдоль +Z, и деревья
        // на -4.2 оказывались ровно НА камере - крона заполняла весь экран и
        // расстояние до ближайшей точки давало 0 м, отсюда «мыло» вблизи.
        for (int i = 0; i < GalleryTreeFiles.Length; i++)
        {
            string file = GalleryTreeFiles[i];
            Vector3 pos = new Vector3(-5.2f + i * 2.6f, 0f, 5.2f);
            InstantiateModel(TreeGalleryFolder + file + ".fbx", "Tree_Gal_" + file, root.transform, pos, 4.0f, foliage, true);
        }

        // Пара уличных фонарей: локальный тёплый свет поверх холодной базы.
        BuildStreetLights(root.transform, wood);

        bool playerOk = false;
        if (player == null)
        {
            Debug.LogError("[VisualTest] ИГРОК НЕ ЗАГРУЖЕН, путь: " + PlayerPrefabPath);
        }
        else
        {
            // Проверяем ровно то, без чего персонаж не походит.
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc == null)
            {
                Debug.LogError("[VisualTest] На Player нет CharacterController - он не сдвинется.");
            }
            else
            {
                // CharacterController должен стоять ногами на полу, иначе капсула
                // уходит в землю и ходьба упирается в пол.
                cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
                player.transform.localPosition = new Vector3(0f, 0f, 0f);

                // Границы движения задаём ЯВНО, ссылкой на коллайдер пола.
                // Иначе PlayerController ищет объект по имени "Ground" через
                // GameObject.Find, а тот ищет по ВСЕМ загруженным сценам и берёт
                // первый попавшийся. В проекте есть SampleScene, и там "Ground"
                // встречается ДВАЖДЫ - можно было схватить не тот, и игрок
                // оказывался зажат в чужом прямоугольнике или в точке.
                BoxCollider groundBox = ground.GetComponent<BoxCollider>();
                if (groundBox == null)
                {
                    Debug.LogError("[VisualTest] У пола нет BoxCollider - границы движения не задать.");
                }
                else
                {
                    // В редакторе autoSyncTransforms выключен, поэтому collider.bounds
                    // отдаёт УСТАРЕВШИЙ кэш физики: пол выглядит как 1x1, хотя трансформ
                    // 16x16. Отчёт врал и уводил в сторону "пола нет". Синхронизируем
                    // перед замером - на Play Mode это не влияет, там движок делает сам.
                    Physics.SyncTransforms();
                    Bounds b = groundBox.bounds;
                    Debug.Log("[VisualTest] Границы движения от пола: X " + b.min.x.ToString("0.0") + ".." + b.max.x.ToString("0.0")
                        + ", Z " + b.min.z.ToString("0.0") + ".." + b.max.z.ToString("0.0")
                        + " (размер " + b.size.x.ToString("0.0") + "x" + b.size.z.ToString("0.0") + ")");
                }

                Debug.Log("[VisualTest] Player готов: CC h=" + cc.height + " r=" + cc.radius
                    + ", Animator=" + (player.GetComponentInChildren<Animator>() != null));
            }
            playerOk = cc != null;

            // Ссылка на коллайдер пола - после всех проверок, чтобы точно применилась.
            if (playerOk)
            {
                BoxCollider groundBox2 = ground.GetComponent<BoxCollider>();
                if (groundBox2 != null)
                {
                    PlayerController controller = player.GetComponent<PlayerController>();
                    if (controller != null)
                    {
                        controller.SetPlatformBounds(groundBox2);

                        // Игрок - ПРЕФАБ-ИНСТАНС, а ссылка на пол лежит в сцене.
                        // Прямое присваивание поля такому инстансу НЕ сохраняется:
                        // Unity не считает его override, и после перезагрузки сцены
                        // ссылка молча откатывается в null. Без этой строки отчёт
                        // показывал "ссылка задана", а на диске её не было.
                        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
                    }
                    else
                    {
                        Debug.LogError("[VisualTest] На Player нет PlayerController - управление не работает.");
                    }
                }
            }

            // Камера едет за игроком, иначе он уйдёт из кадра и смотреть шейдер нечем.
            VisualTestCameraFollow follow = camera.gameObject.GetComponent<VisualTestCameraFollow>();
            if (follow == null)
            {
                follow = camera.gameObject.AddComponent<VisualTestCameraFollow>();
            }
            follow.SetTarget(player.transform);

            // Проверка ровно той поломки, из-за которой игрок не двигался:
            // Camera.main существует ТОЛЬКО при теге MainCamera. Без него Update()
            // падает на cam.forward и не доходит до cc.Move() - тишина в консоли
            // не помогает, поэтому проверяем явно и печатаем в отчёт.
            if (Camera.main == null)
            {
                Debug.LogError("[VisualTest] Camera.main == null: тег MainCamera не стоит, игрок не поедет.");
            }
            else
            {
                Debug.Log("[VisualTest] Камера: тег " + camera.gameObject.tag + ", следует за игроком "
                    + player.name + ", высота " + camera.transform.position.y.ToString("0.00"));
            }
        }

        // Проверка: всё ли реально лежит в целевой сцене. Раньше промах сцены выглядел
        // как "весь декор в моей сцене", и это выяснялось только через час.
        int stray = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
        {
            if (t.gameObject.scene != scene)
            {
                stray++;
            }
        }
        if (stray > 0)
        {
            Debug.LogError("[VisualTest] " + stray + " объектов оказались не в сцене VisualTest. Скажи автору - это баг сборщика.");
        }

        // Последний рубеж: проверяем то, что реально попадёт в файл на диске.
        // Раньше сцена сохранялась «сделанной», а игрока в ней не было - и
        // выяснялось это только при запуске. Считаем рендереры под корнем и
        // отдельно требуем, чтобы игрок был не пустой оболочкой.
        int totalRenderers = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            totalRenderers++;
        }
        if (playerOk && totalRenderers < 3)
        {
            Debug.LogError("[VisualTest] В сцене всего " + totalRenderers
                + " рендереров - похоже, модели не загрузились, смотреть нечего.");
        }
        Debug.Log("[VisualTest] Проверка перед сохранением: объектов под корнем "
            + root.GetComponentsInChildren<Transform>().Length + ", рендереров " + totalRenderers
            + ", камера " + (Camera.main != null ? "MainCamera" : "БЕЗ ТЕГА"));

        // Игрок, манекен и реквизит-ящики. Деревья и растения не включаем: их
        // материалы сами отказываются от hull-обводки (_OUTLINE_OFF).
        WireOutlineSystem(root, new[] { player, showcase, crateA, crateB, Desk1, OfficeChairBlack, CouchBlue, BookCase, CrtMonitor, WoodCrateInt, Newspaper }, true);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Итог одной строкой: сцена может выглядеть нормально, а игрока в ней нет.
        Debug.LogWarning("[VisualTest] СЦЕНА СОБРАНА: " + ScenePath
            + "\n    Игрок (префаб): " + (playerOk ? "OK" : "НЕТ")
            + "\n    Манекен:          " + YesNo(showcase != null)
            + "\n    Tree_Retro:       " + YesNo(treeRetro != null)
            + "\n    Tree_Pack:        " + YesNo(treePack != null)
            + "\n    Plant_House:      " + YesNo(plantHouse != null)
            + "\n    Пол:             " + ground.name
            + "\n    Мимо сцены:       " + stray
            + "\n    Если Игрок: НЕТ - сцена старая, пересобери ещё раз.");

        s_Scene = default(Scene);
    }

    static string YesNo(bool value)
    {
        return value ? "OK" : "НЕТ";
    }

    // Раздаёт OutlineTarget выбранным объектам и вешает OutlineManager.
    //
    // Всё строго по ссылкам: менеджер сам ничего не ищет и не сканирует, поэтому
    // набор обводимых объектов задаётся здесь, в сборщике. Так же удобнее потом
    // вручную дописать реквизит - просто поставить галку в инспекторе.
    static void WireOutlineSystem(GameObject root, GameObject[] outlined, bool withStyleSwitcher = false)
    {
        GameObject system = root.transform.Find("OutlineSystem") != null
            ? root.transform.Find("OutlineSystem").gameObject
            : new GameObject("OutlineSystem");

        system.transform.SetParent(root.transform, false);

        OutlineManager manager = system.GetComponent<OutlineManager>();
        if (manager == null)
        {
            manager = system.AddComponent<OutlineManager>();
        }

        var targets = new System.Collections.Generic.List<OutlineTarget>();

        for (int i = 0; i < outlined.Length; i++)
        {
            GameObject go = outlined[i];
            if (go == null)
            {
                continue;
            }

            // Renderer, а не MeshRenderer: игрок и манекен - SkinnedMeshRenderer.
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);

            OutlineTarget target = go.GetComponent<OutlineTarget>();
            if (target == null)
            {
                target = go.AddComponent<OutlineTarget>();
            }

            // Приватные [SerializeField] ставим через SerializedObject - так же,
            // как это сделал бы инспектор, без рефлексии.
            var so = new SerializedObject(target);
            SerializedProperty renderersProp = so.FindProperty("_renderers");
            renderersProp.arraySize = renderers.Length;
            for (int r = 0; r < renderers.Length; r++)
            {
                renderersProp.GetArrayElementAtIndex(r).objectReferenceValue = renderers[r];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            targets.Add(target);
        }

        var managerSo = new SerializedObject(manager);
        SerializedProperty targetsProp = managerSo.FindProperty("_targets");
        targetsProp.arraySize = targets.Count;
        for (int t = 0; t < targets.Count; t++)
        {
            targetsProp.GetArrayElementAtIndex(t).objectReferenceValue = targets[t];
        }

        managerSo.ApplyModifiedPropertiesWithoutUndo();

        // Кэш строим сразу в редакторе, чтобы окно OutlineManager сразу показывало
        // реальные числа, а не нули до первого запуска.
        manager.BuildCache();

        if (withStyleSwitcher)
        {
            WireStyleSwitcher(system, manager);
        }

        int slots = 0;
        for (int t = 0; t < targets.Count; t++)
        {
            slots += targets[t].RendererCount;
        }

        Debug.Log("[VisualTest] Обводка: объектов " + targets.Count
            + ", рендереров в списках " + slots
            + ", менеджер взял " + manager.RendererCount
            + ", отфильтровал " + manager.SkippedCount);
    }

    // Вешает StyleSwitcher на объект обводки и прописывает пресеты ссылками.
    static void WireStyleSwitcher(GameObject system, OutlineManager manager)
    {
        StyleSwitcher switcher = system.GetComponent<StyleSwitcher>();
        if (switcher == null)
        {
            switcher = system.AddComponent<StyleSwitcher>();
        }

        StylePreset noir = AssetDatabase.LoadAssetAtPath<StylePreset>(StylePresetFolder + "/Preset_Noir.asset");
        StylePreset none = AssetDatabase.LoadAssetAtPath<StylePreset>(StylePresetFolder + "/Preset_None.asset");
        StylePreset silver = AssetDatabase.LoadAssetAtPath<StylePreset>(StylePresetFolder + "/Preset_SilverPines.asset");

        var so = new SerializedObject(switcher);
        so.FindProperty("_noirPreset").objectReferenceValue = noir;
        so.FindProperty("_nonePreset").objectReferenceValue = none;
        SerializedProperty silverProp = so.FindProperty("_silverPinesPreset");
        if (silverProp != null)
        {
            silverProp.objectReferenceValue = silver;
        }
        so.FindProperty("_outlineManager").objectReferenceValue = manager;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        // СНАЧАЛА в целевую сцену, потом parenting: SetParent сцену ребёнка не меняет.
        MoveToScene(go);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        return go;
    }

    // Загружает FBX/GLB/префаб, переводит все рендереры на материал и нормирует по высоте:
    // так сцена читается независимо от исходного масштаба и смещения модели.
    // targetHeight <= 0 - НЕ нормировать (так добавляется готовый префаб персонажа:
    // у него своя анимация и физика, масштаб и начало координат трогать нельзя).
    //
    // Молча проглатывать ошибку загрузки НЕЛЬЗЯ: без модели сцена собирается
    // внешне правильно, а игрока/дерева просто нет. Поэтому тут ретрай через
    // ImportAsset и громкий ERROR в консоль.
    static GameObject InstantiateModel(string assetPath, string name, Transform parent, Vector3 localPos, float targetHeight, Material material, bool cutoutFoliage = false)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            Debug.LogError("[VisualTest] Пустой путь модели для объекта " + name + ".");
            return null;
        }

        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (asset == null)
        {
            // Модель могла ещё не импортироваться - форсируем и пробуем один раз.
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }

        if (asset == null)
        {
            // Файл лежит на диске, но импортировать его нечем. Отдельный случай -
            // .glb/.gltf: их умеет импортировать только пакет glTFast, а его в
            // проекте нет, поэтому LoadAssetAtPath<GameObject> вернёт null сколько
            // угодно раз. Молчаливый null тут стоил бы часа угадывания.
            bool isGltf = assetPath.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase)
                       || assetPath.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase);
            if (isGltf)
            {
                Debug.LogError("[VisualTest] glTF-модель не импортируется: " + assetPath
                    + " (объект " + name + "). Нужен пакет glTFast в Packages/manifest.json -"
                    + " в проекте его нет. Возьми FBX-версию той же модели.");
            }
            else
            {
                Debug.LogError("[VisualTest] НЕ НАЙДЕНА модель " + assetPath + " (объект " + name + "). Проверь путь и переимпортируй ассет.");
            }
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
        if (instance == null)
        {
            instance = Object.Instantiate(asset);
        }
        if (instance == null)
        {
            Debug.LogError("[VisualTest] Не удалось создать экземпляр " + assetPath + " (объект " + name + ").");
            return null;
        }

        instance.name = name;
        MoveToScene(instance);
        instance.transform.SetParent(parent, false);
        if (cutoutFoliage)
        {
            ApplyFoliage(instance, material);
        }
        else
        {
            ApplyMaterial(instance, material);
        }

        if (targetHeight <= 0f)
        {
            instance.transform.localPosition = localPos;
        }
        else
        {
            Bounds bounds = CalcBounds(instance);
            float scale = targetHeight / Mathf.Max(bounds.size.y, 0.0001f);
            instance.transform.localScale = instance.transform.localScale * scale;

            bounds = CalcBounds(instance);
            instance.transform.localPosition = localPos + new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        }

        int renderers = instance.GetComponentsInChildren<Renderer>().Length;
        if (renderers == 0)
        {
            Debug.LogWarning("[VisualTest] " + name + " создан, но в нём НЕТ рендереров - видно нечего. Ассет: " + assetPath);
        }

        // Сколько submesh в модели. Больше одного - значит, у модели несколько
        // материалов, и если слотов меньше, часть геометрии молча не рисуется.
        int maxSubMeshes = 0;
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
        {
            int sub = SubMeshCount(r);
            if (sub > maxSubMeshes)
            {
                maxSubMeshes = sub;
            }
        }
        if (maxSubMeshes > 1)
        {
            Debug.Log("[VisualTest] " + name + ": submesh " + maxSubMeshes + " - материал разложен по всем слотам.");
        }

        return instance;
    }

    static Bounds CalcBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(Vector3.zero, Vector3.one);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds;
    }

    static void ApplyMaterial(GameObject root, Material material)
    {
        if (material == null)
        {
            return;
        }

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            // renderer.sharedMaterial = X сворачивает ВСЕ слоты в один. У модели с
            // несколькими submesh (кожа/глаза/одежда) слоты 1..N после этого
            // перестают рисоваться, и там, где они были, видно пустоту - те же
            // "дыры", о которых сообщают. Поэтому раскладываем материал по КАЖДОМУ
            // слоту, а их число берём из самого меша: меньше слотов, чем submesh,
            // означает, что часть геометрии просто не рисуется.
            int count = SubMeshCount(renderer);
            Material[] slots = new Material[count];
            for (int i = 0; i < count; i++)
            {
                slots[i] = material;
            }
            renderer.sharedMaterials = slots;
        }
    }

    // Сколько submesh у рендерера. Renderer сам это не знает - только меш.
    static int SubMeshCount(Renderer renderer)
    {
        SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
        if (skinned != null && skinned.sharedMesh != null)
        {
            return Mathf.Max(1, skinned.sharedMesh.subMeshCount);
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
        {
            return Mathf.Max(1, filter.sharedMesh.subMeshCount);
        }

        return 1;
    }

    // Листва в низкополигональных деревьях и растениях - это карточки с альфой:
    // в tree_rt_4.mtl у слота листвы прямо прописана map_d, а сам PNG - RGBA.
    // Раньше сборщик подставлял модели ОДИН сплошной материал, и альфа терялась:
    // листва рисовалась сплошными прямоугольниками - "ствол и плоскости".
    //
    // Здесь слоты раскладываются по наличию альфы: с альфой получают cutout-материал
    // с clip, без альфы (ствол, горшки) - сплошной. Три тона и скринтон - те же,
    // что на всех остальных материалах сцены.
    static void ApplyFoliage(GameObject root, Material solidFallback)
    {
        if (solidFallback == null)
        {
            return;
        }

        int cutoutSlots = 0;
        int solidSlots = 0;
        int lostSlots = 0;

        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            Material[] slots = renderer.sharedMaterials;
            if (slots == null || slots.Length == 0)
            {
                continue;
            }

            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                Material slot = slots[i];

                // Слот без текстуры (или текстура потерялась) - сначала пробуем найти
                // PNG по имени материала в паке, и только потом заливаем сплошным.
                Texture tex = slot != null ? slot.mainTexture : null;
                if (tex == null)
                {
                    tex = FindTreeTexture(slot);
                }

                if (tex == null)
                {
                    slots[i] = solidFallback;
                    solidSlots++;
                    lostSlots++;
                    changed = true;
                    continue;
                }

                if (!TextureHasAlpha(tex))
                {
                    // Ствол/горшки: альфы нет, cutout там не нужен и только вредит.
                    // Текстуру коры сознательно НЕ подставляем - нуар держится на
                    // плоских заливках, иначе ствол уедет в стилистику фототекстур.
                    slots[i] = solidFallback;
                    solidSlots++;
                    changed = true;
                    continue;
                }

                Material cutout = EnsureCutoutMaterial(tex, solidFallback);
                if (cutout != null)
                {
                    slots[i] = cutout;
                    cutoutSlots++;
                    changed = true;
                }
            }

            if (changed)
            {
                renderer.sharedMaterials = slots;
            }
        }

        if (lostSlots > 0)
        {
            // Молчаливый сплошной прямоугольник - ровно тот баг, который чиним.
            Debug.LogWarning("[VisualTest] " + root.name + ": " + lostSlots
                + " слотов без текстуры, залиты сплошным цветом - листва может выглядеть плоско.");
        }

        Debug.Log("[VisualTest] " + root.name + ": cutout-слотов " + cutoutSlots + ", сплошных " + solidSlots);
    }

    // Ищет текстуру пака по имени материала слота. Имя материала в FBX совпадает с
    // именем PNG: "tree_rt_4" -> "tree_rt_4.png" (листва, с альфой),
    // "tree_bark_rt_a" -> "tree_bark_rt_a.png" (кора, без альфы).
    static Texture2D FindTreeTexture(Material slot)
    {
        if (slot == null)
        {
            return null;
        }

        string matName = slot.name;
        if (string.IsNullOrEmpty(matName))
        {
            return null;
        }

        // Unity может импортировать имя с суффиксом (1), пробуем и чистую версию.
        string clean = matName;
        int paren = clean.IndexOf('(');
        if (paren > 0)
        {
            clean = clean.Substring(0, paren).Trim();
        }

        if (TreeTextureCache.ContainsKey(clean))
        {
            return TreeTextureCache[clean];
        }

        // Единственное проверенное место, где лежат нужные PNG.
        Texture2D found = AssetDatabase.LoadAssetAtPath<Texture2D>(TreeTextureFolder + "/" + clean + ".png");
        TreeTextureCache[clean] = found;
        return found;
    }

    // Есть ли в PNG альфа-канал. Читаем прямо из файла, а не гадаем по имени и не
    // полагаемся на настройки импорта: цветовой тип лежит в байте 25 блока IHDR
    // (6 = RGBA, 2 = RGB без альфы). Для не-PNG возвращаем false - листва просто
    // останется сплошной, как раньше, но без исключений.
    static bool TextureHasAlpha(Texture texture)
    {
        if (texture == null)
        {
            return false;
        }

        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            byte[] bytes = System.IO.File.ReadAllBytes(path);
            return bytes.Length > 25 && bytes[25] == 6;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    // Cutout-материал на базе сплошного: та же палитра и те же три тона, но
    // clip по альфе. Создаётся один раз на текстуру и лежит ассетом, поэтому
    // сцена не теряет материалы после перезагрузки редактора.
    static Material EnsureCutoutMaterial(Texture texture, Material solidBase)
    {
        string texPath = AssetDatabase.GetAssetPath(texture);
        string texName = System.IO.Path.GetFileNameWithoutExtension(texPath);
        string folder = MaterialFolder + "/Generated";
        string assetPath = folder + "/M_NoirToon_Cutout_" + texName + ".mat";

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(MaterialFolder, "Generated");
            }

            mat = new Material(solidBase);
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        mat.shader = Shader.Find(ShaderName);
        mat.SetTexture("_BaseMap", texture);
        // clip, а не blend: прозрачная сортировка рвёт листву на плоскостях.
        mat.SetFloat("_AlphaClip", 1f);
        mat.SetFloat("_Cutoff", 0.5f);
        mat.renderQueue = 2450;
        ApplyStyleDefaults(mat);

        // Листва - плоские карточки, поэтому инвертированный hull ВЫКЛЮЧЁН: на
        // плоскости он даёт не контур, а сдвинутую копию самой плоскости, то есть
        // висящий в воздухе прямоугольник. Обводку листвы рисует сам шейдер по краю
        // альфы (_CutoutInk), это и есть настоящий силуэт листа.
        // ВАЖНО: строка должна быть ПОСЛЕ ApplyStyleDefaults, тот ставит _OutlineOff=0.
        mat.SetFloat("_OutlineOff", 1f);
        mat.SetFloat("_CutoutInk", FoliageCutoutInk);

        // Leaf PNG из пака очень тёмные: средняя яркость ~0.21. При _BaseColor 0.36
        // albedo падал до 0.08, и после умножения на свет деревья были ЧЁРНЫМИ.
        // _BaseColor - единственный множитель albedo, поэтому здесь он выше единицы.
        // Гейн адаптивный: тёмные листья усиливаются до FoliageTargetLuma, светлые
        // придавливаются, чтобы не выжигаться (см. FoliageTargetLuma).
        float luma = AverageLuma(texture);
        float need = luma > 0.0001f ? FoliageTargetLuma / luma : 1f;
        float scale = Mathf.Min(1f, need / FoliageCutoutGain.r);
        Color gain = new Color(FoliageCutoutGain.r * scale, FoliageCutoutGain.g * scale, FoliageCutoutGain.b * scale, 1f);
        mat.SetColor("_BaseColor", gain);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Средняя яркость текстуры (Rec.709). Импортированные текстуры не readable,
    // поэтому считаем через промежуточный RenderTexture и ReadPixels, а не GetPixel.
    static float AverageLuma(Texture texture)
    {
        if (texture == null)
        {
            return 0f;
        }

        RenderTexture rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(texture, rt);
        RenderTexture.active = rt;
        Texture2D tmp = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tmp.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
        tmp.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color[] px = tmp.GetPixels();
        float sum = 0f;
        for (int i = 0; i < px.Length; i++)
        {
            sum += 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
        }

        UnityEngine.Object.DestroyImmediate(tmp);
        return px.Length > 0 ? sum / px.Length : 0f;
    }

    static Material CreateMaterial(Shader shader, string path, Color baseColor)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.SetColor("_BaseColor", baseColor);
            ApplyStyleDefaults(existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        Material material = new Material(shader);
        material.SetColor("_BaseColor", baseColor);
        ApplyStyleDefaults(material);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // Дефолты стиля, которые обязаны быть в КАЖДОМ материале.
    // Зачем: дефолт в .shader не применяется к уже созданному .mat - в нём лежат
    // старые сериализованные значения. Именно из-за этого старый контур с дырками
    // (_BreakThreshold=0.88) остался бы даже после правки шейдера.
    static void ApplyStyleDefaults(Material material)
    {
        // Контур ВСЕГДА есть: порог дырок = 1 (дырок нет), рваный край выключен.
        SetFloat(material, "_BreakThreshold", 1f);
        SetFloat(material, "_EdgeNoise", 0f);
        SetFloat(material, "_CarveOn", 0f);
        SetFloat(material, "_OutlineOff", 0f);
        // Жирная обводка + то, на каком расстоянии она имеет базовую толщину.
        // Значения в .mat сериализованы и переживают смену шейдера, поэтому их
        // обязательно нужно перезаписывать здесь, а не полагаться на дефолты.
        SetFloat(material, "_OutlineWidth", OutlineWidthDefault);
        SetFloat(material, "_OutlineRefDist", OutlineReferenceDistance);
        // Цвет линии задаём здесь же: без этого отладочный цвет из .mat переживал
        // пересборку сцены, и вся сцена оставалась покрашенной в мусорный цвет.
        if (material.HasProperty("_OutlineColor"))
        {
            material.SetColor("_OutlineColor", OutlineInkColor);
            EditorUtility.SetDirty(material);
        }
        // Пол ширины обязателен и заметен: без него на удалении линия уходит в
        // субпиксель и просто исчезает, а не становится тоньше.
        SetFloat(material, "_OutlineMinWidth", OutlineMinWidth);
        SetFloat(material, "_OutlineDepthBias", OutlineDepthBias);
        // Раскачка линии вбок - единственный параметр, который даёт ЖИВУЮ
        // обводку. Держим его заметным: при Jitter 0.8 размах составлял всего
        // ±0.4 px, и при 8 fps это читалось как статичная линия, а не как
        // перерисованный от руки штрих.
        SetFloat(material, "_Jitter", OutlineJitter);
        // --- Анимация обводки -------------------------------------------------
        // Пульс включён именно ЗДЕСЬ, а не только в OutlineManager: для состояния
        // Normal менеджер отдаёт исходный материал (лишние материалы в сцене
        // ломают батчинг), поэтому параметры анимации обязаны жить в .mat.
        SetFloat(material, "_PulseAmount", OutlinePulseAmount);
        SetFloat(material, "_PulseMinWidth", OutlinePulseMinWidth);
        SetFloat(material, "_PulseMaxWidth", OutlinePulseMaxWidth);
        SetFloat(material, "_PulseSpeed", OutlinePulseSpeed);
        SetFloat(material, "_FillOpacity", OutlineFillOpacity);
        // Внутренняя половина обводки включена.
        SetFloat(material, "_InkStrength", 0.85f);
        // ТРИ тона: тёмная тень -> средняя -> светлая. Значение средней ступени.
        SetFloat(material, "_MidLevel", 0.6f);
        // Границы ступеней. _RampMid - где средняя кончается и начинается светлая:
        // чем он выше, тем меньше светлой зоны и тем чище она выглядит.
        SetFloat(material, "_RampMid", 0.8f);
        SetFloat(material, "_RampDeep", 0.22f);
        // Тон ТОЧКАМИ, не штрихом. Диагональные линии под 45° на среднем тоне
        // читаются как полосы при любой лёгкости - глаз цепляется за непрерывную
        // линию. Сетка точек не имеет направления и читается как тон.
        SetFloat(material, "_ToneMode", 2f);
        // Скринтон живёт ТОЛЬКО в средней ступени: в тёмной тени точки сливались
        // в грязь, а на светлой - в пятна.
        //
        // Тон - это ТОН, а не пятна, поэтому два параметра держатся умеренно:
        //   _ToneInkMax - доля площади под точками (размер точки)
        //   _ToneDepth  - насколько темнеет закрытый пиксель
        // Если оба завысить, средняя ступень снова станет грязной.
        SetFloat(material, "_ToneScale", 8f);
        SetFloat(material, "_ToneCut", 0.15f);
        SetFloat(material, "_ToneStrength", 0.55f);
        SetFloat(material, "_ToneInkMax", 0.4f);
        SetFloat(material, "_ToneDepth", 0.5f);
        // Скринтон по умолчанию ВЫКЛ на всех материалах. Раньше дефолт шейдера был 1,
        // и тон молча наследовался ВСЕМ - из-за этого каждый объект в сцене
        // оказывался в точках, а пол (одна большая плоскость) выглядел грязью.
        // Включать точечно там, где тон действительно нужен.
        //
        // Пишем float по ИМЕНИ СВОЙСТВА (_ScreentoneOn), а не по имени keyword
        // (_SCREENTONE_ON): для [Toggle] Unity держит keyword включённым, пока float
        // свойства не равен нулю, поэтому ручные Enable/DisableKeyword откатывались.
        SetFloat(material, "_ScreentoneOn", 0f);
        // Кипение линии: 12 шагов в секунду, держим 2 шага. Это "перерисовка от
        // руки" в ротоскопическом темпе - достаточно быстро, чтобы глаз ловил
        // движение, но не настолько, чтобы контур дрожал как помехи.
        SetFloat(material, "_StepFps", 12f);
        SetFloat(material, "_StepHold", 2f);
    }

    static void SetFloat(Material material, string property, float value)
    {
        if (material.HasProperty(property))
        {
            material.SetFloat(property, value);
            EditorUtility.SetDirty(material);
        }
    }

    // Фаза 7: свет сцены вынесен в один метод, чтобы VisualTest и TextureProbe
    // держали РОВНО одинаковый свет (иначе сравнение "текстура под нуаром" мерит
    // другой свет и получается нечестным). Значения - эталон нуарной сцены.
    static void ApplyKeyLight(Light key)
    {
        key.transform.rotation = Quaternion.Euler(30f, -38f, 0f);
        key.color = new Color(0.86f, 0.90f, 1f);
        key.intensity = 1.2f;
        // Жёсткая тень - требование брифа фазы 7. Soft-фильтр размазывал границу
        // тени на несколько пикселей и убивал "графичность" нуара; Hard + 4096
        // shadowmap даёт чистый резкий край, как в графическом романе.
        key.shadows = LightShadows.Hard;
        key.shadowStrength = 0.9f;
        // Сдвиги задаются в МЕТРАХ и нормали, и константа. Старые значения
        // normalBias = 1.5 и bias = 1.0 сдвигали выборку тени на полтора метра
        // в сторону нормали, и тень игрока на полу буквально отходила от него и
        // ехала рядом. Чтобы тень примыкала к ногам, сдвиг должен быть порядка
        // сантиметра, а не метра.
        // 0.05/0.02 оставляли микрозазор у ступней и делали край тени «ползучим»
        // при шаге анимации (нормали скелета наклонены), поэтому normalBias = 0,
        // а акне от неё компенсируется именно глубиной: shadowBias = 0.05.
        key.shadowNormalBias = 0f;
        key.shadowBias = 0.05f;
        key.shadowNearPlane = 0.05f;
    }

    // Слабый fill: второй направленный БЕЗ теней, с противоположной стороны.
    // Зачем: тёмная ступень тона без него проваливалась в плоскую заливку
    // _ShadowColor (0.078, 0.102, 0.118) - силуэты в тени теряли форму. Fill
    // обходит заднюю-левую сторону, чтобы читались края и затылки, но намеренно
    // СЛАБЫЙ (0.35): сильный fill задирает тёмную ступень в среднюю и ломает
    // три-тоновую разбивку. Fill не отбрасывает тени - иначе появился бы второй
    // комплект теней и сцена стала бы грязной.
    static void ApplyFillLight(Scene scene)
    {
        Light fill = null;
        foreach (Light l in Object.FindObjectsByType<Light>())
        {
            if (l.gameObject.scene == scene && l.type == LightType.Directional && l.name == FillLightName)
            {
                fill = l;
                break;
            }
        }

        if (fill == null)
        {
            fill = new GameObject(FillLightName).AddComponent<Light>();
            fill.type = LightType.Directional;
            MoveToScene(fill.gameObject);
        }

        // Направление примерно противоположно key (снизу-сзади-справа), чуть выше
        // горизонта, чтобы давал мягкий контровой подсвет контурам.
        fill.transform.rotation = Quaternion.Euler(340f, 142f, 0f);
        fill.color = new Color(0.62f, 0.70f, 0.86f);
        fill.intensity = 0.35f;
        fill.shadows = LightShadows.None;
        fill.shadowStrength = 0f;
    }

    // Фаза 7: холодная гамма окружения. Ambient mode = Flat, чтобы туман/nебо
    // скайбокса не подмешивали тёплый низ сцены. Ground-цвет старой сцены был
    // КОРИЧНЕВАТЫЙ (0.047, 0.043, 0.035) - тёплая дымка снизу противоречила
    // холодной палитре и "согревала" тени. Здесь всё окружение - сине-серое.
    // Значения умеренные: ambient - ЭТО заполнение теней, а не свет; если задрать,
    // тёмная ступень тона поднимется и три-тоновая разбивка снова пропадёт
    // (см. комментарий про _RampMid в ApplyKeyLight).
    static void ApplyEnvironmentTint()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.19f, 0.24f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.subtractiveShadowColor = new Color(0.12f, 0.15f, 0.20f);
    }

    // Пара уличных фонарей для локального тёплого света поверх холодной базы.
    // Зачем в нуаре: чистый холодный key + fill даёт ровную холодную сцену, но
    // "живого" пятна света на ней нет - взгляд не за что зацепить. Тёплый локальный
    // источник справа/слева даёт цветовой контраст (холод/тепло) и объёмный луч,
    // это классический приём нуара. Свет намеренно локальный и умеренный: он не
    // должен поднять тёмную ступень тона всей сцены, только осветить ближнюю зону.
    //
    // Источник - готовый префаб из ассета Mono Limbo Simple Fake Volume (модель
    // столба + Point Light + объёмный конус луча собраны в одном объекте). Экземпляр
    // масштабируется по высоте и переводится на нуарный материал столба.
    static void BuildStreetLights(Transform root, Material lampMat)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(StreetLampPrefabPath);
        if (asset == null)
        {
            Debug.LogWarning("[VisualTest] Не найден префаб фонаря " + StreetLampPrefabPath + " - уличный свет пропущен.");
            return;
        }

        // Общая группа: на повторной сборке старую удаляем, чтобы фонари не плодились.
        Transform existing = root.Find(StreetLightRootName);
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }
        GameObject group = new GameObject(StreetLightRootName);
        MoveToScene(group);
        group.transform.SetParent(root, false);

        // Два фонаря по краям площадки: слева-впереди и справа-позади. Позиции
        // выбраны так, чтобы пятна света не перекрывали друг друга и попадали
        // в кадр следящей камеры.
        Vector3[] positions =
        {
            new Vector3(-4.6f, 0f, 1.2f),
            new Vector3(4.2f, 0f, -1.4f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject lamp = InstantiateModel(StreetLampPrefabPath, "StreetLamp_" + (i + 1), group.transform, positions[i], 4.0f, lampMat);
            if (lamp == null)
            {
                continue;
            }

            // Тёплый локальный акцент. Префабный Point Light слабый (0.2) и белый -
            // поднимаем яркость и красим в тёплый, чтобы давал нуарный контраст
            // с холодной базой. Range достаточный, чтобы пятно читалось, но не
            // заливало всю сцену.
            foreach (Light l in lamp.GetComponentsInChildren<Light>(true))
            {
                l.color = new Color(1f, 0.82f, 0.60f);
                l.intensity = 1.6f;
                l.range = 7f;
                l.shadows = LightShadows.None;
            }
        }

        int lamps = group.transform.childCount;
        if (lamps == 0)
        {
            Debug.LogWarning("[VisualTest] Уличные фонари не созданы.");
        }
        else
        {
            Debug.Log("[VisualTest] Уличных фонарей: " + lamps);
        }
    }

    static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(path.Substring(0, path.LastIndexOf('/')), path.Substring(path.LastIndexOf('/') + 1));
        }
    }

    // ===== Тест PSX-текстур: отдельная сцена-стенд =============================
    // Стенд «текстуры + реальные ассеты» под нуаром:
    //   Блок A (X -0.9/+0.9, Z -1.0): ПАРА кубов на одной текстуре - RAW (URP/Lit)
    //     vs Noir (скринтон ВКЛ) - референс «до/после» стиля.
    //   Блок B (Z 0.6): ПАРА форм (сфера + панель) на той же текстуре под Noir -
    //     как текстура ложится на изгиб и на плоскость.
    //   Реальные ассеты (Z 3..10): бочка и ящик (BrokenVector), дом - диорама DINER
    //     из .rar без задника/террейна.
    // Обводку вешаем только на нуарные объекты стенда: RAW - это URP/Lit, своего
    // контура у него нет, и в общий менеджер его добавлять незачем.
    // Текстуры при сборке переводятся в Point без мипов (PSX-резкость), см.
    // EnsurePointImport: bilinear+mips размывали пиксель-арт в «мыло».
    [MenuItem("Tools/Visual/Build Texture Probe Scene", false, 14)]
    static void BuildProbeSceneFromMenu()
    {
        BuildProbeScene(true);
    }

    // Тот же стенд без диалогов: обычный вариант молча отменяется на вопросе
    // "пересобрать?", и сцена остаётся старой.
    [MenuItem("Tools/Visual/Rebuild Texture Probe Scene (no questions)", false, 15)]
    static void RebuildProbeSceneFromMenu()
    {
        BuildProbeScene(false);
    }

    static void BuildProbeScene(bool ask)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[TextureProbe] Сначала выйди из Play Mode.");
            return;
        }

        Shader noirShader = Shader.Find(ShaderName);
        if (noirShader == null)
        {
            Debug.LogError("[TextureProbe] Шейдер " + ShaderName + " не найден.");
            return;
        }

        Scene scene = FindLoadedScene(ProbeScenePath);
        if (scene.IsValid())
        {
            if (ask && !EditorUtility.DisplayDialog(
                    "TextureProbe уже открыта",
                    "Пересобрать сцену? Все её объекты будут удалены.",
                    "Пересобрать", "Отмена"))
            {
                return;
            }
        }
        else if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ProbeScenePath) != null && !EditorUtility.DisplayDialog(
                     "TextureProbe уже существует",
                     "Перезаписать сцену " + ProbeScenePath + "?",
                     "Перезаписать", "Отмена"))
        {
            return;
        }

        if (!scene.IsValid())
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
        }
        s_Scene = scene;

        GameObject root = new GameObject("TextureProbe");
        MoveToScene(root);

        if (!ConfirmSceneWipe(scene, root))
        {
            Object.DestroyImmediate(root);
            return;
        }
        ClearSceneExcept(scene, root);
        SceneManager.SetActiveScene(scene);

        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialFolder);
        EnsureFolder(ProbeMaterialFolder);

        // Камера СЛЕДЯЩАЯ (VisualTestCameraFollow): цель стенда - ходить по нему WASD
        // и осматривать текстуры с разных дистанций, а не ровный кадр сетки. Смещение
        // задаётся как в основной сцене (см. ProbeFollowOffset/ProbeFollowLookAt).
        // Имя уникальное, чтобы отличать эту камеру, когда рядом открыта VisualTest.
        Camera camera = null;
        foreach (Camera c in Object.FindObjectsByType<Camera>())
        {
            if (c.gameObject.scene == scene)
            {
                camera = c;
                break;
            }
        }
        if (camera == null)
        {
            camera = new GameObject("Probe Camera").AddComponent<Camera>();
            MoveToScene(camera.gameObject);
        }
        camera.gameObject.name = "Probe Camera";
        camera.gameObject.tag = "MainCamera";
        camera.fieldOfView = 50f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);
        if (camera.GetComponent<UniversalAdditionalCameraData>() == null)
        {
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }

        // Свет - ровно настройки VisualTest: иначе "текстура под нуаром" мерила бы
        // другой свет, и сравнение с готовой сценой было бы нечестным.
        Light key = null;
        foreach (Light l in Object.FindObjectsByType<Light>())
        {
            if (l.gameObject.scene == scene && l.type == LightType.Directional)
            {
                key = l;
                break;
            }
        }
        if (key == null)
        {
            key = new GameObject("Directional Light").AddComponent<Light>();
            key.type = LightType.Directional;
            MoveToScene(key.gameObject);
        }
        ApplyKeyLight(key);
        ApplyFillLight(scene);
        ApplyEnvironmentTint();
        // Пол - материал окружения (без обводки и скринтона), как в VisualTest.
        Material environment = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Environment.mat", new Color(0.56f, 0.60f, 0.65f));
        SetFloat(environment, "_OutlineOff", 1f);
        SetFloat(environment, "_InkStrength", 0.55f);
        SetFloat(environment, "_OutlineWidth", 1.0f);
        SetFloat(environment, "_ScreentoneOn", 0f);
        // Пол 30x30: дом-диорама после обрезки задника всё равно широкий, на прежних
        // 16x16 он стоял бы в воздухе.
        GameObject ground = CreatePrimitive(PrimitiveType.Cube, "Ground", root.transform, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 30f));
        ApplyMaterial(ground, environment);

        // Игровой персонаж как ПРЕФАБ - со скриптами управления: по стенду можно
        // ХОДИТЬ (WASD) и осматривать текстуры с разных ракурсов. targetHeight = 0:
        // масштаб и начало координат префаба не трогаем. Материал нейтральный, как у
        // игрока в VisualTest: свои текстуры персонажа под замер стенда не мешаем
        // (и заодно они не попадают в Point-переимпорт ниже).
        Material neutral = CreateMaterial(noirShader, MaterialFolder + "/M_NoirToon_Neutral.mat", new Color(0.70f, 0.73f, 0.76f));
        GameObject player = InstantiateModel(PlayerPrefabPath, "Player", root.transform, ProbePlayerSpawn, 0f, neutral);
        if (player == null)
        {
            Debug.LogError("[TextureProbe] ИГРОК НЕ ЗАГРУЖЕН, путь: " + PlayerPrefabPath);
        }
        else
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc == null)
            {
                Debug.LogError("[TextureProbe] На Player нет CharacterController - он не сдвинется.");
            }
            else
            {
                cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
                player.transform.localPosition = ProbePlayerSpawn;
            }

            // Границы движения - ссылкой на коллайдер пола, а не поиском по имени:
            // GameObject.Find("Ground") берёт первый "Ground" по ВСЕМ сценам, а в
            // SampleScene их два - игрок получил бы чужой прямоугольник.
            BoxCollider groundBox = ground.GetComponent<BoxCollider>();
            PlayerController controller = player.GetComponent<PlayerController>();
            if (groundBox == null || controller == null)
            {
                Debug.LogError("[TextureProbe] Нет коллайдера пола или PlayerController - границы движения не задать.");
            }
            else
            {
                // В редакторе autoSyncTransforms выключен: сразу после создания пола
                // collider.bounds отдаёт устаревший кэш физики (1x1 вместо 30x30).
                // Синхронизируем перед замером - в Play Mode движок делает это сам.
                Physics.SyncTransforms();
                controller.SetPlatformBounds(groundBox);
                // Игрок - префаб-инстанс: прямая запись поля не сохраняется без явной записи модификаций.
                PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            }

            // Камера едет за игроком на том же расстоянии, что в основной сцене.
            VisualTestCameraFollow follow = camera.gameObject.GetComponent<VisualTestCameraFollow>();
            if (follow == null)
            {
                follow = camera.gameObject.AddComponent<VisualTestCameraFollow>();
            }
            follow.Configure(ProbeFollowOffset, ProbeFollowLookAt);
            follow.SetTarget(player.transform);

            Debug.Log("[TextureProbe] Игрок готов: CC h=" + (cc != null ? cc.height : 0f).ToString("0.00")
                + ", камера следит (MainCamera=" + (Camera.main != null) + ").");
        }

        var noirProbes = new System.Collections.Generic.List<GameObject>();

        // --- Блок A: ПАРА кубов на одной текстуре - RAW (URP/Lit) vs Noir, референс
        // «до/после». Раньше была сетка 5 текстур x 3 варианта; задача найдена,
        // держим минимум, чтобы не заслонять реальные ассеты.
        Texture2D probeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ProbeTextures[0]);
        string probeTexName = System.IO.Path.GetFileNameWithoutExtension(ProbeTextures[0]);
        if (probeTex == null)
        {
            Debug.LogError("[TextureProbe] Текстура не найдена: " + ProbeTextures[0]);
        }
        else
        {
            EnsurePointImport(probeTex);
        }
        Material rawCube = CreateLitProbeMaterial(ProbeMaterialFolder + "/M_Probe_RAW_" + probeTexName + ".mat", probeTex);
        Material noirCubeMat = CreateProbeMaterial(noirShader, ProbeMaterialFolder + "/M_Probe_Noir_" + probeTexName + ".mat", Color.white, probeTex);
        // Скринтон ВЫКЛ на стенде: halftone-точки в полутени забивают саму текстуру,
        // а цель стенда - оценить, как текстура читается под нуаром.
        SetFloat(noirCubeMat, "_ScreentoneOn", 0f);

        GameObject cubes = new GameObject("Cubes");
        MoveToScene(cubes);
        cubes.transform.SetParent(root.transform, false);

        const float cubeSize = 0.8f;
        MakeProbeShape(PrimitiveType.Cube, cubes.transform, "RAW", new Vector3(-0.9f, cubeSize * 0.5f, 0f), new Vector3(cubeSize, cubeSize, cubeSize), rawCube);
        GameObject noirCube = MakeProbeShape(PrimitiveType.Cube, cubes.transform, "Noir", new Vector3(0.9f, cubeSize * 0.5f, 0f), new Vector3(cubeSize, cubeSize, cubeSize), noirCubeMat);
        if (noirCube != null)
        {
            noirProbes.Add(noirCube);
        }

        // --- Блок B: ПАРА форм (сфера + панель) на той же текстуре, Noir. Смотрим,
        // как текстура ложится на изгиб и на плоскость. Панель - тонкий куб, а не
        // Quad: у куба нет проблем с отсечением задних граней.
        Material geomNoir = CreateProbeMaterial(noirShader, ProbeMaterialFolder + "/M_Probe_Noir_geo.mat", Color.white, probeTex);
        SetFloat(geomNoir, "_ScreentoneOn", 0f);

        GameObject shapes = new GameObject("Shapes");
        MoveToScene(shapes);
        shapes.transform.SetParent(root.transform, false);

        GameObject noirSphere = MakeProbeShape(PrimitiveType.Sphere, shapes.transform, "Sphere", new Vector3(-0.9f, 0.5f, 0f), new Vector3(1f, 1f, 1f), geomNoir);
        if (noirSphere != null)
        {
            noirProbes.Add(noirSphere);
        }
        GameObject noirPanel = MakeProbeShape(PrimitiveType.Cube, shapes.transform, "Panel", new Vector3(0.9f, 0.7f, 0f), new Vector3(1.6f, 1.4f, 0.06f), geomNoir);
        if (noirPanel != null)
        {
            noirProbes.Add(noirPanel);
        }

        // Кубы/формы ближе к камере, реальные ассеты - глубже.
        cubes.transform.localPosition = new Vector3(0f, 0f, -1.0f);
        shapes.transform.localPosition = new Vector3(0f, 0f, 0.6f);

        // --- Реальные ассеты. Материалы сохраняют текстуру каждого слота, поэтому
        // один кэш на все объекты: 300+ слотов диорамы не должны наплодить дублей.
        var assetMatCache = new System.Collections.Generic.Dictionary<Material, Material>();
        Material assetFallback = CreateProbeMaterial(noirShader, ProbeMaterialFolder + "/M_Probe_Asset_Fallback.mat", new Color(0.62f, 0.63f, 0.64f), null);

        // Мелкий реквизит: бочка + ящик (реальный масштаб ~0.4-0.6 м).
        PlaceNoirAsset(PropBarrelPath, "Prop_Barrel", root.transform, new Vector3(-3.4f, 0f, 3.2f), 0f, 0f, noirShader, assetFallback, assetMatCache, null);
        PlaceNoirAsset(PropCratePath, "Prop_Crate", root.transform, new Vector3(-2.5f, 0f, 4.1f), 25f, 0f, noirShader, assetFallback, assetMatCache, null);

        // Дом: FBX диорамы без задника/террейна/озеленения, нормируем по габариту в
        // плане до ~9 м и ставим позади машины.
        PlaceNoirAsset(DinerModelPath, "House_Diner", root.transform, new Vector3(0f, 0f, 10f), 180f, 9f, noirShader, assetFallback, assetMatCache, DinerStripNames);

        // PSX-резкость: Point, без мипов, анизо 0 - и у текстур стенда, и у текстур
        // реальных ассетов. Иначе bilinear+mips размазывают пиксель-арт в «мыло».
        AssetDatabase.StartAssetEditing();
        System.Collections.Generic.HashSet<Texture2D> pointTex = new System.Collections.Generic.HashSet<Texture2D>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null)
                {
                    continue;
                }
                Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                if (t == null)
                {
                    t = m.mainTexture;
                }
                Texture2D t2 = t as Texture2D;
                if (t2 != null && pointTex.Add(t2))
                {
                    EnsurePointImport(t2);
                }
            }
        }
        AssetDatabase.StopAssetEditing();
        AssetDatabase.Refresh();

        WireOutlineSystem(root, noirProbes.ToArray());

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ProbeScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.LogWarning("[TextureProbe] СЦЕНА СОБРАНА: " + ProbeScenePath
            + "\n    Блок A: 2 куба (RAW vs Noir) на текстуре " + probeTexName
            + "\n    Блок B: 2 формы (сфера + панель) под Noir"
            + "\n    Ассеты: бочка, ящик, дом-диорама DINER (без задника)"
            + "\n    Объектов в обводке: " + noirProbes.Count);

        s_Scene = default(Scene);
    }

    // Объект стенда. Материал null - объект не создаём (RAW пропал без URP/Lit).
    static GameObject MakeProbeShape(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material material)
    {
        if (material == null)
        {
            return null;
        }

        GameObject go = CreatePrimitive(type, name, parent, localPos, localScale);
        ApplyMaterial(go, material);
        return go;
    }

    // Ставит реальный ассет (префаб/FBX) в стенд под нуар-стиль: сохраняет текстуру
    // каждого слота (в отличие от ApplyMaterial, который сворачивает всю модель в
    // один цвет), убирает лишние дочерние объекты по префиксу имени и нормирует по
    // габариту в плане. targetMaxXZ <= 0 - масштаб НЕ трогаем (реальный масштаб).
    static GameObject PlaceNoirAsset(string assetPath, string name, Transform parent, Vector3 localPos, float yaw, float targetMaxXZ, Shader noirShader, Material fallback, System.Collections.Generic.Dictionary<Material, Material> cache, string[] stripPrefixes)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (asset == null)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }
        if (asset == null)
        {
            Debug.LogError("[TextureProbe] НЕ НАЙДЕН ассет " + assetPath + " (объект " + name + ").");
            return null;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
        if (instance == null)
        {
            instance = Object.Instantiate(asset) as GameObject;
        }
        if (instance == null)
        {
            Debug.LogError("[TextureProbe] Не удалось создать экземпляр " + assetPath + ".");
            return null;
        }

        instance.name = name;
        MoveToScene(instance);
        instance.transform.SetParent(parent, false);

        if (stripPrefixes != null && stripPrefixes.Length > 0)
        {
            StripChildren(instance, stripPrefixes);
        }

        ApplyNoirPreservingTextures(instance, noirShader, fallback, cache);
        instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        if (targetMaxXZ > 0f)
        {
            Bounds initial = CalcBounds(instance);
            float maxXZ = Mathf.Max(initial.size.x, initial.size.z);
            if (maxXZ > 0.0001f)
            {
                instance.transform.localScale = instance.transform.localScale * (targetMaxXZ / maxXZ);
            }
        }

        // Прижимаем к полу и центруем по XZ (bounds уже с учётом поворота и масштаба).
        Bounds bounds = CalcBounds(instance);
        instance.transform.localPosition = localPos + new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

        Debug.Log("[TextureProbe] " + name + ": рендереров " + instance.GetComponentsInChildren<Renderer>().Length
            + ", габарит " + bounds.size.x.ToString("F2") + " x " + bounds.size.y.ToString("F2") + " x " + bounds.size.z.ToString("F2"));
        return instance;
    }

    // Удаляет прямых детей, чьё имя равно или начинается с одного из префиксов.
    static void StripChildren(GameObject root, string[] prefixes)
    {
        var toRemove = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in root.transform)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (child.name == prefixes[i] || child.name.StartsWith(prefixes[i], System.StringComparison.Ordinal))
                {
                    toRemove.Add(child.gameObject);
                    break;
                }
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            Object.DestroyImmediate(toRemove[i]);
        }
    }

    // Переводит рендереры на NoirToon, СОХРАНЯЯ текстуру каждого слота: на каждый
    // уникальный исходный материал заводим один нуарный (кэш). Иначе модель с 300+
    // слотами наплодила бы дубли материалов, а ApplyMaterial свернул бы все текстуры
    // в один цвет. Материалы встроенные - Unity сериализует их прямо в сцену.
    static void ApplyNoirPreservingTextures(GameObject root, Shader noirShader, Material fallback, System.Collections.Generic.Dictionary<Material, Material> cache)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = renderer.sharedMaterials;
            if (slots == null || slots.Length == 0)
            {
                continue;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                Material src = slots[i];
                if (src == null)
                {
                    slots[i] = fallback;
                    continue;
                }

                Material noir;
                if (!cache.TryGetValue(src, out noir))
                {
                    noir = new Material(noirShader);
                    noir.name = "M_Noir_" + src.name;

                    Texture tex = null;
                    if (src.HasProperty("_BaseMap"))
                    {
                        tex = src.GetTexture("_BaseMap");
                    }
                    if (tex == null)
                    {
                        tex = src.mainTexture;
                    }

                    if (tex != null)
                    {
                        // albedo = текстура (белый множитель), как у probe-материалов.
                        noir.SetTexture("_BaseMap", tex);
                        noir.SetColor("_BaseColor", Color.white);
                    }
                    else if (src.HasProperty("_BaseColor"))
                    {
                        // Без текстуры сохраняем цвет источника (корпус машины, металл).
                        noir.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                    }
                    else if (fallback != null && fallback.HasProperty("_BaseColor"))
                    {
                        noir.SetColor("_BaseColor", fallback.GetColor("_BaseColor"));
                    }

                    ApplyStyleDefaults(noir);
                    // Скринтон ВЫКЛ на стенде (см. BuildProbeScene): точки в полутени
                    // мешают оценивать текстуру реальных ассетов.
                    noir.SetFloat("_ScreentoneOn", 0f);
                    cache[src] = noir;
                }
                slots[i] = noir;
            }

            renderer.sharedMaterials = slots;
        }
    }

    // PSX-фильтр для текстуры стенда: Point, без мипов, анизо 0. Правим через
    // TextureImporter, а не руками в .meta - Unity сам перезапишет и переимпортирует.
    // ВНИМАНИЕ: это меняет импорт САМОГО ассета (текстуры общие с игровым миром).
    static void EnsurePointImport(Texture2D tex)
    {
        if (tex == null)
        {
            return;
        }

        string path = AssetDatabase.GetAssetPath(tex);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool changed = false;
        if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.anisoLevel != 0) { importer.anisoLevel = 0; changed = true; }
        if (changed)
        {
            importer.SaveAndReimport();
            Debug.Log("[TextureProbe] " + System.IO.Path.GetFileName(path) + " -> Point, mips off, aniso 0");
        }
    }

    // Материал NoirToon для текстурной пробы: та же база стиля, что у сцены,
    // но albedo = текстура (base color белый - чистый замер текстуры).
    static Material CreateProbeMaterial(Shader shader, string path, Color baseColor, Texture texture)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", baseColor);
        material.SetTexture("_BaseMap", texture);
        ApplyStyleDefaults(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    // Референс "до стиля": стандартный URP/Lit с той же текстурой. Материал ассетом,
    // чтобы не размножать его на каждый куб.
    static Material CreateLitProbeMaterial(string path, Texture texture)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogError("[TextureProbe] Не найден шейдер 'Universal Render Pipeline/Lit' - RAW-референс пропущен.");
            return null;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(lit);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = lit;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        SetFloat(material, "_Metallic", 0f);
        SetFloat(material, "_Smoothness", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
