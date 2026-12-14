using System.Collections.Generic;
using UnityEngine;

// Источник предметов для инвентаря. В первую очередь подхватывает ассеты ItemData из
// Assets/Resources/Items (там лежат боевые предметы с моделями, иконками и описаниями).
// Если ассетов нет (например, проверка на пустом проекте) — создаёт простые демо-предметы,
// чтобы инвентарь и подбор можно было проверить без сцены.
public static class DemoItemFactory
{
    private const string ItemsResourcePath = "Items";

    private static readonly List<ItemData> _items = new List<ItemData>();
    private static bool _loaded;

    public static IReadOnlyList<ItemData> All => _items;

    // Создаёт набор предметов один раз. Сначала ищет ассеты в Resources, иначе — демо-набор.
    public static List<ItemData> CreateAll()
    {
        if (_loaded) return _items;
        _loaded = true;

        ItemData[] assets = Resources.LoadAll<ItemData>(ItemsResourcePath);
        if (assets != null && assets.Length > 0)
        {
            for (int i = 0; i < assets.Length; i++) _items.Add(assets[i]);
            return _items;
        }

        // Лечебные предметы не стакаются: в одном слоте максимум один, иначе не видно, сколько
        // осталось при 100% здоровья. Патроны по-прежнему стакаются.
        _items.Add(Create("pills", "Таблетки", ItemType.Heal, false, 3, 25f));
        _items.Add(Create("ammo_box", "Коробка патронов", ItemType.Ammo, true, 6, 0f, 12));
        _items.Add(Create("revolver", "Револьвер", ItemType.Weapon, false, 1));

        return _items;
    }

    // Предмет заданного типа для сценарного объекта, у которого не назначен ассет.
    public static ItemData GetFirstOfType(ItemType type)
    {
        CreateAll();
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i] != null && _items[i].Type == type) return _items[i];
        }

        return null;
    }

    private static ItemData Create(string id, string displayName, ItemType type,
        bool stackable, int maxStack, float healAmount = 0f, int ammoAmount = 0)
    {
        var item = ScriptableObject.CreateInstance<ItemData>();
        item.name = "ItemData_" + id;
        item.Configure(id, displayName, type, null, stackable, maxStack, healAmount, ammoAmount);
        return item;
    }
}
