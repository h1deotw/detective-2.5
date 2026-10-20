using UnityEngine;

// Настройки оружия как данные. Создаётся через Create > Combat > Weapon Data.
// Хранит урон, темп, размер магазина, тип перезарядки и привязку к патронам по id.
[CreateAssetMenu(menuName = "Combat/Weapon Data", fileName = "WeaponData")]
public class WeaponData : ScriptableObject
{
    [Header("Идентификация")]
    [SerializeField] private string _weaponId = "weapon";
    [SerializeField] private string _displayName = "Weapon";
    // id предмета-патрона в инвентаре (ItemData.Id). Пусто — оружие не тратит патроны.
    [SerializeField] private string _ammoItemId = "ammo_9mm";

    [Header("Стрельба")]
    [Tooltip("Урон за попадание.")]
    [SerializeField, Min(0f)] private float _damage = 25f;

    [Tooltip("Выстрелов в секунду.")]
    [SerializeField, Min(0.05f)] private float _fireRate = 4f;

    [Tooltip("Размер магазина (патронов без перезарядки).")]
    [SerializeField, Min(1)] private int _magazineSize = 6;

    [Tooltip("Дальность луча (м).")]
    [SerializeField, Min(0.1f)] private float _range = 60f;

    [Header("Перезарядка")]
    [Tooltip("Время перезарядки (сек), если миниигра не используется.")]
    [SerializeField, Min(0.1f)] private float _reloadTime = 1.6f;

    [Tooltip("Использовать миниигру перезарядки (кольцо + тайминг).")]
    [SerializeField] private bool _useReloadMinigame;

    [Tooltip("Скорость бегунка по кольцу (доля кольца в секунду).")]
    [SerializeField, Min(0.05f)] private float _minigameSweepSpeed = 1.1f;

    [Tooltip("Центр зелёной зоны (0..1).")]
    [SerializeField, Range(0f, 1f)] private float _minigameZoneCenter = 0.5f;

    [Tooltip("Полуширина зелёной зоны (0..0.5).")]
    [SerializeField, Range(0.01f, 0.5f)] private float _minigameZoneHalfWidth = 0.12f;

    [Tooltip("Множитель времени перезарядки при промахе в миниигре.")]
    [SerializeField, Min(1f)] private float _minigameMissPenalty = 1.35f;

    public string WeaponId => _weaponId;
    public string DisplayName => _displayName;
    public string AmmoItemId => _ammoItemId;
    public float Damage => _damage;
    public float Range => _range;
    public int MagazineSize => _magazineSize;
    public float ReloadTime => _reloadTime;
    public bool UseReloadMinigame => _useReloadMinigame;
    public float MinigameSweepSpeed => _minigameSweepSpeed;
    public float MinigameZoneCenter => _minigameZoneCenter;
    public float MinigameZoneHalfWidth => _minigameZoneHalfWidth;
    public float MinigameMissPenalty => _minigameMissPenalty;

    // Интервал между выстрелами (сек).
    public float FireInterval => 1f / Mathf.Max(0.05f, _fireRate);

    public void Configure(string weaponId, string displayName, float damage, float fireRate,
        int magazineSize, float reloadTime, string ammoItemId, float range = 60f,
        bool useReloadMinigame = false)
    {
        _weaponId = weaponId;
        _displayName = displayName;
        _damage = damage;
        _fireRate = fireRate;
        _magazineSize = magazineSize;
        _reloadTime = reloadTime;
        _ammoItemId = ammoItemId;
        _range = range;
        _useReloadMinigame = useReloadMinigame;
    }

    // Создаёт временный экземпляр в рантайме (демо/тесты), без ассета на диске.
    public static WeaponData CreateRuntime(string weaponId, string displayName, float damage,
        float fireRate, int magazineSize, float reloadTime, string ammoItemId, float range = 60f,
        bool useReloadMinigame = false)
    {
        var data = CreateInstance<WeaponData>();
        data.name = weaponId;
        data.Configure(weaponId, displayName, damage, fireRate, magazineSize, reloadTime,
            ammoItemId, range, useReloadMinigame);
        return data;
    }
}
