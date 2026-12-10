using UnityEngine;

// Чистая логика выносливости: расход на бег/рывок, регенерация после паузы,
// блокировка бега при полном истощении до порога восстановления.
// Не MonoBehaviour — чтобы покрываться EditMode-тестами без запуска игры.
public class PlayerStaminaLogic
{
    private readonly float _max;
    private readonly float _runDrainPerSecond;
    private readonly float _regenPerSecond;
    private readonly float _regenDelay;
    private readonly float _recoverThreshold;

    private float _current;
    private float _idleTime;

    public PlayerStaminaLogic(
        float max = 100f,
        float runDrainPerSecond = 18f,
        float regenPerSecond = 12f,
        float regenDelay = 1.5f,
        float exhaustionRecovery = 20f)
    {
        _max = Mathf.Max(1f, max);
        _runDrainPerSecond = Mathf.Max(0f, runDrainPerSecond);
        _regenPerSecond = Mathf.Max(0f, regenPerSecond);
        _regenDelay = Mathf.Max(0f, regenDelay);
        _recoverThreshold = Mathf.Clamp(exhaustionRecovery, 0f, _max);
        _current = _max;
    }

    public float Current => _current;
    public float Max => _max;
    public float Normalized => _max > 0f ? _current / _max : 0f;

    // Истощение: бег запрещён, пока запас не восстановится до порога.
    public bool IsExhausted { get; private set; }

    public bool CanRun => !IsExhausted && _current > 0f;

    public bool CanSpend(float amount) => amount <= 0f || _current >= amount;

    // Тратит запас (рывок). Если не хватает — ничего не меняет и возвращает false.
    public bool TrySpend(float amount)
    {
        if (amount <= 0f) return true;
        if (_current < amount) return false;

        _current -= amount;
        _idleTime = 0f;
        if (_current <= 0f)
        {
            _current = 0f;
            IsExhausted = true;
        }
        return true;
    }

    // Восстанавливает запас (лечение/бонусы), не выше максимума.
    public void Restore(float amount)
    {
        if (amount <= 0f) return;
        _current = Mathf.Min(_max, _current + amount);
        if (IsExhausted && _current >= _recoverThreshold)
            IsExhausted = false;
    }

    public void Refill()
    {
        _current = _max;
        _idleTime = 0f;
        IsExhausted = false;
    }

    // Кадровый тик: во время бега тратим, в остальное время регенерируем
    // только после паузы _regenDelay.
    public void Tick(float deltaTime, bool sprinting)
    {
        if (deltaTime <= 0f) return;

        if (sprinting && CanRun)
        {
            _current = Mathf.Max(0f, _current - _runDrainPerSecond * deltaTime);
            _idleTime = 0f;
            if (_current <= 0f)
            {
                _current = 0f;
                IsExhausted = true;
            }
            return;
        }

        _idleTime += deltaTime;
        if (_idleTime >= _regenDelay && _current < _max)
            _current = Mathf.Min(_max, _current + _regenPerSecond * deltaTime);

        if (IsExhausted && _current >= _recoverThreshold)
            IsExhausted = false;
    }
}
