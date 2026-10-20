using UnityEngine;

// Чистая логика слуха врага без MonoBehaviour. Проверяет, попадает ли шум в радиус
// слышимости (с учётом затухания), хранит «последний услышанный шум» и его возраст.
// Время передаётся снаружи (Tick), поэтому класс тестируется детерминированно.
public sealed class EnemyHearingLogic
{
    private readonly float _sensitivity;

    private bool _hasHeard;
    private Vector3 _lastNoisePosition;
    private float _lastNoiseTime;

    // sensitivity — множитель громкости конкретного врага (1 = обычный, <1 = глухой).
    public EnemyHearingLogic(float sensitivity = 1f)
    {
        _sensitivity = Mathf.Max(0.01f, sensitivity);
    }

    public bool HasHeard => _hasHeard;
    public Vector3 LastNoisePosition => _lastNoisePosition;
    public float LastNoiseTime => _lastNoiseTime;

    // Может ли враг услышать шум из данной точки в момент времени now.
    // Эффективный радиус = громкость шума * чувствительность.
    public bool CanHear(Vector3 listenerPosition, Vector3 noisePosition, float noiseRadius, float now)
    {
        float range = noiseRadius * _sensitivity;
        if (range <= 0f) return false;

        // Сравнение по квадрату расстояния — без корня на каждый шум.
        float sqrDist = (noisePosition - listenerPosition).sqrMagnitude;
        return sqrDist <= range * range;
    }

    // Регистрирует услышанный шум (вызывать только когда CanHear == true).
    public void RegisterNoise(Vector3 noisePosition, float now)
    {
        _hasHeard = true;
        _lastNoisePosition = noisePosition;
        _lastNoiseTime = now;
    }

    // Возраст последнего шума в секундах. Если шумов не было — очень большое число.
    public float NoiseAge(float now)
    {
        if (!_hasHeard) return float.MaxValue;
        return Mathf.Max(0f, now - _lastNoiseTime);
    }

    // Стоит ли ещё идти на шум: шум был и он не старше памяти.
    public bool ShouldInvestigate(float now, float memory)
    {
        if (!_hasHeard) return false;
        return NoiseAge(now) <= memory;
    }

    // Забыть всё (например, вернулся в патруль).
    public void Clear()
    {
        _hasHeard = false;
        _lastNoisePosition = Vector3.zero;
        _lastNoiseTime = 0f;
    }
}
