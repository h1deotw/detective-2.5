// Приводит материалы импортированных FBX к URP Lit с правильными текстурами.
// Нужен для моделей, у которых внутри FBX лежат материалы без текстуры или с чужим шейдером.
using UnityEditor;
using UnityEngine;

public static class ItemMaterialSetup
{
    const string LitShader = "Universal Render Pipeline/Lit";

    [MenuItem("Tools/Inventory/Fix Item Model Materials")]
    public static void FixMenu()
    {
        Debug.Log(FixAll());
    }

    // Пересобирает материалы всех проблемных предметов и переимпортирует их FBX.
    public static string FixAll()
    {
        System.Text.StringBuilder log = new System.Text.StringBuilder("ItemMaterialSetup:\n");

        // Револьвер: один встроенный материал на шесть кусков модели, атлас ствола лежит рядом.
        Remap("Assets/Models/Weapons/psx-revolver/source/Low Poly Revolver Practice.fbx",
              new[] { "Material" },
              new[]
              {
                  EnsureMat("Assets/Models/Weapons/psx-revolver/Materials/M_Revolver.mat",
                            "Assets/Models/Weapons/psx-revolver/textures/Revolver_Texture.png"),
              },
              log);

        // Кухонный нож: встроенный материал без текстуры (белый клинок) — подменяем на атлас.
        Remap("Assets/Models/Weapons/psx-kitchen-knife/source/Kitchen Knife/Kitchen Knife.fbx",
              new[] { "Kitchen_Knife" },
              new[]
              {
                  EnsureMat("Assets/Models/Weapons/psx-kitchen-knife/Materials/M_KitchenKnife.mat",
                            "Assets/Models/Weapons/psx-kitchen-knife/textures/KitchenKnife.png"),
              },
              log);

        // Нож Майерса: встроенный материал на шейдере 3dsMax, в URP он не рендерится.
        Remap("Assets/Models/Weapons/ps1-michael-myers-knife/source/ps1-meyers-knife-a.fbx",
              new[] { "Material #26" },
              new[]
              {
                  EnsureMat("Assets/Models/Weapons/ps1-michael-myers-knife/Materials/M_MeyersKnife.mat",
                            "Assets/Models/Weapons/ps1-michael-myers-knife/textures/ps1-meyers-knife-tex.png"),
              },
              log);

        // Газета: два листа — окровавленный и чистый, у обоих материалов текстур не было.
        Remap("Assets/Models/Props/Clutter/psx-style-newspaper/source/Newspaper.fbx",
              new[] { "Blood", "Material.001" },
              new[]
              {
                  EnsureMat("Assets/Models/Props/Clutter/psx-style-newspaper/Materials/M_NewspaperBlood.mat",
                            "Assets/Models/Props/Clutter/psx-style-newspaper/textures/Newspaper 1 - Copy.png"),
                  EnsureMat("Assets/Models/Props/Clutter/psx-style-newspaper/Materials/M_Newspaper.mat",
                            "Assets/Models/Props/Clutter/psx-style-newspaper/textures/Newspaper 1.jpeg"),
              },
              log);

        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // Перевешивает материалы FBX на внешние ассеты и переимпортирует модель.
    static void Remap(string fbxPath, string[] materialNames, Material[] targets, System.Text.StringBuilder log)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            log.AppendLine("  НЕТ ИМПОРТЁРА: " + fbxPath);
            return;
        }

        for (int i = 0; i < materialNames.Length; i++)
        {
            if (i >= targets.Length || targets[i] == null) continue;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), materialNames[i]), targets[i]);
            log.AppendLine("  " + materialNames[i] + " -> " + AssetDatabase.GetAssetPath(targets[i]));
        }

        importer.SaveAndReimport();
        log.AppendLine("  переимпорт: " + fbxPath);
    }

    // Берёт готовый материал или создаёт URP Lit с текстурой по указанному пути.
    static Material EnsureMat(string matPath, string texturePath)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (tex == null) return null;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            EnsureFolder(matPath);
            mat = new Material(Shader.Find(LitShader));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = Shader.Find(LitShader);
        }

        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Создаёт отсутствующие папки для ассета.
    static void EnsureFolder(string assetPath)
    {
        string dir = System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(dir)) return;

        string[] parts = dir.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
