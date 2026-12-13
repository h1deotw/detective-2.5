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

    // Z — быстрое лечение: первая аптечка из инвентаря без открытия панели.
    [SerializeField] private Key _healKey = Key.Z;
    [SerializeField, Min(0f)] private float _healCooldown = 0.35f;

    private float _nextHealTime;

    private PlayerHealth _playerHealth;
    private WeaponController _weaponController;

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
        if (_createDemoItems)
        {
            DemoItemFactory.CreateAll();

            // Тестовый предмет для контекстного меню: таблетки лежат в инвентаре при старте.
            ItemData testItem = FindDemoItem("pills");
            if (testItem != null) Inventory.Add(testItem, 1);
        }
    }

    // Ищет демо-предмет по id — для точечной выдачи без изменения фабрики.
    private static ItemData FindDemoItem(string id)
    {
        var all = DemoItemFactory.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && all[i].Id == id) return all[i];
        }

        return null;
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
        // Пауза: лечение и отладочные клавиши не срабатывают.
        if (UiInputLock.Blocked) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (_enableDebugKey && keyboard.f1Key.wasPressedThisFrame) GrantDemoItem();

        if (keyboard[_healKey].wasPressedThisFrame) TryQuickHeal();
    }

    // Z — быстрое лечение без открытия инвентаря. Кулдаун не даёт потратить
    // весь запас аптечек одним зажатием.
    public bool TryQuickHeal()
    {
        if (Inventory == null) return false;
        if (Time.unscaledTime < _nextHealTime) return false;

        PlayerHealth health = ResolvePlayerHealth();
        if (health == null || health.IsDead) return false;

        if (health.CurrentHealth >= health.MaxHealth)
        {
            PushHint("Здоровье полное");
            _nextHealTime = Time.unscaledTime + _healCooldown;
            return false;
        }

        if (UseFirstHealSlot())
        {
            _nextHealTime = Time.unscaledTime + _healCooldown;
            return true;
        }

        PushHint("Нет аптечки");
        _nextHealTime = Time.unscaledTime + _healCooldown;
        return false;
    }

    // Первая аптечка из сетки или быстрых слотов. Порядок: сетка сверху вниз, потом слоты.
    private bool UseFirstHealSlot()
    {
        for (int i = 0; i < Inventory.Capacity; i++)
        {
            InventorySlot slot = Inventory.GetSlot(i);
            if (slot == null || slot.IsEmpty || slot.Item == null) continue;
            if (slot.Item.Type != ItemType.Heal || slot.Item.HealAmount <= 0f) continue;
            if (UseSlot(i)) return true;
        }

        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            InventorySlot slot = Inventory.GetQuickSlot(i);
            if (slot == null || slot.IsEmpty || slot.Item == null) continue;
            if (slot.Item.Type != ItemType.Heal || slot.Item.HealAmount <= 0f) continue;
            if (UseQuickSlot(i)) return true;
        }

        return false;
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

    // Применяет предмет из быстрого слота: оружие берётся в руки, лечение расходуется.
    // Патроны и улики из быстрого слота не применяются.
    public bool UseQuickSlot(int quickIndex)
    {
        if (Inventory == null) return false;

        InventorySlot slot = Inventory.GetQuickSlot(quickIndex);
        if (slot == null || slot.IsEmpty || slot.Item == null) return false;

        ItemData item = slot.Item;

        if (item.Type == ItemType.Weapon) return EquipWeaponFromQuickSlot(quickIndex, item);
        if (item.Type != ItemType.Heal || item.HealAmount <= 0f) return false;

        return Inventory.UseQuickSlot(quickIndex, TryApplyEffect);
    }

    // Кладёт предмет из сетки в быстрый слот. quickIndex < 0 — первый свободный слот.
    public bool EquipSlotToQuickSlot(int cellIndex, int quickIndex = -1)
    {
        if (Inventory == null) return false;

        if (quickIndex < 0) quickIndex = FindFreeQuickSlot();
        if (quickIndex < 0)
        {
            PushHint("Все быстрые слоты заняты");
            return false;
        }

        if (!Inventory.TryEquipToQuickSlot(cellIndex, quickIndex))
        {
            PushHint("Предмет не помещается в быстрый слот");
            return false;
        }

        if (_logActions) Debug.Log($"[Inventory] Предмет в быстром слоте {quickIndex + 1}.");
        return true;
    }

    // Возвращает предмет из быстрого слота обратно в сетку.
    public bool UnequipQuickSlot(int quickIndex)
    {
        if (Inventory == null) return false;

        InventorySlot quick = Inventory.GetQuickSlot(quickIndex);
        if (quick == null || quick.IsEmpty) return false;

        if (!Inventory.TryUnequipFromQuickSlot(quickIndex))
        {
            PushHint("В инвентаре нет места");
            return false;
        }

        if (_logActions) Debug.Log($"[Inventory] Снято с быстрого слота {quickIndex + 1}.");
        return true;
    }

    private int FindFreeQuickSlot()
    {
        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            InventorySlot slot = Inventory.GetQuickSlot(i);
            if (slot != null && slot.IsEmpty) return i;
        }

        return -1;
    }

    // Переносит оружие из сетки в руку. Старое оружие возвращается в инвентарь;
    // если для него нет места — смена отменяется, новое остаётся в сетке.
    private bool EquipWeaponFromSlot(int index, ItemData weapon)
    {
        if (Inventory == null || weapon == null) return false;

        WeaponController wc = ResolveWeaponController();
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

    // Берёт оружие из быстрого слота в руки. Старое оружие возвращается в сетку.
    private bool EquipWeaponFromQuickSlot(int quickIndex, ItemData weapon)
    {
        if (Inventory == null || weapon == null) return false;
        if (_handItem != null && _handItem.Id == weapon.Id) return true;

        WeaponController wc = ResolveWeaponController();
        if (wc == null)
        {
            Debug.LogWarning($"[Inventory] WeaponController не найден — «{weapon.DisplayName}» не экипирован.");
            return false;
        }

        ItemData previous = _handItem;
        // Место проверяем до изъятия: если старое оружие не вернуть, ничего не меняем.
        if (previous != null && !Inventory.CanAdd(previous, 1))
        {
            PushHint("Нет места для смены оружия");
            return false;
        }

        if (!Inventory.RemoveFromQuickSlot(quickIndex, 1)) return false;
        if (previous != null) Inventory.Add(previous, 1);

        wc.EquipWeapon(weapon.Id);
        SetHandItem(weapon);

        if (_logActions) Debug.Log($"[Inventory] В руках: {weapon.DisplayName} (быстрый слот {quickIndex + 1}).");
        return true;
    }

    // Выбрасывает всё содержимое ячейки сетки в мир: снимает стак и создаёт подбираемый объект.
    public bool DropSlot(int cellIndex)
    {
        if (Inventory == null) return false;

        InventorySlot slot = Inventory.GetSlot(cellIndex);
        if (slot == null || slot.IsEmpty || slot.Item == null) return false;

        ItemData item = slot.Item;
        int amount = slot.Count;
        if (!Inventory.Remove(cellIndex, amount)) return false;

        // Выброшенное оружие не должно остаться в руках копией.
        if (_handItem == item)
        {
            WeaponController weapon = ResolveWeaponController();
            if (weapon != null) weapon.UnequipWeapon();
            SetHandItem(null);
        }

        SpawnWorldItem(item, amount);
        if (_logActions) Debug.Log($"[Inventory] Выброшено: {item.DisplayName} x{amount}.");
        return true;
    }

    // Выбрасывает стак из быстрого слота. Если этот предмет был в руках — руки освобождаются,
    // иначе выброшенное оружие осталось бы висеть в руках копией.
    public bool DropQuickSlot(int quickIndex)
    {
        if (Inventory == null) return false;

        InventorySlot slot = Inventory.GetQuickSlot(quickIndex);
        if (slot == null || slot.IsEmpty || slot.Item == null) return false;

        ItemData item = slot.Item;
        int amount = slot.Count;
        if (!Inventory.RemoveFromQuickSlot(quickIndex, amount)) return false;

        if (_handItem == item)
        {
            WeaponController weapon = ResolveWeaponController();
            if (weapon != null) weapon.UnequipWeapon();
            SetHandItem(null);
        }

        SpawnWorldItem(item, amount);
        if (_logActions) Debug.Log($"[Inventory] Выброшено из быстрого слота: {item.DisplayName} x{amount}.");
        return true;
    }

    // Создаёт подбираемый объект перед игроком: модель предмета, если она назначена, иначе
    // простой маркер. Коллайдер и Rigidbody нужны, чтобы предмет падал на пол и лежал.
    private void SpawnWorldItem(ItemData item, int amount)
    {
        if (item == null) return;

        PlayerHealth health = ResolvePlayerHealth();
        Transform player = health != null ? health.transform : transform;
        Vector3 forward = player.forward;

        GameObject root = new GameObject($"[Pickup] {item.DisplayName}");
        root.transform.position = player.position + forward * 1.2f + Vector3.up * 1.2f;
        root.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);

        if (item.Model != null)
        {
            GameObject model = Instantiate(item.Model, root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
        }
        else
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Marker";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localScale = Vector3.one * 0.18f;
        }

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = Vector3.one * 0.25f;

        Rigidbody body = root.AddComponent<Rigidbody>();
        body.mass = 0.25f;
        body.linearDamping = 1.5f;
        body.angularDamping = 2f;
        body.linearVelocity = forward * 1.2f + Vector3.up * 1.5f;

        root.AddComponent<WorldItemPickup>().Configure(item, amount);
    }

    private WeaponController ResolveWeaponController()
    {
        if (_weaponController != null) return _weaponController;
        _weaponController = FindFirstObjectByType<WeaponController>();
        return _weaponController;
    }

    private static void PushHint(string message)
    {
        if (PickupHintUI.Instance == null) PickupHintUI.EnsureExists();
        if (PickupHintUI.Instance != null) PickupHintUI.Instance.Push(message);
    }

    private void SetHandItem(ItemData item)
    {
        if (_handItem == item) return;
        _handItem = item;
        HandChanged?.Invoke();
    }

    // Полный сброс прогресса (например, после смерти): пустая сетка, быстрые слоты и руки.
    // Очищаем модель на месте, а не пересоздаём сервис: ссылку на Inventory держит InventoryUI.
    public void ResetProgress()
    {
        if (Inventory == null) return;

        Inventory.Clear();

        if (_handItem != null)
        {
            _handItem = null;
            HandChanged?.Invoke();
        }

        if (_logActions) Debug.Log("[Inventory] Прогресс сброшен.");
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