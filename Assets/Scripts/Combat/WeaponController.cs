using DC.HealthSystem;
using UnityEngine;
using UnityEngine.InputSystem;

// Оружие игрока: хитскан из центра камеры по ЛКМ, перезарядка по R; оружие достаётся
// через быстрые слоты инвентаря. Само-вешается на игрока через RuntimeInitializeOnLoadMethod — сцену и префабы
// не правим. Боезапас берётся из инвентаря по ItemData.Id (WeaponData.AmmoItemId).
[RequireComponent(typeof(PlayerController))]
public class WeaponController : MonoBehaviour
{
    public const string RevolverId = "revolver";

    [Header("Отладка")]
    [Tooltip("Использовать встроенные параметры оружия, если ассеты WeaponData не заданы.")]
    [SerializeField] private bool _useBuiltinWeapons = true;

    [Tooltip("Показывать попадания в консоли.")]
    [SerializeField] private bool _logShots = true;

    [Tooltip("Радиус слышимости выстрела (м). Враги-заражённые ориентируются на этот шум.")]
    [SerializeField, Min(0f)] private float _shotNoiseRadius = 25f;

    [Tooltip("Громкость звука попадания по врагу.")]
    [SerializeField, Range(0f, 1f)] private float _bloodHitVolume = 0.6f;

    // Оружие по слотам: 0 — револьвер.
    private WeaponData[] _weapons;
    private WeaponLogic[] _logics;
    private int _activeIndex;
    private string _equippedWeaponId;
    public string EquippedWeaponId => _equippedWeaponId;

    private Camera _camera;
    private PlayerController _controller;

    // Буфер под луч: переиспользуется, чтобы не аллоцировать массив на каждый выстрел.
    private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

    public WeaponData ActiveWeapon => _weapons != null && _activeIndex < _weapons.Length
        ? _weapons[_activeIndex] : null;

    public WeaponLogic ActiveLogic => _logics != null && _activeIndex < _logics.Length
        ? _logics[_activeIndex] : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null && controller.GetComponent<WeaponController>() == null)
            controller.gameObject.AddComponent<WeaponController>();
    }

    private void Awake()
    {
        _controller = GetComponent<PlayerController>();
        BuildWeapons();

        _camera = Camera.main;
        if (_camera == null) _camera = FindFirstObjectByType<Camera>();
    }

    // Собирает список оружия: встроенные параметры — рабочая база, ассеты можно
    // подставить позже через ConfigureWeapons. Пока используем рантайм-данные.
    private void BuildWeapons()
    {
        if (!_useBuiltinWeapons)
        {
            _weapons = new WeaponData[0];
            _logics = new WeaponLogic[0];
            return;
        }

        _weapons = new[]
        {
            WeaponData.CreateRuntime(RevolverId, "Револьвер", damage: 34f, fireRate: 3.5f,
                magazineSize: 6, reloadTime: 1.5f, ammoItemId: "ammo_9mm", range: 70f,
                useReloadMinigame: false)
        };

        _logics = new WeaponLogic[_weapons.Length];
        for (int i = 0; i < _weapons.Length; i++)
            _logics[i] = new WeaponLogic(_weapons[i].MagazineSize, _weapons[i].FireInterval, _weapons[i].ReloadTime);

        _activeIndex = 0;
    }

    private void Update()
    {
        // Открытая пауза забирает ввод целиком.
        if (UiInputLock.Blocked) return;

        // Инвентарь открыт — игрок в нём, стрельбу не трогаем.
        if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) return;
        if (ReloadMinigameUI.Instance != null && ReloadMinigameUI.Instance.IsActive) return;

        Keyboard keyboard = Keyboard.current;

        // Перезарядка по R. Цифры 1-6 заняты быстрыми слотами инвентаря.
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame) TryReload();

        TickReload();

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !string.IsNullOrEmpty(_equippedWeaponId)) TryFire();
    }

    private void TickReload()
    {
        WeaponLogic logic = ActiveLogic;
        if (logic == null) return;

        if (logic.Tick(Time.deltaTime))
        {
            // Перезарядка завершена по таймеру — доливаем патроны из инвентаря.
            ConsumeAmmoForReload();
        }
    }

    // Сколько патронов для активного оружия лежит в инвентаре (для HUD и проверки перезарядки).
    public int ReserveAmmo
    {
        get
        {
            WeaponData weapon = ActiveWeapon;
            if (weapon == null || string.IsNullOrEmpty(weapon.AmmoItemId)) return 0;
            return CountAmmo(weapon.AmmoItemId);
        }
    }

    public void EquipWeapon(string weaponId)
    {
        _equippedWeaponId = weaponId;
        if (weaponId == RevolverId) SwitchWeapon(0);
    }

    public void UnequipWeapon()
    {
        _equippedWeaponId = null;
    }

    private void SwitchWeapon(int index)
    {
        if (_weapons == null || index < 0 || index >= _weapons.Length) return;
        _activeIndex = index;
        if (_logShots) Debug.Log($"[Weapon] Взято: {ActiveWeapon.DisplayName} " +
                                 $"({ActiveLogic.InMagazine}/{ActiveWeapon.MagazineSize})");
    }

    private void TryFire()
    {
        WeaponData weapon = ActiveWeapon;
        WeaponLogic logic = ActiveLogic;
        if (weapon == null || logic == null) return;

        if (logic.IsReloading) return;

        if (!logic.Fire(Time.time)) return;

        FireRaycast(weapon);
    }

    private void FireRaycast(WeaponData weapon)
    {
        // Выстрел слышно далеко — публикуем шум для врагов-заражённых.
        NoiseEvent.Publish(transform.position, _shotNoiseRadius, gameObject);

        Transform origin = _camera != null ? _camera.transform : transform;
        Ray ray = new Ray(origin.position, origin.forward);

        // Камера обычно стоит за спиной игрока, поэтому луч сначала упирается в свой же
        // коллайдер. Свои попадания пропускаем и берём ближайшую чужую цель.
        int count = Physics.RaycastNonAlloc(ray, _hitBuffer, weapon.Range, ~0, QueryTriggerInteraction.Ignore);

        RaycastHit hit = default;
        float nearest = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = _hitBuffer[i];
            if (IsOwnCollider(candidate.collider)) continue;

            if (candidate.distance < nearest)
            {
                nearest = candidate.distance;
                hit = candidate;
                found = true;
            }
        }

        if (!found)
        {
            if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: промах.");
            return;
        }

        Health health = hit.collider.GetComponentInParent<Health>();
        if (health != null)
        {
            health.Damage(weapon.Damage);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play(SoundId.BloodHit, _bloodHitVolume, 0.1f);
            if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: попадание в {hit.collider.name} " +
                                    "(-" + weapon.Damage + ").");
        }
        else if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: попадание в {hit.collider.name} (без Health).");
    }

    // Свой коллайдер: камера и оружие живут на игроке или рядом с ним, стрелять в себя нельзя.
    private bool IsOwnCollider(Collider collider)
    {
        if (collider == null) return true;
        if (collider.GetComponentInParent<PlayerHealth>() != null) return true;
        return collider.transform.root == transform.root;
    }

    private void TryReload()
    {
        WeaponData weapon = ActiveWeapon;
        WeaponLogic logic = ActiveLogic;
        if (weapon == null || logic == null) return;

        // Без патронов в инвентаре перезарядку не начинаем: автозаполнения «из воздуха» нет.
        if (!string.IsNullOrEmpty(weapon.AmmoItemId) && CountAmmo(weapon.AmmoItemId) <= 0) return;
        if (!logic.TryStartReload()) return;

        // Миниигра только у оружия с флагом. Промах не отменяет перезарядку — только штраф по времени.
        if (weapon.UseReloadMinigame && ReloadMinigameUI.Instance != null)
        {
            ReloadMinigameUI.Instance.Show(weapon, OnMinigameFinished);
        }
    }

    // Миниигра завершилась: true — идеальная перезарядка (сразу), false — обычная по таймеру.
    private void OnMinigameFinished(bool success)
    {
        WeaponLogic logic = ActiveLogic;
        if (logic == null) return;

        if (success)
        {
            logic.CompleteReloadImmediately();
            ConsumeAmmoForReload();
            // FillFromAmmo внутри ConsumeAmmoForReload доливает ровно то, что нашлось в инвентаре.
        }
        // Промах: перезарядка идёт своим таймером, TickReload завершит её и спишет патроны.
    }

    // Досыпает в магазин столько патронов из инвентаря, сколько реально нашлось и влезло.
    private void ConsumeAmmoForReload()
    {
        WeaponLogic logic = ActiveLogic;
        WeaponData weapon = ActiveWeapon;
        if (logic == null || weapon == null) return;

        // Оружие без предмета-патрона считает магазин бесконечным.
        if (string.IsNullOrEmpty(weapon.AmmoItemId))
        {
            logic.FillFromAmmo(logic.MagazineSize);
            return;
        }

        int need = logic.MagazineSize - logic.InMagazine;
        int removed = 0;
        for (int i = 0; i < need; i++)
        {
            if (!RemoveOneAmmo(weapon.AmmoItemId)) break;
            removed++;
        }

        int loaded = logic.FillFromAmmo(removed);
        if (loaded > 0)
        {
            if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: перезарядка, +{loaded} ({weapon.AmmoItemId}).");
        }
        else if (_logShots) Debug.LogWarning($"[Weapon] {weapon.DisplayName}: нет патронов ({weapon.AmmoItemId}).");
    }

    private static Inventory GetInventory()
    {
        return InventoryService.Instance != null ? InventoryService.Instance.Inventory : null;
    }

    private static int CountAmmo(string ammoItemId)
    {
        Inventory inv = GetInventory();
        if (inv == null) return 0;

        int total = 0;
        for (int i = 0; i < inv.Slots.Count; i++)
        {
            InventorySlot slot = inv.Slots[i];
            if (!slot.IsEmpty && slot.Item != null && slot.Item.Id == ammoItemId)
                total += slot.Count;
        }

        // Патроны могут лежать и в быстрых слотах.
        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            InventorySlot slot = inv.GetQuickSlot(i);
            if (slot != null && !slot.IsEmpty && slot.Item != null && slot.Item.Id == ammoItemId)
                total += slot.Count;
        }

        return total;
    }

    // Снимает один патрон с первого подходящего стака.
    private static bool RemoveOneAmmo(string ammoItemId)
    {
        Inventory inv = GetInventory();
        if (inv == null) return false;

        for (int i = 0; i < inv.Capacity; i++)
        {
            InventorySlot slot = inv.GetSlot(i);
            if (slot == null || slot.IsEmpty || slot.Item == null) continue;
            if (slot.Item.Id != ammoItemId) continue;

            return inv.Remove(i, 1);
        }

        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            InventorySlot slot = inv.GetQuickSlot(i);
            if (slot == null || slot.IsEmpty || slot.Item == null) continue;
            if (slot.Item.Id != ammoItemId) continue;

            return inv.RemoveFromQuickSlot(i, 1);
        }

        return false;
    }
}
