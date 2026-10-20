using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Создаёт 10 ассетов ItemData с моделями, иконками и описаниями по брифу задачи 4 (хвост).
// Запуск: Assets > Items > Build Item Assets. Повторный запуск перезаписывает существующие.
public static class ItemAssetBuilder
{
    private const string ItemsFolder = "Assets/Resources/Items";
    private const string Icon64 = "Assets/Models/Props/Misc/psx-pack/psx-motel-pickup-icons-icons/psx-motel-pickup-icons/64";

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
            new Def { Id = "medkit", Name = "Аптечка", Type = ItemType.Heal, Size = new Vector2Int(2, 2),
                MaxStack = 1, Heal = 35f, Icon = "pill_bottle",
                Model = "Assets/Models/Props/Misc/psx-motel-3d-pickups-full-pack/detailed/fbx/SM_Motel_PillBottle.fbx",
                Description = "Медицинский набор. Бинт, йод и робкая надежда дожить до утра." },
            new Def { Id = "ammo_12ga", Name = "Патроны 12ga", Type = ItemType.Ammo, Size = new Vector2Int(1, 1),
                MaxStack = 4, Ammo = 4, Icon = "cash_box",
                Model = "Assets/Models/Weapons/12-buckshot-box-psx/source/12 buckshot Ammo box.fbx",
                Description = "Коробка картечи. Хороша, когда спрашивать уже не хочется." },
            new Def { Id = "ammo_9mm", Name = "Патроны 9mm", Type = ItemType.Ammo, Size = new Vector2Int(1, 1),
                MaxStack = 4, Ammo = 4, Icon = "battery",
                Model = "Assets/Models/Weapons/9mm-ammobox-psx/source/9mm AmmoBox.fbx",
                Description = "Девять миллиметров. Достаточно, чтобы закончить неудобный разговор." },
            new Def { Id = "revolver", Name = "Револьвер", Type = ItemType.Weapon, Size = new Vector2Int(2, 2),
                MaxStack = 1, Icon = "key_board",
                Model = "Assets/Models/Weapons/psx-revolver/source/Low Poly Revolver Practice.fbx",
                Description = "Шесть патронов и много вопросов без ответов." },
            new Def { Id = "shotgun", Name = "Дробовик", Type = ItemType.Weapon, Size = new Vector2Int(3, 2),
                MaxStack = 1, Icon = "cash_box",
                Model = "Assets/Models/Weapons/psx-shotgun/source/Shotgun.fbx",
                Description = "Аргумент, который не переспрашивает дважды." },
            new Def { Id = "kitchen_knife", Name = "Кухонный нож", Type = ItemType.Weapon, Size = new Vector2Int(1, 2),
                MaxStack = 1, Icon = "disposable_razor",
                Model = "Assets/Models/Weapons/psx-kitchen-knife/source/Kitchen Knife/Kitchen Knife.fbx",
                Description = "Слишком чистый для кухни, где всё пошло не так." },
            new Def { Id = "meyers_knife", Name = "Нож Майерса", Type = ItemType.Weapon, Size = new Vector2Int(1, 2),
                MaxStack = 1, Icon = "disposable_razor",
                Model = "Assets/Models/Weapons/ps1-michael-myers-knife/source/ps1-meyers-knife-a.fbx",
                Description = "Тусклый, тяжёлый, знал больше, чем должен был." },
            new Def { Id = "newspaper", Name = "Газета", Type = ItemType.Weapon, Size = new Vector2Int(2, 2),
                MaxStack = 1, Icon = "newspaper",
                Model = "Assets/Models/Props/Clutter/psx-style-newspaper/source/Newspaper.fbx",
                Description = "Чужие заголовки. Кто-то читал их слишком внимательно." },
            new Def { Id = "vhs_tape", Name = "VHS-кассета", Type = ItemType.Weapon, Size = new Vector2Int(1, 1),
                MaxStack = 1, Icon = "vhs_tape",
                Model = "Assets/Models/Props/Electronics/psx-vhs-tape/source/Vhs_Tape_FREE.fbx",
                Description = "Плёнка помнит всё, что предпочли бы стереть." },
            new Def { Id = "bible", Name = "Библия", Type = ItemType.Weapon, Size = new Vector2Int(2, 2),
                MaxStack = 1, Icon = "folded_note",
                Model = "Assets/Models/Props/Clutter/psx-holy-bible/source/HOLY BIBLE FREE.fbx",
                Description = "Тяжёлая книга о прощении. В Харлоу-Бей её носят не только для чтения." }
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
        string path = $"{Icon64}/{name}.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) return null;
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }

    // Иконки motel-пака импортированы как обычные текстуры — переводим их в Sprite (Single),
    // иначе в поле Icon спрайт не подставляется. Меши/текстуры моделей это не затрагивает.
    private static void EnsureSprite(string name)
    {
        string path = $"{Icon64}/{name}.png";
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
