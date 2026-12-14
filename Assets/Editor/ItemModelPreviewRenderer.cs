// Рендерит 3D-модели всех ItemData в PNG-превью (изолированно, без правки открытой сцены).
// Используется для проверки моделей и для будущих иконок инвентаря.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ItemModelPreviewRenderer
{
    const int Size = 512;
    const string OutDir = "_previews/models";
    const string ItemFolder = "Assets/Resources/Items";

    // Пункт меню для ручного запуска из редактора.
    [MenuItem("Tools/Inventory/Render Item Model Previews")]
    public static void RenderAllMenu()
    {
        Debug.Log(RenderAll());
    }

    // Обходит все ItemData, рендерит модель каждого предмета в <проект>/_previews/models/<id>.png
    public static string RenderAll()
    {
        string outDir = Path.Combine(ProjectRoot(), OutDir);
        Directory.CreateDirectory(outDir);

        List<string> lines = new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { ItemFolder });
        System.Array.Sort(guids);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null) continue;

            if (item.Model == null)
            {
                lines.Add(item.Id + ": NO MODEL");
                continue;
            }

            string file = Path.Combine(outDir, item.Id + ".png");
            bool ok = RenderOne(item.Model, file, out string info);
            lines.Add(item.Id + ": " + (ok ? "OK" : "FAIL") + " | " + info);
        }

        return "ItemModelPreviewRenderer:\n" + string.Join("\n", lines.ToArray());
    }

    // Отладочный прогон: рендерит одну модель и печатает значения пикселей фона и габариты.
    public static string Diag(string itemId)
    {
        ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/" + itemId + ".asset");
        if (item == null || item.Model == null) return "no item/model: " + itemId;

        string outDir = Path.Combine(ProjectRoot(), OutDir);
        Directory.CreateDirectory(outDir);
        bool ok = RenderOne(item.Model, Path.Combine(outDir, "diag_" + itemId + ".png"), out string info);

        return itemId + " ok=" + ok + " " + info + " corner=" + CornerPixel(Path.Combine(outDir, "diag_" + itemId + ".png"));
    }

    // Рендерит конкретную модель (или дочерний объект FBX) в _previews/models/<outName>.png.
    // Нужен, чтобы проверять чужие модели до подключения их к ItemData.
    public static string RenderModel(string assetPath, string childName, string outName, int size)
    {
        GameObject source = null;
        if (string.IsNullOrEmpty(childName))
        {
            source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }
        else
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (Object o in all)
            {
                GameObject g = o as GameObject;
                if (g != null && g.name == childName) { source = g; break; }
            }
        }

        if (source == null) return "NOT FOUND: " + assetPath + " / " + childName;

        string outDir = Path.Combine(ProjectRoot(), OutDir);
        Directory.CreateDirectory(outDir);
        string file = Path.Combine(outDir, outName + ".png");
        bool ok = RenderOne(source, file, size, out string info);
        return outName + " ok=" + ok + " " + info;
    }

    static string CornerPixel(string pngPath)
    {
        if (!File.Exists(pngPath)) return "no file";
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        tex.LoadImage(File.ReadAllBytes(pngPath));
        Color32 c = tex.GetPixels32()[3];
        Object.DestroyImmediate(tex);
        return "R" + c.r + " G" + c.g + " B" + c.b + " A" + c.a;
    }

    static string ProjectRoot()
    {
        return Path.GetDirectoryName(Application.dataPath);
    }

    static bool RenderOne(GameObject source, string pngPath, out string info)
    {
        return RenderOne(source, pngPath, Size, out info);
    }

    // Рендерит один префаб/модель: ракурс 3/4 сверху, камера подгоняется по габаритам.
    static bool RenderOne(GameObject source, string pngPath, int size, out string info)
    {
        return RenderOneAt(source, pngPath, size, new Vector3(0.34f, 0.46f, -0.82f), 30f, out info);
    }

    // Рендерит все предметы заданным ракурсом в <проект>/_previews/<subdir>/ — подбор «иконочного» угла.
    public static string RenderAllAngle(string subdir, float dx, float dy, float dz, float fov)
    {
        string outDir = Path.Combine(ProjectRoot(), Path.Combine("_previews", subdir));
        Directory.CreateDirectory(outDir);

        Vector3 dir = new Vector3(dx, dy, dz).normalized;
        List<string> lines = new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { ItemFolder });
        System.Array.Sort(guids);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null || item.Model == null) continue;

            bool ok = RenderOneAt(item.Model, Path.Combine(outDir, item.Id + ".png"), Size, dir, fov, out string info);
            lines.Add(item.Id + ": " + (ok ? "OK" : "FAIL") + " | " + info);
        }

        return subdir + ":\n" + string.Join("\n", lines.ToArray());
    }

    // Рендерит все предметы «иконочным» ракурсом: плоские предметы разворачиваются лицом к камере,
    // затем всё поворачивается на yaw/pitch — так видно объём, а не тонкую линию.
    // rollFlat выравнивает в кадре плоские предметы (ножи, револьвер), rollTall — вытянутые по вертикали (шприц).
    public static string RenderAllIcons(string subdir, float yaw, float pitch, float fov, float rollFlat, float rollTall)
    {
        string outDir = Path.Combine(ProjectRoot(), Path.Combine("_previews", subdir));
        Directory.CreateDirectory(outDir);

        Vector3 dir = new Vector3(0f, 0.15f, -1f).normalized;
        List<string> lines = new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { ItemFolder });
        System.Array.Sort(guids);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null || item.Model == null) continue;

            bool ok = RenderOneIcon(item.Id, item.Model, Path.Combine(outDir, item.Id + ".png"), dir, yaw, pitch, fov, rollFlat, rollTall, out string info);
            lines.Add(item.Id + ": " + (ok ? "OK" : "FAIL") + " | " + info);
        }

        return subdir + ":\n" + string.Join("\n", lines.ToArray());
    }

    // Иконочная ориентация: если предмет «плоский» по Y, он ставится лицом к камере,
    // длинная ось выравнивается горизонтально, сверху добавляется yaw/pitch для объёма.
    // Предметам из списка крен в кадре не нужен (сейчас таких нет).
    static readonly string[] NoRollIds = { };

    // Ручной крен в плоскости кадра там, где авто-выравнивание по силуэту ошибается:
    // у револьвера общая масса силуэта тянется от ствола к рукояти, поэтому её PCA
    // даёт диагональ ствола. 180° разворачивает ствол влево, рукоять — вниз.
    // Такие предметы ещё и не наклоняются в глубину (см. ниже) — лежат прямо перед камерой.
    static readonly Dictionary<string, float> ManualRollById = new Dictionary<string, float>
    {
        { "revolver", 180f },
    };

    static bool RenderOneIcon(string id, GameObject source, string pngPath, Vector3 dir, float yaw, float pitch, float fov, float rollFlat, float rollTall, out string info)
    {
        info = "";
        PreviewRenderUtility util = new PreviewRenderUtility();
        GameObject go = null;
        try
        {
            util.camera.clearFlags = CameraClearFlags.SolidColor;
            util.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            util.camera.fieldOfView = fov;
            util.camera.aspect = 1f;
            util.camera.nearClipPlane = 0.01f;
            util.camera.farClipPlane = 500f;
            util.camera.allowHDR = false;
            util.camera.allowMSAA = true;

            util.lights[0].intensity = 1.05f;
            util.lights[0].color = new Color(1f, 0.96f, 0.88f);
            util.lights[0].transform.rotation = Quaternion.Euler(42f, 28f, 0f);
            util.lights[1].intensity = 0.6f;
            util.lights[1].color = new Color(0.7f, 0.79f, 1f);
            util.lights[1].transform.rotation = Quaternion.Euler(12f, -128f, 0f);

            util.AddSingleGO(MakeLight("ExtraRim", new Color(0.86f, 0.91f, 1f), 0.75f, new Vector3(16f, 196f, 0f)));
            util.AddSingleGO(MakeLight("ExtraBottom", new Color(1f, 0.94f, 0.86f), 0.4f, new Vector3(-58f, 4f, 0f)));

            go = Object.Instantiate(source);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;

            bool flatOnY = false;
            bool tallOnY = false;
            bool flatish = false;
            float roll = 0f;
            if (TryComputeBounds(go, out Bounds raw))
            {
                float maxExt = Mathf.Max(raw.size.x, Mathf.Max(raw.size.y, raw.size.z));
                float minExt = Mathf.Min(raw.size.x, Mathf.Min(raw.size.y, raw.size.z));
                float midExt = raw.size.x + raw.size.y + raw.size.z - maxExt - minExt;
                // «Плоский» = тонкая ось заметно меньше средней: лист бумаги, лезвие, рама револьвера.
                bool thin = minExt > 0f && maxExt / minExt > 2.5f && minExt < midExt * 0.45f;
                flatOnY = thin && raw.size.y <= minExt + 1e-4f;
                // Вытянутый по вертикали предмет (шприц) — его катим по диагонали, а не ставим столбиком.
                tallOnY = !flatOnY && raw.size.y >= maxExt - 1e-4f && (minExt > 0f && maxExt / minExt > 2.5f);
                // Остальные «плоские» предметы (тонкая ось уже смотрит в камеру) только разворачиваем в кадре.
                flatish = thin && !tallOnY;

                // Плоский предмет ставим лицом к камере: тонкая ось уходит в глубину.
                Quaternion orient = flatOnY ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
                go.transform.rotation = orient;

                if (TryComputeBounds(go, out Bounds after))
                {
                    float yaw90 = after.size.x >= after.size.z ? 0f : 90f;
                    go.transform.rotation = Quaternion.Euler(0f, yaw90, 0f) * orient;
                }
                // Иконочный наклон: поворот вокруг вертикали у всех, лёгкий наклон вокруг длинной оси — у плоских.
                // Предметы с ручным креном (револьвер) лежат строго лицом к камере, без ухода в глубину.
                bool noRoll = System.Array.IndexOf(NoRollIds, id) >= 0;
                bool hasManualRoll = ManualRollById.TryGetValue(id, out float manualRoll);
                if (!hasManualRoll)
                    go.transform.rotation = Quaternion.Euler(flatOnY ? pitch : 0f, -yaw, 0f) * go.transform.rotation;

                // Финальный «крен» в плоскости кадра: 180° переворачивает ножи/револьвер, у шприца — диагональ.
                roll = noRoll ? 0f : (hasManualRoll ? manualRoll : (flatish ? rollFlat : (tallOnY ? rollTall : 0f)));
                if (Mathf.Abs(roll) > 0.01f)
                    go.transform.rotation = Quaternion.Euler(0f, 0f, roll) * go.transform.rotation;
            }

            util.AddSingleGO(go);

            if (!TryComputeBounds(go, out Bounds bounds) || bounds.size.sqrMagnitude <= 0f)
            {
                info = "empty bounds";
                return false;
            }

            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float distance = ComputeFitDistance(bounds, look, util.camera.fieldOfView, util.camera.aspect);

            util.camera.transform.position = bounds.center - dir.normalized * distance;
            util.camera.transform.rotation = look;
            util.camera.nearClipPlane = Mathf.Max(0.001f, distance - bounds.extents.magnitude * 3f);
            util.camera.farClipPlane = distance + bounds.extents.magnitude * 4f;

            // Плоские предметы без ручного крена доворачиваем по замеру силуэта на картинке:
            // меши из префабов нечитаемые (isReadable=false), поэтому геометрия недоступна.
            // Итерация 1 — пробная поправка, итерация 2 — уточнение по двум замерам, 3-я — финал.
            float cum = 0f;
            float ang0 = 0f, delta0 = 0f;
            int passes = (flatish && !ManualRollById.ContainsKey(id)) ? 3 : 1;

            for (int pass = 0; pass < passes; pass++)
            {
                util.BeginPreview(new Rect(0f, 0f, Size, Size), GUIStyle.none);
                util.camera.Render();
                RenderTexture rt = util.EndPreview() as RenderTexture;
                SaveAsPng(rt, pngPath, Size);

                if (!flatish || passes == 1 || pass == passes - 1) break;

                float angle = MeasureSilhouetteAngle(pngPath);
                if (float.IsNaN(angle)) break;

                float delta;
                if (pass == 0)
                {
                    ang0 = angle;
                    delta = angle;
                    delta0 = delta;
                }
                else
                {
                    // Линейная связь «доворот → угол силуэта» (k≈±1): по двум точкам
                    // считаем, какой доворот обнулит угол.
                    float k = Mathf.Abs(delta0) > 1e-4f ? (angle - ang0) / delta0 : 0f;
                    if (Mathf.Abs(k) < 0.05f) break;
                    delta = -angle / k;
                }

                if (Mathf.Abs(delta) < 0.15f) break;

                cum += delta;
                go.transform.rotation = Quaternion.AngleAxis(delta, dir.normalized) * go.transform.rotation;

                if (!TryComputeBounds(go, out bounds)) break;
                distance = ComputeFitDistance(bounds, look, util.camera.fieldOfView, util.camera.aspect);
                util.camera.transform.position = bounds.center - dir.normalized * distance;
                util.camera.nearClipPlane = Mathf.Max(0.001f, distance - bounds.extents.magnitude * 3f);
                util.camera.farClipPlane = distance + bounds.extents.magnitude * 4f;
            }

            info = string.Format("bounds {0:F2}x{1:F2}x{2:F2} flat={3} tall={4} roll={5} dist {6:F2} tilt {7:F1}",
                bounds.size.x, bounds.size.y, bounds.size.z, flatOnY, tallOnY, roll, distance, cum);
            return true;
        }
        finally
        {
            if (go != null) Object.DestroyImmediate(go);
            util.Cleanup();
        }
    }

    // Общий путь рендера: ракурс dir, узкий fov = почти ортографическая проекция как у иконок.
    static bool RenderOneAt(GameObject source, string pngPath, int size, Vector3 dir, float fov, out string info)
    {
        info = "";
        PreviewRenderUtility util = new PreviewRenderUtility();
        GameObject go = null;
        try
        {
            util.camera.clearFlags = CameraClearFlags.SolidColor;
            util.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            util.camera.fieldOfView = fov;
            // Кадр квадратный: без фиксированного aspect камера считает FOV по окну Game,
            // и объекты по горизонтали вылезают за край.
            util.camera.aspect = 1f;
            util.camera.nearClipPlane = 0.01f;
            util.camera.farClipPlane = 500f;
            util.camera.allowHDR = false;
            util.camera.allowMSAA = true;

            // Две штатные лампы превью: ключевая сверху-слева и заполняющая справа.
            util.lights[0].intensity = 1.05f;
            util.lights[0].color = new Color(1f, 0.96f, 0.88f);
            util.lights[0].transform.rotation = Quaternion.Euler(42f, 28f, 0f);
            util.lights[1].intensity = 0.6f;
            util.lights[1].color = new Color(0.7f, 0.79f, 1f);
            util.lights[1].transform.rotation = Quaternion.Euler(12f, -128f, 0f);

            // Контровой и подсветка снизу — иначе тёмные PSX-текстуры сливаются с фоном.
            util.AddSingleGO(MakeLight("ExtraRim", new Color(0.86f, 0.91f, 1f), 0.75f, new Vector3(16f, 196f, 0f)));
            util.AddSingleGO(MakeLight("ExtraBottom", new Color(1f, 0.94f, 0.86f), 0.4f, new Vector3(-58f, 4f, 0f)));

            go = Object.Instantiate(source);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;

            // Авто-ориентация: длинная горизонтальная сторона предмета кладётся поперёк кадра.
            if (TryComputeBounds(go, out Bounds raw))
            {
                float yaw = raw.size.x >= raw.size.z ? 0f : 90f;
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            util.AddSingleGO(go);

            if (!TryComputeBounds(go, out Bounds bounds) || bounds.size.sqrMagnitude <= 0f)
            {
                info = "empty bounds";
                return false;
            }

            // Ракурс задаётся снаружи: для превью моделей — «сверху-три четверти», для иконок — плоский.
            Vector3 lookDir = dir.normalized;
            Quaternion look = Quaternion.LookRotation(lookDir, Vector3.up);
            float distance = ComputeFitDistance(bounds, look, util.camera.fieldOfView, util.camera.aspect);

            util.camera.transform.position = bounds.center - lookDir * distance;
            util.camera.transform.rotation = look;
            util.camera.nearClipPlane = Mathf.Max(0.001f, distance - bounds.extents.magnitude * 3f);
            util.camera.farClipPlane = distance + bounds.extents.magnitude * 4f;

            util.BeginPreview(new Rect(0f, 0f, size, size), GUIStyle.none);
            util.camera.Render();
            Texture result = util.EndPreview();

            RenderTexture rt = result as RenderTexture;
            if (rt == null)
            {
                info = "unexpected preview texture " + result;
                return false;
            }

            SaveAsPng(rt, pngPath, size);

            info = string.Format("bounds {0:F2}x{1:F2}x{2:F2} dist {3:F2}",
                bounds.size.x, bounds.size.y, bounds.size.z, distance);
            return true;
        }
        finally
        {
            if (go != null) Object.DestroyImmediate(go);
            util.Cleanup();
        }
    }

    // Читает превью-текстуру и пишет PNG с корректной гаммой (превью в линейном пространстве).
    static void SaveAsPng(RenderTexture rt, string pngPath, int size)
    {
        Texture2D raw = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        raw.ReadPixels(new Rect(0f, 0f, size, size), 0, 0);
        raw.Apply();
        RenderTexture.active = previous;

        Color32[] src = raw.GetPixels32();
        for (int i = 0; i < src.Length; i++)
        {
            src[i] = new Color32(
                LinearToSrgb8(src[i].r),
                LinearToSrgb8(src[i].g),
                LinearToSrgb8(src[i].b),
                src[i].a);
        }

        Texture2D png = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
        png.SetPixels32(src);
        png.Apply();
        File.WriteAllBytes(pngPath, png.EncodeToPNG());

        Object.DestroyImmediate(png);
        Object.DestroyImmediate(raw);
    }

    static byte LinearToSrgb8(byte linear)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(linear / 255f) * 255f), 0, 255);
    }

    static GameObject MakeLight(string name, Color color, float intensity, Vector3 euler)
    {
        GameObject go = new GameObject(name);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        go.transform.rotation = Quaternion.Euler(euler);
        return go;
    }

    // Минимальная дистанция, при которой все 8 углов bounds влезают в кадр с запасом.
    static float ComputeFitDistance(Bounds bounds, Quaternion look, float verticalFov, float aspect)
    {
        Vector3 right = look * Vector3.right;
        Vector3 up = look * Vector3.up;
        Vector3 forward = look * Vector3.forward;

        float tanV = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
        float tanH = tanV * Mathf.Max(aspect, 0.0001f);

        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;
        float distance = 0f;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);

            Vector3 v = corner - c;
            float x = Mathf.Abs(Vector3.Dot(v, right));
            float y = Mathf.Abs(Vector3.Dot(v, up));
            float z = Vector3.Dot(v, forward);

            distance = Mathf.Max(distance, x / tanH - z);
            distance = Mathf.Max(distance, y / tanV - z);
        }

        return Mathf.Max(distance * 1.12f, bounds.extents.magnitude * 0.6f);
    }

    // Угол длинной оси силуэта на готовом PNG (градусы, диапазон −90…90).
    // Нужен, чтобы выставить плоский предмет строго по горизонтали кадра.
    static float MeasureSilhouetteAngle(string pngPath)
    {
        if (!File.Exists(pngPath)) return float.NaN;

        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        try
        {
            if (!tex.LoadImage(File.ReadAllBytes(pngPath))) return float.NaN;

            int w = tex.width;
            int h = tex.height;
            Color32[] px = tex.GetPixels32();

            double sum = 0.0, sx = 0.0, sy = 0.0;
            for (int y = 0; y < h; y += 2)
            {
                int row = y * w;
                for (int x = 0; x < w; x += 2)
                {
                    if (px[row + x].a <= 40) continue;
                    sx += x; sy += y; sum += 1.0;
                }
            }
            if (sum < 32.0) return float.NaN;

            double mx = sx / sum;
            double my = sy / sum;
            double cxx = 0.0, cyy = 0.0, cxy = 0.0;
            for (int y = 0; y < h; y += 2)
            {
                int row = y * w;
                for (int x = 0; x < w; x += 2)
                {
                    if (px[row + x].a <= 40) continue;
                    double dx = x - mx;
                    double dy = y - my;
                    cxx += dx * dx; cyy += dy * dy; cxy += dx * dy;
                }
            }

            // Ось в координатах картинки (Y вниз), поэтому в кадре угол противоположный по знаку.
            double deg = 0.5 * System.Math.Atan2(2.0 * cxy, cxx - cyy) * Mathf.Rad2Deg;
            deg = -deg;
            if (deg > 90.0) deg -= 180.0;
            else if (deg <= -90.0) deg += 180.0;
            return (float)deg;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }

    // Габариты модели по вершинам мешей: точнее Renderer.bounds и не тянет пустые объекты.
    static bool TryComputeBounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds(Vector3.zero, Vector3.zero);
        bool has = false;

        MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter f in filters)
        {
            if (f.sharedMesh == null) continue;
            Matrix4x4 m = f.transform.localToWorldMatrix;
            foreach (Vector3 v in f.sharedMesh.vertices)
            {
                Vector3 world = m.MultiplyPoint3x4(v);
                if (!has) { bounds = new Bounds(world, Vector3.zero); has = true; }
                else bounds.Encapsulate(world);
            }
        }

        if (has) return true;

        // Фолбэк для скиннедов и прочего без MeshFilter.
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return has;
    }
}
