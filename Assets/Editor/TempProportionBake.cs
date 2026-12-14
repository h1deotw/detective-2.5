// Временная утилита: перенос пропорций (из IdleGeneric.anim) на сырые mixamo-клипы подбора и смерти.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TempProportionBake
{
    // 20 костей торса/конечностей: кисти и пальцы не анимируются (держат позу префаба)
    static readonly string[] RotBones =
    {
        "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head",
        "LeftShoulder", "RightShoulder", "LeftArm", "RightArm",
        "LeftForeArm", "RightForeArm",
        "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg",
        "LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"
    };

    const string BakedIdlePath = "Assets/Anim/PlayerGeneric/IdleGeneric.anim";
    const string RawIdlePath = "Assets/Anim/Player Anim/Idle.fbx";
    const string PrefabPath = "Assets/Prefab/Models/PSX_Male_36.prefab";

    // Первый клип из FBX (без __preview__)
    static AnimationClip FindClip(string path)
    {
        AnimationClip res = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var clip = asset as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__")) { res = clip; break; }
        }
        return res;
    }

    // Локальный поворот кости из кривых клипа
    static Quaternion EvalRot(AnimationClip clip, string path, float t)
    {
        var curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"));
        if (curve == null) return new Quaternion(0f, 0f, 0f, 1f);
        var cy = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"));
        var cz = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"));
        var cw = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"));
        return new Quaternion(curve.Evaluate(t), cy.Evaluate(t), cz.Evaluate(t), cw.Evaluate(t));
    }

    // Кости по короткому имени (без префикса mixamorig:)
    static Dictionary<string, Transform> Bones(GameObject go)
    {
        var map = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("mixamorig:")) continue;
            var key = t.name.Substring(10);
            if (!map.ContainsKey(key)) map[key] = t;
        }
        return map;
    }

    // Точка входа: считает постоянную поворотную дельту «сырой клип → пропорции префаба» и печёт оба клипа
    public static string Bake()
    {
        var sb = new StringBuilder();
        var bakedIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>(BakedIdlePath);
        if (bakedIdle == null) return "НЕТ IdleGeneric.anim";

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var prefabGo = (GameObject)Object.Instantiate(prefab);
        prefabGo.hideFlags = HideFlags.HideAndDontSave;
        var prefabBones = Bones(prefabGo);
        var hipsRest = prefabBones["Hips"].localPosition;

        var idleGo = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RawIdlePath));
        idleGo.hideFlags = HideFlags.HideAndDontSave;
        var idleBones = Bones(idleGo);

        var delta = new Dictionary<string, Quaternion>();
        var paths = new Dictionary<string, string>();
        string result;

        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.SampleAnimationClip(idleGo, FindClip(RawIdlePath), 0f);
            for (int i = 0; i < RotBones.Length; i++)
            {
                var name = RotBones[i];
                var tr = idleBones[name];
                var path = AnimationUtility.CalculateTransformPath(tr, idleGo.transform);
                paths[name] = path;
                delta[name] = Quaternion.Inverse(tr.localRotation) * EvalRot(bakedIdle, path, 0f);
            }

            result = "delta Hips=" + Quaternion.Angle(new Quaternion(0f, 0f, 0f, 1f), delta["Hips"]).ToString("F2")
                + " Arm=" + Quaternion.Angle(new Quaternion(0f, 0f, 0f, 1f), delta["LeftArm"]).ToString("F2")
                + " Neck=" + Quaternion.Angle(new Quaternion(0f, 0f, 0f, 1f), delta["Neck"]).ToString("F2")
                + "\npath Spine=" + paths["Spine"]
                + "\n" + BakeOne("Assets/Anim/PlayerMixamo/PickUp.fbx", "Assets/Resources/Anim/PlayerMixamo/PickUpBaked.anim", "PickUpBaked", bakedIdle, delta, paths, hipsRest, new[] { 0.4f, 1.6f }, 0.5f)
                + "\n" + BakeOne("Assets/Anim/PlayerMixamo/DyingBackwards.fbx", "Assets/Resources/Anim/PlayerMixamo/DeathBackwardsBaked.anim", "DeathBackwardsBaked", bakedIdle, delta, paths, hipsRest, 0f, 4.6f);
        }
        finally
        {
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(idleGo);
            Object.DestroyImmediate(prefabGo);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return result;
    }

    // Запекает один сырой клип: повороты 20 костей × дельта, позиция Hips со сдвигом на rest префаба, масштабы из IdleGeneric
    static string BakeOne(string srcFbx, string outPath, string clipName, AnimationClip bakedIdle,
        Dictionary<string, Quaternion> delta, Dictionary<string, string> paths, Vector3 hipsRest,
        float startT, float endT)
    {
        return BakeOne(srcFbx, outPath, clipName, bakedIdle, delta, paths, hipsRest,
            new[] { startT, endT }, 0f);
    }

    // Вариант с набором отрезков: пары «начало, конец» склеиваются подряд.
    // Так из подбора выбрасывается долгое удержание позы осмотра, а возврат рук остаётся.
    // idleBlendTail > 0 — последние N секунд плавно подмешивают позу Idle, чтобы возврат контроллера не дёргался.
    static string BakeOne(string srcFbx, string outPath, string clipName, AnimationClip bakedIdle,
        Dictionary<string, Quaternion> delta, Dictionary<string, string> paths, Vector3 hipsRest,
        float[] rawSegments, float idleBlendTail)
    {
        var srcClip = FindClip(srcFbx);
        if (srcClip == null) return "НЕТ клипа: " + srcFbx;

        var srcGo = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(srcFbx));
        srcGo.hideFlags = HideFlags.HideAndDontSave;
        var bones = Bones(srcGo);

        // Разбиваем набор пар на отрезки и считаем суммарную длительность.
        int segCount = rawSegments.Length / 2;
        var segStarts = new float[segCount];
        var segDurs = new float[segCount];
        float rawSpan = 0f;
        for (int i = 0; i < segCount; i++)
        {
            segStarts[i] = rawSegments[i * 2];
            segDurs[i] = Mathf.Max(0.02f, rawSegments[i * 2 + 1] - rawSegments[i * 2]);
            rawSpan += segDurs[i];
        }

        // Хвост подмешивания в Idle добавляется сверх сырых отрезков, а не съедает их.
        float tail = Mathf.Max(0f, idleBlendTail);
        float span = rawSpan + tail;

        var outClip = new AnimationClip { name = clipName, frameRate = 30f };
        int frames = Mathf.Max(2, Mathf.RoundToInt(span * 30f) + 1);
        float step = span / (frames - 1);

        var rot = new AnimationCurve[RotBones.Length, 4];
        var pos = new AnimationCurve[3];
        for (int i = 0; i < RotBones.Length; i++)
            for (int a = 0; a < 4; a++) rot[i, a] = new AnimationCurve();
        for (int a = 0; a < 3; a++) pos[a] = new AnimationCurve();

        AnimationMode.SampleAnimationClip(srcGo, srcClip, segStarts[0]);
        var hipsOffset = hipsRest - bones["Hips"].localPosition;

        // Поза покоя из запечённого Idle — цель подмешивания в хвосте клипа.
        var idleRot = new Quaternion[RotBones.Length];
        for (int i = 0; i < RotBones.Length; i++)
            idleRot[i] = EvalRot(bakedIdle, paths[RotBones[i]], 0f);

        for (int f = 0; f < frames; f++)
        {
            float t = f * step;
            AnimationMode.SampleAnimationClip(srcGo, srcClip,
                RawTimeAt(segStarts, segDurs, t, srcClip.length));

            // Вес подмешивания: 0 на всём сыром отрезке, 1 в последнем кадре хвоста.
            float w = 0f;
            if (tail > 0f && t > rawSpan)
            {
                w = Mathf.Clamp01((t - rawSpan) / tail);
                w = w * w * (3f - 2f * w);
            }

            for (int i = 0; i < RotBones.Length; i++)
            {
                var q = bones[RotBones[i]].localRotation * delta[RotBones[i]];
                if (w > 0f) q = Quaternion.Slerp(q, idleRot[i], w);
                q.Normalize();
                rot[i, 0].AddKey(t, q.x);
                rot[i, 1].AddKey(t, q.y);
                rot[i, 2].AddKey(t, q.z);
                rot[i, 3].AddKey(t, q.w);
            }
            var lp = bones["Hips"].localPosition + hipsOffset;
            pos[0].AddKey(t, lp.x);
            pos[1].AddKey(t, lp.y);
            pos[2].AddKey(t, lp.z);
        }

        for (int i = 0; i < RotBones.Length; i++)
        {
            var p = paths[RotBones[i]];
            AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(p, typeof(Transform), "m_LocalRotation.x"), rot[i, 0]);
            AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(p, typeof(Transform), "m_LocalRotation.y"), rot[i, 1]);
            AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(p, typeof(Transform), "m_LocalRotation.z"), rot[i, 2]);
            AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(p, typeof(Transform), "m_LocalRotation.w"), rot[i, 3]);
        }
        var hipsPath = paths["Hips"];
        AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(hipsPath, typeof(Transform), "m_LocalPosition.x"), pos[0]);
        AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(hipsPath, typeof(Transform), "m_LocalPosition.y"), pos[1]);
        AnimationUtility.SetEditorCurve(outClip, EditorCurveBinding.FloatCurve(hipsPath, typeof(Transform), "m_LocalPosition.z"), pos[2]);

        // Масштабы (пропорции) берём ровно те же, что в запечённом Idle — но константами на своей длине
        float endTime = step * (frames - 1);
        foreach (var binding in AnimationUtility.GetCurveBindings(bakedIdle))
        {
            if (!binding.propertyName.StartsWith("m_LocalScale")) continue;
            var src = AnimationUtility.GetEditorCurve(bakedIdle, binding);
            if (src == null || src.length == 0) continue;
            var flat = new AnimationCurve();
            flat.AddKey(0f, src.keys[0].value);
            flat.AddKey(endTime, src.keys[0].value);
            AnimationUtility.SetEditorCurve(outClip, binding, flat);
        }

        var settings = AnimationUtility.GetAnimationClipSettings(outClip);
        settings.loopTime = false;
        settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(outClip, settings);

        AssetDatabase.DeleteAsset(outPath);
        AssetDatabase.CreateAsset(outClip, outPath);
        Object.DestroyImmediate(srcGo);
        return "OK " + outPath + " len=" + outClip.length.ToString("F2")
            + " posY(last)=" + pos[1].Evaluate(endTime).ToString("F3")
            + " curves=" + AnimationUtility.GetCurveBindings(outClip).Length;
    }

    // Переводит время запечённого клипа в время сырого: отрезки идут подряд.
    static float RawTimeAt(float[] starts, float[] durs, float time, float clipLength)
    {
        float offset = 0f;
        for (int i = 0; i < starts.Length; i++)
        {
            if (time <= offset + durs[i] || i == starts.Length - 1)
                return Mathf.Min(starts[i] + Mathf.Max(0f, time - offset), starts[i] + durs[i]);
            offset += durs[i];
        }
        return starts[starts.Length - 1];
    }
}
#endif
