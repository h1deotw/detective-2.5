using UnityEngine;

// Тип предмета. Определяет, что предмет делает при использовании.
public enum ItemType
{
    Weapon,
    Ammo,
    Heal
}

// Описание предмета. Обычно создаётся как ассет через Create > Inventory > Item Data,
// но поддерживает и создание в рантайме (демо-набор, юнит-тесты) через Configure.
[CreateAssetMenu(menuName = "Inventory/Item Data", fileName = "ItemData")]
public class ItemData : ScriptableObject
{
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private Sprite _icon;
    [SerializeField] private ItemType _type;
    [SerializeField] private bool _stackable = true;
    [SerializeField] private int _maxStack = 1;
    [SerializeField] private float _healAmount;
    [SerializeField] private int _ammoAmount;

    public string Id => _id;
    public string DisplayName => _displayName;
    public Sprite Icon => _icon;
    public ItemType Type => _type;

    // Предмет стакается, только если разрешена стакабельность и в стек больше одной штуки.
    public bool Stackable => _stackable && _maxStack > 1;
    public int MaxStack => Mathf.Max(1, _maxStack);
    public float HealAmount => _healAmount;
    public int AmmoAmount => _ammoAmount;

    // Применить предмет можно только если это лечащий предмет с ненулевым эффектом.
    // Оружие и патроны пока просто лежат в инвентаре.
    public bool IsUsable => _type == ItemType.Heal && _healAmount > 0f;

    // Заполняет поля предмета, созданного в рантайме. Для обычных предметов значения
    // задаются в инспекторе, этот метод нужен демо-набору и юнит-тестам.
    public void Configure(string id, string displayName, ItemType type, Sprite icon = null,
        bool stackable = true, int maxStack = 1, float healAmount = 0f, int ammoAmount = 0)
    {
        _id = id;
        _displayName = displayName;
        _type = type;
        _icon = icon;
        _stackable = stackable;
        _maxStack = maxStack;
        _healAmount = healAmount;
        _ammoAmount = ammoAmount;
    }
}
