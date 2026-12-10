using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Разовый инструмент разведки пака Imersa Small Town: раскладка, габариты,
// обзорные кадры без дальнего фона. Сцены проекта не трогает.
// Меню: Tools/Visual/Probe Small Town Layout.
public static class SmallTownProbe
{
    const string ModelPath = "Assets/Models/PSX_Packs/Imersa/Small_Town_Free.fbx";
    const string OutDir = "Assets/Screenshots/probe";
    const int W = 1280, H = 720;

    [MenuItem("Tools/Visual/Probe Small Town Layout", false, 42)]
    static void Probe()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogWarning("[STProbe] нет модели " + ModelPath); return; }

        Scene scene = EditorSceneManager.NewPreviewScene();
        GameObject inst = (GameObject)Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(inst, scene);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.identity;

        foreach (Transform child in inst.transform)
        {
            Renderer[] rs = child.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0)
            {
                Debug.Log("[STProbe] " + child.name + " pos " + Fmt(child.position) + " без рендереров");
                continue;
            }
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            Debug.Log("[STProbe] " + child.name + " pos " + Fmt(child.position) + " частей " + rs.Length + " бокс " + Fmt(b.size) + " центр " + Fmt(b.center));
        }

        Transform backdrop = FindDeep(inst.transform, "Backdrop");
        if (backdrop != null) backdrop.gameObject.SetActive(false);

        MakeLight(scene, new Vector3(40f, 140f, 0f), 1.25f);
        MakeLight(scene, new Vector3(15f, -30f, 0f), 0.5f);

        // общий вид всей сцены
        Bounds all = new Bounds();
        bool init = false;
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (r.transform.IsChildOf(backdrop)) continue;
            if (!init) { all = r.bounds; init = true; } else all.Encapsulate(r.bounds);
        }
        Debug.Log("[STProbe] без фона бокс " + Fmt(all.size) + " центр " + Fmt(all.center));

        Vector3 c = all.center;
        float d = all.extents.magnitude * 1.7f;
        Shot(scene, c + new Vector3(-d * 0.55f, d * 0.55f, -d * 0.75f), c, "layout_iso");
        ShotTop(scene, c + new Vector3(0f, d * 1.2f, 0f), c, "layout_top");
        Shot(scene, c + new Vector3(0f, all.size.y * 0.1f, -d * 0.9f), c, "layout_front");

        Object.DestroyImmediate(inst);
        EditorSceneManager.ClosePreviewScene(scene);
        AssetDatabase.Refresh();
        Debug.Log("[STProbe] готово: " + OutDir);
    }

    // Разовый разбор материалов/текстур, встроенных в FBX Imersa.
    [MenuItem("Tools/Visual/Probe Imersa Materials", false, 43)]
    static void ProbeMaterials()
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
        var texList = new List<Texture2D>();
        var matList = new List<Material>();
        foreach (Object o in all)
        {
            if (o is Texture2D t) texList.Add(t);
            else if (o is Material m) matList.Add(m);
        }
        Debug.Log("[StMat] текстур " + texList.Count + ", материалов " + matList.Count);
        for (int i = 0; i < texList.Count && i < 20; i++)
            Debug.Log("[StMat] T" + i + " " + texList[i].name + " " + texList[i].width + "x" + texList[i].height);

        int withTex = 0;
        var sb = new StringBuilder();
        for (int i = 0; i < matList.Count; i++)
        {
            Material m = matList[i];
            Texture main = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (main == null && m.HasProperty("_MainTex")) main = m.GetTexture("_MainTex");
            if (main != null) withTex++;
            if (i < 25)
                sb.Append("\n[StMat] M").Append(i).Append(' ').Append(m.name)
                  .Append(" sh=").Append(m.shader != null ? m.shader.name : "null")
                  .Append(" tex=").Append(main != null ? main.name : "-")
                  .Append(" col=").Append(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")
                  .Append(" main=").Append(m.HasProperty("_MainColor") ? m.GetColor("_MainColor").ToString() : "-");
        }
        Debug.Log("[StMat] с текстурой " + withTex + " из " + matList.Count + sb);
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static string Fmt(Vector3 v)
    {
        return v.x.ToString("0.0") + "x" + v.y.ToString("0.0") + "x" + v.z.ToString("0.0");
    }

    static void Shot(Scene scene, Vector3 pos, Vector3 target, string name)
    {
        var camGo = new GameObject("ProbeCam");
        SceneManager.MoveGameObjectToScene(camGo, scene);
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.57f, 0.60f, 1f);
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 2000f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
        Save(cam, OutDir + "/" + name + ".png");
        Object.DestroyImmediate(camGo);
    }

    static void ShotTop(Scene scene, Vector3 pos, Vector3 target, string name)
    {
        var camGo = new GameObject("ProbeCam");
        SceneManager.MoveGameObjectToScene(camGo, scene);
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.57f, 0.60f, 1f);
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 2000f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.forward);
        Save(cam, OutDir + "/" + name + ".png");
        Object.DestroyImmediate(camGo);
    }

    static void MakeLight(Scene scene, Vector3 euler, float intensity)
    {
        var go = new GameObject("ProbeLight");
        SceneManager.MoveGameObjectToScene(go, scene);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = Color.white;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        go.transform.rotation = Quaternion.Euler(euler);
    }

    static void Save(Camera cam, string path)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        try
        {
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0f, 0f, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
    }
}
