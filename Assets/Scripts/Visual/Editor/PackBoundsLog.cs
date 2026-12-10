using System.Text;
using UnityEditor;
using UnityEngine;

// Разовый инструмент: пишет в консоль габариты и центр моделей паков.
// Меню: Tools/Visual/Log Pack Bounds.
public static class PackBoundsLog
{
    [MenuItem("Tools/Visual/Log Pack Bounds", false, 41)]
    static void LogBounds()
    {
        string[] folders =
        {
            "Assets/Models/PSX_Packs/Zonpsx",
            "Assets/Models/PSX_Packs/Imersa",
            "Assets/Models/PSX_Packs/Zenthrall"
        };
        StringBuilder sb = new StringBuilder("[Bounds]");
        foreach (string folder in folders)
        {
            string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { folder });
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (prefab == null) continue;
                Renderer[] rends = prefab.GetComponentsInChildren<Renderer>(true);
                if (rends.Length == 0) continue;
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                sb.Append("\n").Append(System.IO.Path.GetFileNameWithoutExtension(p))
                  .Append(" size=").Append(Fmt(b.size))
                  .Append(" center=").Append(Fmt(b.center))
                  .Append(" rotEuler=").Append(Fmt(prefab.transform.rotation.eulerAngles));
            }
        }
        Debug.Log(sb.ToString());
    }

    static string Fmt(Vector3 v)
    {
        return "(" + v.x.ToString("0.0") + "," + v.y.ToString("0.0") + "," + v.z.ToString("0.0") + ")";
    }
}
