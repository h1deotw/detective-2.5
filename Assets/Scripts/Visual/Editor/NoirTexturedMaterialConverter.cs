using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Конвертер текстурных PSX-материалов в нуарный шейдер.
//
// Задача: не потерять текстуру PSX-модели, но получить три-тоновый нуар и обводку.
// Работает по активной сцене: каждый материал рендерера, который ещё не на
// Noir/Core/NoirToon, получает свою копию ассетом в Assets/Materials/Noir/Generated/Textured
// и подставляется в рендереры. Один исходный материал = один новый ассет.
//
// Базовый шаблон - M_NoirToon_Environment: из него копируются все стилевые
// параметры (тон, обводка, шаги анимации), поэтому сцена показывает тот же
// одобренный нуар, что и основная. BaseMap/BaseColor/BaseMap_ST берутся
// из исходного материала, то есть текстура остаётся родной.
//
// Emissive-поверхности (вывески, лампы) переводятся в _Unlit: знак светится
// сам, не завися от ночного ключевого света.
public static class NoirTexturedMaterialConverter
{
    private const string NoirToonShader = "Noir/Core/NoirToon";
    private const string TemplatePath = "Assets/Materials/Noir/M_NoirToon_Environment.mat";
    private const string GeneratedRoot = "Assets/Materials/Noir/Generated";
    private const string OutputRoot = GeneratedRoot + "/Textured";

    [MenuItem("Tools/Visual/Style/Convert Textured Materials To Noir")]
    public static void ConvertActiveScene()
    {
        Material template = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
        Shader noirShader = Shader.Find(NoirToonShader);
        if (template == null || noirShader == null)
        {
            Debug.LogError("[NoirTexturedMaterialConverter] нет шаблона " + TemplatePath + " или шейдера " + NoirToonShader);
            return;
        }

        EnsureFolder();

        Scene scene = SceneManager.GetActiveScene();
        var done = new Dictionary<Material, Material>();
        var created = new List<string>();
        int renderers = 0;

        Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r.gameObject.scene != scene)
            {
                continue;
            }

            // Рендерер может иметь несколько слотов материалов (ствол + листва у
            // деревьев), поэтому обходим все, а не только первый.
            Material[] slots = r.sharedMaterials;
            bool touched = false;
            for (int s = 0; s < slots.Length; s++)
            {
                Material source = slots[s];
                if (source == null || (source.shader != null && source.shader.name == NoirToonShader))
                {
                    continue;
                }

                Material target;
                if (!done.TryGetValue(source, out target))
                {
                    target = CreateFromTemplate(template, noirShader, source);
                    done.Add(source, target);
                    created.Add(source.name + " -> " + target.name);
                }

                if (target != null)
                {
                    slots[s] = target;
                    touched = true;
                }
            }

            if (touched)
            {
                r.sharedMaterials = slots;
                renderers++;
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[NoirTexturedMaterialConverter] сцена " + scene.name +
                  ": материалов " + done.Count + ", рендереров " + renderers + "\n" +
                  string.Join("\n", created.ToArray()));
    }

    // Один новый ассет на исходный материал. Повторный запуск переиспользует
    // уже созданный файл и переточивает его под текущий источник.
    private static Material CreateFromTemplate(Material template, Shader noirShader, Material source)
    {
        string assetPath = OutputRoot + "/M_NoirToon_Tex_" + Sanitize(source.name) + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(template);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            // Копия шаблона поверх существующего ассета: сброс стилевых значений
            // к эталону, не создавая дубликат ассета.
            mat.CopyPropertiesFromMaterial(template);
        }

        mat.shader = noirShader;

        if (source.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            mat.SetVector("_BaseMap_ST", source.GetVector("_BaseMap_ST"));
        }
        else if (source.HasProperty("_MainTex"))
        {
            mat.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
        }

        if (source.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        }
        else if (source.HasProperty("_Color"))
        {
            mat.SetColor("_BaseColor", source.GetColor("_Color"));
        }

        // Cutout-логика переносится с исходника: у PSX-растительности и сеток
        // прозрачность живёт в альфе текстуры, и без clip она превращается в квадрат.
        bool cutout = false;
        for (int i = 0; i < source.shaderKeywords.Length; i++)
        {
            if (source.shaderKeywords[i] == "_ALPHATEST_ON")
            {
                cutout = true;
                break;
            }
        }

        if (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f)
        {
            cutout = true;
        }

        mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        if (cutout)
        {
            float cutoff = source.HasProperty("_Cutoff") ? source.GetFloat("_Cutoff") : 0.5f;
            mat.SetFloat("_Cutoff", cutoff > 0f ? cutoff : 0.5f);
            mat.renderQueue = 2450;
        }
        else
        {
            mat.renderQueue = -1;
        }

        // Вывески и лампы в исходнике эмиссивные. В NoirToon-эмиссии нет, поэтому
        // переводим их в unlit: они сами источник света по картинке и не гаснут
        // в ночной тени.
        bool emissive = false;
        for (int i = 0; i < source.shaderKeywords.Length; i++)
        {
            if (source.shaderKeywords[i] == "_EMISSION")
            {
                emissive = true;
                break;
            }
        }

        mat.SetFloat("_Unlit", emissive ? 1f : 0f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(GeneratedRoot))
        {
            AssetDatabase.CreateFolder("Assets/Materials/Noir", "Generated");
        }

        if (!AssetDatabase.IsValidFolder(OutputRoot))
        {
            AssetDatabase.CreateFolder(GeneratedRoot, "Textured");
        }
    }

    // Имя ассета из имени материала: точки/пробелы в именах PSX-материалов
    // ("6twelve.001") ломают пути и поиск по имени.
    private static string Sanitize(string value)
    {
        char[] chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
            {
                chars[i] = '_';
            }
        }

        return new string(chars);
    }
}
