using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Готовит клип подбора для аниматора игрока: Mixamo-клип (кости mixamorig:*) переносится
// на скелет psx-рига игрока (pelvis/spine_01/clavicle_l/...) и сохраняется отдельным .anim
// в Resources. Исходный FBX и контроллер игрока не трогаются.
//
// ВАЖНО (фикс «персонаж ложится/летит»): кости игрока и Mixamo имеют РАЗНУЮ rest-позу и
// разную иерархию осей. Копировать локальные повороты напрямую нельзя — ноги/таз улетают.
// Поэтому работает полноценный ИЕРАРХИЧЕСКИЙ РЕТАРГЕТ в мировом пространстве (parent-first):
//   1) собираем мировые rest- и позные повороты источника (Mixamo) по дереву;
//   2) мировая дельта источника:      D(t) = Sworld(t) * Sworld_rest⁻¹;
//   3) мировая поза цели:             Tworld(t) = D(t) * Tworld_rest;
//   4) локальная поза цели:           local(t) = Inv(parentWorld(t)) * Tworld(t),
//      где parentWorld(t) — уже посчитанная мировая поза родителя ЦЕЛИ (того же кадра).
// Позиция таза переносится так же в мировом фрейме: delta_world = Ps(t) − Ps_rest,
// Tworld_pos = Trest_world_pos + delta_world, затем в локальную через родителя цели.
// «identity» клипа соответствует rest-позе игрока (как в рабочих Idle/Walk/Run).
// Запуск: Assets > Items > Build Pickup Clip. Повторный запуск перезаписывает клип.
public static class PickupClipBuilder
{
    private const string SourceFbx = "Assets/Anim/Lifting.fbx";
    private const string OutputClip = "Assets/Resources/Items/Pickup_Lifting.anim";
    // Целевой риг берём из сцены: под объектом Player кости уже переименованы под psx-скелет.
    private const string TargetPlayerName = "Player";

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

    // Узел дерева костей: локальный rest, имена родителя/детей, кривые поворота (источник).
    private sealed class Node
    {
        public string Name;
        public string Parent;
        public string TargetPath;   // путь кости в иерархии сцены (только для целевых узлов)
        public Quaternion RestRot;
        public Vector3 RestPos;
        public AnimationCurve Rx, Ry, Rz, Rw;   // поворот источника (mixamo), может быть null
        public AnimationCurve Px, Py, Pz;       // позиция источника (только Hips обычно)

        public bool HasRot => Rx != null;
        public bool HasPos => Px != null;
    }

    [MenuItem("Assets/Items/Build Pickup Clip")]
    public static void Build()
    {
        AnimationClip source = LoadClip(SourceFbx);
        if (source == null)
        {
            Debug.LogError($"[PickupClip] Не найден клип в {SourceFbx}.");
            return;
        }

        var player = GameObject.Find(TargetPlayerName);
        if (player == null)
        {
            Debug.LogError("[PickupClip] Не найден объект 'Player' в открытой сцене — " +
                           "открой SampleScene перед сборкой клипа подбора.");
            return;
        }

        var map = BuildFullMap();

        // Корень для путей кривых — трансформ Animator'а (клип играет именно от него).
        // У игрока Animator стоит на вложенном объекте Model, поэтому путь pelvis — "Armature/root/pelvis".
        var anim = player.GetComponentInChildren<Animator>();
        Transform bindingRoot = anim != null ? anim.transform : player.transform;

        // --- Дерево источника (Mixamo): узлы по коротким именам без префикса. ---
        var srcNodes = BuildSourceTree(source);
        // --- Дерево цели (psx-риг игрока): узлы по именам костей сцены. ---
        var tgtNodes = BuildTargetTree(bindingRoot);

        // Сэмплируем времена для каждой кости из её x-кривой поворота (или позиции).
        var bindings = AnimationUtility.GetCurveBindings(source);
        var renamed = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(OutputClip) };

        int rotated = 0, moved = 0, skipped = 0;

        // Сопоставленные кости источника -> цель.
        var pairs = new List<KeyValuePair<Node, Node>>();
        foreach (var kv in srcNodes)
        {
            if (!map.TryGetValue(kv.Key, out string tgtPath)) continue;
            string tgtSeg = LastSegment(tgtPath);
            if (!tgtNodes.TryGetValue(tgtSeg, out Node tgt)) continue;
            pairs.Add(new KeyValuePair<Node, Node>(kv.Value, tgt));
        }

        // --- ПОВОРОТЫ: по одной кости, parent-first. ---
        // Времена берём объединением по всем костям, чтобы дельты были в одних кадрах.
        outPos.Clear();
        var allTimes = CollectTimes(srcNodes, TrimStart, TrimEnd);
        if (allTimes.Count < 2) { Debug.LogError("[PickupClip] Нет ключей в исходном клипе."); return; }

        // Кэш мировых поз источника и цели на каждый сэмпл, чтобы не пересчитывать дерево.
        var srcWorldRest = ComputeWorldRest(srcNodes);
        var tgtWorldRest = ComputeTargetWorldRest(tgtNodes);

        // Для записи: аккумулятор мировых поз цели (по имени кости) на текущий кадр.
        var tgtWorldPose = new Dictionary<string, Quaternion>();
        var tgtWorldPos = new Dictionary<string, Vector3>();

        // Целевые кости, которые реально анимируем (множество целей).
        var animatedTargets = new HashSet<string>();
        foreach (var kv in pairs) animatedTargets.Add(kv.Value.Name);

        // Инициализируем аккумуляторы rest-мировыми значениями (кости вне анимации остаются в rest).
        foreach (var kv in tgtNodes)
        {
            tgtWorldPose[kv.Key] = tgtWorldRest.ContainsKey(kv.Key) ? tgtWorldRest[kv.Key] : Quaternion.identity;
        }

        // Подготовим контейнеры кривых результата: имя кости -> списки кейфреймов.
        var outRot = new Dictionary<string, List<Keyframe>[]>();
        foreach (var kv in pairs)
        {
            if (kv.Key.HasRot && animatedTargets.Contains(kv.Value.Name))
                outRot[kv.Value.Name] = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
        }

        foreach (float t in allTimes)
        {
            // 1) мировые позы источника на кадр t
            var srcWorldPose = ComputeSourceWorldPose(srcNodes, srcWorldRest, t);
            // 2) сбрасываем мировые позы цели в rest перед обходом
            foreach (var kv in tgtNodes)
                tgtWorldPose[kv.Key] = tgtWorldRest.ContainsKey(kv.Key) ? tgtWorldRest[kv.Key] : Quaternion.identity;

            // 3) parent-first обход цели: для каждой анимированной кости считаем мировую позу
            //    из дельты источника, затем локальную (через уже посчитанного родителя цели).
            foreach (var kv in tgtNodes) // tgtNodes построены parent-first
            {
                Node tgt = kv.Value;
                if (!animatedTargets.Contains(tgt.Name)) continue;

                // найдём пару источник для этой цели
                Node src = null;
                foreach (var p in pairs) if (p.Value.Name == tgt.Name) { src = p.Key; break; }
                if (src == null || !src.HasRot) continue;

                Quaternion sRest = srcWorldRest[src.Name];
                Quaternion sPose = srcWorldPose[src.Name];
                Quaternion delta = sPose * Quaternion.Inverse(sRest);

                Quaternion tRest = tgtWorldRest.ContainsKey(tgt.Name) ? tgtWorldRest[tgt.Name] : Quaternion.identity;
                Quaternion tWorld = delta * tRest;
                tgtWorldPose[tgt.Name] = tWorld;

                // локальная = Inv(parentWorldPose) * tWorld
                Quaternion parentWorld = (tgt.Parent != null && tgtWorldPose.ContainsKey(tgt.Parent))
                    ? tgtWorldPose[tgt.Parent] : Quaternion.identity;
                Quaternion localPose = Quaternion.Inverse(parentWorld) * tWorld;
                localPose = Quaternion.Normalize(localPose);

                var lists = outRot[tgt.Name];
                lists[0].Add(new Keyframe(t, localPose.x));
                lists[1].Add(new Keyframe(t, localPose.y));
                lists[2].Add(new Keyframe(t, localPose.z));
                lists[3].Add(new Keyframe(t, localPose.w));
            }

            // 4) ПОЗИЦИИ: переносим дельту мировых позиций (обычно только Hips -> pelvis).
            foreach (var p in pairs)
            {
                if (!p.Key.HasPos) continue;
                string tName = p.Value.Name;
                // мировая позиция источника в rest и в позе
                Vector3 sRestPos = srcNodes[p.Key.Name].RestPos; // локальная у корня = мировая
                Vector3 sPosePos = new Vector3(p.Key.Px.Evaluate(t), p.Key.Py.Evaluate(t), p.Key.Pz.Evaluate(t));
                Vector3 deltaWorld = sPosePos - sRestPos;

                Vector3 tRestPosWorld = TargetWorldRestPos(tgtNodes, tgtWorldRest, tName);
                Vector3 tWorldPos = tRestPosWorld + deltaWorld;

                Quaternion parentWorld = (p.Value.Parent != null && tgtWorldPose.ContainsKey(p.Value.Parent))
                    ? tgtWorldPose[p.Value.Parent] : Quaternion.identity;
                // локальная позиция: Inv(parentWorld) * (tWorldPos - parentWorldPos)
                Vector3 parentWorldPos = ParentWorldRestPos(tgtNodes, tgtWorldRest, p.Value.Parent);
                Vector3 localPos = Quaternion.Inverse(parentWorld) * (tWorldPos - parentWorldPos);

                if (!outPos.ContainsKey(tName))
                    outPos[tName] = new[] { new List<Keyframe>(), new List<Keyframe>(), new List<Keyframe>() };
                var pl = outPos[tName];
                pl[0].Add(new Keyframe(t, localPos.x));
                pl[1].Add(new Keyframe(t, localPos.y));
                pl[2].Add(new Keyframe(t, localPos.z));
            }
        }

        // --- Запись кривых в клип. ---
        // Путь целевой кости нам нужен для bindings. Соберём имя -> путь по map.
        var nameToPath = new Dictionary<string, string>();
        foreach (var kv in tgtNodes) nameToPath[kv.Key] = kv.Value.TargetPath;

        foreach (var kv in outRot)
        {
            string path = nameToPath[kv.Key];
            WriteRot(renamed, path, kv.Value);
            rotated++;
        }
        foreach (var kv in outPos)
        {
            string path = nameToPath[kv.Key];
            WritePos(renamed, path, kv.Value);
            moved++;
        }

        renamed.frameRate = source.frameRate;

        EnsureFolder("Assets/Resources/Items");
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(OutputClip) != null)
            AssetDatabase.DeleteAsset(OutputClip);

        AssetDatabase.CreateAsset(renamed, OutputClip);
        AssetDatabase.SaveAssets();

        Debug.Log($"[PickupClip] Готово: {OutputClip} — поворотов {rotated}, позиций {moved}, " +
                  $"пропущено {skipped}, кадров {allTimes.Count}, длина {renamed.length:0.00} с " +
                  $"(обрезано {TrimStart}–{TrimEnd} с).");
    }

    // Временные накопители позиций (объявлены полями, т.к. Build собирает их в цикле кадров).
    private static readonly Dictionary<string, List<Keyframe>[]> outPos = new Dictionary<string, List<Keyframe>[]>();

    // ---------- Сборка деревьев ----------

    // Дерево источника: только скелетные кости (игнорируем служебные объекты FBX),
    // узлы — по короткому имени без префикса mixamorig:. Порядок: parent-first.
    private static Dictionary<string, Node> BuildSourceTree(AnimationClip source)
    {
        var nodes = new Dictionary<string, Node>();
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx);

        // Локальные rest из FBX.
        var rest = new Dictionary<string, Transform>();
        if (go != null)
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = Short(t.name);
                if (!rest.ContainsKey(n)) rest[n] = t;
            }

        // Кривые поворотов/позиций по короткому имени кости.
        foreach (var b in AnimationUtility.GetCurveBindings(source))
        {
            string seg = Short(LastSegment(b.path));
            if (!rest.ContainsKey(seg)) continue;
            if (!nodes.ContainsKey(seg))
            {
                var tr = rest[seg];
                nodes[seg] = new Node
                {
                    Name = seg,
                    Parent = tr.parent != null ? Short(tr.parent.name) : null,
                    RestRot = tr.localRotation,
                    RestPos = tr.localPosition,
                };
            }
            var node = nodes[seg];
            switch (b.propertyName)
            {
                case "m_LocalRotation.x": node.Rx = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalRotation.y": node.Ry = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalRotation.z": node.Rz = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalRotation.w": node.Rw = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalPosition.x": node.Px = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalPosition.y": node.Py = AnimationUtility.GetEditorCurve(source, b); break;
                case "m_LocalPosition.z": node.Pz = AnimationUtility.GetEditorCurve(source, b); break;
            }
        }

        // Убедимся, что у всех узлов есть родители в дереве (даже без кривых).
        foreach (var kv in new List<string>(nodes.Keys))
        {
            var n = nodes[kv];
            while (n.Parent != null && !nodes.ContainsKey(n.Parent) && rest.ContainsKey(n.Parent))
            {
                var p = rest[n.Parent];
                nodes[n.Parent] = new Node
                {
                    Name = n.Parent,
                    Parent = p.parent != null ? Short(p.parent.name) : null,
                    RestRot = p.localRotation,
                    RestPos = p.localPosition,
                };
                n = nodes[n.Parent];
            }
        }
        return nodes;
    }

    // Дерево цели: узлы по именам костей сцены, с сохранением пути (TargetPath) ОТНОСИТЕЛЬНО
    // bindingRoot (трансформ Animator'а). Обход в ширину гарантирует parent-first.
    private static Dictionary<string, Node> BuildTargetTree(Transform bindingRoot)
    {
        var nodes = new Dictionary<string, Node>();
        var queue = new Queue<Transform>();
        queue.Enqueue(bindingRoot);
        var paths = new Dictionary<Transform, string>();
        paths[bindingRoot] = "";
        while (queue.Count > 0)
        {
            var t = queue.Dequeue();
            string path = paths[t];
            if (t != bindingRoot)
            {
                nodes[t.name] = new Node
                {
                    Name = t.name,
                    Parent = t.parent != null && t.parent != bindingRoot ? t.parent.name : null,
                    RestRot = t.localRotation,
                    RestPos = t.localPosition,
                    TargetPath = path,
                };
            }
            foreach (Transform c in t)
            {
                paths[c] = path.Length == 0 ? c.name : path + "/" + c.name;
                queue.Enqueue(c);
            }
        }
        return nodes;
    }

    // ---------- Мировые rest/pose ----------

    private static Dictionary<string, Quaternion> ComputeWorldRest(Dictionary<string, Node> nodes)
    {
        var acc = new Dictionary<string, Quaternion>();
        var visited = new HashSet<string>();
        foreach (var kv in nodes) WorldRestRec(kv.Key, nodes, acc, visited);
        return acc;
    }

    private static Quaternion WorldRestRec(string name, Dictionary<string, Node> nodes,
        Dictionary<string, Quaternion> acc, HashSet<string> visited)
    {
        if (acc.TryGetValue(name, out Quaternion q)) return q;
        if (!nodes.TryGetValue(name, out Node n)) return Quaternion.identity;
        Quaternion parent = n.Parent != null ? WorldRestRec(n.Parent, nodes, acc, visited) : Quaternion.identity;
        q = parent * n.RestRot;
        acc[name] = q;
        return q;
    }

    private static Dictionary<string, Quaternion> ComputeTargetWorldRest(Dictionary<string, Node> nodes)
    {
        var acc = new Dictionary<string, Quaternion>();
        foreach (var kv in nodes) // parent-first
        {
            Quaternion parent = kv.Value.Parent != null && acc.ContainsKey(kv.Value.Parent)
                ? acc[kv.Value.Parent] : Quaternion.identity;
            acc[kv.Key] = parent * kv.Value.RestRot;
        }
        return acc;
    }

    private static Dictionary<string, Quaternion> ComputeSourceWorldPose(Dictionary<string, Node> nodes,
        Dictionary<string, Quaternion> rest, float t)
    {
        var acc = new Dictionary<string, Quaternion>();
        foreach (var kv in nodes)
            SourcePoseRec(kv.Key, nodes, acc, t);
        return acc;
    }

    private static Quaternion SourcePoseRec(string name, Dictionary<string, Node> nodes,
        Dictionary<string, Quaternion> acc, float t)
    {
        if (acc.TryGetValue(name, out Quaternion q)) return q;
        if (!nodes.TryGetValue(name, out Node n)) return Quaternion.identity;
        Quaternion local = n.HasRot
            ? new Quaternion(n.Rx.Evaluate(t), n.Ry.Evaluate(t), n.Rz.Evaluate(t), n.Rw.Evaluate(t))
            : n.RestRot;
        Quaternion parent = n.Parent != null ? SourcePoseRec(n.Parent, nodes, acc, t) : Quaternion.identity;
        q = parent * local;
        acc[name] = q;
        return q;
    }

    // Мировая rest-позиция целевой кости (аккумуляция локальных позиций от корня к кости).
    private static Vector3 TargetWorldRestPos(Dictionary<string, Node> nodes,
        Dictionary<string, Quaternion> worldRot, string name)
    {
        var chain = new List<Node>();
        Node n;
        while (name != null && nodes.TryGetValue(name, out n))
        {
            chain.Add(n);
            name = n.Parent;
        }
        chain.Reverse();
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        for (int i = 0; i < chain.Count; i++)
        {
            pos += rot * chain[i].RestPos;
            rot = rot * chain[i].RestRot;
        }
        return pos;
    }

    private static Vector3 ParentWorldRestPos(Dictionary<string, Node> nodes,
        Dictionary<string, Quaternion> worldRot, string parentName)
    {
        if (parentName == null) return Vector3.zero;
        return TargetWorldRestPos(nodes, worldRot, parentName);
    }

    // ---------- Времена ----------

    private static List<float> CollectTimes(Dictionary<string, Node> nodes, float start, float end)
    {
        var set = new SortedSet<float>();
        foreach (var kv in nodes)
        {
            var n = kv.Value;
            AnimationCurve c = n.Rx ?? n.Px;
            if (c == null) continue;
            foreach (var k in c.keys)
                if (k.time >= start - 1e-5f && k.time <= end + 1e-5f) set.Add(k.time);
        }
        var list = new List<float>(set);
        if (list.Count == 0) return list;
        if (list[0] > start) list.Insert(0, start);
        if (list[list.Count - 1] < end) list.Add(end);
        return list;
    }

    // ---------- Запись ----------

    private static void WriteRot(AnimationClip clip, string path, List<Keyframe>[] l)
    {
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalRotation.x"), new AnimationCurve(l[0].ToArray()));
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalRotation.y"), new AnimationCurve(l[1].ToArray()));
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalRotation.z"), new AnimationCurve(l[2].ToArray()));
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalRotation.w"), new AnimationCurve(l[3].ToArray()));
    }

    private static void WritePos(AnimationClip clip, string path, List<Keyframe>[] l)
    {
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalPosition.x"), new AnimationCurve(l[0].ToArray()));
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalPosition.y"), new AnimationCurve(l[1].ToArray()));
        AnimationUtility.SetEditorCurve(clip, Binding(path, "m_LocalPosition.z"), new AnimationCurve(l[2].ToArray()));
    }

    private static EditorCurveBinding Binding(string path, string property)
    {
        return new EditorCurveBinding { path = path, type = typeof(Transform), propertyName = property };
    }

    // ---------- Утилиты ----------

    private static string Short(string name)
    {
        const string prefix = "mixamorig:";
        return name.StartsWith(prefix) ? name.Substring(prefix.Length) : name;
    }

    private static string LastSegment(string path)
    {
        return path.Contains("/") ? path.Substring(path.LastIndexOf('/') + 1) : path;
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
