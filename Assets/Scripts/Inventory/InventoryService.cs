using UnityEngine;
using UnityEngine.InputSystem;

// Единственная точка входа в инвентарь: создаётся сама при загрузке сцены, чтобы не
// приходилось вручную вешать компонент на объект (сцену в этой задаче не правим).
// Держит модель инвентаря, подписан на подбор предметов и применяет эффекты предметов.
[DefaultExecutionOrder(-100)]
public class InventoryService : MonoBehaviour
{
    public static InventoryService Instance { get; private set; }

    public Inventory Inventory { get; private set; }

    // Оружие, которое сейчас в руках. Отдельный слот вне сетки инвентаря.
    public ItemData HandItem => _handItem;

    public event System.Action HandChanged;

    private ItemData _handItem;

    [SerializeField, Min(1)] private int _capacity = Inventory.DefaultCapacity;

    // Демо-предметы нужны только для проверки без ассетов ItemData.
    [SerializeField] private bool _createDemoItems = true;

    // Отладочная клавиша F1: выдаёт предмет без сцены. Включать на время проверки.
    [SerializeField] private bool _enableDebugKey = true;

    [SerializeField] private bool _logActions = true;

    private PlayerHealth _playerHealth;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[Inventory]").AddComponent<InventoryService>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        // Инвентарь должен переживать смену сцен.
        DontDestroyOnLoad(gameObject);

        Inventory = new Inventory(_capacity);
        if (_createDemoItems) DemoItemFactory.CreateAll();
    }

    private void OnEnable()
    {
        PickupEvent.ItemPickedUp += HandleItemPickedUp;
    }

    private void OnDisable()
    {
        PickupEvent.ItemPickedUp -= HandleItemPickedUp;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!_enableDebugKey || Keyboard.current == null) return;
        if (Keyboard.current.f1Key.wasPressedThisFrame) GrantDemoItem();
    }

    // Применяет предмет из слота: оружие — в слот руки, лечащий предмет восстанавливает HP
    // и расходуется. Патроны и улики не применяются и не тратятся.
    public bool UseSlot(int index)
    {
        if (Inventory == null) return false;

        InventorySlot slot = Inventory.GetSlot(index);
        if (slot == null || slot.IsEmpty || slot.Item == null) return false;

        ItemData item = slot.Item;

        if (item.Type == ItemType.Weapon) return EquipWeaponFromSlot(index, item);

        // Только лечение: IsUsable у Ammo/Misc выключен, но проверяем явно, чтобы не тратить их.
        if (item.Type != ItemType.Heal || item.HealAmount <= 0f) return false;

        return Inventory.Use(index, TryApplyEffect);
    }

    // Переносит оружие из сетки в руку. Старое оружие возвращается в инвентарь;
    // если для него нет места — смена отменяется, новое остаётся в сетке.
    private bool EquipWeaponFromSlot(int index, ItemData weapon)
    {
        if (Inventory == null || weapon == null) return false;

        var wc = FindFirstObjectByType<WeaponController>();
        if (wc == null)
        {
            Debug.LogWarning($"[Inventory] WeaponController не найден — «{weapon.DisplayName}» не экипирован.");
            return false;
        }

        // Это же оружие уже в руках — второй экземпляр не трогаем.
        if (_handItem != null && _handItem.Id == weapon.Id) return true;

        ItemData previous = _handItem;

        // Сначала освобождаем ячейку нового оружия, иначе старому может не хватить места.
        if (!Inventory.Remove(index, 1)) return false;

        if (previous != null && !Inventory.Add(previous, 1))
        {
            // Старое не влезло — откатываем перенос, чтобы оружие не потерялось.
            Inventory.Add(weapon, 1);
            if (_logActions)
            {
                Debug.LogWarning($"[Inventory] Нет места вернуть «{previous.DisplayName}» — смена оружия отменена.");
            }

            if (PickupHintUI.Instance == null) PickupHintUI.EnsureExists();
            if (PickupHintUI.Instance != null) PickupHintUI.Instance.Push("Нет места для смены оружия");
            return false;
        }

        wc.EquipWeapon(weapon.Id);
        SetHandItem(weapon);

        if (_logActions) Debug.Log($"[Inventory] В руках: {weapon.DisplayName}.");
        return true;
    }

    private void SetHandItem(ItemData item)
    {
        if (_handItem == item) return;
        _handItem = item;
        HandChanged?.Invoke();
    }

    // Отладочная выдача предмета: ближайший по типу к выбранному, иначе первый в наборе.
    public bool GrantDemoItem(ItemType preferred = ItemType.Heal)
    {
        if (Inventory == null) return false;

        ItemData item = DemoItemFactory.GetFirstOfType(preferred);
        if (item == null && DemoItemFactory.All.Count > 0) item = DemoItemFactory.All[0];
        if (item == null) return false;

        return AddItem(item, 1);
    }

    public bool AddItem(ItemData item, int amount = 1)
    {
        if (Inventory == null || item == null) return false;

        bool added = Inventory.Add(item, amount);

        if (added)
        {
            if (_logActions)
            {
                Debug.Log($"[Inventory] Добавлено: {item.DisplayName} x{amount} " +
                          $"(занято {Inventory.UsedSlotsCount}/{Inventory.Capacity}).");
            }
            return true;
        }

        if (_logActions)
        {
            Debug.LogWarning($"[Inventory] Не влезает: {item.DisplayName} x{amount}. " +
                             "Инвентарь заполнен или предмет не помещается в стек.");
        }

        // Сообщение показываем и при выключенном логе: игрок должен видеть, почему подбор не сработал.
        if (PickupHintUI.Instance == null) PickupHintUI.EnsureExists();
        if (PickupHintUI.Instance != null) PickupHintUI.Instance.Push("Инвентарь заполнен");

        return false;
    }

    private void HandleItemPickedUp(ItemData item, int amount)
    {
        AddItem(item, amount);
    }

    // Применяет эффект предмета. Возвращает false, если эффект не прошёл — тогда предмет
    // не списывается (например, у игрока уже полное здоровье или он мёртв).
    private bool TryApplyEffect(ItemData item)
    {
        if (item == null || !item.IsUsable) return false;

        PlayerHealth health = ResolvePlayerHealth();
        if (health == null)
        {
            Debug.LogWarning("[Inventory] PlayerHealth не найден в сцене — предмет не применён.");
            return false;
        }

        if (health.IsDead) return false;
        if (health.CurrentHealth >= health.MaxHealth)
        {
            if (_logActions) Debug.Log("[Inventory] Здоровье уже полное — предмет не потрачен.");
            return false;
        }

        health.Heal(item.HealAmount);
        if (_logActions) Debug.Log($"[Inventory] Применено: {item.DisplayName} (+{item.HealAmount} HP).");
        return true;
    }

    // Поиск игрока один раз, дальше ссылка кэшируется (по правилам проекта поиск в цикле запрещён).
    private PlayerHealth ResolvePlayerHealth()
    {
        if (_playerHealth != null) return _playerHealth;
        _playerHealth = FindFirstObjectByType<PlayerHealth>();
        return _playerHealth;
    }
}