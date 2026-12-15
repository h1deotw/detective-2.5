using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Сборка локации "забегаловка" в SampleScene из DinerDiorama.fbx и diner_manifest.json:
// материалы, worlduv, свет, сдвиг старой платформы, игрок и камера. Меню Tools/Visual/Build Diner Scene,
// Tools/Visual/Render Diner Previews снимает 5 ракурсов из редактора без Play Mode.
public static class DinerSceneBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string DinerFbx = "Assets/Models/Building/Street/Diners/Scene/DinerDiorama.fbx";
    const string ManifestPath = "Assets/Models/Building/Street/Diners/Scene/diner_manifest.json";
    const string TexDir = "Assets/Models/Building/Street/Diners/_imported/DINER/Textures/";
    const string MatDir = "Assets/Materials/Diner";
    const string MeshDir = "Assets/Models/Building/Street/Diners/Scene/Generated";
    const string PreviewDir = "_previews/diner_preview";

    const float CameraDistance = 14f;
    const float CameraHeight = 1.72f;
    const float CameraFov = 25.4f;
    const float PlayerScale = 1.35f;
    const float CeilingFrontZ = 2.0f;

    const bool SpawnMolly = false;
    const string MollyFbx = "Assets/Models/Characters/Characters_psx_1.1/Characters_psx_01/Models/No-Rig/Female/Character_31_Female.fbx";
    static readonly Vector3 MollyPos = new Vector3(-20.05f, 0f, -5.78f);
    const float MollyYaw = 90f;
    const float MollyHeight = 2.39f;

    static readonly string[] KeepNames =
    {
        "Main Camera", "Directional Light", "Global Volume", "Player",
        "UI_Game", "EventSystem", "InputHandler"
    };

    static readonly HashSet<string> ShadowSpots = new HashSet<string>
    {
        "PendantSpot0", "PendantSpot1", "PendantSpot2", "ExitSpot", "CounterSpot"
    };

    const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
    // Подгонка света под эталонные рендеры Blender: экспозиция/контраст сцены.
    const float GradePostExposure = -0.20f;
    const float GradeContrast = 0.12f;
    const float BloomThreshold = 1.0f;
    const float BloomIntensity = 0.30f;
    // Плоские AREA-лампы из Blender в URP заменены направленными вниз спотами:
    // omni-точка заливала потолок и стены ровным светом.
    const float AreaSpotAngle = 140f;
    const float AreaSpotInnerRatio = 0.5f;
    const float AreaIntensityFactor = 0.075f; // поднято с 0.065 после удаления скрытых заливок
    const float SpotIntensityFactor = 0.052f;
    const float PendantSpotFactor = 0.020f; // приглушено: столы/будущие NPC за столами не пересвечивать
    // Трубчатые потолочные светильники Tube/ExitTube: их AREA-источники в манифесте почти не светили.
    const float TubeAreaFactor = 0.55f;
    const float TubeAreaRange = 5.5f;
    const float PointIntensityFactor = 0.065f;
    // Компенсация GI Cycles плоским тёплым ambient в URP: синий world.color давал тёмные холодные стены.
    static readonly Color AmbientFillColor = new Color(0.50f, 0.42f, 0.33f);
    const float AreaRangeMin = 4f;
    const float AreaRangeMax = 14f;
    const float AreaRangeFactor = 2.2f;
    static readonly Color BackdropColor = new Color(0.004f, 0.005f, 0.007f);
    // Подъём подвесов над кабинками: меши плафонов/колб и их источники сдвигаются на одну величину.
    const float PendantRaise = 0.80f;
    // Множитель яркости точечных ламп у табличек EXIT/WC и локальная дальность их подсветки.
    const float SignPointBoost = 7f;
    const float SignPointRange = 3.0f;
    // Потолочные плафоны CeilBox0-4: широкий тёплый спот вниз под каждым (сам плафон эмиссивный, но не светил).
    static readonly Color CeilBoxLightColor = new Color(1.0f, 0.72f, 0.46f);
    const float CeilBoxIntensity = 36f;
    const float CeilBoxSpotAngle = 125f;
    const float CeilBoxInnerRatio = 0.45f;
    const float CeilBoxRange = 12f;
    const float CeilBoxDropBelow = 0.04f;
    // Оконный свет WinIn0-2 перенесён из-за задней стены в проём окна (чуть впереди жалюзи z=-6.08).
    const float WinInPlaneZ = -6.0f;

    // --- модели манифеста ------------------------------------------------

    [Serializable]
    class MeshData
    {
        public string name;
        public string[] mats;
    }

    [Serializable]
    class MaterialData
    {
        public string name;
        public string kind;
        public float[] color;
        public float rough;
        public float metal;
        public float[] emission;
        public float emission_str;
        public string tex;
        public float[] tint;
        public float worlduv;
        public float uvscale;
        public float alpha;
    }

    [Serializable]
    class LightData
    {
        public string name;
        public string type;
        public float[] loc;
        public float[] rot;
        public float energy;
        public float[] color;
        public float size;
        public float size_y;
        public float spot_size;
        public float spot_blend;
    }

    [Serializable]
    class WorldData
    {
        public float[] color;
        public float strength;
    }

    [Serializable]
    class DioramaData
    {
        public float X0;
        public float X1;
        public float YFRONT;
        public float YW;
        public float T;
        public float CZ;
    }

    [Serializable]
    class Manifest
    {
        public MeshData[] meshes;
        public MaterialData[] materials;
        public string[] used_materials;
        public LightData[] lights;
        public WorldData world;
        public DioramaData diorama;
    }

    // --- меню ------------------------------------------------------------

    [MenuItem("Tools/Visual/Build Diner Scene", false, 40)]
    static void BuildFromMenu()
    {
        Build();
    }

    [MenuItem("Tools/Visual/Render Diner Previews", false, 41)]
    static void RenderFromMenu()
    {
        RenderPreviews();
    }

    // --- сборка сцены ----------------------------------------------------

    static void Build()
    {
        Scene scene = EnsureScene();
        Manifest manifest = LoadManifest();
        if (manifest == null) return;

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(DinerFbx);
        if (fbx == null)
        {
            Debug.LogError("[Diner] не найден " + DinerFbx);
            return;
        }

        RemoveRoot(scene, "DinerRoot");
        RemoveRoot(scene, "DinerLights");

        // Копия FBX обычным клоном: сценовые правки не привязаны к префабу-ассету.
        GameObject root = UnityEngine.Object.Instantiate(fbx);
        root.name = "DinerRoot";
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        SceneManager.MoveGameObjectToScene(root, scene);

        Dictionary<string, Material> mats = CreateMaterials(manifest);
        Dictionary<string, MeshData> meshMap = new Dictionary<string, MeshData>();
        if (manifest.meshes != null)
        {
            foreach (MeshData md in manifest.meshes)
            {
                if (!string.IsNullOrEmpty(md.name) && !meshMap.ContainsKey(md.name)) meshMap[md.name] = md;
            }
        }

        AssignMaterials(root, mats, meshMap);
        RaisePendants(root);
        ApplyWorldUV(root, manifest);
        TrimCeiling(root);
        AddColliders(root);

        // Габариты пола нового зала — из меша Floor (до перемещения старой сцены).
        Bounds floorBounds = new Bounds(new Vector3(-12.55f, -0.1f, -2.25f), new Vector3(28.9f, 0.2f, 8.5f));
        foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.name == "Floor") { floorBounds = mr.bounds; break; }
        }

        int lightCount = BuildLights(scene, manifest, root);
        ApplyWorld(manifest);
        ApplyPostVolume();

        Transform player = CleanLegacyAndGround(scene, floorBounds);
        SetupPlayerAndCamera(scene, player, manifest, floorBounds.max.y);
        PlaceNpcs(scene, floorBounds.max.y);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Diner] сцена собрана: материалов=" + mats.Count + " ламп=" + lightCount
            + " пол=" + floorBounds.size.x.ToString("0.0") + "x" + floorBounds.size.z.ToString("0.0"));
    }

    static Scene EnsureScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != ScenePath)
        {
            if (scene.IsValid() && scene.isDirty && scene.path == ScenePath) EditorSceneManager.SaveScene(scene);
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        SceneManager.SetActiveScene(scene);
        return scene;
    }

    static Manifest LoadManifest()
    {
        if (!File.Exists(ManifestPath))
        {
            Debug.LogError("[Diner] не найден " + ManifestPath);
            return null;
        }
        string json = File.ReadAllText(ManifestPath);
        // JsonUtility не переносит null в float-поля — заменяем на 0.
        json = Regex.Replace(json, "(\"worlduv\"\\s*:\\s*)null", "${1}0");
        json = Regex.Replace(json, "(\"uvscale\"\\s*:\\s*)null", "${1}0");
        return JsonUtility.FromJson<Manifest>(json);
    }

    static void RemoveRoot(Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject go in roots)
        {
            if (go != null && go.name == name) UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static Color ToColor(float[] a, Color fallback)
    {
        if (a == null || a.Length < 3) return fallback;
        return new Color(a[0], a[1], a[2], 1f);
    }

    // Создаёт/обновляет материалы из манифеста в Assets/Materials/Diner (GUID сохраняются при повторной сборке).
    static Dictionary<string, Material> CreateMaterials(Manifest manifest)
    {
        var dict = new Dictionary<string, Material>();
        if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);
        AssetDatabase.Refresh();

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogError("[Diner] не найден шейдер URP/Lit");
            return dict;
        }

        var defs = new Dictionary<string, MaterialData>();
        if (manifest.materials != null)
        {
            foreach (MaterialData d in manifest.materials)
            {
                if (!string.IsNullOrEmpty(d.name) && !defs.ContainsKey(d.name)) defs[d.name] = d;
            }
        }

        if (manifest.used_materials == null) return dict;
        foreach (string used in manifest.used_materials)
        {
            if (string.IsNullOrEmpty(used) || dict.ContainsKey(used)) continue;
            if (!defs.TryGetValue(used, out MaterialData d))
            {
                Debug.LogWarning("[Diner] нет описания материала " + used);
                continue;
            }

            string path = MatDir + "/" + used + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(lit);
            mat.name = used;
            if (mat.shader != lit) mat.shader = lit;

            bool hasTex = !string.IsNullOrEmpty(d.tex);
            Texture2D tex = null;
            if (hasTex)
            {
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + d.tex);
                if (tex == null) Debug.LogWarning("[Diner] нет текстуры " + d.tex + " для " + used);
            }

            Color baseColor = (hasTex && d.tint != null && d.tint.Length >= 3)
                ? ToColor(d.tint, Color.white)
                : ToColor(d.color, Color.white);
            float smoothness = Mathf.Clamp01(1f - d.rough);

            // Оверрайды по эталону: пол в манифесте слишком яркий (tint 3.05) и почти матовый
            // (rough 0.95), торец пола светится на тёмном фоне.
            if (used == "FloorMat")
            {
                baseColor = new Color(1.10f, 0.86f, 0.60f, 1f);
                smoothness = 0.45f;
            }
            else if (used == "CutFaceMat")
            {
                baseColor = new Color(0.16f, 0.14f, 0.12f, 1f);
            }
            else if (used == "WallMat")
            {
                // Стена по эталону чуть светлее манифестного tint 0.42.
                baseColor = new Color(0.48f, 0.48f, 0.434f, 1f);
            }
            else if (used == "CeilMat")
            {
                // Потолок в эталоне читаемо тёплый, а манифестный tint 0.2 давал почти чёрный.
                baseColor = new Color(0.48f, 0.41f, 0.32f, 1f);
            }
            else if (used == "PendantShade")
            {
                // Плафоны подвесов в эталоне тёмные тёплые: светлая база + emission 0.55 давали белёсые.
                baseColor = new Color(0.20f, 0.16f, 0.10f, 1f);
                smoothness = 0.30f;
            }
            else if (used == "ExitSignGlow" || used == "RestSignGlow")
            {
                // Буквы табличек — чистый неон, как emission-only материал в Blender:
                // без диффузной базы и бликов, иначе тёплый ambient и specular выбеляют цвет.
                baseColor = new Color(0.015f, 0.015f, 0.015f, 1f);
                smoothness = 0f;
            }
            else if (used == "ExitSignPanel")
            {
                baseColor = new Color(0.055f, 0.013f, 0.010f, 1f);
            }
            else if (used == "Emissor")
            {
                // Неоновая вывеска OPEN 24 HRS: тёмная база, чтобы жёлтая диффузная не выбеляла цвет.
                baseColor = new Color(0.02f, 0.01f, 0.005f, 1f);
                smoothness = 0f;
            }
            else if (used == "CeilBoxLamp" || used == "FluoTube")
            {
                // Плафоны/трубки: тёмная база, свечение только эмиссией (иначе светлые полосы перетягивают внимание).
                baseColor = new Color(0.05f, 0.035f, 0.02f, 1f);
                smoothness = 0f;
            }

            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", Mathf.Clamp01(d.metal));

            // Непрозрачные: Surface=Opaque, Blend One Zero.
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;

            bool hasEmission = d.emission != null && d.emission.Length >= 3
                && (d.emission[0] > 0f || d.emission[1] > 0f || d.emission[2] > 0f) && d.emission_str > 0f;
            if (hasEmission)
            {
                Color emission = ToColor(d.emission, Color.black) * d.emission_str;
                // Подбор под Neutral-тонмаппинг: EXIT — кораллово-розовый неон (в манифесте
                // 0.165/0.118 уходил в бежевый), WC — чуть ярче и теплее.
                // Яркая эмиссия Neutral-тонмаппинг выбеляет в белый, поэтому держим peak у порога bloom:
                // после снятия клипа (HDR-превью) EXIT/WC подтянуты к замерам d_exit/d_counter.
                if (used == "ExitSignGlow") emission = new Color(1.0f, 0.30f, 0.26f) * 2.2f;
                else if (used == "RestSignGlow") emission = new Color(0.92f, 0.90f, 0.86f) * 1.4f;
                // Неон "OPEN 24 HRS" (Sign_s): в манифесте emission (1,0,0.0055)*1 почти не светится.
                // Neutral-тонмаппинг выбеляет пик — держим ~1.75 с малым G и нулевым B, чтобы неон был оранжево-красным.
                else if (used == "Emissor") emission = new Color(1.0f, 0.06f, 0.0f) * 1.75f;
                // Потолочные светильники: выше порога bloom, но теплее и не белым пятном.
                else if (used == "CeilBoxLamp") emission = new Color(1.0f, 0.62f, 0.36f) * 1.9f;
                else if (used == "FluoTube") emission = new Color(1.0f, 0.68f, 0.40f) * 1.8f;
                else if (used == "PendantShade") emission = new Color(0.95f, 0.75f, 0.50f) * 0.17f;

                bool neonOnly = used == "ExitSignGlow" || used == "RestSignGlow" || used == "Emissor"
                    || used == "CeilBoxLamp" || used == "FluoTube";
                mat.SetColor("_EmissionColor", emission);
                mat.EnableKeyword("_EMISSION");
                mat.SetFloat("_SpecularHighlights", neonOnly ? 0f : 1f);
                if (neonOnly) mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                else mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
                mat.SetFloat("_SpecularHighlights", 1f);
                mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            dict[used] = mat;
        }
        return dict;
    }

    // Материалы назначаются по имени слота FBX; если имя не совпало — по порядку из манифеста.
    static void AssignMaterials(GameObject root, Dictionary<string, Material> mats, Dictionary<string, MeshData> meshMap)
    {
        int assigned = 0, missed = 0;
        foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] slots = mr.sharedMaterials;
            if (slots == null || slots.Length == 0) continue;
            Material[] result = new Material[slots.Length];
            meshMap.TryGetValue(mr.name, out MeshData md);
            for (int i = 0; i < slots.Length; i++)
            {
                string slotName = slots[i] != null ? slots[i].name : null;
                Material m = null;
                if (!string.IsNullOrEmpty(slotName)) mats.TryGetValue(slotName, out m);
                if (m == null && md != null && md.mats != null && md.mats.Length == slots.Length)
                {
                    mats.TryGetValue(md.mats[i], out m);
                }
                if (m != null) { result[i] = m; assigned++; }
                else
                {
                    result[i] = slots[i];
                    missed++;
                    Debug.LogWarning("[Diner] материал не назначен: " + mr.name + " слот " + (slotName ?? "(null)"));
                }
            }
            mr.sharedMaterials = result;
        }
        Debug.Log("[Diner] материалы назначено=" + assigned + " пропущено=" + missed);
    }

    // Обрезает Ceiling по фронту диорамы (Z <= 2.0): в FBX плита выступает на 1 м вперёд стен.
    static void TrimCeiling(GameObject root)
    {
        MeshFilter mf = null;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.name == "Ceiling") { mf = f; break; }
        }
        if (mf == null || mf.sharedMesh == null) return;

        Mesh mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
        mesh.name = "Ceiling_Trimmed";
        Transform t = mf.transform;
        Vector3[] verts = mesh.vertices;
        int changed = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 w = t.TransformPoint(verts[i]);
            if (w.z > CeilingFrontZ)
            {
                w.z = CeilingFrontZ;
                verts[i] = t.InverseTransformPoint(w);
                changed++;
            }
        }
        if (changed == 0) { UnityEngine.Object.DestroyImmediate(mesh); return; }
        mesh.vertices = verts;
        mesh.RecalculateBounds();

        if (!Directory.Exists(MeshDir)) Directory.CreateDirectory(MeshDir);
        string path = MeshDir + "/Ceiling_Trimmed.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        mf.sharedMesh = mesh;
        Debug.Log("[Diner] Ceiling обрезан по Z: вершин=" + changed + " frontZ=" + CeilingFrontZ.ToString("0.0"));
    }

    // Поднимает подвесные лампы над кабинками на PendantRaise: верх плафона уходит за потолок и скрыт им.
    static void RaisePendants(GameObject root)
    {
        int count = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Pendant") && !t.name.StartsWith("Bulb")) continue;
            Vector3 p = t.localPosition;
            p.y += PendantRaise;
            t.localPosition = p;
            count++;
        }
        Debug.Log("[Diner] подвесы подняты на " + PendantRaise.ToString("0.00", CultureInfo.InvariantCulture) + ": объектов=" + count);
    }

    // Создаёт статичные BoxCollider'ы по bounds мешей: стойка, кабинки, перегородки, стулья, стены и двери.
    static void AddColliders(GameObject root)
    {
        var renderers = new Dictionary<string, Bounds>();
        foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderers.ContainsKey(mr.name)) renderers[mr.name] = mr.bounds;
        }

        Transform cols = new GameObject("Colliders").transform;
        cols.SetParent(root.transform, false);

        int count = 0;
        count += AddBoxCollider(cols, "Col_Counter", renderers, new[] { "CounterBase", "CounterKick", "CounterTop", "Showcase_c", "Coffee_machine_c" });
        count += AddBoxCollider(cols, "Col_Booth0", renderers, new[] { "Seat", "Table" });
        count += AddBoxCollider(cols, "Col_Booth1", renderers, new[] { "Seat_Seat1", "Table_Table1" });
        count += AddBoxCollider(cols, "Col_Booth2", renderers, new[] { "Seat_Seat2", "Table_Table2" });
        count += AddBoxCollider(cols, "Col_Divider0", renderers, new[] { "Wood", "DividerCap0" });
        count += AddBoxCollider(cols, "Col_Divider1", renderers, new[] { "Wood_Wood1", "DividerCap1" });
        count += AddBoxCollider(cols, "Col_Divider2", renderers, new[] { "Wood_Wood2", "DividerCap2" });
        count += AddBoxCollider(cols, "Col_Chair0", renderers, new[] { "Chair_ch0" });
        count += AddBoxCollider(cols, "Col_Chair1", renderers, new[] { "Chair_ch1" });
        count += AddBoxCollider(cols, "Col_Chair2", renderers, new[] { "Chair_ch2" });
        count += AddBoxCollider(cols, "Col_BackWall", renderers, new[] { "BackLow0", "BackLow1", "BackLow2", "BackHigh0", "BackHigh1", "BackHigh2", "BackExitHead", "BackToiletHead", "Door_02_exit", "Door_frame_02_exit", "Door_toilet", "Door_frame_toilet" });
        count += AddBoxCollider(cols, "Col_LeftWall", renderers, new[] { "LeftWall" });
        count += AddBoxCollider(cols, "Col_RightWall", renderers, new[] { "RightWall" });
        Debug.Log("[Diner] коллайдеров=" + count);
    }

    // Объединяет bounds перечисленных мешей в один BoxCollider; отсутствующие имена пропускает.
    static int AddBoxCollider(Transform parent, string name, Dictionary<string, Bounds> renderers, string[] names)
    {
        bool has = false;
        Bounds b = new Bounds();
        foreach (string n in names)
        {
            Bounds rb;
            if (!renderers.TryGetValue(n, out rb)) continue;
            if (!has) { b = rb; has = true; } else b.Encapsulate(rb);
        }
        if (!has) return 0;

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = b.center;
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = b.size;
        return 1;
    }

    // Пересчитывает UV пола и среза по мировым координатам (worlduv в манифесте).
    static void ApplyWorldUV(GameObject root, Manifest manifest)
    {
        if (manifest.materials == null) return;
        var worlduvByMat = new Dictionary<string, float>();
        foreach (MaterialData d in manifest.materials)
        {
            if (!string.IsNullOrEmpty(d.name) && d.worlduv > 0f) worlduvByMat[d.name] = d.worlduv;
        }
        if (worlduvByMat.Count == 0) return;

        if (!Directory.Exists(MeshDir)) Directory.CreateDirectory(MeshDir);
        AssetDatabase.Refresh();

        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;
            Material[] slots = mr.sharedMaterials;
            float scale = 0f;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                if (worlduvByMat.TryGetValue(slots[i].name, out float s)) { scale = s; break; }
            }
            if (scale <= 0f) continue;

            string matName = slots[0] != null ? slots[0].name : mf.name;
            Mesh src = mf.sharedMesh;
            Mesh mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = src.name + "_WorldUV";
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            Vector3[] verts = mesh.vertices;
            Vector2[] uv = new Vector2[verts.Length];
            bool cutFace = matName == "CutFaceMat";
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = l2w.MultiplyPoint3x4(verts[i]);
                uv[i] = cutFace
                    ? new Vector2(-p.x * scale, p.y * scale)
                    : new Vector2(-p.x * scale, -p.z * scale);
            }
            mesh.uv = uv;

            string path = MeshDir + "/" + mf.name + "_WorldUV.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            mf.sharedMesh = mesh;
            Debug.Log("[Diner] worlduv " + mf.name + " scale=" + scale.ToString(CultureInfo.InvariantCulture) + " verts=" + verts.Length);
        }
    }

    // Направление лампы Blender: локальная -Z через Euler XYZ (R = Rz*Ry*Rx), затем в оси Unity (-x, z, -y).
    static Vector3 BlenderLightDirection(float[] rot)
    {
        float rx = rot != null && rot.Length > 0 ? rot[0] : 0f;
        float ry = rot != null && rot.Length > 1 ? rot[1] : 0f;
        float rz = rot != null && rot.Length > 2 ? rot[2] : 0f;
        float cx = Mathf.Cos(rx), sx = Mathf.Sin(rx);
        float cy = Mathf.Cos(ry), sy = Mathf.Sin(ry);
        float cz = Mathf.Cos(rz), sz = Mathf.Sin(rz);
        float bx = -cx * sy * cz - sx * sz;
        float by = -cx * sy * sz + sx * cz;
        float bz = -cx * cy;
        Vector3 dir = new Vector3(-bx, bz, -by);
        return dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.down;
    }

    // Ставит +Z лампы вдоль направления света; для направления, близкого к вертикали, берёт forward как up.
    static void OrientLight(Transform t, Vector3 dir)
    {
        Vector3 up = Mathf.Abs(dir.y) > 0.98f ? Vector3.forward : Vector3.up;
        t.localRotation = Quaternion.LookRotation(dir, up);
    }

    // Оставляет только источники с видимым светильником, окном или табличкой; скрытые заливки Blender отброшены.
    static bool IsFixtureLight(string name)
    {
        if (name.StartsWith("PendantSpot") || name.StartsWith("PendantGlow") || name.StartsWith("WinIn")) return true;
        switch (name)
        {
            case "TubeArea0":
            case "TubeArea1":
            case "CounterSpot":
            case "ExitTubeArea":
            case "ExitSpot":
            case "ExitSignGlow":
            case "RestSignGlow":
                return true;
        }
        return false;
    }

    // Добавляет по споту под каждый видимый потолочный плафон CeilBox: позиция берётся из bounds меша плафона.
    static int BuildCeilBoxLights(Transform holder, GameObject root)
    {
        var bounds = new Dictionary<string, Bounds>();
        foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.name.StartsWith("CeilBox") && !bounds.ContainsKey(mr.name)) bounds[mr.name] = mr.bounds;
        }
        int count = 0;
        for (int i = 0; i < 16; i++)
        {
            Bounds b;
            if (!bounds.TryGetValue("CeilBox" + i, out b)) continue;
            GameObject go = new GameObject("L_CeilBox" + i);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(b.center.x, b.min.y - CeilBoxDropBelow, b.center.z);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = CeilBoxLightColor;
            l.spotAngle = CeilBoxSpotAngle;
            l.innerSpotAngle = CeilBoxSpotAngle * CeilBoxInnerRatio;
            l.range = CeilBoxRange;
            l.intensity = CeilBoxIntensity;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            OrientLight(go.transform, Vector3.down);
            count++;
        }
        return count;
    }

    // Собирает свет: привязанные к светильникам источники манифеста + новые лампы под CeilBox; возвращает число ламп.
    static int BuildLights(Scene scene, Manifest manifest, GameObject root)
    {
        GameObject holder = new GameObject("DinerLights");
        SceneManager.MoveGameObjectToScene(holder, scene);
        int count = 0;
        if (manifest.lights != null)
        {
            foreach (LightData d in manifest.lights)
            {
                if (!IsFixtureLight(d.name)) continue;
                GameObject go = new GameObject("L_" + d.name);
                go.transform.SetParent(holder.transform, false);
                float x = d.loc != null && d.loc.Length > 0 ? d.loc[0] : 0f;
                float y = d.loc != null && d.loc.Length > 1 ? d.loc[1] : 0f;
                float z = d.loc != null && d.loc.Length > 2 ? d.loc[2] : 0f;
                Vector3 localPos = new Vector3(-x, z, -y);
                // Источники подвесов поднимаются синхронно с их плафонами.
                if (d.name.StartsWith("PendantSpot") || d.name.StartsWith("PendantGlow")) localPos.y += PendantRaise;
                // Оконный свет светит из проёма окна, а не из-за задней стены.
                if (d.name.StartsWith("WinIn")) localPos.z = WinInPlaneZ;
                go.transform.localPosition = localPos;
                go.transform.localRotation = Quaternion.identity;
                Vector3 dir = BlenderLightDirection(d.rot);

                Light l = go.AddComponent<Light>();
                l.color = ToColor(d.color, Color.white);
                l.renderMode = LightRenderMode.ForcePixel;
                l.shadows = ShadowSpots.Contains(d.name) ? LightShadows.Soft : LightShadows.None;

                if (d.type == "SPOT")
                {
                    l.type = LightType.Spot;
                    l.spotAngle = Mathf.Clamp(d.spot_size, 1f, 179f);
                    l.innerSpotAngle = Mathf.Clamp(d.spot_size * (1f - d.spot_blend * 0.8f), 1f, l.spotAngle);
                    // Подвесы над столами светят слабее: иначе пересвет столешниц и будущих NPC за столами.
                    float spotFactor = d.name.StartsWith("PendantSpot") ? PendantSpotFactor : SpotIntensityFactor;
                    l.intensity = d.energy * spotFactor;
                    OrientLight(go.transform, dir);
                }
                else if (d.type == "AREA")
                {
                    // Плоские AREA-лампы Blender → широкие споты вдоль направления из манифеста:
                    // часть ламп светит горизонтально (окна, залив стен и стойки), а не вниз.
                    l.type = LightType.Spot;
                    l.spotAngle = AreaSpotAngle;
                    l.innerSpotAngle = AreaSpotAngle * AreaSpotInnerRatio;
                    bool isTube = d.name.StartsWith("TubeArea") || d.name == "ExitTubeArea";
                    l.range = isTube ? TubeAreaRange : Mathf.Clamp(Mathf.Max(d.size, d.size_y) * AreaRangeFactor, AreaRangeMin, AreaRangeMax);
                    l.intensity = d.energy * (isTube ? TubeAreaFactor : AreaIntensityFactor);
                    OrientLight(go.transform, dir);
                }
                else
                {
                    l.type = LightType.Point;
                    l.range = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(d.energy, 0f)) * 1.2f, 5f, 16f);
                    l.intensity = d.energy * PointIntensityFactor;
                    // У табличек EXIT/WC подсветка панели усилена: слабый en=1 не давал тёмно-бордового ореола.
                    if (d.name == "ExitSignGlow")
                    {
                        l.color = new Color(1.0f, 0.38f, 0.26f);
                        l.intensity *= SignPointBoost;
                        l.range = SignPointRange;
                    }
                    else if (d.name == "RestSignGlow")
                    {
                        l.color = new Color(0.95f, 0.90f, 0.82f);
                        l.intensity *= SignPointBoost * 0.75f;
                        l.range = SignPointRange;
                    }
                }
                count++;
            }
        }
        count += BuildCeilBoxLights(holder.transform, root);
        Debug.Log("[Diner] источников света=" + count + " (манифест " + (manifest.lights != null ? manifest.lights.Length : 0) + ")");
        return count;
    }

    static void ApplyWorld(Manifest manifest)
    {
        if (manifest.world == null) return;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = AmbientFillColor;
        RenderSettings.reflectionIntensity = 0.15f;
    }

    // Тонмаппинг и грейд Global Volume: Neutral сохраняет тёплую палитру эталона,
    // экспозиция/контраст подогнаны по замерам средних RGB кадров.
    static void ApplyPostVolume()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            Debug.LogWarning("[Diner] нет профиля " + VolumeProfilePath);
            return;
        }
        profile.components.RemoveAll(c => c == null);

        Tonemapping tone = profile.components.Find(c => c is Tonemapping) as Tonemapping;
        if (tone == null)
        {
            tone = ScriptableObject.CreateInstance<Tonemapping>();
            tone.name = "Tonemapping";
            tone.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(tone, profile);
            profile.components.Add(tone);
        }
        tone.active = true;
        tone.mode.Override(TonemappingMode.Neutral);

        Bloom bloom = profile.components.Find(c => c is Bloom) as Bloom;
        if (bloom == null)
        {
            bloom = ScriptableObject.CreateInstance<Bloom>();
            bloom.name = "Bloom";
            bloom.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(bloom, profile);
            profile.components.Add(bloom);
        }
        bloom.active = true;
        bloom.threshold.Override(BloomThreshold);
        bloom.intensity.Override(BloomIntensity);
        bloom.scatter.Override(0.5f);
        bloom.highQualityFiltering.Override(true);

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
        grade.postExposure.Override(GradePostExposure);
        grade.contrast.Override(GradeContrast);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        Debug.Log("[Diner] volume: Neutral postExposure=" + GradePostExposure.ToString(CultureInfo.InvariantCulture)
            + " contrast=" + GradeContrast.ToString(CultureInfo.InvariantCulture)
            + " bloom=" + BloomThreshold.ToString(CultureInfo.InvariantCulture) + "/" + BloomIntensity.ToString(CultureInfo.InvariantCulture));
    }

    // Удаляет старые корни тестовой сцены (кроме keep-списка и билдера), создаёт новый Ground.
    static Transform CleanLegacyAndGround(Scene scene, Bounds floorBounds)
    {
        Transform keep = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go == null) continue;
            if (go.name == "Directional Light")
            {
                Light dl = go.GetComponent<Light>();
                if (dl != null) dl.enabled = false;
            }
            if (go.name == "Player") keep = go.transform;

            if (Array.IndexOf(KeepNames, go.name) >= 0) continue;
            if (go.name.StartsWith("Diner")) continue;

            // Всё остальное — старые объекты тестовой/уличной сцены: удаляем,
            // чтобы в SampleScene не оставалось двойного содержимого.
            UnityEngine.Object.DestroyImmediate(go);
        }

        GameObject ground = new GameObject("Ground");
        SceneManager.MoveGameObjectToScene(ground, scene);
        ground.transform.position = Vector3.zero;
        BoxCollider box = ground.AddComponent<BoxCollider>();
        box.size = new Vector3(floorBounds.size.x, 0.2f, floorBounds.size.z);
        box.center = new Vector3(floorBounds.center.x, floorBounds.max.y - 0.1f, floorBounds.center.z);
        return keep;
    }

    static void SetupPlayerAndCamera(Scene scene, Transform player, Manifest manifest, float floorY)
    {
        Vector3 playerPos = new Vector3(0f, 0f, -0.5f);
        if (player == null)
        {
            GameObject pgo = FindRoot(scene, "Player");
            if (pgo != null) player = pgo.transform;
        }
        if (player != null)
        {
            player.localScale = Vector3.one * PlayerScale;
            PlayerScaler scaler = player.GetComponent<PlayerScaler>();
            if (scaler != null) scaler.size = 1f;

            // CharacterController в покое стоит на полу с зазором skinWidth.
            // Сразу ставим корень в рантайм-позицию покоя — без падения на старте.
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null)
            {
                float sy = player.lossyScale.y;
                float restY = floorY + cc.skinWidth - (cc.center.y - cc.height * 0.5f) * sy;
                player.position = new Vector3(playerPos.x, restY, playerPos.z);
                Debug.Log("[Diner] Player scale=" + PlayerScale.ToString("0.00") + " restY=" + restY.ToString("0.0000") + " ccH=" + cc.height.ToString("0.000") + " ccCY=" + cc.center.y.ToString("0.000"));
            }
            else
            {
                player.position = playerPos;
            }
            playerPos = player.position;
        }

        GameObject camGo = FindRoot(scene, "Main Camera");
        if (camGo == null)
        {
            Debug.LogWarning("[Diner] Main Camera не найдена");
            return;
        }

        Vector3 camPos = playerPos + new Vector3(0f, CameraHeight, CameraDistance);
        Vector3 lookAt = new Vector3(playerPos.x, 1.50f, -5.9f);

        camGo.transform.position = camPos;
        camGo.transform.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);

        Camera cam = camGo.GetComponent<Camera>();
        if (cam != null)
        {
            cam.fieldOfView = CameraFov;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackdropColor;
            cam.farClipPlane = 120f;
        }

        ThirdPersonCamera tpc = camGo.GetComponent<ThirdPersonCamera>();
        if (tpc != null)
        {
            tpc.autoTargetName = "Player";
            tpc.fixedDistance = CameraDistance;
            tpc.fixedHeight = CameraHeight;
            tpc.followSmooth = 12f;
        }
        else
        {
            Debug.LogWarning("[Diner] ThirdPersonCamera не найдена на Main Camera");
        }
    }

    // NPC за стойкой: Молли (Character_31_Female) в проёме между кофемашиной и витриной,
    // лицом к камере/залу (+Z), рост под игрока (PlayerScale), материал FBX уже матовый (Smoothness 0).
    static void PlaceNpcs(Scene scene, float floorY)
    {
        RemoveRoot(scene, "DinerNPCs");
        if (!SpawnMolly) return;

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MollyFbx);
        if (fbx == null)
        {
            Debug.LogError("[Diner] не найден " + MollyFbx);
            return;
        }

        GameObject holder = new GameObject("DinerNPCs");
        SceneManager.MoveGameObjectToScene(holder, scene);

        GameObject npc = UnityEngine.Object.Instantiate(fbx);
        npc.name = "NPC_Molly";
        npc.transform.SetParent(holder.transform, false);

        // Исходный меш повёрнут на -90 по X; yaw вокруг мировой Y разворачивает лицо (-X) в +Z.
        Quaternion baseRot = npc.transform.rotation;
        npc.transform.rotation = Quaternion.Euler(0f, MollyYaw, 0f) * baseRot;

        // Масштаб: целевой рост от пола, по габаритам рендереров (пивот в ступнях).
        Bounds b = new Bounds(npc.transform.position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>(true))
        {
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        float rawH = Mathf.Max(b.size.y, 0.01f);
        float s = MollyHeight / rawH;
        npc.transform.localScale = Vector3.one * s;

        Vector3 pos = MollyPos;
        pos.y = floorY;
        npc.transform.position = pos;

        // Точная посадка ступней на пол после масштаба и поворота.
        float minY = float.MaxValue;
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>(true))
        {
            if (r.enabled && r.gameObject.activeInHierarchy) minY = Mathf.Min(minY, r.bounds.min.y);
        }
        if (minY < float.MaxValue)
        {
            pos.y += floorY - minY;
            npc.transform.position = pos;
        }

        Debug.Log("[Diner] NPC_Molly scale=" + s.ToString("0.000") + " pos=" + npc.transform.position.ToString("F2")
            + " height=" + MollyHeight.ToString("0.00") + " bounds=" + b.size.ToString("F2"));
    }

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go != null && go.name == name) return go;
        }
        return null;
    }

    // --- рендер превью из редактора --------------------------------------

    struct PreviewView
    {
        public string name;
        public Vector3 posBlender;
        public Vector3 tgtBlender;
        public float lens;
        public int width;
        public int height;

        public PreviewView(string name, float px, float py, float pz, float tx, float ty, float tz, float lens, int w, int h)
        {
            this.name = name;
            posBlender = new Vector3(px, py, pz);
            tgtBlender = new Vector3(tx, ty, tz);
            this.lens = lens;
            width = w;
            height = h;
        }
    }

    static readonly PreviewView[] Views =
    {
        new PreviewView("booths", 7.87f, -14f, 1.72f, 7.87f, 5.9f, 1.50f, 45f, 1400, 720),
        new PreviewView("exit", 1.6f, -14f, 1.72f, 1.6f, 5.9f, 1.50f, 45f, 1400, 720),
        new PreviewView("counter", 19.8f, -14f, 1.72f, 19.8f, 5.9f, 1.50f, 45f, 1400, 720),
        new PreviewView("wide", 12.6f, -22f, 2.52f, 12.6f, 6.0f, 1.30f, 24f, 1900, 760),
        new PreviewView("walk", 8.6f, -17.5f, 2.95f, 8.6f, 4.6f, 0.92f, 30f, 1600, 820)
    };

    static void RenderPreviews()
    {
        Scene scene = EnsureScene();
        GameObject camGo = FindRoot(scene, "Main Camera");
        if (camGo == null)
        {
            Debug.LogError("[Diner] Main Camera не найдена для рендера");
            return;
        }

        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", PreviewDir));
        Directory.CreateDirectory(outDir);

        foreach (PreviewView v in Views)
        {
            GameObject clone = UnityEngine.Object.Instantiate(camGo);
            clone.name = "__DinerPreviewCam";
            clone.transform.position = new Vector3(-v.posBlender.x, v.posBlender.z, -v.posBlender.y);
            Vector3 tgt = new Vector3(-v.tgtBlender.x, v.tgtBlender.z, -v.tgtBlender.y);
            clone.transform.rotation = Quaternion.LookRotation(tgt - clone.transform.position, Vector3.up);

            ThirdPersonCamera tpc = clone.GetComponent<ThirdPersonCamera>();
            if (tpc != null) UnityEngine.Object.DestroyImmediate(tpc);
            AudioListener al = clone.GetComponent<AudioListener>();
            if (al != null) UnityEngine.Object.DestroyImmediate(al);

            Camera pc = clone.GetComponent<Camera>();
            pc.fieldOfView = VerticalFov(v.lens, v.width, v.height);
            pc.clearFlags = CameraClearFlags.SolidColor;
            pc.backgroundColor = BackdropColor;
            pc.targetTexture = null;

            // HDR-таргет: LDR RT режет линейный цвет до 1.0 до постобработки (клип яркости, как в Game view без HDR).
            RenderTexture rt = new RenderTexture(v.width, v.height, 24, RenderTextureFormat.DefaultHDR, RenderTextureReadWrite.Linear);
            rt.antiAliasing = 1;
            pc.targetTexture = rt;
            pc.Render();
            pc.targetTexture = null;

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D hdr = new Texture2D(v.width, v.height, TextureFormat.RGBAHalf, false, true);
            hdr.ReadPixels(new Rect(0, 0, v.width, v.height), 0, 0);
            hdr.Apply();
            RenderTexture.active = prev;
            rt.Release();

            // В HDR RT после постобработки лежит линейный цвет — переводим в sRGB вручную.
            Color[] src = hdr.GetPixels();
            UnityEngine.Object.DestroyImmediate(hdr);
            Texture2D tex = new Texture2D(v.width, v.height, TextureFormat.RGBA32, false, true);
            Color[] dst = new Color[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                Color c = src[i];
                dst[i] = new Color(LinearToSrgb(c.r), LinearToSrgb(c.g), LinearToSrgb(c.b), 1f);
            }
            tex.SetPixels(dst);
            tex.Apply();

            byte[] png = tex.EncodeToPNG();
            string file = Path.Combine(outDir, "unity_" + v.name + ".png");
            File.WriteAllBytes(file, png);

            Color32[] px = tex.GetPixels32();
            double sum = 0;
            for (int i = 0; i < px.Length; i++)
            {
                sum += (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / 255.0;
            }
            Debug.Log("[Diner] preview unity_" + v.name + ".png яркость=" + ((sum / px.Length) * 100.0).ToString("0.0") + "%");

            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(clone);
        }
    }

    // Перевод линейного канала в sRGB (стандартная кривая, как в финальном бэке).
    static float LinearToSrgb(float c)
    {
        c = Mathf.Clamp01(c);
        return c <= 0.0031308f ? 12.92f * c : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
    }

    // Вертикальный FOV: сенсор 36 мм по горизонтали, lens — мм, кадр WxH.
    static float VerticalFov(float lens, int w, int h)
    {
        float tanHalfH = Mathf.Tan(Mathf.Atan(18f / lens));
        return 2f * Mathf.Atan(tanHalfH * h / w) * Mathf.Rad2Deg;
    }
}
