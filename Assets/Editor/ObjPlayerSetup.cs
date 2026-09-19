using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Сборка игрока из Character.obj:
//  - опорный скелет mixamorig берётся из анимации Idle.fbx
//  - меш Character.obj масштабируется и скиннится на этот скелет
//  - руки скелета доворачиваются в A-pose, как у меша
//  - настраиваются CharacterController, PlayerController, Animator (Idle/Walk/Run),
//    материал из DiffuseMap.png, камера и позиция на земле.
public static class ObjPlayerSetup
{
    const string SceneName      = "SampleScene";
    const string PlayerName     = "Player";
    const string ObjPath        = "Assets/Models/Characters/Player/Character.obj";
    const string TexPath        = "Assets/Models/Characters/Player/DiffuseMap.png";
    const string IdleFbxPath    = "Assets/Anim/Player Anim/Idle.fbx";
    const string WalkFbxPath    = "Assets/Anim/Player Anim/Walking (3).fbx";
    const string RunFbxPath     = "Assets/Anim/Player Anim/Slow Run (2).fbx";
    const string ControllerPath = "Assets/Animators/PlayerObj.controller";
    const string MatPath        = "Assets/Models/Characters/Player/PlayerMat.mat";
    const string BodyMarkerName = "Body";

    // Итоговая высота игрока в метрах (можно изменить под свой вкус).
    const float PlayerSize = 1.9f;

    static readonly Vector3 PlayerSpot = new Vector3(0f, 0f, 0.145f);

    // Автопересборка ОТКЛЮЧЕНА: игрок теперь ригится через AutoRig
    // (BuildPlayerAutoRig.cs). Старый путь держим только как ручной пункт меню.
    // [InitializeOnLoadMethod]
    // static void AutoSetupOnLoad()
    // {
    //     var scene = SceneManager.GetActiveScene();
    //     Debug.LogWarning("[ObjPlayerSetup] загружен: сцена=" + (scene != null ? scene.name : "<null>") +
    //                      ", есть Player=" + (GameObject.Find(PlayerName) != null) +
    //                      ", компиляция=" + EditorApplication.isCompiling);
    //     EditorApplication.delayCall += TryRun;
    // }

    // Пересобрать игрока всегда (удаляет старый Player и мусор, строит новый, сохраняет сцену).
    [MenuItem("Tools/Detective/Rebuild OBJ Player")]
    static void MenuRebuild()
    {
        Rebuild();
    }

    [MenuItem("Tools/Detective/Ping ObjPlayerSetup")]
    static void MenuPing()
    {
        var scene = SceneManager.GetActiveScene();
        Debug.LogWarning("[ObjPlayerSetup] ping: сцена=" + (scene != null ? scene.name : "<null>") +
                         " путь=" + (scene != null ? scene.path : "-") +
                         " есть Player=" + (GameObject.Find(PlayerName) != null) +
                         " компиляция=" + EditorApplication.isCompiling);
    }

    static void TryRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ObjPlayerSetup] пропуск: редактор в Play/переключении.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene == null || scene.name != SceneName)
        {
            Debug.LogWarning("[ObjPlayerSetup] пропуск: активная сцена '" + (scene != null ? scene.name : "<null>") +
                             "', ожидается '" + SceneName + "'.");
            return;
        }

        Rebuild();
    }

    static void Rebuild()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene == null || scene.name != SceneName)
        {
            Debug.LogWarning("[ObjPlayerSetup] не пересобрал: активная сцена не '" + SceneName + "'.");
            return;
        }

        try
        {
            // удаляем старый/битый Player
            var existing = GameObject.Find(PlayerName);
            if (existing != null)
            {
                Debug.LogWarning("[ObjPlayerSetup] удаляю старый Player (детей=" + existing.transform.childCount + ")");
                Object.DestroyImmediate(existing);
            }

            // удаляем лишние занесённые в сцену экземпляры Character.obj
            var roots = scene.GetRootGameObjects();
            var strays = roots.Where(g => g.name.Trim().ToLowerInvariant() == "character 01").ToArray();
            foreach (var s in strays)
            {
                Debug.LogWarning("[ObjPlayerSetup] удаляю лишний объект '" + s.name + "'");
                Object.DestroyImmediate(s);
            }

            Build();

            EditorSceneManager.SaveScene(scene);
            Debug.LogWarning("[ObjPlayerSetup] ГОТОВО: игрок собран из Character.obj и сцена сохранена.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[ObjPlayerSetup] ОШИБКА: " + e);
        }
    }

    static void Build()
    {
        // ---------- 1. Читаемый меш OBJ ----------
        var objImporter = AssetImporter.GetAtPath(ObjPath) as ModelImporter;
        if (objImporter == null) throw new System.Exception("ModelImporter не найден: " + ObjPath);
        if (!objImporter.isReadable)
        {
            objImporter.isReadable = true;
            objImporter.SaveAndReimport();
        }

        var objPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ObjPath);
        if (objPrefab == null) throw new System.Exception("Не загрузился " + ObjPath);

        var srcMf = objPrefab.GetComponentInChildren<MeshFilter>();
        if (srcMf == null || srcMf.sharedMesh == null) throw new System.Exception("У OBJ нет MeshFilter/Mesh");

        var mesh = Object.Instantiate(srcMf.sharedMesh);
        mesh.name = "Character_Skinned";

        var verts = mesh.vertices;
        Vector3 oMin = verts[0], oMax = verts[0];
        for (int i = 1; i < verts.Length; i++)
        {
            oMin = Vector3.Min(oMin, verts[i]);
            oMax = Vector3.Max(oMax, verts[i]);
        }
        float objHeight = oMax.y - oMin.y;
        if (objHeight <= 0.0001f) throw new System.Exception("Нулевая высота меша OBJ");

        // ---------- 2. Скелет Mixamo из Idle.fbx ----------
        var idlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IdleFbxPath);
        if (idlePrefab == null) throw new System.Exception("Не загрузился " + IdleFbxPath);

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(idlePrefab);
        rig.name = "Rig";

        var bones = rig.GetComponentsInChildren<Transform>(true)
            .Where(t => t != rig.transform && t.name.StartsWith("mixamorig"))
            .ToArray();
        if (bones.Length < 10)
            throw new System.Exception("Костей mixamorig найдено слишком мало: " + bones.Length);

        // ---------- 3. Корень игрока ----------
        var ground = GameObject.Find("Ground");
        float groundY = 0f;
        if (ground != null)
        {
            var gr = ground.GetComponent<Renderer>();
            if (gr != null) groundY = gr.bounds.max.y;
        }

        var player = new GameObject(PlayerName);
        player.transform.position = new Vector3(PlayerSpot.x, groundY + 0.01f, PlayerSpot.z);
        player.transform.rotation = Quaternion.identity;

        rig.transform.SetParent(player.transform, false);

        // Высота скелета в модельном пространстве (не зависит от масштаба корня импорта)
        float localMin = float.MaxValue, localMax = float.MinValue;
        var w2l = rig.transform.worldToLocalMatrix;
        for (int i = 0; i < bones.Length; i++)
        {
            var lp = w2l.MultiplyPoint3x4(bones[i].position);
            if (lp.y < localMin) localMin = lp.y;
            if (lp.y > localMax) localMax = lp.y;
        }
        float localH = localMax - localMin;
        if (localH <= 0.0001f) throw new System.Exception("Нулевая высота скелета в модельном пространстве");

        // Масштаб корня Rig так, чтобы скелет был ровно PlayerSize.
        float rootScale = PlayerSize / localH;
        rig.transform.localScale = new Vector3(rootScale, rootScale, rootScale);
        Debug.LogWarning("[ObjPlayerSetup] высотаСкелетаЛокальная=" + localH.ToString("F3") +
                         " -> scale корня=" + rootScale.ToString("F4"));

        var body = new GameObject(BodyMarkerName);
        body.transform.SetParent(player.transform, false);

        // ---------- 4. Разворот скелета лицом вперёд (+Z) ----------
        FixFacing(rig, bones);

        // ---------- 5. Масштаб и выравнивание меша по костям ----------
        Vector3 bMin, bMax;
        BoneBounds(bones, out bMin, out bMax);
        float skelHeight = bMax.y - bMin.y;
        if (skelHeight <= 0.0001f) throw new System.Exception("Нулевая высота скелета");
        float s = skelHeight / objHeight;

        body.transform.localScale = new Vector3(s, s, s);
        body.transform.position = new Vector3(
            player.transform.position.x - (oMin.x + oMax.x) * 0.5f * s,
            player.transform.position.y - oMin.y * s,
            player.transform.position.z - (oMin.z + oMax.z) * 0.5f * s);

        Debug.LogWarning("[ObjPlayerSetup] костей=" + bones.Length +
                         " высотаСкелета=" + skelHeight.ToString("F3") +
                         " высотаМеша=" + objHeight.ToString("F3") +
                         " масштаб=" + s.ToString("F4") +
                         " ground='" + (ground != null ? ground.name : "<нет>") + "'");

        // ---------- 6. Слепок позы скелета: руки НЕ доворачиваем ----------
        // Меш привязывается в своей родной A-pose позе; вращение рук только настроит
        // анимации криво ("вывернутые"). Оставляем кости Mixamo как есть (T-образно),
        // а углы A-pose меша уедут в bindposes автоматически.
        Debug.LogWarning("[ObjPlayerSetup] руки не трогаю (слепок позы берётся как есть)");

        // ---------- 7. Скиннинг ----------
        var l2w = body.transform.localToWorldMatrix;
        var bindposes = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            bindposes[i] = bones[i].worldToLocalMatrix * l2w;

        var bw = new BoneWeight[verts.Length];
        for (int vi = 0; vi < verts.Length; vi++)
        {
            Vector3 wp = l2w.MultiplyPoint3x4(verts[vi]);
            int b1 = 0, b2 = -1;
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int bi = 0; bi < bones.Length; bi++)
            {
                float d = DistanceToBone(bones[bi], wp);
                if (d < d1) { d2 = d1; b2 = b1; d1 = d; b1 = bi; }
                else if (d < d2) { d2 = d; b2 = bi; }
            }

            if (b2 < 0)
            {
                bw[vi] = new BoneWeight { boneIndex0 = b1, weight0 = 1f };
                continue;
            }

            float w1 = 1f / (d1 * d1 + 0.05f);
            float w2 = 1f / (d2 * d2 + 0.05f);
            float sum = w1 + w2;
            w1 /= sum;
            w2 /= sum;

            if (w2 < 0.2f)
                bw[vi] = new BoneWeight { boneIndex0 = b1, weight0 = 1f };
            else
                bw[vi] = new BoneWeight { boneIndex0 = b1, weight0 = w1, boneIndex1 = b2, weight1 = w2 };
        }
        mesh.boneWeights = bw;
        mesh.bindposes = bindposes;
        mesh.RecalculateBounds();

        var smr = body.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = bones;
        smr.rootBone = bones[0];
        smr.updateWhenOffscreen = true;
        smr.quality = SkinQuality.Bone2;
        smr.sharedMaterials = new[] { CreateMaterial() };

        Debug.LogWarning("[ObjPlayerSetup] меш вершин=" + mesh.vertexCount +
                         " subMesh=" + mesh.subMeshCount +
                         " шейдер=" + (smr.sharedMaterial != null ? smr.sharedMaterial.shader.name : "<null>") +
                         " bounds(y)" + mesh.bounds.min.y.ToString("F3") + ".." + mesh.bounds.max.y.ToString("F3"));

        // ---------- 8. Компоненты игрока ----------
        var cc = player.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.95f, 0f);
        cc.height = 1.9f;
        cc.radius = 0.2f;

        var pc = player.AddComponent<PlayerController>();
        pc.walkSpeed = 2.5f;
        pc.runSpeed = 4f;
        pc.turnSmoothTime = 0.1f;
        pc.gravity = -2f;
        pc.groundCheckDistance = 0.3f;
        pc.groundStickForce = 20f;

        player.AddComponent<PlayerScaler>();

        var anim = rig.GetComponent<Animator>();
        if (anim == null) anim = rig.AddComponent<Animator>();
        anim.runtimeAnimatorController = EnsureController();
        anim.applyRootMotion = false;

        // ---------- 9. Камера ----------
        var cam = Object.FindObjectOfType<ThirdPersonCamera>();
        if (cam != null) cam.target = player.transform;
        else Debug.LogWarning("[ObjPlayerSetup] ThirdPersonCamera на сцене не найден");

        // ---------- 10. Поставить ступни на землю ----------
        BoneBounds(bones, out bMin, out bMax);
        var pos = player.transform.position;
        pos.y += groundY - bMin.y;
        player.transform.position = pos;

        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    // Скелет Mixamo обычно смотрит вперёд (+Z). Если нет — разворачиваем Rig.
    static void FixFacing(GameObject rig, Transform[] bones)
    {
        var foot = FindBone(bones, "mixamorig:LeftFoot");
        var toe  = FindBone(bones, "mixamorig:LeftToeBase");
        if (foot == null || toe == null) return;

        Vector3 fwd = toe.position - foot.position;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) return;

        if (Vector3.Dot(fwd.normalized, Vector3.forward) < 0f)
        {
            Debug.LogWarning("[ObjPlayerSetup] скелет смотрит назад, разворачиваю Rig на 180°");
            rig.transform.rotation *= Quaternion.Euler(0f, 180f, 0f);
        }
    }

    static Transform FindBone(Transform[] bones, string name)
    {
        for (int i = 0; i < bones.Length; i++)
            if (bones[i].name == name) return bones[i];
        return null;
    }

    static void BoneBounds(Transform[] bones, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int i = 0; i < bones.Length; i++)
        {
            var p = bones[i].position;
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
    }

    // Продолжение кости: потомок, чей вектор лучше всего совпадает с осью кости (+Y локально).
    // Для костей с несколькими ветвями (позвоночник -> руки/шея) это выбирает именно "прямое" продолжение.
    static Transform SegmentEnd(Transform b)
    {
        Transform best = null;
        float bestDot = -1f;
        Vector3 up = b.TransformDirection(Vector3.up);
        for (int i = 0; i < b.childCount; i++)
        {
            var ch = b.GetChild(i);
            if (!ch.name.StartsWith("mixamorig")) continue;
            Vector3 dir = ch.position - b.position;
            if (dir.sqrMagnitude < 1e-8f) continue;
            float d = Vector3.Dot(dir.normalized, up);
            if (d > bestDot) { bestDot = d; best = ch; }
        }
        return best;
    }

    static float DistanceToBone(Transform bone, Vector3 p)
    {
        Vector3 a = bone.position;
        var end = SegmentEnd(bone);
        Vector3 c = end != null ? end.position : a + bone.TransformDirection(Vector3.up) * 0.03f;

        Vector3 ab = c - a;
        float len2 = ab.sqrMagnitude;
        if (len2 < 1e-8f) return Vector3.Distance(p, a);
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
        return Vector3.Distance(p, a + ab * t);
    }

    static Material CreateMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (existing != null) return existing;

        string[] shaders = { "Universal Render Pipeline/Lit", "Standard" };
        Shader shader = null;
        foreach (var name in shaders)
        {
            shader = Shader.Find(name);
            if (shader != null) break;
        }
        if (shader == null) return null;

        var mat = new Material(shader);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        if (tex != null && shader.name == "Universal Render Pipeline/Lit")
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
        }
        else if (tex != null)
        {
            mat.SetTexture("_MainTex", tex);
        }
        else
        {
            Debug.LogWarning("[ObjPlayerSetup] Не найдена текстура " + TexPath);
        }

        AssetDatabase.CreateAsset(mat, MatPath);
        return mat;
    }

    static AnimatorController EnsureController()
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        EnsureLoop(IdleFbxPath);
        EnsureLoop(WalkFbxPath);
        EnsureLoop(RunFbxPath);

        AnimationClip idle = LoadClip(IdleFbxPath);
        AnimationClip walk = LoadClip(WalkFbxPath);
        AnimationClip run  = LoadClip(RunFbxPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

        var sm = controller.layers[0].stateMachine;

        var idleState = sm.AddState("Idle");
        idleState.motion = idle;
        var walkState = sm.AddState("Walk");
        walkState.motion = walk;
        var runState = sm.AddState("Run");
        runState.motion = run;
        sm.defaultState = idleState;

        AddTransition(idleState, walkState, 0.1f, true);
        AddTransition(walkState, runState, 0.7f, true);
        AddTransition(runState, walkState, 0.7f, false);
        AddTransition(walkState, idleState, 0.1f, false);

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

    static void EnsureLoop(string modelPath)
    {
        var imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (imp == null) return;

        var clips = imp.clipAnimations;
        if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;

        bool changed = false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (!clips[i].loopTime)
            {
                clips[i].loopTime = true;
                changed = true;
            }
        }

        if (changed)
        {
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
        }
    }

    static AnimationClip LoadClip(string modelPath)
    {
        AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.Contains("__"))
            .ToArray();
        if (clips.Length == 0) throw new System.Exception("Клипы не найдены в: " + modelPath);
        return clips[0];
    }
}