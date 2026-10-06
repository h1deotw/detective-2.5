using System.Collections.Generic;
using UnityEngine;

// Демо-предметы, создаваемые в рантайме. Нужны потому, что .asset-файлы ItemData в рамках
// задачи не создаются, а проверить инвентарь и подбор без предметов нельзя.
// В боевой сборке демо-набор не нужен — тогда в инспекторе выключается _createDemoItems.
public static class DemoItemFactory
{
    private static readonly List<ItemData> _items = new List<ItemData>();

    public static IReadOnlyList<ItemData> All => _items;

    // Создаёт демо-набор один раз. Тип подбора — по требованию: аптечка, патроны, оружие.
    public static List<ItemData> CreateAll()
    {
        if (_items.Count > 0) return _items;

        // Аптечка не стакается: в одном слоте максимум одна, иначе не видно, сколько
        // осталось при 100% здоровья. Патроны по-прежнему стакаются.
        _items.Add(Create("medkit", "Аптечка", ItemType.Heal, false, 1, 35f));
        _items.Add(Create("ammo_box", "Коробка патронов", ItemType.Ammo, true, 4, 0f, 12));
        _items.Add(Create("revolver", "Револьвер", ItemType.Weapon, false, 1));

        return _items;
    }

    // Предмет заданного типа для сценарного объекта, у которого не назначен ассет.
    public static ItemData GetFirstOfType(ItemType type)
    {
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