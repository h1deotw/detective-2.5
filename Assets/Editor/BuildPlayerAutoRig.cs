using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Завершениецель AutoRig-игрока:
//  2. Импорт 3 Mixamo-клипов (Idle/Walk/Run) как Humanoid (ретаргет on-колёк никакой
//     кривизны не вносит — работает через мышечное пространство аватара).
//  3. Сборка Humanoid-аватара из скелета, созданного AutoRig прямо в сцене,
//     назначение его на Animator, создание AnimatorController (Idle/Walk/Run + Speed),
//     чистка мусора и сохранение сцены.
public static class BuildPlayerAutoRig
{
    const string SceneName      = "SampleScene";
    const string PlayerName     = "Player";
    const string IdleFbxPath    = "Assets/Anim/Player Anim/Idle.fbx";
    const string WalkFbxPath    = "Assets/Anim/Player Anim/Walking (3).fbx";
    const string RunFbxPath     = "Assets/Anim/Player Anim/Slow Run (2).fbx";
    const string AvatarPath     = "Assets/Animators/PlayerAutoRigAvatar.asset";
    const string ControllerPath = "Assets/Animators/PlayerAutoRig.controller";
    const string HipsName       = "mixamorig:Hips";

    [MenuItem("Tools/Detective/2. Import Mixamo Clips as Humanoid")]
    public static void MenuImportHumanoid()
    {
        try
        {
            ImportHumanoid(IdleFbxPath);
            ImportHumanoid(WalkFbxPath);
            ImportHumanoid(RunFbxPath);
            Debug.LogWarning("[BuildPlayerAutoRig] 2/3 клипов импортированы как Humanoid.");
        }
        catch (Exception e)
        {
            Debug.LogError("[BuildPlayerAutoRig] ОШИБКА импорта Humanoid: " + e);
        }
    }

    [MenuItem("Tools/Detective/3. Build AutoRig Avatar + Animator")]
    public static void MenuBuild()
    {
        try
        {
            Build();
        }
        catch (Exception e)
        {
            Debug.LogError("[BuildPlayerAutoRig] ОШИБКА сборки: " + e);
        }
    }

    static void ImportHumanoid(string modelPath)
    {
        var imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (imp == null) throw new Exception("Нет ModelImporter: " + modelPath);

        if (imp.animationType != ModelImporterAnimationType.Human)
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.SaveAndReimport();
        }
        else
        {
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        }

        // Включить Loop Time у клипов (для циклов Idle/Walk/Run).
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>())
        {
            if (clip.name.Contains("__")) continue;
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            if (!s.loopTime)
            {
                s.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, s);
            }
        }
    }

    static AnimatorController EnsureController()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var sm = controller.layers[0].stateMachine;
        var idle = sm.AddState("Idle");
        idle.motion = LoadClip(IdleFbxPath);
        var walk = sm.AddState("Walk");
        walk.motion = LoadClip(WalkFbxPath);
        var run = sm.AddState("Run");
        run.motion = LoadClip(RunFbxPath);
        sm.defaultState = idle;

        AddTransition(idle, walk, 0.1f, true);
        AddTransition(walk, run, 0.7f, true);
        AddTransition(run, walk, 0.7f, false);
        AddTransition(walk, idle, 0.1f, false);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static void AddTransition(AnimatorState from, AnimatorState to, float threshold, bool greater)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.15f;
        t.AddCondition(greater ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, threshold, "Speed");
    }

    static AnimationClip LoadClip(string modelPath)
    {
        AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.Contains("__"))
            .ToArray();
        if (clips.Length == 0) throw new Exception("Клипы не найдены в: " + modelPath);
        return clips[0];
    }

    static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene == null || scene.name != SceneName)
            throw new Exception("Активная сцена не '" + SceneName + "'.");

        var player = GameObject.Find(PlayerName);
        if (player == null) throw new Exception("Игрок '" + PlayerName + "' не найден в сцене.");
        var hips = FindInScene(player, HipsName);
        if (hips == null) throw new Exception("Кость '" + HipsName + "' не найдена под игроком.");

        var avatarRoot = hips.parent != null ? hips.parent.gameObject : hips.gameObject;

        // --- 1. Аватар из скелета AutoRig ---
        var human = BuildHumanBones(avatarRoot.transform);
        if (human == null || human.Length == 0) throw new Exception("Не удалось составить маппинг костей.");
        var skeleton = BuildSkeleton(avatarRoot.transform);

        var desc = new HumanDescription();
        desc.human = human;
        desc.skeleton = skeleton;
        desc.armStretch = 0.05f;
        desc.legStretch = 0.05f;
        desc.upperArmTwist = 0.5f;
        desc.lowerArmTwist = 0.5f;
        desc.upperLegTwist = 0.5f;
        desc.lowerLegTwist = 0.5f;

        var avatar = AvatarBuilder.BuildHumanAvatar(avatarRoot, desc);
        if (avatar == null) throw new Exception("AvatarBuilder вернул null (проверь маппинг и целостность скелета).");
        if (AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath) != null)
            AssetDatabase.DeleteAsset(AvatarPath);
        AssetDatabase.CreateAsset(avatar, AvatarPath);
        AssetDatabase.SaveAssets();

        var anim = avatarRoot.GetComponent<Animator>();
        if (anim == null) anim = avatarRoot.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = EnsureController();
        anim.applyRootMotion = false;

        // --- 2. Мусор ---
        var strays = scene.GetRootGameObjects()
            .Where(g => g.name == "Player_ForAutoRig" || string.IsNullOrEmpty(g.name.Trim()))
            .ToArray();
        foreach (var s in strays)
        {
            Debug.LogWarning("[BuildPlayerAutoRig] удаляю мусор '" + s.name + "'");
            UnityEngine.Object.DestroyImmediate(s);
        }

        // --- 3. Камера ---
        var cam = UnityEngine.Object.FindObjectOfType<ThirdPersonCamera>();
        if (cam != null) cam.target = player.transform;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.LogWarning("[BuildPlayerAutoRig] ГОТОВО: аватар=" + AvatarPath
            + " controller=" + ControllerPath
            + " humanBone=" + human.Length
            + " skeleton=" + skeleton.Length
            + " anim=" + (anim != null));
    }

    static Transform FindInScene(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // mixamorig-имена -> стандартные имена Unity HumanBodyBones.
    static readonly Dictionary<string, string> Mapping = new Dictionary<string, string>
    {
        { "mixamorig:Hips", "Hips" },
        { "mixamorig:Spine", "Spine" },
        { "mixamorig:Spine1", "Chest" },
        { "mixamorig:Spine2", "UpperChest" },
        { "mixamorig:Neck", "Neck" },
        { "mixamorig:Head", "Head" },

        { "mixamorig:LeftShoulder", "LeftShoulder" },
        { "mixamorig:LeftArm", "LeftUpperArm" },
        { "mixamorig:LeftForeArm", "LeftLowerArm" },
        { "mixamorig:LeftHand", "LeftHand" },
        { "mixamorig:RightShoulder", "RightShoulder" },
        { "mixamorig:RightArm", "RightUpperArm" },
        { "mixamorig:RightForeArm", "RightLowerArm" },
        { "mixamorig:RightHand", "RightHand" },

        { "mixamorig:LeftUpLeg", "LeftUpperLeg" },
        { "mixamorig:LeftLeg", "LeftLowerLeg" },
        { "mixamorig:LeftFoot", "LeftFoot" },
        { "mixamorig:LeftToeBase", "LeftToes" },
        { "mixamorig:RightUpLeg", "RightUpperLeg" },
        { "mixamorig:RightLeg", "RightLowerLeg" },
        { "mixamorig:RightFoot", "RightFoot" },
        { "mixamorig:RightToeBase", "RightToes" },

        { "mixamorig:LeftHandThumb1", "Left Thumb Proximal" },
        { "mixamorig:LeftHandThumb2", "Left Thumb Intermediate" },
        { "mixamorig:LeftHandThumb3", "Left Thumb Distal" },
        { "mixamorig:LeftHandIndex1", "Left Index Proximal" },
        { "mixamorig:LeftHandIndex2", "Left Index Intermediate" },
        { "mixamorig:LeftHandIndex3", "Left Index Distal" },
        { "mixamorig:RightHandThumb1", "Right Thumb Proximal" },
        { "mixamorig:RightHandThumb2", "Right Thumb Intermediate" },
        { "mixamorig:RightHandThumb3", "Right Thumb Distal" },
        { "mixamorig:RightHandIndex1", "Right Index Proximal" },
        { "mixamorig:RightHandIndex2", "Right Index Intermediate" },
        { "mixamorig:RightHandIndex3", "Right Index Distal" },
    };

    static HumanBone[] BuildHumanBones(Transform root)
    {
        var bones = new HashSet<Transform>();
        AppendAll(root, bones);

        var list = new List<HumanBone>();
        foreach (var t in bones)
        {
            string humanName;
            if (!Mapping.TryGetValue(t.name, out humanName)) continue;
            var hb = new HumanBone();
            hb.boneName = t.name;
            hb.humanName = humanName;
            list.Add(hb);
        }
        return list.ToArray();
    }

    static void AppendAll(Transform t, HashSet<Transform> set)
    {
        set.Add(t);
        for (int i = 0; i < t.childCount; i++)
            AppendAll(t.GetChild(i), set);
    }

    static SkeletonBone[] BuildSkeleton(Transform root)
    {
        var list = new List<SkeletonBone>();
        AppendSkeleton(root, list);
        return list.ToArray();
    }

    static void AppendSkeleton(Transform t, List<SkeletonBone> list)
    {
        var b = new SkeletonBone();
        b.name = t.name;
        b.position = t.localPosition;
        b.rotation = t.localRotation;
        b.scale = t.localScale;
        list.Add(b);
        for (int i = 0; i < t.childCount; i++)
            AppendSkeleton(t.GetChild(i), list);
    }
}