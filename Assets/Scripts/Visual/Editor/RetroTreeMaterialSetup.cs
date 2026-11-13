using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Подключение текстур к деревьям Retro Tree Pack и перевод листвы в cutout.
//
// В FBX-импорте материалы пустые: текстуры лежат отдельными PNG в Textures/Low Res.
// Скрипт создаёт исходные URP-материалы (ствол - opaque, листва - cutout с
// двусторонним рендером), подставляет их в экземпляры деревьев активной сцены
// и дополнительно просит импортёр PNG учитывать альфу. Дальше эти материалы
// переводит в нуар NoirTexturedMaterialConverter.
public static class RetroTreeMaterialSetup
{
    private const string PackRoot = "Assets/Models/Props/Nature/Retro Tree Pack v1.0/Retro Tree Pack/";
    private const string ModelRoot = PackRoot + "Models/Low Res/other-formats/FBX/";
    private const string TextureRoot = PackRoot + "Textures/Low Res/";
    private const string MaterialRoot = "Assets/Materials/Nature/RetroTrees";
    private const string LitShader = "Universal Render Pipeline/Lit";

    [MenuItem("Tools/Visual/Style/Setup Retro Trees")]
    public static void SetupActiveScene()
    {
        Shader lit = Shader.Find(LitShader);
        if (lit == null)
        {
            Debug.LogError("[RetroTreeMaterialSetup] нет шейдера " + LitShader);
            return;
        }

        EnsureFolder();

        Scene scene = SceneManager.GetActiveScene();
        var cache = new Dictionary<string, Material>();
        int renderers = 0;

        Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r.gameObject.scene != scene)
            {
                continue;
            }

            if (FindTreeModelPath(r) == null)
            {
                continue;
            }

            Material[] slots = r.sharedMaterials;
            bool touched = false;
            for (int s = 0; s < slots.Length; s++)
            {
                Material source = slots[s];
                if (source == null)
                {
                    continue;
                }

                // Лесной слот определяется по совпадению имени материала с моделью.
                bool isLeaf = source.name.StartsWith("tree_rt_") || source.name.StartsWith("dead_tree_rt_") ||
                              source.name.StartsWith("small_tree_rt_");

                Material built = GetOrCreate(cache, lit, source.name, isLeaf);
                if (built != null)
                {
                    slots[s] = built;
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
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[RetroTreeMaterialSetup] сцена " + scene.name + ": материалов " + cache.Count +
                  ", рендереров " + renderers);
    }

    // Путь исходного FBX для рендерера-префаба дерева. Прочие объекты сцены пропускаем.
    private static string FindTreeModelPath(Renderer r)
    {
        GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
        if (root == null)
        {
            return null;
        }

        string path = ModelRoot + root.name + ".fbx";
        return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null ? path : null;
    }

    private static Material GetOrCreate(Dictionary<string, Material> cache, Shader lit, string sourceName, bool isLeaf)
    {
        Material cached;
        if (cache.TryGetValue(sourceName, out cached))
        {
            return cached;
        }

        string texturePath = TextureRoot + sourceName + ".png";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            Debug.LogWarning("[RetroTreeMaterialSetup] нет текстуры " + texturePath);
            return null;
        }

        EnsureAlpha(texturePath);

        string assetPath = MaterialRoot + "/M_Tree_" + sourceName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(lit);
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        mat.shader = lit;
        mat.SetTexture("_BaseMap", texture);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Cull", isLeaf ? 0f : 2f);
        mat.SetFloat("_AlphaClip", isLeaf ? 1f : 0f);

        if (isLeaf)
        {
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cutoff", 0.5f);
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = 2450;
        }
        else
        {
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;
        }

        EditorUtility.SetDirty(mat);
        cache.Add(sourceName, mat);
        return mat;
    }

    // PNG из пака хранят форму листа в альфе; без alphaIsTransparency импортёр
    // выкидывает альфу и листва превращается в прямоугольники.
    private static void EnsureAlpha(string texturePath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        if (importer.alphaIsTransparency && importer.mipmapEnabled)
        {
            return;
        }

        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Nature"))
        {
            AssetDatabase.CreateFolder("Assets/Materials", "Nature");
        }

        if (!AssetDatabase.IsValidFolder(MaterialRoot))
        {
            AssetDatabase.CreateFolder("Assets/Materials/Nature", "RetroTrees");
        }
    }
}
