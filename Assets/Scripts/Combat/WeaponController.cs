using DC.HealthSystem;
using UnityEngine;
using UnityEngine.InputSystem;

// Оружие игрока: хитскан из центра камеры по ЛКМ, перезарядка по R (с миниигрой для
// дробовика), переключение оружия цифрами 1/2 при закрытом инвентаре. Само-вешается на
// игрока через RuntimeInitializeOnLoadMethod — сцену и префабы не правим.
// Боезапас берётся из инвентаря по ItemData.Id (WeaponData.AmmoItemId).
[RequireComponent(typeof(PlayerController))]
public class WeaponController : MonoBehaviour
{
    public const string RevolverId = "revolver";
    public const string ShotgunId = "shotgun";

    [Header("Отладка")]
    [Tooltip("Использовать встроенные параметры оружия, если ассеты WeaponData не заданы.")]
    [SerializeField] private bool _useBuiltinWeapons = true;

    [Tooltip("Показывать попадания в консоли.")]
    [SerializeField] private bool _logShots = true;

    [Tooltip("Радиус слышимости выстрела (м). Враги-заражённые ориентируются на этот шум.")]
    [SerializeField, Min(0f)] private float _shotNoiseRadius = 25f;

    // Оружие по слотам: 0 — револьвер, 1 — дробовик.
    private WeaponData[] _weapons;
    private WeaponLogic[] _logics;
    private int _activeIndex;

    private Camera _camera;
    private PlayerController _controller;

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
                useReloadMinigame: false),
            WeaponData.CreateRuntime(ShotgunId, "Дробовик", damage: 90f, fireRate: 1.1f,
                magazineSize: 2, reloadTime: 1.9f, ammoItemId: "ammo_12ga", range: 18f,
                useReloadMinigame: true)
        };

        _logics = new WeaponLogic[_weapons.Length];
        for (int i = 0; i < _weapons.Length; i++)
            _logics[i] = new WeaponLogic(_weapons[i].MagazineSize, _weapons[i].FireInterval, _weapons[i].ReloadTime);

        _activeIndex = 0;
    }

    private void Update()
    {
        // Инвентарь открыт — игрок в нём, стрельбу не трогаем.
        if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) return;
        if (ReloadMinigameUI.Instance != null && ReloadMinigameUI.Instance.IsActive) return;

        Keyboard keyboard = Keyboard.current;

        // Переключение оружия 1/2 (свободны, пока инвентарь закрыт).
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) SwitchWeapon(0);
            if (keyboard.digit2Key.wasPressedThisFrame) SwitchWeapon(1);
            if (keyboard.rKey.wasPressedThisFrame) TryReload();
        }

        TickReload();

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) TryFire();
    }

    private void TickReload()
    {
        WeaponLogic logic = ActiveLogic;
        if (logic == null) return;

        if (logic.Tick(Time.deltaTime))
        {
            // Перезарядка завершена по таймеру — списываем патроны.
            ConsumeAmmoForReload();
        }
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

        if (!logic.Fire(Time.time))
        {
            // Магазин пуст — автоматически начинаем перезарядку.
            if (logic.InMagazine <= 0) TryReload();
            return;
        }

        FireRaycast(weapon);
    }

    private void FireRaycast(WeaponData weapon)
    {
        // Выстрел слышно далеко — публикуем шум для врагов-заражённых.
        NoiseEvent.Publish(transform.position, _shotNoiseRadius, gameObject);

        Transform origin = _camera != null ? _camera.transform : transform;
        Ray ray = new Ray(origin.position, origin.forward);

        if (!Physics.Raycast(ray, out RaycastHit hit, weapon.Range))
        {
            if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: промах.");
            return;
        }

        Health health = hit.collider.GetComponentInParent<Health>();
        if (health != null)
        {
            health.Damage(weapon.Damage);
            if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: попадание в {hit.collider.name} " +
                                    "(-" + weapon.Damage + ").");
        }
        else if (_logShots)
        {
            Debug.Log($"[Weapon] {weapon.DisplayName}: попадание в {hit.collider.name} (без Health).");
        }
    }

    private void TryReload()
    {
        WeaponData weapon = ActiveWeapon;
        WeaponLogic logic = ActiveLogic;
        if (weapon == null || logic == null) return;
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
        }
        // Промах: перезарядка идёт своим таймером, TickReload завершит её и спишет патроны.
    }

    // Списывает из инвентаря столько патронов, сколько влезло в магазин.
    private void ConsumeAmmoForReload()
    {
        WeaponLogic logic = ActiveLogic;
        WeaponData weapon = ActiveWeapon;
        if (logic == null || weapon == null) return;
        if (string.IsNullOrEmpty(weapon.AmmoItemId)) return;

        int available = CountAmmo(weapon.AmmoItemId);
        int toLoad = Mathf.Min(available, weapon.MagazineSize);
        if (toLoad <= 0)
        {
            if (_logShots) Debug.LogWarning($"[Weapon] {weapon.DisplayName}: нет патронов ({weapon.AmmoItemId}).");
            return;
        }

        for (int i = 0; i < toLoad; i++)
        {
            if (!RemoveOneAmmo(weapon.AmmoItemId)) break;
        }

        if (_logShots) Debug.Log($"[Weapon] {weapon.DisplayName}: перезарядка, +{toLoad} ({weapon.AmmoItemId}).");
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

        return false;
    }
}
