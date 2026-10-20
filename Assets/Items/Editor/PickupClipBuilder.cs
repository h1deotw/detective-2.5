using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// Готовит клип подбора для аниматора игрока: Mixamo-клип (кости mixamorig:*) переименовывается
// под скелет psx-рига игрока (pelvis/spine_01/clavicle_l/...) и сохраняется отдельным .anim
// в Resources. Исходный FBX и контроллер игрока не трогаются.
// Запуск: Assets > Items > Build Pickup Clip. Повторный запуск перезаписывает клип.
public static class PickupClipBuilder
{
    private const string SourceFbx = "Assets/Anim/Lifting.fbx";
    private const string OutputClip = "Assets/Resources/Items/Pickup_Lifting.anim";

    // Костная база модели игрока до веток рук/ног/шеи.
    private const string RigRoot = "Armature/root/pelvis";
    private const string Spine1 = RigRoot + "/spine_01";
    private const string Spine2 = Spine1 + "/spine_02";
    private const string Spine3 = Spine2 + "/spine_03";

    // Обрезаем хвост «осмотра предмета»: подбор укладывается примерно в первые 2 секунды,
    // дальше анимация стоит на месте и держит позу (в исходнике ~3 с лишнего).
    private const float TrimStart = 0f;
    private const float TrimEnd = 2f;

    // Соответствие Mixamo-костей скелету psx-рига.
    private static readonly Dictionary<string, string> BoneMap = new Dictionary<string, string>
    {
        { "Hips", RigRoot },
        { "Spine", Spine1 },
        { "Spine1", Spine2 },
        { "Spine2", Spine3 },
        { "Neck", Spine3 + "/neck_01" },
        { "Head", Spine3 + "/neck_01/Head" },

        { "LeftUpLeg", RigRoot + "/thigh_l" },
        { "LeftLeg", RigRoot + "/thigh_l/calf_l" },
        { "LeftFoot", RigRoot + "/thigh_l/calf_l/foot_l" },
        { "LeftToeBase", RigRoot + "/thigh_l/calf_l/foot_l/ball_l" },
        { "RightUpLeg", RigRoot + "/thigh_r" },
        { "RightLeg", RigRoot + "/thigh_r/calf_r" },
        { "RightFoot", RigRoot + "/thigh_r/calf_r/foot_r" },
        { "RightToeBase", RigRoot + "/thigh_r/calf_r/foot_r/ball_r" },

        { "LeftShoulder", Spine3 + "/clavicle_l" },
        { "LeftArm", Spine3 + "/clavicle_l/upperarm_l" },
        { "LeftForeArm", Spine3 + "/clavicle_l/upperarm_l/lowerarm_l" },
        { "LeftHand", Spine3 + "/clavicle_l/upperarm_l/lowerarm_l/hand_l" },
        { "RightShoulder", Spine3 + "/clavicle_r" },
        { "RightArm", Spine3 + "/clavicle_r/upperarm_r" },
        { "RightForeArm", Spine3 + "/clavicle_r/upperarm_r/lowerarm_r" },
        { "RightHand", Spine3 + "/clavicle_r/upperarm_r/lowerarm_r/hand_r" },
    };

    // Пальцы: Mixamo <Finger><1..3> -> psx <finger>_0<1..3>_<side>.
    private static readonly string[] Fingers = { "Index", "Middle", "Pinky", "Ring", "Thumb" };
    private static readonly string[] Sides = { "Left", "Right" };

    [MenuItem("Assets/Items/Build Pickup Clip")]
    public static void Build()
    {
        AnimationClip source = LoadClip(SourceFbx);
        if (source == null)
        {
            Debug.LogError($"[PickupClip] Не найден клип в {SourceFbx}.");
            return;
        }

        var map = BuildFullMap();
        var renamed = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(OutputClip) };

        int copied = 0, skipped = 0;
        var bindings = AnimationUtility.GetCurveBindings(source);
        foreach (var binding in bindings)
        {
            string newPath = RemapPath(binding.path, map);
            if (newPath == null) { skipped++; continue; }

            var curve = AnimationUtility.GetEditorCurve(source, binding);
            if (curve == null) { skipped++; continue; }

            // Подрезаем кривую под окно подбора.
            var trimmed = TrimCurve(curve, TrimStart, TrimEnd);
            var newBinding = new EditorCurveBinding
            {
                path = newPath,
                type = binding.type,
                propertyName = binding.propertyName,
            };
            AnimationUtility.SetEditorCurve(renamed, newBinding, trimmed);
            copied++;
        }

        renamed.frameRate = source.frameRate;

        EnsureFolder("Assets/Resources/Items");
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputClip) != null)
            AssetDatabase.DeleteAsset(OutputClip);

        AssetDatabase.CreateAsset(renamed, OutputClip);
        AssetDatabase.SaveAssets();

        Debug.Log($"[PickupClip] Готово: {OutputClip} — кривых {copied}, пропущено {skipped}, " +
                  $"длина {renamed.length:0.00} с (обрезано {TrimStart}–{TrimEnd} с).");
    }

    private static AnimationClip LoadClip(string path)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (var a in assets)
            if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        return null;
    }

    private static Dictionary<string, string> BuildFullMap()
    {
        var map = new Dictionary<string, string>(BoneMap);
        foreach (string side in Sides)
        {
            string sfx = side == "Left" ? "l" : "r";
            foreach (string finger in Fingers)
            {
                string mixFinger = finger == "Index" || finger == "Middle" || finger == "Pinky" || finger == "Ring"
                    ? finger.ToLowerInvariant()
                    : "thumb";
                string hand = Spine3 + $"/clavicle_{sfx}/upperarm_{sfx}/lowerarm_{sfx}/hand_{sfx}";
                string parent = hand;
                for (int seg = 1; seg <= 3; seg++)
                {
                    string bone = $"{mixFinger}_0{seg}_{sfx}";
                    parent = parent + "/" + bone;
                    map[$"{side}Hand{finger}{seg}"] = parent;
                }
            }
        }
        return map;
    }

    // Переводит путь Mixamo (mixamorig:Hips/mixamorig:Spine/...) в путь psx-рига, либо null.
    private static string RemapPath(string mixamoPath, Dictionary<string, string> map)
    {
        string[] segments = mixamoPath.Split('/');
        string remapped = null;
        foreach (string segment in segments)
        {
            string bone = segment;
            const string prefix = "mixamorig:";
            if (bone.StartsWith(prefix)) bone = bone.Substring(prefix.Length);

            if (!map.TryGetValue(bone, out string rigPath)) return null;
            remapped = rigPath;
        }
        return remapped;
    }

    // Оставляет только ключи в окне [start, end]; крайние точки интерполируются.
    private static AnimationCurve TrimCurve(AnimationCurve curve, float start, float end)
    {
        if (curve.length == 0) return curve;

        var keys = new List<Keyframe>();
        float valueAtStart = curve.Evaluate(start);

        if (start <= curve.keys[0].time)
            keys.Add(new Keyframe(start, valueAtStart, 0f, 0f));
        else
            keys.Add(new Keyframe(start, valueAtStart, curve.Evaluate(start + 0.001f) - valueAtStart, 0f));

        foreach (var key in curve.keys)
            if (key.time > start && key.time < end)
                keys.Add(key);

        float valueAtEnd = curve.Evaluate(end);
        keys.Add(new Keyframe(end, valueAtEnd, 0f, curve.Evaluate(end - 0.001f) - valueAtEnd));

        return new AnimationCurve(keys.ToArray());
    }

    // Записывает клип как YAML-ассет .anim (без AssetDatabase.CreateAsset).
    private static void EnsureFolder(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
        {
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(folder);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
