using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Разовый инструмент разведки: рендерит модель с четырёх сторон,
// чтобы понять, какой стороной у неё фасад (вывеска/дверь).
// Меню: Tools/Visual/Probe Building Orientation. Сцену проекта не трогает.
public static class ModelOrientationProbe
{
    const string OutDir = "Assets/Screenshots/probe";
    const int Size = 640;

    [MenuItem("Tools/Visual/Probe Building Orientation", false, 40)]
    static void Probe()
    {
        Directory.CreateDirectory(OutDir);
        ProbeOne("Assets/Models/PSX_Packs/Zenthrall/PSX_Commercial_PizzaRestaurant.fbx", "pizza");
        ProbeOne("Assets/Models/PSX_Packs/Zenthrall/PSX_KitPrefab_SidingHouse.fbx", "house");
        ProbeOne("Assets/Models/PSX_Packs/Zonpsx/PBP1_Building3.fbx", "far3");
        ProbeOne("Assets/Models/PSX_Packs/Zonpsx/PBP1_Corner1.fbx", "corner1");
        AssetDatabase.Refresh();
        Debug.Log("[Probe] готово: " + OutDir);
    }

    static void ProbeOne(string path, string tag)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Probe] нет префаба " + path); return; }

        Scene scene = EditorSceneManager.NewPreviewScene();
        GameObject inst = (GameObject)Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(inst, scene);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = prefab.transform.rotation;

        Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        Vector3 c = b.center;
        float d = b.extents.magnitude * 2.2f;

        var camGo = new GameObject("ProbeCam");
        SceneManager.MoveGameObjectToScene(camGo, scene);
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.57f, 0.60f, 1f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;

        MakeLight(scene, new Vector3(30f, -40f, 0f), 1.1f);
        MakeLight(scene, new Vector3(20f, 140f, 0f), 0.5f);

        string[] names = { "minusX", "plusX", "minusZ", "plusZ" };
        Vector3[] dirs = { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
        for (int i = 0; i < dirs.Length; i++)
        {
            Vector3 pos = c + dirs[i] * d + Vector3.up * (b.size.y * 0.25f);
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(c - pos, Vector3.up);
            Save(cam, OutDir + "/" + tag + "_" + names[i] + ".png");
        }

        Object.DestroyImmediate(inst);
        EditorSceneManager.ClosePreviewScene(scene);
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
        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 1;
        var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        try
        {
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
    }
}
