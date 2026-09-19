using UnityEngine;
using UnityEditor;

// Подготовка Character.obj к AutoRig:
//  - ставит меш в сцену, масштабирует ровно в 1.9 м (как прежний персонаж),
//  - ставит ступни на землю, вешает материал,
//  - выделяет объект, чтобы осталось лишь открыть Window -> AutoRig Light и нажать View Bones/Rig.
public static class PrepareAutoRig
{
    const float TargetHeight = 1.9f;
    const string ObjPath = "Assets/Models/Characters/Player/Character.obj";
    const string TexPath = "Assets/Models/Characters/Player/DiffuseMap.png";
    const string MatPath = "Assets/Models/Characters/Player/PlayerMat.mat";

    [MenuItem("Tools/Detective/1. Prepare OBJ for AutoRig")]
    public static void Run()
    {
        var go = LoadMesh(ObjPath, "Player_ForAutoRig");
        if (go == null) return;

        // Масштаб: высота OBJ -> ровно 1.9 м
        var rend = go.GetComponentInChildren<MeshRenderer>();
        if (rend != null)
        {
            var bounds = rend.bounds;
            float h = bounds.size.y;
            if (h > 0.0001f)
            {
                float s = TargetHeight / h;
                go.transform.localScale = Vector3.one * s;
                rend = go.GetComponentInChildren<MeshRenderer>();
                bounds = rend.bounds;
                Debug.LogWarning("[PrepareAutoRig] высота меша=" + h.ToString("F3") +
                                 " -> scale=" + s.ToString("F5") +
                                 " (итог=" + bounds.size.y.ToString("F3") + " м)");
            }
        }

        // Ступни на пол
        var ground = GameObject.Find("Ground");
        float groundY = ground != null ? ground.transform.position.y : 0f;
        if (rend != null)
        {
            var b = rend.bounds;
            var p = go.transform.position;
            p.y += groundY - b.min.y;
            go.transform.position = p;
        }

        go.transform.rotation = Quaternion.identity;
        go.transform.position = new Vector3(go.transform.position.x, groundY, go.transform.position.z);

        // Материал из текстуры
        AssignMaterial(go);

        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        Debug.LogWarning("[PrepareAutoRig] готово: '" + go.name + "' выделен. " +
                         "Дальше: Window -> AutoRig Light -> View Bones -> (плотность/структура) -> Rig. " +
                         "Поставь галку Save Mesh, чтобы результат сохранился.");
    }

    static GameObject LoadMesh(string objPath, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (prefab == null)
        {
            Debug.LogError("[PrepareAutoRig] не найден OBJ: " + objPath);
            return null;
        }
        var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
        var parent = stage != null ? stage.prefabContentsRoot.transform : null;
        var go = (GameObject)UnityEngine.Object.Instantiate(prefab, parent);
        go.name = name;
        return go;
    }

    static void AssignMaterial(GameObject go)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (existing == null)
        {
            string[] shaders = { "Universal Render Pipeline/Lit", "Standard" };
            Shader shader = null;
            foreach (var n in shaders)
            {
                shader = Shader.Find(n);
                if (shader != null) break;
            }
            if (shader == null) return;

            existing = new Material(shader);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (tex != null) existing.mainTexture = tex;
            AssetDatabase.CreateAsset(existing, MatPath);
        }

        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r.sharedMaterials == null || r.sharedMaterials.Length == 0)
                r.sharedMaterial = existing;
        }
    }
}