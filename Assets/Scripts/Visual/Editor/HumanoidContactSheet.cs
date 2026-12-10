// Просмотр гуманоидов: каждой модели NPC-пака и игрока рендерит 4 ракурса
// (спереди, 3/4, профиль, сзади) отдельным PNG-полосатым листом + HTML-галерею.
// Меню: Tools/Visual/Render Humanoid Model Views → Assets/Screenshots/Humanoid/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

static class HumanoidContactSheet
{
    const string NpcRoot = "Assets/Models/Characters/NPC/Characters_psx";
    const string PlayerRoot = "Assets/Models/Characters/Player";
    const string OutRoot = "Assets/Screenshots/Humanoid";
    const string LegendPath = OutRoot + "/legend.csv";
    const string HtmlPath = OutRoot + "/index.html";

    const int CellSize = 512;
    const float TargetHeight = 2f;

    // Ракурсы: поворот модели по Y относительно «лицом к камере»
    static readonly float[] ViewAngles = { 0f, 45f, 90f, 180f };

    // Слой, на который переводим модели и студию: камера видит только его,
    // иначе в кадр попадает геометрия открытой сцены (комната, UI, пропсы).
    const int SheetLayer = 31;

    static readonly Color Bg = new Color(0.13f, 0.13f, 0.15f, 1f);

    // 5x7 цифры для нумерации (bit4 — левый пиксель строки, массив сверху вниз)
    static readonly byte[][] Digits =
    {
        new byte[] { 14, 17, 17, 17, 17, 17, 14 },
        new byte[] { 4, 12, 4, 4, 4, 4, 14 },
        new byte[] { 14, 17, 1, 2, 4, 8, 31 },
        new byte[] { 31, 2, 4, 2, 1, 17, 14 },
        new byte[] { 2, 6, 10, 18, 31, 2, 2 },
        new byte[] { 31, 16, 30, 1, 1, 17, 14 },
        new byte[] { 6, 8, 16, 30, 17, 17, 14 },
        new byte[] { 31, 1, 2, 4, 8, 8, 8 },
        new byte[] { 14, 17, 17, 14, 17, 17, 14 },
        new byte[] { 14, 17, 17, 15, 1, 2, 12 },
    };

    // Одна карточка галереи для HTML-страницы
    struct Entry
    {
        public int Num;
        public string Name;
        public string Group;
        public string AssetPath;
        public string File;
    }

    [MenuItem("Tools/Visual/Render Humanoid Model Views")]
    static void Run()
    {
        var paths = CollectModels();
        if (paths.Count == 0)
        {
            Debug.LogError("[HumanoidSheet] Модели не найдены в " + NpcRoot + " / " + PlayerRoot);
            return;
        }

        Directory.CreateDirectory(OutRoot);

        var entries = new List<Entry>(paths.Count);
        var matCache = new Dictionary<Material, Material>();
        Scene temp = default(Scene);
        Camera cam = null;

        try
        {
            // Обычная additive-сцена: камеру в preview-сцене URP не рендерит,
            // в кадр попадает активная сцена проекта.
            temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            cam = CreateStudio(temp);

            for (int i = 0; i < paths.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Просмотр гуманоидов", paths[i], (float)i / paths.Count);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) continue;

                GameObject inst = null;
                try
                {
                    inst = BuildInstance(prefab, temp);
                    if (inst == null) continue;

                    ApplyTextured(inst, matCache);

                    var views = new List<Texture2D>(ViewAngles.Length);
                    for (int a = 0; a < ViewAngles.Length; a++)
                    {
                        // Поворот вокруг оси, проходящей через центр модели — силуэт не уезжает
                        inst.transform.rotation = Quaternion.Euler(0f, 180f + ViewAngles[a], 0f);
                        views.Add(Capture(cam));
                    }

                    var strip = Compose(views);
                    DrawNumber(strip, i + 1);

                    string name = Path.GetFileNameWithoutExtension(paths[i]);
                    string file = (i + 1).ToString("00") + "_" + name + ".png";
                    File.WriteAllBytes(OutRoot + "/" + file, strip.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(strip);

                    entries.Add(new Entry
                    {
                        Num = i + 1,
                        Name = name,
                        Group = GroupName(paths[i]),
                        AssetPath = paths[i],
                        File = file,
                    });
                }
                catch (Exception e)
                {
                    Debug.LogError("[HumanoidSheet] " + paths[i] + ": " + e);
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
            if (temp.IsValid()) EditorSceneManager.CloseScene(temp, true);
            foreach (var m in matCache.Values) if (m != null) UnityEngine.Object.DestroyImmediate(m);
        }

        WriteLegend(entries);
        WriteHtml(entries);

        AssetDatabase.Refresh();
        Debug.Log("[HumanoidSheet] Готово: " + entries.Count + " моделей x " + ViewAngles.Length +
                  " ракурса → " + OutRoot);
    }

    // Список FBX: Male → Female → Killers → Player, внутри группы по алфавиту
    static List<string> CollectModels()
    {
        var all = new List<string>();
        AddFbx(all, NpcRoot);
        AddFbx(all, PlayerRoot);

        // Character.obj в папке игрока — дубликат той же модели, его не берём
        return all
            .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .OrderBy(p => GroupRank(p))
            .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    static void AddFbx(List<string> target, string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            target.Add(AssetDatabase.GUIDToAssetPath(guid));
    }

    static int GroupRank(string path)
    {
        if (path.Contains("/Player/")) return 3;
        if (path.Contains("/Male/")) return 0;
        if (path.Contains("/Female/")) return 1;
        if (path.Contains("/Killers/")) return 2;
        return 4;
    }

    static string GroupName(string path)
    {
        if (path.Contains("/Player/")) return "Player";
        if (path.Contains("/Male/")) return "Male";
        if (path.Contains("/Female/")) return "Female";
        if (path.Contains("/Killers/")) return "Killers";
        return Path.GetFileName(Path.GetDirectoryName(path));
    }

    // ---------------------------------------------------------------- модель

    // Инстанс во временной сцене: рост приведён к общему, ноги на нуле, центрирован по X/Z
    static GameObject BuildInstance(GameObject prefab, Scene scene)
    {
        var inst = (GameObject)UnityEngine.Object.Instantiate(prefab);
        inst.hideFlags = HideFlags.DontSave;
        SceneManager.MoveGameObjectToScene(inst, scene);
        SetLayer(inst);

        // Модели паков смотрят в -Z (спиной к камере) — разворачиваем лицом.
        inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        var b = CalcBounds(inst);
        if (b.size.y < 0.0001f) { UnityEngine.Object.DestroyImmediate(inst); return null; }

        float k = TargetHeight / b.size.y;
        if (!Mathf.Approximately(k, 1f)) inst.transform.localScale *= k;

        b = CalcBounds(inst);
        inst.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);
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

    // Подмена материалов на URP/Lit с текстурой источника: FBX из паков часто висят
    // на Standard-шейдере и в URP горят розовым, а clay-рендер скрыл бы текстуру.
    static void ApplyTextured(GameObject root, Dictionary<Material, Material> cache)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            var src = renderers[i].sharedMaterials;
            var dst = new Material[src.Length];
            for (int m = 0; m < src.Length; m++) dst[m] = Convert(src[m], cache);
            renderers[i].sharedMaterials = dst;
        }
    }

    static Material Convert(Material src, Dictionary<Material, Material> cache)
    {
        if (src == null) return null;
        if (cache.TryGetValue(src, out var cached)) return cached;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = new Material(shader) { name = "Sheet_" + src.name, hideFlags = HideFlags.DontSave };

        Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : src.mainTexture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

        // Прозрачные/вырезные материалы (волосы, ткань) — включаем alpha clip, иначе будут чёрные плашки
        bool cutout = src.renderQueue >= 2400 || (src.HasProperty("_Mode") && src.GetFloat("_Mode") >= 1f);
        if (cutout && mat.HasProperty("_AlphaClip"))
        {
            mat.SetFloat("_AlphaClip", 1f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? Mathf.Max(0.01f, src.GetFloat("_Cutoff")) : 0.5f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }

        cache[src] = mat;
        return mat;
    }

    // ---------------------------------------------------------------- студия

    static Camera CreateStudio(Scene scene)
    {
        var camGo = new GameObject("SheetCamera");
        SceneManager.MoveGameObjectToScene(camGo, scene);

        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = TargetHeight * 0.6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Bg;
        cam.cullingMask = 1 << SheetLayer;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 60f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;
        camGo.transform.position = new Vector3(0f, TargetHeight * 0.5f, -8f);
        camGo.transform.rotation = Quaternion.identity;

        AddLight(scene, "SheetKey", new Color(1f, 0.97f, 0.93f), 1.35f, new Vector3(28f, 195f, 0f));
        AddLight(scene, "SheetFill", new Color(0.62f, 0.72f, 0.9f), 0.65f, new Vector3(12f, 130f, 0f));
        AddLight(scene, "SheetRim", new Color(0.8f, 0.85f, 1f), 0.5f, new Vector3(20f, 340f, 0f));
        return cam;
    }

    static void AddLight(Scene scene, string name, Color color, float intensity, Vector3 euler)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.layer = SheetLayer;
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        go.transform.rotation = Quaternion.Euler(euler);
    }

    // Весь инстанс (включая кости и меши) на служебный слой, чтобы камера студии
    // видела только модель, а не содержимое открытой сцены.
    static void SetLayer(GameObject root)
    {
        var stack = new Stack<Transform>();
        stack.Push(root.transform);
        while (stack.Count > 0)
        {
            var t = stack.Pop();
            t.gameObject.layer = SheetLayer;
            for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
        }
    }

    // Рендер камеры в текстуру (URP-путь, как в ModelAuditBaker)
    static Texture2D Capture(Camera cam)
    {
        var rt = new RenderTexture(CellSize, CellSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;

        var result = new Texture2D(CellSize, CellSize, TextureFormat.RGB24, false);
        try
        {
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            result.ReadPixels(new Rect(0f, 0f, CellSize, CellSize), 0, 0);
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

    // ---------------------------------------------------------------- нумерация и склейка

    // Рисует номер в левом верхнем углу (5x7 шрифт, чтобы не тянуть TMP/шрифты)
    static void DrawNumber(Texture2D tex, int number)
    {
        int scale = Mathf.Max(2, tex.height / 64);
        string s = number.ToString();
        int gw = 5, gh = 7, gap = 1, pad = 2 * scale;
        int plateW = (s.Length * gw + (s.Length - 1) * gap) * scale + pad * 2;
        int plateH = gh * scale + pad * 2;

        int w = tex.width;
        var px = tex.GetPixels32();
        var plate = new Color32(18, 18, 22, 255);
        var ink = new Color32(240, 240, 240, 255);

        for (int y = 0; y < plateH; y++)
        {
            int py = tex.height - 1 - y;
            if (py < 0) break;
            for (int x = 0; x < plateW && x < w; x++) px[py * w + x] = plate;
        }

        for (int c = 0; c < s.Length; c++)
        {
            int d = s[c] - '0';
            if (d < 0 || d > 9) continue;
            var rows = Digits[d];
            int ox = pad + c * (gw + gap) * scale;

            for (int gy = 0; gy < gh; gy++)
            {
                for (int gx = 0; gx < gw; gx++)
                {
                    if ((rows[gy] & (1 << (gw - 1 - gx))) == 0) continue;
                    for (int sy = 0; sy < scale; sy++)
                    {
                        int py = tex.height - 1 - (pad + gy * scale + sy);
                        if (py < 0) continue;
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int pxx = ox + gx * scale + sx;
                            if (pxx >= w) continue;
                            px[py * w + pxx] = ink;
                        }
                    }
                }
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
    }

    // Ракурсы в одну горизонтальную полосу: слева направо front → 3/4 → side → back
    static Texture2D Compose(List<Texture2D> views)
    {
        int w = CellSize * views.Count;
        int h = CellSize;

        var strip = new Texture2D(w, h, TextureFormat.RGB24, false);
        var px = new Color32[w * h];
        var bg = (Color32)Bg;
        for (int i = 0; i < px.Length; i++) px[i] = bg;

        for (int i = 0; i < views.Count; i++)
        {
            var t = views[i];
            if (t == null) continue;

            int ox = i * CellSize;
            var src = t.GetPixels32();
            for (int y = 0; y < h && y < t.height; y++)
            {
                int dst = y * w + ox;
                int s = y * t.width;
                for (int x = 0; x < CellSize && x < t.width; x++) px[dst + x] = src[s + x];
            }

            UnityEngine.Object.DestroyImmediate(t);
        }

        strip.SetPixels32(px);
        strip.Apply();
        return strip;
    }

    // ---------------------------------------------------------------- таблица и галерея

    static void WriteLegend(List<Entry> entries)
    {
        var csv = new StringBuilder("num;name;group;file;path\r\n");
        foreach (var e in entries)
            csv.AppendLine(string.Join(";", e.Num.ToString(), e.Name, e.Group, e.File, e.AssetPath));
        File.WriteAllText(LegendPath, csv.ToString(), new UTF8Encoding(true));
    }

    // HTML-галерея: все карточки на одной странице, без Unity и без больших PNG в чате
    static void WriteHtml(List<Entry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<title>Гуманоиды проекта</title><style>");
        sb.AppendLine("body{margin:0;padding:24px;background:#121215;color:#e8e8ec;font:14px/1.4 Segoe UI,Arial,sans-serif}");
        sb.AppendLine("h1{font-size:18px;font-weight:600;margin:0 0 4px}");
        sb.AppendLine(".sub{color:#8d8d99;margin-bottom:20px}");
        sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(520px,1fr));gap:16px}");
        sb.AppendLine(".card{background:#1a1a1f;border:1px solid #26262e;border-radius:8px;overflow:hidden}");
        sb.AppendLine(".card img{display:block;width:100%;height:auto}");
        sb.AppendLine(".cap{padding:8px 10px;display:flex;gap:8px;align-items:baseline}");
        sb.AppendLine(".num{color:#7f7f8c;font-variant-numeric:tabular-nums}");
        sb.AppendLine(".name{font-weight:600}");
        sb.AppendLine(".grp{margin-left:auto;color:#8d8d99;font-size:12px;text-transform:uppercase;letter-spacing:.5px}");
        sb.AppendLine("</style></head><body>");
        sb.AppendFormat("<h1>Гуманоиды проекта — {0} моделей</h1>\n", entries.Count);
        sb.AppendLine("<div class=\"sub\">Ракурсы слева направо: спереди · 3/4 · профиль · сзади. Рост приведён к общему.</div>");
        sb.AppendLine("<div class=\"grid\">");

        foreach (var e in entries)
        {
            sb.AppendFormat(
                "<div class=\"card\"><img src=\"{0}\" alt=\"{1}\" loading=\"lazy\">" +
                "<div class=\"cap\"><span class=\"num\">{2}</span><span class=\"name\">{1}</span>" +
                "<span class=\"grp\">{3}</span></div></div>\n",
                e.File, Escape(e.Name), e.Num, Escape(e.Group));
        }

        sb.AppendLine("</div></body></html>");
        File.WriteAllText(HtmlPath, sb.ToString(), new UTF8Encoding(false));
    }

    static string Escape(string s)
    {
        return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }
}
