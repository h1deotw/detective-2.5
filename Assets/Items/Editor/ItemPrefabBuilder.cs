using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Создаёт 10 префабов pickup-предметов в Assets/Prefabs/Items.
// За основу берётся ObjectPrefab из EndlessExistence (EE_Object + ObjectContainer +
// InteractionSensor), в него подставляется FBX-модель предмета и добавляется InventoryPickup
// со ссылкой на ItemData. Запуск: Assets > Items > Build Item Prefabs.
public static class ItemPrefabBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs/Items";
    private const string BasePrefab = "Assets/EndlessExistence/Item Interaction/Prefabs/ObjectPrefab/ObjectPrefab.prefab";
    private const string ItemsFolder = "Assets/Resources/Items";

    private static readonly (string Id, string Model)[] Items =
    {
        ("medkit", "Assets/Models/Props/Misc/psx-motel-3d-pickups-full-pack/detailed/fbx/SM_Motel_PillBottle.fbx"),
        ("ammo_12ga", "Assets/Models/Weapons/12-buckshot-box-psx/source/12 buckshot Ammo box.fbx"),
        ("ammo_9mm", "Assets/Models/Weapons/9mm-ammobox-psx/source/9mm AmmoBox.fbx"),
        ("revolver", "Assets/Models/Weapons/psx-revolver/source/Low Poly Revolver Practice.fbx"),
        ("shotgun", "Assets/Models/Weapons/psx-shotgun/source/Shotgun.fbx"),
        ("kitchen_knife", "Assets/Models/Weapons/psx-kitchen-knife/source/Kitchen Knife/Kitchen Knife.fbx"),
        ("meyers_knife", "Assets/Models/Weapons/ps1-michael-myers-knife/source/ps1-meyers-knife-a.fbx"),
        ("newspaper", "Assets/Models/Props/Clutter/psx-style-newspaper/source/Newspaper.fbx"),
        ("vhs_tape", "Assets/Models/Props/Electronics/psx-vhs-tape/source/Vhs_Tape_FREE.fbx"),
        ("bible", "Assets/Models/Props/Clutter/psx-holy-bible/source/HOLY BIBLE FREE.fbx")
    };

    [MenuItem("Assets/Items/Build Item Prefabs")]
    public static void Build()
    {
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab);
        if (basePrefab == null)
        {
            Debug.LogError($"[ItemPrefabBuilder] Не найден базовый префаб: {BasePrefab}");
            return;
        }

        EnsureFolder(PrefabsFolder);
        int built = 0;

        for (int i = 0; i < Items.Length; i++)
        {
            string id = Items[i].Id;
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>($"{ItemsFolder}/{id}.asset");
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Items[i].Model);
            if (item == null || model == null)
            {
                Debug.LogWarning($"[ItemPrefabBuilder] Пропущен {id}: item={item != null}, model={model != null}");
                continue;
            }

            string path = $"{PrefabsFolder}/{id}.prefab";
            var root = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            root.name = id;

            ReplaceMesh(root, model);
            AttachPickup(root, item);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            built++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ItemPrefabBuilder] Готово: {built} префабов в {PrefabsFolder}.");
    }

    // Заменяет демо-меш (Sphere) на модель предмета: меш-объект называется DemoMesh.
    private static void ReplaceMesh(GameObject root, GameObject model)
    {
        Transform demo = FindDeep(root.transform, "DemoMesh");
        Transform holder = FindDeep(root.transform, "ObjectMeshHolder");
        if (holder == null) holder = root.transform;

        if (demo != null) Object.DestroyImmediate(demo.gameObject);

        GameObject instance = Object.Instantiate(model, holder);
        instance.name = model.name;
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
    }

    private static void AttachPickup(GameObject root, ItemData item)
    {
        var pickup = root.GetComponent<InventoryPickup>();
        if (pickup == null) pickup = root.AddComponent<InventoryPickup>();

        var so = new SerializedObject(pickup);
        so.FindProperty("_item").objectReferenceValue = item;
        so.FindProperty("_amount").intValue = 1;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }

        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
