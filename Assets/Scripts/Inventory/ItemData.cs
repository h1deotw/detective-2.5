using UnityEngine;

// Тип предмета. Определяет, что предмет делает при использовании.
public enum ItemType
{
    Weapon,
    Ammo,
    Heal,
    // Нейтральный тип для улик/мусора: не лечит и не экипируется.
    Misc
}

// Описание предмета. Обычно создаётся как ассет через Create > Inventory > Item Data,
// но поддерживает и создание в рантайме (демо-набор, юнит-тесты) через Configure.
[CreateAssetMenu(menuName = "Inventory/Item Data", fileName = "ItemData")]
public class ItemData : ScriptableObject
{
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField, TextArea] private string _description;
    [SerializeField] private Sprite _icon;
    [SerializeField] private ItemType _type;
    [SerializeField] private bool _stackable = true;
    [SerializeField] private int _maxStack = 1;
    [SerializeField] private float _healAmount;
    [SerializeField] private int _ammoAmount;
    // Размер карточки предмета в ячейках сетки инвентаря (ширина x высота).
    [SerializeField] private Vector2Int _size = new Vector2Int(1, 1);
    // Модель для 3D-превью в слоте: FBX/префаб с мешем предмета.
    [SerializeField] private GameObject _model;

    public string Id => _id;
    public string DisplayName => _displayName;
    public string Description => _description;
    public Sprite Icon => _icon;
    public ItemType Type => _type;
    public GameObject Model => _model;

    // Размер не может быть меньше 1x1 — некорректные значения в ассете не ломают сетку.
    public Vector2Int Size => new Vector2Int(Mathf.Max(1, _size.x), Mathf.Max(1, _size.y));

    // Предмет стакается, только если разрешена стакабельность и в стек больше одной штуки.
    public bool Stackable => _stackable && _maxStack > 1;
    public int MaxStack => Mathf.Max(1, _maxStack);
    public float HealAmount => _healAmount;
    public int AmmoAmount => _ammoAmount;

    // "Использовать" показывается для лечения с ненулевым эффектом
    // и для оружия (оно экипируется в слот руки).
    public bool IsUsable => (_type == ItemType.Heal && _healAmount > 0f) || _type == ItemType.Weapon;

    // Заполняет поля предмета, созданного в рантайме. Для обычных предметов значения
    // задаются в инспекторе, этот метод нужен демо-набору и юнит-тестам.
    public void Configure(string id, string displayName, ItemType type, Sprite icon = null,
        bool stackable = true, int maxStack = 1, float healAmount = 0f, int ammoAmount = 0,
        string description = null, Vector2Int size = default)
    {
        _id = id;
        _displayName = displayName;
        _type = type;
        _icon = icon;
        _stackable = stackable;
        _maxStack = maxStack;
        _healAmount = healAmount;
        _ammoAmount = ammoAmount;
        _description = description;
        _size = size;
    }
}
