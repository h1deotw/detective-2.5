using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Редакторный инструмент для пресетов стиля.
//
// Собирает материалы нуар-шейдера из Assets/Materials/Noir и стили обводки из
// OutlineManager текущей сцены, после чего пишет/обновляет два ассета:
// Preset_Noir (снимок текущего одобренного вида) и Preset_None (стиль выключен).
// Меню в Tools/Visual/Style. Ручной выбор пресета в инспекторе не нужен.
public static class StylePresetTools
{
    private const string MaterialRoot = "Assets/Materials/Noir";
    private const string PresetRoot = "Assets/Scripts/Visual/Style/Presets";
    private const string NoirPresetPath = PresetRoot + "/Preset_Noir.asset";
    private const string NonePresetPath = PresetRoot + "/Preset_None.asset";
    private const string SilverPinesPresetPath = PresetRoot + "/Preset_SilverPines.asset";
    private const string NoirToonShader = "Noir/Core/NoirToon";
    // RAW-вид стиля None: обычный lit-шейдер URP вместо нуарного тута.
    private const string LitShader = "Universal Render Pipeline/Lit";
    // Глобальный Volume-профиль нуар-сцены (фаза 7: тонемап, контраст, холод).
    private const string NoirVolumePath = "Assets/Graphics/PostProcess/NoirPainterly.asset";
    // SilverPines: более холодная/контрастная ночная версия того же профиля.
    private const string SilverPinesVolumePath = "Assets/Graphics/PostProcess/SilverPines.asset";

    [MenuItem("Tools/Visual/Style/Capture Preset_Noir From Current")]
    public static void CaptureNoir()
    {
        List<Material> materials = CollectNoirMaterials();
        OutlineManager manager = FindManager();

        if (materials.Count == 0)
        {
            Debug.LogError("[StylePresetTools] не найдено материалов с шейдером " + NoirToonShader + " в " + MaterialRoot);
            return;
        }

        OutlineManager.OutlineStyle[] styles = manager != null ? manager.GetStyles() : null;
        bool screenOutline = manager == null || manager.ScreenOutline;

        StylePreset preset = LoadOrCreate(NoirPresetPath);
        preset.SetDisplayName("Noir");
        preset.Capture(materials.ToArray(), styles, screenOutline);

        // Свет/окружение: захватываем текущие источники сцены и глобальный
        // Volume-профиль, чтобы переключение пресета восстанавливало и свет.
        preset.CaptureLighting(CollectLights(), LoadVolumeProfile());

        EditorUtility.SetDirty(preset);
        AssetDatabase.SaveAssets();

        Debug.Log("[StylePresetTools] Preset_Noir обновлён: материалов " + materials.Count +
                  ", стилей обводки " + (styles != null ? styles.Length : 0) +
                  ", свет " + preset.LightCount +
                  ", окружение " + preset.HasEnvironment +
                  ", экранная обводка " + screenOutline, preset);
        Selection.activeObject = preset;
    }

    [MenuItem("Tools/Visual/Style/Capture Preset_SilverPines From Current")]
    public static void CaptureSilverPines()
    {
        List<Material> materials = CollectNoirMaterials();
        OutlineManager manager = FindManager();

        if (materials.Count == 0)
        {
            Debug.LogError("[StylePresetTools] не найдено материалов с шейдером " + NoirToonShader + " в " + MaterialRoot);
            return;
        }

        OutlineManager.OutlineStyle[] styles = manager != null ? manager.GetStyles() : null;
        bool screenOutline = manager == null || manager.ScreenOutline;

        StylePreset preset = LoadOrCreate(SilverPinesPresetPath);
        preset.SetDisplayName("SilverPines");
        preset.Capture(materials.ToArray(), styles, screenOutline);

        // Тот же нуарный свет/ambient, но Volume - холодный ночной профиль.
        preset.CaptureLighting(CollectLights(), LoadVolumeProfile(SilverPinesVolumePath));

        EditorUtility.SetDirty(preset);
        AssetDatabase.SaveAssets();

        Debug.Log("[StylePresetTools] Preset_SilverPines обновлён: материалов " + materials.Count +
                  ", свет " + preset.LightCount +
                  ", окружение " + preset.HasEnvironment, preset);
        Selection.activeObject = preset;
    }

    [MenuItem("Tools/Visual/Style/Capture Preset_None From Current")]
    public static void CaptureNone()
    {
        List<Material> materials = CollectNoirMaterials();
        OutlineManager manager = FindManager();

        if (materials.Count == 0)
        {
            Debug.LogError("[StylePresetTools] не найдено материалов с шейдером " + NoirToonShader + " в " + MaterialRoot);
            return;
        }

        OutlineManager.OutlineStyle[] styles = manager != null ? manager.GetStyles() : null;

        StylePreset preset = LoadOrCreate(NonePresetPath);
        preset.SetDisplayName("None");
        preset.Capture(materials.ToArray(), styles, false);

        // Стиль выключен: материалы возвращаем на RAW-шейдер URP/Lit -
        // это даёт плавный свет и обычную палитру без нуарных ступеней.
        preset.SetShaderForAll(LitShader);
        preset.SetAllFloat("_ScreentoneOn", 0f);
        preset.SetAllFloat("_PaperOn", 0f);
        preset.SetAllFloat("_ToneStrength", 0f);
        preset.SetAllFloat("_ToneInkMax", 0f);
        preset.SetAllFloat("_InkStrength", 0f);
        preset.SetAllFloat("_Jitter", 0f);
        preset.SetAllFloat("_PulseAmount", 0f);
        preset.SetAllFloat("_CutoutInk", 0f);
        preset.SetAllFloat("_OutlineOn", 0f);
        preset.SetAllFloat("_OutlineOff", 1f);
        preset.SetOutlineWidths(0f, 0f);
        preset.SetScreenOutline(false);
        // Стиль выключен: свет/окружение тоже не трогаем (RAW-вид - это материалы,
        // а не смена времени суток).
        preset.ClearLighting();

        EditorUtility.SetDirty(preset);
        AssetDatabase.SaveAssets();

        Debug.Log("[StylePresetTools] Preset_None обновлён: материалов " + materials.Count, preset);
        Selection.activeObject = preset;
    }

    [MenuItem("Tools/Visual/Style/Open Presets Folder")]
    public static void OpenFolder()
    {
        Object folder = AssetDatabase.LoadAssetAtPath<Object>(PresetRoot);
        if (folder != null)
        {
            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }
    }

    private static List<Material> CollectNoirMaterials()
    {
        var result = new List<Material>();
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && material.shader != null && material.shader.name == NoirToonShader)
            {
                result.Add(material);
            }
        }

        return result;
    }

    private static OutlineManager FindManager()
    {
        OutlineManager[] managers = Object.FindObjectsByType<OutlineManager>(FindObjectsSortMode.None);
        return managers.Length > 0 ? managers[0] : null;
    }

    // Свет сцены для снимка пресета: оба направленных источника (key + fill).
    // Ищем по типу, но только в активной сцене - иначе захватим свет чужой сцены.
    private static Light[] CollectLights()
    {
        Scene active = SceneManager.GetActiveScene();
        var result = new List<Light>();
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].gameObject.scene == active && lights[i].type == LightType.Directional)
            {
                result.Add(lights[i]);
            }
        }

        return result.ToArray();
    }

    private static UnityEngine.Rendering.VolumeProfile LoadVolumeProfile()
    {
        return LoadVolumeProfile(NoirVolumePath);
    }

    private static UnityEngine.Rendering.VolumeProfile LoadVolumeProfile(string path)
    {
        return AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
    }

    private static StylePreset LoadOrCreate(string path)
    {
        StylePreset preset = AssetDatabase.LoadAssetAtPath<StylePreset>(path);
        if (preset != null)
        {
            return preset;
        }

        EnsureFolder();
        preset = ScriptableObject.CreateInstance<StylePreset>();
        AssetDatabase.CreateAsset(preset, path);
        return preset;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(PresetRoot))
        {
            AssetDatabase.CreateFolder("Assets/Scripts/Visual/Style", "Presets");
        }
    }
}
