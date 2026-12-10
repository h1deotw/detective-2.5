using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Материалы Imersa: FBX отдаёт пустые URP/Lit с именами M_BK_*,
// а текстуры лежат отдельно в Textures/Imersa. Здесь они сводятся вместе
// на NoirToon и переиспользуются как обычные .mat-ассеты.
public static class ImersaMaterialFactory
{
    const string TexRoot = "Assets/Models/PSX_Packs/Textures/Imersa";
    const string MatRoot = "Assets/Materials/Packs/Imersa";
    const string TemplatePath = "Assets/Materials/Packs/M_Pack_Concrete_Curb.mat";
    const string ImersaPath = "Assets/Models/PSX_Packs/Imersa/Small_Town_Free.fbx";

    static Dictionary<string, Texture2D> _textures;
    static Dictionary<string, Material> _materials;

    public static Dictionary<string, Material> Build()
    {
        if (_materials != null) return _materials;

        _materials = new Dictionary<string, Material>();
        _textures = new Dictionary<string, Texture2D>();

        foreach (string g in AssetDatabase.FindAssets("t:Texture2D", new[] { TexRoot }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string key = Path.GetFileNameWithoutExtension(p);
            // _N/_S — нормали и гладкость, их шейдер пока не использует.
            if (key.EndsWith("_N") || key.EndsWith("_S")) continue;
            if (!_textures.ContainsKey(key)) _textures[key] = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        Material template = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
        if (template == null)
        {
            Debug.LogWarning("[Street] нет шаблона материала " + TemplatePath);
            return _materials;
        }

        if (!AssetDatabase.IsValidFolder(MatRoot))
            AssetDatabase.CreateFolder("Assets/Materials/Packs", "Imersa");

        int created = 0;
        int tinted = 0;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ImersaPath))
        {
            if (!(o is Material src) || string.IsNullOrEmpty(src.name)) continue;

            string path = MatRoot + "/" + src.name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(template);
                m.name = src.name;
                ApplyLook(m, src.name);
                AssetDatabase.CreateAsset(m, path);
                created++;
            }
            if (ApplyRoofTint(m, src.name))
            {
                EditorUtility.SetDirty(m);
                tinted++;
            }
            _materials[src.name] = m;
        }

        if (created > 0 || tinted > 0)
        {
            AssetDatabase.SaveAssets();
            if (created > 0) Debug.Log("[Street] материалов Imersa создано: " + created);
        }
        return _materials;
    }

    static void ApplyLook(Material m, string matName)
    {
        if (!m.HasProperty("_BaseMap") || !m.HasProperty("_BaseColor")) return;

        Texture2D tex = FindTexture(matName);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
        }
        else
        {
            // Без текстуры — приглушённый цвет по имени, чтобы фасад не был белым.
            int h = 0;
            foreach (char c in matName) h = unchecked(h * 31 + c);
            float hue = Mathf.Abs(h % 100) / 100f;
            m.SetColor("_BaseColor", Color.HSVToRGB(hue, 0.16f, 0.5f));
        }
        if (m.HasProperty("_WorldUV")) m.SetFloat("_WorldUV", 0f);
    }

    // Красная металлочерепица ночью читалась «дневным» пятном: приглушаем базу
    // в тёмный холодный тон, а не правим общий материал пака.
    static bool ApplyRoofTint(Material m, string matName)
    {
        if (!m.HasProperty("_BaseColor")) return false;
        Color target;
        if (matName.Contains("RoofingMetalRed")) target = new Color(0.26f, 0.28f, 0.33f, 1f);
        else if (matName.Contains("ShingleBrown")) target = new Color(0.28f, 0.29f, 0.32f, 1f);
        else return false;
        if (m.GetColor("_BaseColor") == target) return false;
        m.SetColor("_BaseColor", target);
        return true;
    }

    static Texture2D FindTexture(string matName)
    {
        string key = matName;
        if (key.StartsWith("M_BK_")) key = key.Substring(5);
        else if (key.StartsWith("M_")) key = key.Substring(2);

        _textures.TryGetValue(key, out Texture2D tex);
        if (tex != null) return tex;

        // Служебные суффиксы вроде _Glow берут текстуру базовой детали.
        int cut = key.LastIndexOf('_');
        if (cut > 0) _textures.TryGetValue(key.Substring(0, cut), out tex);
        return tex;
    }

    // Подменяет материалы здания на наши, сохраняя порядок слотов.
    public static void Apply(GameObject go)
    {
        Dictionary<string, Material> mats = Build();
        if (mats.Count == 0) return;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                string n = slots[i].name;
                if (mats.TryGetValue(n, out Material rep)) slots[i] = rep;
            }
            r.sharedMaterials = slots;
        }
    }
}
