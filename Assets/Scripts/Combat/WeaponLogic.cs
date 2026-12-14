using UnityEngine;

// Чистая логика оружия без MonoBehaviour: очередь выстрелов по fire rate, магазин,
// перезарядка по таймеру. Покрывается EditMode-тестами. Время передаётся снаружи
// (Tick), поэтому класс не зависит от UnityEngine.Time и тестируется детерминированно.
public sealed class WeaponLogic
{
    public const int MaxMagazine = 999;

    private readonly float _fireInterval;
    private readonly float _reloadTime;
    private readonly int _magazineSize;

    private int _inMagazine;
    private bool _reloading;
    private float _reloadTimer;
    private float _nextFireTime = -1f;
    private bool _hasFired;

    public WeaponLogic(int magazineSize, float fireInterval, float reloadTime)
    {
        _magazineSize = Mathf.Clamp(magazineSize, 0, MaxMagazine);
        _fireInterval = Mathf.Max(0f, fireInterval);
        _reloadTime = Mathf.Max(0f, reloadTime);
        _inMagazine = _magazineSize;
    }

    public int MagazineSize => _magazineSize;
    public int InMagazine => _inMagazine;
    public bool IsReloading => _reloading;
    public bool IsFull => _inMagazine >= _magazineSize;

    // 0..1 — прогресс перезарядки, для прогресс-бара/кольца.
    public float ReloadProgress => _reloadTime <= 0f ? (_reloading ? 1f : 0f)
        : Mathf.Clamp01(_reloadTimer / _reloadTime);

    // Продвигает таймеры. Возвращает true в кадр окончания перезарядки: магазин
    // сам не заполняется, вызывающий код доливает патроны через FillFromAmmo.
    public bool Tick(float deltaTime)
    {
        if (!_reloading || deltaTime <= 0f) return false;

        _reloadTimer += deltaTime;
        if (_reloadTimer < _reloadTime) return false;

        _reloading = false;
        _reloadTimer = 0f;
        return true;
    }

    // Можно ли выстрелить сейчас (есть патрон, не перезаряжаемся, прошёл интервал).
    public bool CanFire(float now)
    {
        if (_reloading) return false;
        if (_inMagazine <= 0) return false;
        if (_hasFired && now < _nextFireTime) return false;
        return true;
    }

    // Списывает патрон и ставит интервал до следующего выстрела.
    public bool Fire(float now)
    {
        if (!CanFire(now)) return false;

        _inMagazine--;
        _nextFireTime = now + _fireInterval;
        _hasFired = true;
        return true;
    }

    // Начинает перезарядку. Перезарядка с пустым магазином обнуляет fire-delay.
    public bool TryStartReload()
    {
        if (_reloading || IsFull || _magazineSize <= 0) return false;

        _reloading = true;
        _reloadTimer = 0f;
        return true;
    }

    // Досрочно завершает перезарядку (например, «идеальный» ввод в миниигре).
    // Патроны доливает вызывающий код через FillFromAmmo, а не «из воздуха».
    public void CompleteReloadImmediately()
    {
        if (!_reloading) return;
        _reloading = false;
        _reloadTimer = 0f;
    }

    // Заполняет магазин из найденного боезапаса. Принимает, сколько патронов доступно.
    // Возвращает, сколько патронов реально ушло в магазин.
    public int FillFromAmmo(int available)
    {
        int need = _magazineSize - _inMagazine;
        int take = Mathf.Clamp(available, 0, need);
        _inMagazine += take;
        return take;
    }

    public void ResetToFull()
    {
        _inMagazine = _magazineSize;
        _reloading = false;
        _reloadTimer = 0f;
        _hasFired = false;
        _nextFireTime = -1f;
    }
}
