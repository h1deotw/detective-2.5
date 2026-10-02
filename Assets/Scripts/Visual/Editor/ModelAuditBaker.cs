using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Аудит моделей: пакетно рендерит все FBX из папки в сетку-скриншот и пишет отчёт.
// Зачем: за один взгляд разложить модели по категориям (A — годится в крупный план,
// B — средний план, C — только спина/декор, D — не персонаж, E — убийцы/монстры)
// и увидеть реальный объём работы, не открывая 80 префабов вручную.
//
// Три листа на каждую модель:
//   Body       — clay-рендер в игровом ракурсе (серый материал, ключевой свет + заливка).
//                Нужен, чтобы честно судить геометрию: стиль ведь прячет дефекты.
//   Head       — крупный план головы в том же ракурсе (судить лицо).
//   Silhouette — чёрный силуэт на белом (судить читаемость формы, без деталей).
// Плюс audit_report.csv и audit_manifest.json с метриками (меши, треугольники, материалы,
// размер текстур, исходный рост модели и коэффициент нормализации).
//
// Рендер: превью-сцена + RenderPipeline.SubmitRenderRequest (единственный поддерживаемый
// в URP 17 способ отрендерить одну камеру вне игрового цикла).
//
// Меню: Tools/Visual/Model Audit Baker. Файлы проекта не трогает, пишет только в Assets/Screenshots/Audit.
public class ModelAuditBaker : EditorWindow
{
    const string DefaultFolder = "Assets/Models/Characters";
    const string OutputDir = "Assets/Screenshots/Audit";
    const string ManifestPath = OutputDir + "/audit_manifest.json";
    const string CsvPath = OutputDir + "/audit_report.csv";

    // Метрики одной модели (сериализуются в манифест, поэтому public-поля)
    [Serializable]
    public class ModelInfo
    {
        public string name;
        public string path;
        public int meshes;
        public int tris;
        public int materials;
        public int texWidth;
        public int texHeight;
        public float srcHeight;
        public float scaleFactor;
    }

    [Serializable]
    public class Manifest
    {
        public int cellSize;
        public int columns;
        public int count;
        public string bodySheet;
        public string headSheet;
        public string silhouetteSheet;
        public List<ModelInfo> items = new List<ModelInfo>();
    }

    [SerializeField] private string _folder = DefaultFolder;
    [SerializeField] private int _columns = 8;
    [SerializeField] private int _cellSize = 192;
    [SerializeField] private float _targetHeight = 1.8f;
    [SerializeField] private float _yaw;
    [SerializeField] private float _camDistance = 4.4f;
    [SerializeField] private float _camHeight = 1.1f;
    [SerializeField] private float _camFov = 40f;
    [SerializeField] private float _keyIntensity = 1.6f;
    [SerializeField] private float _fillIntensity = 0.35f;
    [SerializeField] private int _sheet;

    [NonSerialized] private Manifest _manifest;
    [NonSerialized] private Vector2 _scroll;
    [NonSerialized] private int _selected = -1;
    [NonSerialized] private bool _showSettings;

    [MenuItem("Tools/Visual/Model Audit Baker")]
    static void Open()
    {
        var win = GetWindow<ModelAuditBaker>("Model Audit");
        win.minSize = new Vector2(620, 460);
        win.LoadManifest();
    }

    void OnEnable()
    {
        LoadManifest();
    }

    // ---------------------------------------------------------------- интерфейс

    void OnGUI()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Аудит моделей — сетка-скрин для триажа", EditorStyles.boldLabel);

        _showSettings = EditorGUILayout.Foldout(_showSettings, "Настройки ракурса", true);
        if (_showSettings)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                _folder = EditorGUILayout.TextField("Папка с FBX", _folder);
                _columns = Mathf.Clamp(EditorGUILayout.IntField("Колонок", _columns), 1, 16);
                _cellSize = EditorGUILayout.IntSlider("Размер ячейки", _cellSize, 96, 512);
                _targetHeight = EditorGUILayout.FloatField("Рост модели (нормализация)", _targetHeight);
                _yaw = EditorGUILayout.Slider("Поворот Y, °", _yaw, -180f, 180f);
                _camDistance = EditorGUILayout.FloatField("Дистанция камеры", _camDistance);
                _camHeight = EditorGUILayout.FloatField("Высота камеры", _camHeight);
                _camFov = EditorGUILayout.FloatField("FOV камеры", _camFov);
                _keyIntensity = EditorGUILayout.FloatField("Ключевой свет", _keyIntensity);
                _fillIntensity = EditorGUILayout.FloatField("Заливающий свет", _fillIntensity);
                EditorGUILayout.LabelField("Ракурс по умолчанию взят из SampleScene: дистанция 4.4, высота 1.1, фокус 50 мм.",
                    EditorStyles.miniLabel);
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Запечь сетку", GUILayout.Height(24))) Bake();
            if (GUILayout.Button("Открыть папку", GUILayout.Height(24))) EditorUtility.RevealInFinder(OutputDir);
            if (GUILayout.Button("Перечитать", GUILayout.Height(24))) LoadManifest();
        }

        _sheet = GUILayout.Toolbar(_sheet, new[] { "Тело", "Голова", "Силуэт" });

        if (_manifest == null || _manifest.items == null || _manifest.items.Count == 0)
        {
            EditorGUILayout.HelpBox("Сетка ещё не запечена. Нажми «Запечь сетку» — рендер всех FBX из папки.",
                MessageType.Info);
            return;
        }

        DrawSheet();
        DrawSelected();
    }

    // Показ листа: текстура + подписи моделей поверх ячеек + подсветка выбранной
    void DrawSheet()
    {
        string sheetPath = SheetPath(_sheet);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);
        if (tex == null)
        {
            EditorGUILayout.HelpBox("Лист не найден: " + sheetPath, MessageType.Warning);
            return;
        }

        float availWidth = Mathf.Max(240f, position.width - 24f);
        float scale = Mathf.Min(1f, availWidth / tex.width);
        float w = tex.width * scale;
        float h = tex.height * scale;
        float cell = _manifest.cellSize * scale;

        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(Mathf.Min(h + 4f, 1400f)));
        var rect = GUILayoutUtility.GetRect(w, h);
        GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, false);

        var labelStyle = new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.UpperLeft,
            fontSize = 9,
            clipping = TextClipping.Clip
        };

        for (int i = 0; i < _manifest.items.Count; i++)
        {
            int col = i % _manifest.columns;
            int row = i / _manifest.columns;
            var cellRect = new Rect(rect.x + col * cell, rect.y + row * cell, cell, cell);
            var info = _manifest.items[i];

            if (i == _selected)
                EditorGUI.DrawRect(cellRect, new Color(1f, 0.85f, 0.2f, 0.25f));

            var ev = Event.current;
            if (cellRect.Contains(ev.mousePosition) && ev.type == EventType.MouseDown && ev.button == 0)
                _selected = i;

            string tris = info.tris > 0 ? info.tris.ToString(CultureInfo.InvariantCulture) + " тр" : "тр ?";
            GUI.Label(new Rect(cellRect.x + 2f, cellRect.y + 1f, cellRect.width - 4f, cellRect.height - 2f),
                info.name + "\n" + tris, labelStyle);
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField("Лист: " + _manifest.items.Count + " моделей, ячейка " + _manifest.cellSize +
            " px, колонок " + _manifest.columns, EditorStyles.miniLabel);
    }

    // Инфо о выбранной модели + кнопка «подсветить в проекте»
    void DrawSelected()
    {
        if (_selected < 0 || _selected >= _manifest.items.Count) return;
        var info = _manifest.items[_selected];

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Выбрано: " + info.name, EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Путь: " + info.path, EditorStyles.miniLabel);
        EditorGUILayout.LabelField(string.Format("Мешей: {0}   Треугольников: {1}   Материалов: {2}   Текстура: {3}x{4}   Исходный рост: {5:0.###}   Нормировка: x{6:0.###}",
            info.meshes, info.tris, info.materials, info.texWidth, info.texHeight, info.srcHeight, info.scaleFactor),
            EditorStyles.miniLabel);

        if (GUILayout.Button("Подсветить ассет в Project"))
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(info.path));
    }

    // ---------------------------------------------------------------- запекание

    void Bake()
    {
        if (!AssetDatabase.IsValidFolder(_folder))
        {
            EditorUtility.DisplayDialog("Аудит моделей", "Папка не найдена: " + _folder, "Ок");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { _folder });
        List<string> paths = guids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog("Аудит моделей", "FBX в папке не найдены: " + _folder, "Ок");
            return;
        }

        Directory.CreateDirectory(OutputDir);

        var manifest = new Manifest { cellSize = _cellSize, columns = _columns, count = paths.Count };
        var body = new List<Texture2D>(paths.Count);
        var head = new List<Texture2D>(paths.Count);
        var silhouette = new List<Texture2D>(paths.Count);

        Material clay = CreateClayMaterial();
        Material black = CreateUnlitMaterial(Color.black);

        var lightBg = new Color(0.86f, 0.86f, 0.86f, 1f);
        Vector3 bodyTarget = new Vector3(0f, _targetHeight * 0.55f, 0f);
        Vector3 headTarget = new Vector3(0f, _targetHeight * 0.88f, 0f);

        Scene previewScene = default(Scene);
        Camera cam = null;

        try
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            cam = CreateStudioCamera(previewScene, _camFov);

            for (int i = 0; i < paths.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Аудит моделей", paths[i], (float)i / paths.Count);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) continue;

                GameObject inst = null;
                try
                {
                    float srcHeight;
                    inst = BuildInstance(prefab, out srcHeight);
                    if (inst == null) continue;

                    SceneManager.MoveGameObjectToScene(inst, previewScene);
                    manifest.items.Add(Measure(inst, paths[i], srcHeight));

                    // Тело — clay
                    ApplyMaterial(inst, clay);
                    cam.backgroundColor = lightBg;
                    body.Add(Capture(cam, new Vector3(0f, _camHeight, -_camDistance), bodyTarget, _camFov));

                    // Силуэт
                    ApplyMaterial(inst, black);
                    cam.backgroundColor = Color.white;
                    silhouette.Add(Capture(cam, new Vector3(0f, _camHeight, -_camDistance), bodyTarget, _camFov));

                    // Голова крупно
                    ApplyMaterial(inst, clay);
                    cam.backgroundColor = lightBg;
                    head.Add(Capture(cam, new Vector3(0f, headTarget.y, -1.2f), headTarget, 32f));
                }
                catch (Exception e)
                {
                    Debug.LogError("[ModelAudit] Ошибка на " + paths[i] + ": " + e);
                }
                finally
                {
                    if (inst != null) UnityEngine.Object.DestroyImmediate(inst);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            if (clay != null) UnityEngine.Object.DestroyImmediate(clay);
            if (black != null) UnityEngine.Object.DestroyImmediate(black);
        }

        if (manifest.items.Count == 0)
        {
            EditorUtility.DisplayDialog("Аудит моделей", "Ни одна модель не отрендерилась — смотри Console.", "Ок");
            return;
        }

        manifest.bodySheet = SaveSheet(Compose(body, lightBg), "audit_body.png");
        manifest.headSheet = SaveSheet(Compose(head, lightBg), "audit_head.png");
        manifest.silhouetteSheet = SaveSheet(Compose(silhouette, Color.white), "audit_silhouette.png");

        SaveCsv(manifest.items);
        File.WriteAllText(ManifestPath, JsonUtility.ToJson(manifest, true), Encoding.UTF8);
        AssetDatabase.ImportAsset(ManifestPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();

        _manifest = manifest;
        _selected = -1;
        Debug.Log("[ModelAudit] Готово: " + manifest.items.Count + " моделей → " + OutputDir);
    }

    void LoadManifest()
    {
        if (!File.Exists(ManifestPath)) { _manifest = null; return; }
        try
        {
            _manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ModelAudit] Манифест не читается: " + e.Message);
            _manifest = null;
        }
    }

    // ---------------------------------------------------------------- помощники

    // Путь к файлу выбранного листа
    string SheetPath(int index)
    {
        if (_manifest == null) return string.Empty;
        switch (index)
        {
            case 1: return OutputDir + "/" + _manifest.headSheet;
            case 2: return OutputDir + "/" + _manifest.silhouetteSheet;
            default: return OutputDir + "/" + _manifest.bodySheet;
        }
    }

    // Серый материал для честной оценки геометрии
    Material CreateClayMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = new Material(shader) { name = "AuditClay", hideFlags = HideFlags.DontSave };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.64f, 1f));
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.62f, 0.62f, 0.64f, 1f));
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
        if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
        return mat;
    }

    // Плоский цвет без освещения — для листа силуэтов
    Material CreateUnlitMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        var mat = new Material(shader) { name = "AuditFlat", hideFlags = HideFlags.DontSave };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        return mat;
    }

    // ---------------------------------------------------------------- студия

    // Камера + два directional-света в отдельной превью-сцене
    Camera CreateStudioCamera(Scene scene, float fov)
    {
        var camGo = new GameObject("AuditCamera");
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 100f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;

        CreateLight(scene, "AuditKey", new Color(1f, 0.98f, 0.94f), _keyIntensity, new Vector3(38f, -125f, 0f));
        CreateLight(scene, "AuditFill", new Color(0.72f, 0.8f, 0.9f), _fillIntensity, new Vector3(15f, 60f, 0f));
        return cam;
    }

    static void CreateLight(Scene scene, string name, Color color, float intensity, Vector3 euler)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        go.transform.rotation = Quaternion.Euler(euler);
    }

    // Рендер камеры в текстуру через официальный путь URP
    Texture2D Capture(Camera cam, Vector3 camPos, Vector3 lookAt, float fov)
    {
        var tr = cam.transform;
        tr.position = camPos;
        tr.rotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);
        cam.fieldOfView = fov;

        var rt = new RenderTexture(_cellSize, _cellSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;

        var result = new Texture2D(_cellSize, _cellSize, TextureFormat.RGB24, false);
        try
        {
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            result.ReadPixels(new Rect(0f, 0f, _cellSize, _cellSize), 0, 0);
            result.Apply();
            RenderTexture.active = prev;
        }
        finally
        {
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        return result;
    }

    // ---------------------------------------------------------------- модель

    // Инстанс модели, приведённый к общему росту и поставленный ногами в ноль
    GameObject BuildInstance(GameObject prefab, out float srcHeight)
    {
        var inst = (GameObject)UnityEngine.Object.Instantiate(prefab);
        inst.hideFlags = HideFlags.DontSave;

        var bounds = CalcBounds(inst);
        if (bounds.size.y < 0.0001f)
        {
            UnityEngine.Object.DestroyImmediate(inst);
            srcHeight = 0f;
            return null;
        }

        srcHeight = bounds.size.y;
        float k = _targetHeight / srcHeight;
        if (!Mathf.Approximately(k, 1f)) inst.transform.localScale = inst.transform.localScale * k;

        bounds = CalcBounds(inst);
        inst.transform.position = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        inst.transform.rotation = inst.transform.rotation * Quaternion.Euler(0f, _yaw, 0f);

        return inst;
    }

    static Bounds CalcBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one * 0.01f);

        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    static void ApplyMaterial(GameObject root, Material material)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            int count = Mathf.Max(1, renderers[i].sharedMaterials.Length);
            var mats = new Material[count];
            for (int m = 0; m < count; m++) mats[m] = material;
            renderers[i].sharedMaterials = mats;
        }
    }

    ModelInfo Measure(GameObject inst, string path, float srcHeight)
    {
        var info = new ModelInfo
        {
            name = Path.GetFileNameWithoutExtension(path),
            path = path,
            srcHeight = srcHeight,
            scaleFactor = _targetHeight / srcHeight
        };

        int tris = 0;
        int meshes = 0;

        var filters = inst.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            var mesh = filters[i].sharedMesh;
            if (mesh == null) continue;
            meshes++;
            tris += CountTriangles(mesh);
        }

        var skins = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length; i++)
        {
            var mesh = skins[i].sharedMesh;
            if (mesh == null) continue;
            meshes++;
            tris += CountTriangles(mesh);
        }

        var materials = new HashSet<Material>();
        int texW = 0, texH = 0;
        var renderers = inst.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var mats = renderers[i].sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null) continue;
                materials.Add(mats[m]);
                var tex = mats[m].mainTexture;
                if (tex == null) continue;
                texW = Mathf.Max(texW, tex.width);
                texH = Mathf.Max(texH, tex.height);
            }
        }

        info.meshes = meshes;
        info.tris = tris;
        info.materials = materials.Count;
        info.texWidth = texW;
        info.texHeight = texH;
        return info;
    }

    // Треугольники считаем через GetIndexCount: у импортированных FBX индексные данные
    // часто нечитаемы (выключен Read/Write), поэтому доступ обёрнут в try/catch
    static int CountTriangles(Mesh mesh)
    {
        try
        {
            int indices = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) indices += (int)mesh.GetIndexCount(s);
            return indices / 3;
        }
        catch
        {
            return 0;
        }
    }

    // ---------------------------------------------------------------- вывод

    // Склейка миниатюр в сетку; первая модель — в левом верхнем углу
    Texture2D Compose(List<Texture2D> thumbs, Color bg)
    {
        int columns = Mathf.Max(1, _columns);
        int rows = Mathf.Max(1, Mathf.CeilToInt(thumbs.Count / (float)columns));
        int w = _cellSize * columns;
        int h = _cellSize * rows;

        var sheet = new Texture2D(w, h, TextureFormat.RGB24, false);
        var pixels = new Color32[w * h];
        var bg32 = (Color32)bg;
        for (int i = 0; i < pixels.Length; i++) pixels[i] = bg32;

        for (int i = 0; i < thumbs.Count; i++)
        {
            var t = thumbs[i];
            if (t == null) continue;

            int ox = (i % columns) * _cellSize;
            int oy = (rows - 1 - i / columns) * _cellSize;
            var thumb = t.GetPixels32();

            for (int y = 0; y < _cellSize && y < t.height; y++)
            {
                int dstRow = (oy + y) * w + ox;
                int srcRow = y * t.width;
                for (int x = 0; x < _cellSize && x < t.width; x++) pixels[dstRow + x] = thumb[srcRow + x];
            }

            if (t != null) UnityEngine.Object.DestroyImmediate(t);
        }

        sheet.SetPixels32(pixels);
        sheet.Apply();
        return sheet;
    }

    string SaveSheet(Texture2D sheet, string fileName)
    {
        string path = OutputDir + "/" + fileName;
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        if (sheet != null) UnityEngine.Object.DestroyImmediate(sheet);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return fileName;
    }

    void SaveCsv(List<ModelInfo> items)
    {
        var sb = new StringBuilder();
        sb.AppendLine("name;path;meshes;tris;materials;texW;texH;srcHeight;scaleFactor");

        for (int i = 0; i < items.Count; i++)
        {
            var m = items[i];
            sb.AppendLine(string.Join(";",
                m.name,
                m.path,
                m.meshes,
                m.tris,
                m.materials,
                m.texWidth,
                m.texHeight,
                m.srcHeight.ToString("0.###", CultureInfo.InvariantCulture),
                m.scaleFactor.ToString("0.###", CultureInfo.InvariantCulture)));
        }

        File.WriteAllText(CsvPath, sb.ToString(), Encoding.UTF8);
        AssetDatabase.ImportAsset(CsvPath, ImportAssetOptions.ForceUpdate);
    }
}
