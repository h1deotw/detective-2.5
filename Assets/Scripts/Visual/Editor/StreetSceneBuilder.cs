using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Сборка демонстрационной улицы (2.5D нуар) из пака PSX_Packs.
// Отдельный билдер: старые сцены GasStationTest/VisualTest не трогает.
// Меню Tools/Visual/Build Street Scene собирает сцену и сохраняет её;
// Tools/Visual/Render Street Frame снимает кадр 1920x1080 и меряет яркость.
public static class StreetSceneBuilder
{
    const string ScenePath = "Assets/Scenes/VisualTest/Street.unity";
    const string PackRoot = "Assets/Models/PSX_Packs";
    const string MatRoot = "Assets/Materials/Packs";
    const string ProfilePath = "Assets/Graphics/PostProcess/SilverPines_Street.asset";
    const string SkyPath = "Assets/Materials/Noir/Generated/M_NoirSkyOvercast.mat";
    const string FramePath = "Assets/Screenshots/street_v1.png";

    const string Zenthrall = PackRoot + "/Zenthrall/";
    const string Zonpsx = PackRoot + "/Zonpsx/";
    const string ImersaPath = PackRoot + "/Imersa/Small_Town_Free.fbx";
    const string DinerPath = "Assets/Models/Building/dinner-ps1-style/source/dinnerPs1.fbx";
    const string DinerTexRoot = "Assets/Models/Building/dinner-ps1-style/textures/";
    const string TreesRoot = "Assets/Anime Trees/Prefabs/";

    // Улица идёт по оси X, камера смотрит вдоль неё справа налево.
    const float FacadeZ = 2f;
    const float RoadCenterZ = -5f;
    const float RoadWidth = 7f;
    const float SidewalkZ = 0.5f;

    [MenuItem("Tools/Visual/Build Street Scene", false, 20)]
    static void BuildFromMenu()
    {
        Build();
    }

    [MenuItem("Tools/Visual/Render Street Frame", false, 21)]
    static void RenderFromMenu()
    {
        RenderFrame();
    }

    public static void Build()
    {
        // Если прошлая сборка уже открыта, закрываем её, чтобы не плодить дубликаты сцены.
        Scene stale = SceneManager.GetSceneByPath(ScenePath);
        if (stale.IsValid() && stale.isLoaded) EditorSceneManager.CloseScene(stale, true);

        // Закрываем безымянные сцены-остатки: грязная Untitled от прошлой сборки
        // несёт полный дубль улицы (свет, камера, геометрия), из-за чего рендер
        // даёт случайную яркость от запуска к запуску.
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.IsValid() && s.isLoaded && string.IsNullOrEmpty(s.path))
                EditorSceneManager.CloseScene(s, true);
        }

        // Переиспользуем активную сцену, если она безымянная (после закрытия
        // последней сцены Unity держит именно пустую Untitled), иначе создаём
        // новую аддитивную. Содержимое вычищаем в любом случае.
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || !string.IsNullOrEmpty(scene.path))
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }
        foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);
        SceneManager.SetActiveScene(scene);

        Dictionary<string, Material> packMats = LoadPackMaterials();
        Material zonpsxMat = EnsureZonpsxMaterial();

        BuildCamera(scene);
        BuildLights(scene);
        BuildPostVolume(scene);
        ApplyEnvironment();
        BuildGround(scene, packMats);
        BuildBuildings(scene, packMats);
        BuildFarCity(scene, zonpsxMat);
        BuildGreenery(scene);
        BuildProps(scene, packMats);
        BuildLamps(scene);
        BuildRain(scene);
        LiftNightShadows(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log("[Street] сцена собрана: " + ScenePath);
    }

    // NoirToon не берёт ambient и интенсивность ламп: итог = albedo * lerp(тень, свет).
    // Вертикальные фасады ловят низкий ndotl и падают в shadow-ступень, поэтому без
    // подъёма обоих концов рампы улица тонет в чёрном. Поднимаем и тень, и свет.
    static void LiftNightShadows(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (m.HasProperty("_ShadowColor"))
                        m.SetColor("_ShadowColor", new Color(0.38f, 0.44f, 0.54f, 1f));
                    if (m.HasProperty("_LightColor"))
                        m.SetColor("_LightColor", new Color(1.0f, 1.03f, 1.10f, 1f));
                }
            }
        }
    }

    // --- материалы -----------------------------------------------------

    static Dictionary<string, Material> LoadPackMaterials()
    {
        var result = new Dictionary<string, Material>();
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MatRoot });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) continue;
            string key = Path.GetFileNameWithoutExtension(p).Replace("M_Pack_", "");
            result[key] = m;
        }
        return result;
    }

    static Material EnsureZonpsxMaterial()
    {
        string path = MatRoot + "/M_Pack_Zonpsx_Atlas1.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
        {
            // Фасады Zonpsx — односторонние плоскости: отключаем отсечение,
            // иначе стены исчезают, если смотреть на них с обратной стороны.
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
        Material template = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/M_Pack_Concrete_Curb.mat");
        Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(PackRoot + "/Textures/Zonpsx/Atlas1.png");
        if (template == null || atlas == null) return template;
        m = new Material(template);
        m.name = "M_Pack_Zonpsx_Atlas1";
        m.SetTexture("_BaseMap", atlas);
        m.SetFloat("_Cull", 0f);
        AssetDatabase.CreateAsset(m, path);
        AssetDatabase.SaveAssets();
        return m;
    }

    static void ApplyMaterials(GameObject go, Dictionary<string, Material> packMats, Material forced)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                Material rep = null;
                if (forced != null) rep = forced;
                else
                {
                    string key = src.name.Replace("_K10", "").Replace("PSX_", "").Trim();
                    if (packMats != null) packMats.TryGetValue(key, out rep);
                }
                if (rep != null) mats[i] = rep;
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
    }

    // Материалы динера-пака: fbx приходит без текстур, собираем их из соседних jpeg/png
    // на шаблоне паков и раздаём по рендерерам (вывеска / витрина / остальной корпус).
    static void ApplyDinerMaterials(GameObject diner)
    {
        Material template = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/M_Pack_Concrete_Curb.mat");
        if (template == null) { Debug.LogWarning("[Street] нет шаблона материалов паков"); return; }

        Material diff = EnsureDinerMaterial(template, "M_Diner_Diff", "dinerDiff.jpeg");
        Material m2 = EnsureDinerMaterial(template, "M_Diner_M2", "dinerM2.jpeg");
        Material sign = EnsureDinerMaterial(template, "M_Diner_Sign", "dinerSign.png");

        // Тёплые акценты: витрина — янтарная, вывеска — тёплый красный неон,
        // корпус — слегка тёплый, чтобы динер не выпадал из палитры холодной улицы.
        diff.SetColor("_BaseColor", new Color(1f, 0.95f, 0.88f, 1f));
        m2.SetColor("_BaseColor", new Color(1f, 0.72f, 0.45f, 1f));
        sign.SetColor("_BaseColor", new Color(1f, 0.50f, 0.30f, 1f));

        foreach (Renderer r in diner.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name.ToLowerInvariant();
            Material pick = n.Contains("sign") ? sign : n.Contains("window") ? m2 : diff;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = pick;
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            Debug.Log("[Street] динер: " + r.name + " -> " + pick.name);
        }
    }

    static Material EnsureDinerMaterial(Material template, string matName, string texFile)
    {
        string path = MatRoot + "/" + matName + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(template);
            m.name = matName;
            AssetDatabase.CreateAsset(m, path);
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DinerTexRoot + texFile);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        if (m.HasProperty("_WorldUV")) m.SetFloat("_WorldUV", 0f);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    // --- каркас сцены ---------------------------------------------------

    static void BuildCamera(Scene scene)
    {
        GameObject camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        MoveToScene(camGo, scene);
        // 2.5D как в Silver Pine: одна сторона улицы, камера «почти сбоку».
        // Низко (уровень 1–2 этажа), лёгкий поворот по Y даёт диагональ — ряд
        // фасадов уходит вдаль, а наклон вниз оставляет дорогу внизу кадра.
        Vector3 eye = new Vector3(-4f, 4.5f, -10f);
        Vector3 look = new Vector3(16f, 2.5f, 1f);
        camGo.transform.position = eye;
        camGo.transform.rotation = Quaternion.LookRotation(look - eye, Vector3.up);
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 800f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.allowHDR = true;

        UniversalAdditionalCameraData data = camGo.GetComponent<UniversalAdditionalCameraData>();
        if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
    }

    static void BuildLights(Scene scene)
    {
        GameObject keyGo = new GameObject("KeyLight");
        MoveToScene(keyGo, scene);
        // Отвесный лунный свет: земля и крыши (нормаль вверх) получают высокий
        // ndotl и попадают в lit-ступень, иначе вся сцена валится в тень.
        keyGo.transform.rotation = Quaternion.Euler(68f, -32f, 0f);
        Light key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional;
        // Ночь: холодная луна почти без прямого света, форму читает силуэт и лампы.
        key.color = new Color(0.62f, 0.72f, 0.95f);
        key.intensity = 0.34f;
        // Тени нужны ВКЛЮЧЁННЫМИ: NoirLightLevel делает step(0.5, shadowAttenuation),
        // и при LightShadows.None URP отдаёт attenuation=0 — вся сцена валится в тень.
        // С Soft shadow-map рендерится в cam.Render() и незатенённое получает 1.
        key.shadows = LightShadows.Soft;
        key.shadowStrength = 0.85f;
        key.shadowBias = 0.05f;
        key.shadowNormalBias = 0f;

        GameObject fillGo = new GameObject("FillLight");
        MoveToScene(fillGo, scene);
        fillGo.transform.rotation = Quaternion.Euler(330f, 148f, 0f);
        Light fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.40f, 0.52f, 0.80f);
        fill.intensity = 0.26f;
        fill.shadows = LightShadows.None;
    }

    static void BuildPostVolume(Scene scene)
    {
        GameObject volGo = new GameObject("PostFX");
        MoveToScene(volGo, scene);
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.weight = 1f;
        vol.priority = 10f;

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        vol.profile = profile;
        if (profile == null) return;

        // Ночью ореолы ламп несут всю атмосферу: без bloom яркие головы фонарей
        // выглядят просто белыми точками.
        // VolumeProfile.Add<T> добавляет компонент не как сабассет и оставляет в списке
        // пустую ссылку — создаём вручную и сразу чистим битые элементы.
        profile.components.RemoveAll(c => c == null);
        Bloom bloom = profile.components.Find(c => c is Bloom) as Bloom;
        if (bloom == null)
        {
            bloom = ScriptableObject.CreateInstance<Bloom>();
            bloom.name = "Bloom";
            bloom.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(bloom, profile);
            profile.components.Add(bloom);
        }
        if (bloom == null) return;
        bloom.active = true;
        // Порог опущен ниже яркости бульба: раньше голова фонаря обрезалась в белую
        // точку без ореола. Теперь мягкий тёплый венчик у каждой лампы.
        bloom.threshold.Override(0.90f);
        bloom.intensity.Override(0.90f);
        bloom.scatter.Override(0.70f);
        bloom.tint.Override(new Color(1f, 0.88f, 0.72f));
        bloom.highQualityFiltering.Override(true);

        // Экспозиция: ночь по-прежнему должна держать кадр в 12–18 % яркости,
        // иначе улица читается чёрной плитой. Значение живёт в коде, чтобы
        // пересборка не откатывала подкрученный вручную грейд.
        ColorAdjustments grade = profile.components.Find(c => c is ColorAdjustments) as ColorAdjustments;
        if (grade == null)
        {
            grade = ScriptableObject.CreateInstance<ColorAdjustments>();
            grade.name = "ColorAdjustments";
            grade.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(grade, profile);
            profile.components.Add(grade);
        }
        grade.active = true;
        // postExposure — EV-ступени (2^n). contrast/saturation в URP — не проценты,
        // а множители: contrast=10 (11x) занулял все тени, saturation=-15
        // экстраполировал за грейскейл. Ставим умеренные значения.
        grade.postExposure.Override(1.8f);
        grade.saturation.Override(-0.20f);
        grade.contrast.Override(0.15f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    static void ApplyEnvironment()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        // Туман ночи: дальние фасады и город тонут в холодной дымке, средний план остаётся чётким.
        // Цвет близок к ночному небу, иначе дальний план светлеет и выдаёт «картонность».
        RenderSettings.fogDensity = 0.0105f;
        // Холодная синяя ночь: туман и ambient уводят всю сцену в синеву (#1A2238),
        // тёплыми остаются только лампы и окна — иначе кадр читается коричневым/«осенним».
        RenderSettings.fogColor = new Color(0.102f, 0.133f, 0.219f);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.210f, 0.250f, 0.400f);
        RenderSettings.ambientEquatorColor = new Color(0.140f, 0.170f, 0.270f);
        RenderSettings.ambientGroundColor = new Color(0.060f, 0.070f, 0.110f);
        RenderSettings.ambientIntensity = 1f;

        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
        if (sky != null)
        {
            // Ночное дождливое небо: холодный синий верх (#0A0E1A), у горизонта лёгкое
            // холодно-синее зарево с чуть тёплым отсветом города.
            sky.SetColor("_ZenithColor", new Color(0.039f, 0.055f, 0.102f));
            sky.SetColor("_HorizonColor", new Color(0.085f, 0.105f, 0.190f));
            sky.SetColor("_BelowColor", new Color(0.055f, 0.070f, 0.120f));
            sky.SetColor("_CloudDark", new Color(0.045f, 0.060f, 0.100f));
            sky.SetColor("_CloudLight", new Color(0.085f, 0.105f, 0.165f));
            sky.SetFloat("_GradientHeight", 0.5f);
            sky.SetFloat("_CloudScale", 2.2f);
            sky.SetFloat("_Coverage", 0.60f);
            sky.SetFloat("_Softness", 0.35f);
            sky.SetFloat("_PerspOffset", 0.35f);
            sky.SetFloat("_Warp", 1.5f);
            sky.SetFloat("_GapAmount", 0.55f);
            sky.SetFloat("_GapWidth", 0.10f);
            sky.SetFloat("_GapHeight", 0.05f);
            sky.SetFloat("_Exposure", 1.0f);
            RenderSettings.skybox = sky;
        }
    }

    static void BuildGround(Scene scene, Dictionary<string, Material> packMats)
    {
        Material roadMat = EnsureRoadMaterial(packMats);

        // Большой пол под всей сценой, чтобы не было дыр между тайлами.
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Ground_Base";
        MoveToScene(floor, scene);
        floor.transform.position = new Vector3(0f, -0.18f, 0f);
        floor.transform.localScale = new Vector3(400f, 1f, 400f);
        if (roadMat != null) floor.GetComponent<Renderer>().sharedMaterial = roadMat;

        // Асфальт одной плоскостью на всю длину улицы (ось X).
        GameObject roadPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        roadPlane.name = "Road_Plane";
        MoveToScene(roadPlane, scene);
        roadPlane.transform.position = new Vector3(0f, -0.02f, RoadCenterZ);
        roadPlane.transform.localScale = new Vector3(24f, 1f, RoadWidth / 10f);
        if (roadMat != null) roadPlane.GetComponent<Renderer>().sharedMaterial = roadMat;

        GameObject roadRoot = new GameObject("Road");
        MoveToScene(roadRoot, scene);
        // Разметка одним тайлом: повторять её каждые 8 м нельзя, зебра задвоится.
        Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Street_Road_Straight.fbx"),
            "Road_Marking", roadRoot.transform, new Vector3(-16f, 0f, RoadCenterZ), 90f, packMats, null);

        // Тротуар у линии фасадов — единственная пешеходная полоса кадра.
        GameObject walkRoot = new GameObject("Sidewalk");
        MoveToScene(walkRoot, scene);
        Material walkMat = EnsureSidewalkMaterial(roadMat);
        GameObject walkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Street_Sidewalk_Straight.fbx");
        for (int x = -120; x <= 120; x += 8)
            Place(walkPrefab, "Walk_" + x, walkRoot.transform, new Vector3(x, 0f, SidewalkZ), 90f, packMats, walkMat);
    }

    // Тротуар мокрый, но слабее дороги: плиты крупнее, блеск мельче,
    // иначе полоса тротуара спорит с асфальтом за внимание.
    static Material EnsureSidewalkMaterial(Material road)
    {
        if (road == null) return null;
        string path = MatRoot + "/Sidewalk_Wet.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(road);
            mat.name = "Sidewalk_Wet";
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.CopyPropertiesFromMaterial(road);
        mat.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.28f, 1f));
        mat.SetColor("_ShadowColor", new Color(0.28f, 0.32f, 0.42f, 1f));
        mat.SetFloat("_WetStrength", 0.35f);
        mat.SetFloat("_WetGloss", 190f);
        mat.SetFloat("_WetStreak", 0.1f);
        if (mat.HasProperty("_AddLightStrength")) mat.SetFloat("_AddLightStrength", 2.0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static Material EnsureRoadMaterial(Dictionary<string, Material> packMats)
    {
        // Текстура Asphalt_Road очень тёмная; берём weathered-бетон и тонируем
        // в холодный серый — виден агрегат, тон как у мокрого асфальта.
        string path = MatRoot + "/Road_Surface.mat";
        Material road = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (road == null)
        {
            Material source;
            if (!packMats.TryGetValue("Concrete_Weathered", out source) || source == null) return null;
            road = new Material(source);
            road.name = "Road_Surface";
            AssetDatabase.CreateAsset(road, path);
        }
        road.SetColor("_BaseColor", new Color(0.24f, 0.26f, 0.32f, 1f));
        // NoirToon не берёт интенсивность/ambient: тёмные зоны = _ShadowColor.
        // Поднимаем до лунно-синего, иначе пол и дорога проваливаются в чёрное.
        road.SetColor("_ShadowColor", new Color(0.32f, 0.36f, 0.46f, 1f));
        road.SetFloat("_WorldUV", 1f);
        if (road.HasProperty("_WetStrength"))
        {
            // Ровный тёмный мокрый асфальт: без сильного streak-шума, иначе
            // поверхность распадается на «камуфляжные» пятна. Тёплые пятна фонарей
            // лягут поверх чистого тона и будут читаться как свет, а не как грязь.
            road.SetFloat("_WetStrength", 0.50f);
            road.SetFloat("_WetGloss", 300f);
            road.SetColor("_WetTint", new Color(0.30f, 0.40f, 0.60f, 1f));
            road.SetFloat("_WetStreak", 0.0f);
        }
        if (road.HasProperty("_AddLightStrength")) road.SetFloat("_AddLightStrength", 2.0f);
        EditorUtility.SetDirty(road);
        AssetDatabase.SaveAssets();
        return road;
    }

    static void BuildBuildings(Scene scene, Dictionary<string, Material> packMats)
    {
        GameObject root = new GameObject("Buildings");
        MoveToScene(root, scene);

        // Один ряд фасадов вдоль X, справа налево: коттедж, магазин, церковь, забегаловка.
        PlaceImersa("Houses_A - Cottage", "House_Right", root.transform, 40f);

        PlaceImersa("Houses_A - Cottage", "Cottage", root.transform, 26f);
        PlaceImersa("Commercial_A - GeneralStore", "GeneralStore", root.transform, 6f);
        PlaceImersa("Civic_A - Church", "Church", root.transform, -18f);

        GameObject diner = Place(AssetDatabase.LoadAssetAtPath<GameObject>(DinerPath),
            "Diner", root.transform, new Vector3(-34f, 0f, FacadeZ), 180f, null, null);
        if (diner != null)
        {
            ScaleToHeight(diner, 6.5f);
            AlignBuilding(diner, -34f, FacadeZ);
            SnapToGround(diner, 0f);
            ApplyDinerMaterials(diner);
            LogBounds(diner);
        }

        GameObject pizza = Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Commercial_PizzaRestaurant.fbx"),
            "Pizza", root.transform, new Vector3(-50f, 0f, FacadeZ), 0f, packMats, null);
        if (pizza != null) { ScaleToHeight(pizza, 7.5f); AlignBuilding(pizza, -50f, FacadeZ); SnapToGround(pizza, 0f); }

        // Дальний конец улицы добиваем повторами, чтобы ряд не обрывался в кадре.
        PlaceImersa("Houses_A - Cottage", "Cottage_Far", root.transform, -62f);
        GameObject sidingFar = Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_KitPrefab_SidingHouse.fbx"),
            "House_Far", root.transform, new Vector3(-74f, 0f, FacadeZ), 0f, packMats, null);
        if (sidingFar != null) { AlignBuilding(sidingFar, -74f, FacadeZ); SnapToGround(sidingFar, 0f); }
    }

    // Достаёт из диорамы Imersa одно здание: остальные дома, свет и фон удаляются.
    static GameObject PlaceImersa(string childName, string name, Transform parent, float x, bool mirror = false)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(ImersaPath);
        if (src == null) { Debug.LogWarning("[Street] нет модели Imersa"); return null; }

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        Transform keep = null;
        foreach (Transform t in inst.transform)
            if (t.name == childName) keep = t;
        if (keep == null)
        {
            Debug.LogWarning("[Street] в Imersa нет узла " + childName);
            Object.DestroyImmediate(inst);
            return null;
        }

        GameObject go = new GameObject(name);
        keep.SetParent(go.transform, true);
        Object.DestroyImmediate(inst);
        ImersaMaterialFactory.Apply(go);

        // Пивот пака смещён относительно дома: центрируем по подошве.
        Bounds b = WorldBounds(go, false);
        keep.position -= new Vector3(b.center.x, b.min.y, b.center.z);

        if (mirror)
        {
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * go.transform.rotation;
            AlignBuildingMirror(go, x, FacadeZ);
        }
        else
        {
            AlignBuilding(go, x, FacadeZ);
        }
        SnapToGround(go, 0f);
        go.transform.SetParent(parent, true);
        LogBounds(go);
        return go;
    }

    static void BuildFarCity(Scene scene, Material zonpsxMat)
    {
        GameObject root = new GameObject("FarCity");
        MoveToScene(root, scene);

        // Дальний город: два тона — передний ряд темнее, задний светлее и растворяется в дымке.
        // Дальше горизонта по яркости: раньше силуэты были светлее неба
        // и читались парящими картонными плитами.
        Material farFront = EnsureFarMaterial(zonpsxMat, "FarCity_Silhouette", new Color(0.045f, 0.055f, 0.085f));
        Material farBack = EnsureFarMaterial(zonpsxMat, "FarCity_Silhouette_Back", new Color(0.065f, 0.075f, 0.110f));

        // Масштаб по габаритам: узкие высотки при масштабе по ширине раздувались
        // в небоскрёбы во весь кадр.
        string[] frontModels = { "PBP1_Building4", "PBP1_Building1", "PBP1_Building2", "PBP1_Building4", "PBP1_Building3", "PBP1_Building1", "PBP1_Building2" };
        float[] frontX = { -108f, -72f, -36f, 0f, 36f, 72f, 108f };
        float[] frontW = { 18f, 20f, 17f, 22f, 18f, 20f, 17f };
        float[] frontH = { 9f, 10f, 8.5f, 10.5f, 9f, 9.5f, 8f };
        for (int i = 0; i < frontModels.Length; i++)
        {
            GameObject f = Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zonpsx + frontModels[i] + ".fbx"),
                "Far_A" + i + "_" + frontModels[i], root.transform, new Vector3(frontX[i], 0f, 42f + (i % 3) * 2f), 0f, null, farFront);
            if (f == null) continue;
            ScaleToBox(f, frontW[i], frontH[i]);
            SnapToGround(f, 0f);
        }

        // Второй ряд выше и дальше — силуэты над крышами домов, в просветах первого ряда.
        string[] backModels = { "PBP1_Building1", "PBP1_Building4", "PBP1_Building2", "PBP1_Building3", "PBP1_Building1", "PBP1_Building2" };
        float[] backX = { -90f, -54f, -18f, 18f, 54f, 90f };
        float[] backW = { 20f, 22f, 19f, 21f, 20f, 19f };
        float[] backH = { 12f, 13f, 11.5f, 12.5f, 12f, 11.5f };
        for (int i = 0; i < backModels.Length; i++)
        {
            GameObject b = Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zonpsx + backModels[i] + ".fbx"),
                "Far_B" + i + "_" + backModels[i], root.transform, new Vector3(backX[i], 0f, 58f + (i % 2) * 4f), 0f, null, farBack);
            if (b == null) continue;
            ScaleToBox(b, backW[i], backH[i]);
            SnapToGround(b, 0f);
        }
    }

    static Material EnsureFarMaterial(Material zonpsxMat, string fileName, Color tint)
    {
        if (zonpsxMat == null) return null;
        string path = MatRoot + "/" + fileName + ".mat";
        Material far = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (far == null)
        {
            far = new Material(zonpsxMat);
            far.name = fileName;
            AssetDatabase.CreateAsset(far, path);
        }
        // Тёмный атлас Zonpsx в тонируемом шейдере проваливался в чёрный:
        // дальний город — плоский Unlit-силуэт в цвете дымки.
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit != null && far.shader != unlit) far.shader = unlit;
        far.SetTexture("_BaseMap", null);
        far.SetColor("_BaseColor", tint);
        if (far.HasProperty("_Cull")) far.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(far);
        AssetDatabase.SaveAssets();
        return far;
    }

    static void BuildProps(Scene scene, Dictionary<string, Material> packMats)
    {
        GameObject root = new GameObject("Props");
        MoveToScene(root, scene);

        // Столбы вдоль одного тротуара, кронштейн смотрит на дорогу (в -Z).
        GameObject lightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Prop_Streetlight_CobraHead.fbx");
        float[] lampX = { -62f, -36f, -10f, 16f, 38f };
        for (int i = 0; i < lampX.Length; i++)
            SnapToGround(Place(lightPrefab, "Streetlight_" + i, root.transform,
                new Vector3(lampX[i], 0f, -0.8f), 0f, packMats, null), 0f);

        SnapToGround(Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Prop_Dumpster.fbx"), "Dumpster",
            root.transform, new Vector3(42f, 0f, 1.2f), -90f, packMats, null), 0f);
        SnapToGround(Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Prop_FireHydrant.fbx"), "Hydrant",
            root.transform, new Vector3(2f, 0f, -0.6f), 0f, packMats, null), 0f);
        SnapToGround(Place(AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Prop_StopSign_StreetNames.fbx"), "StopSign",
            root.transform, new Vector3(30f, 0f, -0.9f), 150f, packMats, null), 0f);

        GameObject bag = AssetDatabase.LoadAssetAtPath<GameObject>(Zenthrall + "PSX_Debris_TrashBag_Full.fbx");
        for (int i = 0; i < 5; i++)
        {
            float x = -33f + (i % 3) * 0.42f;
            float z = 1.2f + (i / 3) * 0.48f;
            float rot = i * 47f;
            SnapToGround(Place(bag, "TrashBag_" + i, root.transform, new Vector3(x, 0f, z), rot, packMats, null), 0f);
        }
    }

    // Лампы шейдера NoirToon: точки тёплого света в глобальный массив.
    static void BuildLamps(Scene scene)
    {
        GameObject root = new GameObject("Lamps");
        MoveToScene(root, scene);
        root.AddComponent<SceneLampLights>();

        // Источники строго под кронштейнами столбов из BuildProps, иначе пятна
        // висят в воздухе рядом с фонарём.
        Material glow = EnsureLampGlowMaterial();
        float[] lampX = { -62f, -36f, -10f, 16f, 38f };
        for (int i = 0; i < lampX.Length; i++)
            AddLamp(root.transform, "Lamp_" + i, new Vector3(lampX[i], 6.3f, -2.4f),
                new Color(1f, 0.72f, 0.42f), 80f, 9f, glow);

        // Витрина забегаловки и вывеска: тёплый карман у входа.
        AddLamp(root.transform, "Lamp_Diner", new Vector3(-34f, 3.4f, 0.2f),
            new Color(1f, 0.78f, 0.50f), 20f, 9f, null);
        AddLamp(root.transform, "Lamp_DinerSign", new Vector3(-34f, 4.6f, 1.2f),
            new Color(1f, 0.45f, 0.30f), 9f, 6f, null);

        // После добавления всех ламп явно отправляем их в шейдер: OnEnable
        // сработал раньше, пока детей ещё не было.
        SceneLampLights driver = root.GetComponent<SceneLampLights>();
        if (driver != null) driver.RefreshLamps();
    }

    static Material EnsureLampGlowMaterial()
    {
        string path = MatRoot + "/Lamp_Glow.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            m = new Material(sh);
            m.name = "Lamp_Glow";
            AssetDatabase.CreateAsset(m, path);
        }
        // Значения выше 1 нужны, чтобы bloom вытащил ореол из головы фонаря;
        // тёплый перекос каналов даёт оранжевый венчик, а не белый шарик.
        m.SetColor("_BaseColor", new Color(7f, 4.4f, 1.8f, 1f));
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    static void AddLamp(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, Material glow)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;

        if (glow == null) return;
        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = name + "_Bulb";
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.transform.SetParent(go.transform, false);
        bulb.transform.localScale = Vector3.one * 0.5f;
        Renderer r = bulb.GetComponent<Renderer>();
        r.sharedMaterial = glow;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Дождь: одна система частиц над улицей. Эмиттер повёрнут на +90° по X,
    // поэтому его локальная +Z смотрит вниз — частицы падают со сдвигом ветра.
    static void BuildRain(Scene scene)
    {
        GameObject go = new GameObject("Rain");
        MoveToScene(go, scene);
        go.transform.position = new Vector3(-20f, 7f, -6f);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 10f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.05f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(17f, 22f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.82f, 0.86f, 0.94f, 0.22f));
        main.gravityModifier = 0.25f;
        main.maxParticles = 7000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 3400f;

        ParticleSystem.ShapeModule shape = ps.shape;
        // Локальные Y/Z после поворота на 90° по X — это глубина и высота:
        // объём дождя заполняет всю видимую часть улицы, а не тонкий лист.
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(120f, 48f, 14f);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 0.10f;
        r.velocityScale = 0.03f;
        r.sharedMaterial = EnsureRainMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
    }

    static Material EnsureRainMaterial()
    {
        string path = MatRoot + "/Rain_Streak.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            m = new Material(sh);
            m.name = "Rain_Streak";
            AssetDatabase.CreateAsset(m, path);
        }
        // Прозрачный шейд: капли тают в воздухе, не превращаясь в белые штрихи.
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 10f);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.75f, 0.84f, 0.98f, 1f));
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Rain Particles/Textures/Rain Sprite.png");
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        }
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    // Деревья вдоль улицы: редкими группами между домами, чтобы не закрывать фасады.
    static void BuildGreenery(Scene scene)
    {
        GameObject root = new GameObject("Greenery");
        MoveToScene(root, scene);

        string[] trees = { "Tree_03", "Tree_02", "Tree_05" };
        float[] treeX = { -46.5f, -69f, -86f };
        float[] treeH = { 7.4f, 7.2f, 6.8f };
        for (int i = 0; i < trees.Length; i++)
        {
            GameObject t = Place(AssetDatabase.LoadAssetAtPath<GameObject>(TreesRoot + trees[i] + ".prefab"),
                "Tree_" + i, root.transform, new Vector3(treeX[i], 0f, -0.6f), i * 37f, null, null);
            if (t == null) continue;
            ScaleToHeight(t, treeH[i]);
            SnapToGround(t, 0f);
            ApplyTreeTint(t);
        }

        // Кусты по краю тротуара у фасадов.
        string[] bushes = { "Bush_01", "Bush_02", "Bush_03", "Bush_04", "Bush_01", "Bush_02" };
        float[] bushX = { 38f, 29f, 18f, -12f, -22f, -54f };
        for (int i = 0; i < bushes.Length; i++)
        {
            GameObject b = Place(AssetDatabase.LoadAssetAtPath<GameObject>(TreesRoot + bushes[i] + ".prefab"),
                "Bush_" + i, root.transform, new Vector3(bushX[i], 0f, 1.1f), i * 53f, null, null);
            if (b == null) continue;
            ScaleToHeight(b, 1.3f);
            SnapToGround(b, 0f);
            ApplyTreeTint(b);
        }

        AssetDatabase.SaveAssets();
    }

    static readonly Dictionary<string, Material> TreeMats = new Dictionary<string, Material>();

    // Кроны в пасмурном свете читаются почти чёрными: поднимаем тон листвы
    // копиями материалов, оригиналы пака не трогаем.
    static void ApplyTreeTint(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty("_Color")) continue;
                mats[i] = StreetLeafMaterial(mats[i]);
            }
            r.sharedMaterials = mats;
        }
    }

    static Material StreetLeafMaterial(Material src)
    {
        if (TreeMats.TryGetValue(src.name, out Material cached) && cached != null) return cached;

        string path = "Assets/Materials/Noir/Generated/Street_" + src.name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(src);
            m.name = "Street_" + src.name;
            AssetDatabase.CreateAsset(m, path);
        }
        Color c = src.GetColor("_Color");
        m.SetColor("_Color", Color.Lerp(c, new Color(0.58f, 0.66f, 0.48f), 0.55f));
        EditorUtility.SetDirty(m);
        TreeMats[src.name] = m;
        return m;
    }

    // --- утилиты --------------------------------------------------------

    static GameObject Place(GameObject prefab, string name, Transform parent, Vector3 pos, float rotY,
        Dictionary<string, Material> packMats, Material forced)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[Street] нет префаба: " + name);
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        // Импортный поворот fbx (270 по X) обязательно сохраняем, иначе модель ложится на бок;
        // сверху накладываем только поворот вокруг мировой Y.
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.rotation;
        go.transform.position = pos;
        ApplyMaterials(go, packMats, forced);
        return go;
    }

    // Ставит объект так, чтобы низ его мирового бокса лёг ровно на groundY.
    static void SnapToGround(GameObject go, float groundY)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        go.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
    }

    static void MoveToScene(GameObject go, Scene scene)
    {
        if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
    }

    // Масштабирует объект так, чтобы его мировой бокс был заданной высоты (модели паков в разных единицах).
    static void ScaleToHeight(GameObject go, float meters)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        if (b.size.y <= 0.0001f) return;
        float k = meters / b.size.y;
        go.transform.localScale = go.transform.localScale * k;
    }

    // Масштаб по ширине: для дальних силуэтов высота важнее ширины, иначе дома
    // растягиваются на полкадра.
    static void ScaleToWidth(GameObject go, float meters)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        if (b.size.x <= 0.0001f) return;
        float k = meters / b.size.x;
        go.transform.localScale = go.transform.localScale * k;
    }

    // Вписывает объект в габарит по ширине и высоте одновременно.
    static void ScaleToBox(GameObject go, float maxWidth, float maxHeight)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        float k = float.MaxValue;
        if (b.size.x > 0.0001f) k = maxWidth / b.size.x;
        if (b.size.y > 0.0001f) k = Mathf.Min(k, maxHeight / b.size.y);
        if (k == float.MaxValue) return;
        go.transform.localScale = go.transform.localScale * k;
    }

    // Общий мировой бокс по всем рендерерам объекта.
    static Bounds WorldBounds(GameObject go, bool includeInactive)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(includeInactive);
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool any = false;
        for (int i = 0; i < rends.Length; i++)
        {
            if (!any) { b = rends[i].bounds; any = true; }
            else b.Encapsulate(rends[i].bounds);
        }
        return b;
    }

    // Ставит дом в ряд: центр по X, фасад по facadeZ, дом уходит вглубь (в +Z).
    static void AlignBuilding(GameObject go, float x, float facadeZ)
    {
        Bounds b = WorldBounds(go, true);
        go.transform.position += new Vector3(x - b.center.x, 0f, facadeZ - b.min.z);
    }

    // Зеркальный аналог: фасад повёрнут на 180°, поэтому к линии прижимаем max.z.
    static void AlignBuildingMirror(GameObject go, float x, float facadeZ)
    {
        Bounds b = WorldBounds(go, true);
        go.transform.position += new Vector3(x - b.center.x, 0f, facadeZ - b.max.z);
    }

    // Короткий лог габаритов: длинные строки Debug.Log молча теряются.
    static void LogBounds(GameObject go)
    {
        Bounds b = WorldBounds(go, true);
        Debug.Log("[Street] " + go.name + " " + b.size.x.ToString("0.0") + "x" + b.size.y.ToString("0.0")
            + "x" + b.size.z.ToString("0.0"));
    }

    // --- рендер кадра и замер яркости -----------------------------------

    static void RenderFrame()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }
        SceneManager.SetActiveScene(scene);
        ApplyEnvironment();

        // Свет и геометрия чужих сцен не должны попадать в кадр; состояние возвращаем в finally,
        // чтобы даже при ошибке ничего не осталось выключенным.
        List<GameObject> hidden = HideOtherScenes(scene);
        try
        {
            CaptureAndMeasure(scene);
        }
        finally
        {
            foreach (GameObject root in hidden)
            {
                if (root != null) root.SetActive(true);
            }
        }
    }

    static List<GameObject> HideOtherScenes(Scene keep)
    {
        var hidden = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s == keep || !s.isLoaded) continue;
            foreach (GameObject root in s.GetRootGameObjects())
            {
                if (root.activeSelf) { root.SetActive(false); hidden.Add(root); }
            }
        }
        return hidden;
    }

    static void CaptureAndMeasure(Scene scene)
    {
        Camera cam = FindCamera(scene);
        if (cam == null)
        {
            Debug.LogError("[Street] камера не найдена в " + ScenePath);
            return;
        }

        // ParticleSystem не симулируется вне Play Mode, а кадр снимается в редакторе:
        // прокручиваем дождь вручную, иначе в кадре пустое небо.
        foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
        {
            ps.Simulate(2.5f, true, true);
        }

        const int W = 1920, H = 1080;
        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        rt.Release();

        Directory.CreateDirectory("Assets/Screenshots");
        File.WriteAllBytes(FramePath, tex.EncodeToPNG());

        Color32[] px = tex.GetPixels32();
        double sum = 0;
        double[] rows = new double[10];
        int[] counts = new int[10];
        for (int y = 0; y < H; y++)
        {
            int band = y * 10 / H;
            for (int x = 0; x < W; x++)
            {
                Color32 c = px[y * W + x];
                double luma = (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0;
                sum += luma;
                rows[band] += luma;
                counts[band]++;
            }
        }
        double avg = sum / (W * H);
        var sb = new System.Text.StringBuilder();
        sb.Append("[Street] яркость кадра=" + (avg * 100.0).ToString("0.0") + "%  строка снизу вверх:");
        for (int b = 0; b < 10; b++)
        {
            sb.Append(" " + ((rows[b] / counts[b]) * 100.0).ToString("0"));
        }
        Debug.Log(sb.ToString());

        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.Refresh();
        Debug.Log("[Street] кадр сохранён: " + FramePath);
    }

    static Camera FindCamera(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Camera c = root.GetComponentInChildren<Camera>(true);
            if (c != null) return c;
        }
        return null;
    }
}
