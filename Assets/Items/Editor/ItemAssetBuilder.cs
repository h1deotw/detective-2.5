using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Создаёт ассеты ItemData с моделями, иконками и описаниями по брифу задачи 4 (хвост).
// Запуск: Assets > Items > Build Item Assets. Повторный запуск перезаписывает существующие.
public static class ItemAssetBuilder
{
    private const string ItemsFolder = "Assets/Resources/Items";
    private const string IconFolder = "Assets/Resources/UI/Icons";

    private struct Def
    {
        public string Id;
        public string Name;
        public ItemType Type;
        public Vector2Int Size;
        public int MaxStack;
        public float Heal;
        public int Ammo;
        public string Icon;
        public string Model;
        public string Description;
    }

    [MenuItem("Assets/Items/Build Item Assets")]
    public static void Build()
    {
        var defs = new List<Def>
        {
            new Def { Id = "ammo_9mm", Name = "Патроны 9mm", Type = ItemType.Ammo, Size = new Vector2Int(2, 1),
                MaxStack = 4, Ammo = 4, Icon = "ammo_9mm",
                Model = "Assets/Models/Weapons/9mm-ammobox-psx/source/9mm AmmoBox.fbx",
                Description = "Девять миллиметров. Достаточно, чтобы закончить неудобный разговор." },
            new Def { Id = "revolver", Name = "Револьвер", Type = ItemType.Weapon, Size = new Vector2Int(2, 1),
                MaxStack = 1, Icon = "revolver",
                Model = "Assets/Prefabs/Items/Models/revolver.prefab",
                Description = "Шесть патронов и много вопросов без ответов." },
            new Def { Id = "pills", Name = "Таблетки", Type = ItemType.Heal, Size = new Vector2Int(1, 1),
                MaxStack = 3, Heal = 25f, Icon = "pills",
                Model = "Assets/Models/Props/Misc/psx-motel-3d-pickups-full-pack/detailed/fbx/SM_Motel_PillBottle.fbx",
                Description = "Блистер обезболивающих. Снимают боль на время." },
            new Def { Id = "syringe", Name = "Шприц", Type = ItemType.Heal, Size = new Vector2Int(1, 1),
                MaxStack = 1, Heal = 50f, Icon = "syringe",
                Model = "Assets/Models/Props/Misc/PSX-Syringe/Syringe/Syringe.fbx",
                Description = "Медицинский шприц. Обезболивающее для тяжёлых случаев." },
        };

        EnsureFolder(ItemsFolder);

        for (int i = 0; i < defs.Count; i++)
        {
            EnsureSprite(defs[i].Icon);
        }

        for (int i = 0; i < defs.Count; i++)
        {
            Def d = defs[i];
            string path = $"{ItemsFolder}/{d.Id}.asset";

            var asset = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            bool created = asset == null;
            if (created) asset = ScriptableObject.CreateInstance<ItemData>();

            asset.Configure(
                d.Id, d.Name, d.Type, LoadIcon(d.Icon),
                stackable: d.MaxStack > 1, maxStack: d.MaxStack,
                healAmount: d.Heal, ammoAmount: d.Ammo,
                description: d.Description, size: d.Size);

            SetField(asset, "_model", AssetDatabase.LoadAssetAtPath<GameObject>(d.Model));

            if (created) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ItemAssetBuilder] Готово: {defs.Count} предметов в {ItemsFolder}.");
    }

    private static Sprite LoadIcon(string name)
    {
        string path = $"{IconFolder}/{name}.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) return null;
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }

    // Иконки предметов могут прийти как обычные текстуры — переводим их в Sprite (Single),
    // иначе в поле Icon спрайт не подставляется. Меши/текстуры моделей это не затрагивает.
    private static void EnsureSprite(string name)
    {
        string path = $"{IconFolder}/{name}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        bool dirty = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            dirty = true;
        }

        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            dirty = true;
        }

        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            dirty = true;
        }

        if (dirty) importer.SaveAndReimport();
    }

    private static void SetField(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
