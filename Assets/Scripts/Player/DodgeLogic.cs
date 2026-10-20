using UnityEngine;

// Чистая логика уворота: решает, можно ли уворот, и считает кривую рывка.
// Вынесена из MonoBehaviour, чтобы покрывать юнит-тестами без сцены.
public class DodgeLogic
{
    private readonly float _duration;
    private readonly float _distance;
    private float _elapsed;

    public DodgeLogic(float duration, float distance)
    {
        _duration = Mathf.Max(0.01f, duration);
        _distance = Mathf.Max(0f, distance);
    }

    public bool IsActive { get; private set; }

    // Направление рывка в плоскости XZ (нормализованное), фиксируется на старте.
    public Vector3 Direction { get; private set; }

    // Запускает рывок. direction не нормализуется здесь — вызывающий даёт готовый вектор.
    public void Start(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        Direction = direction.normalized;
        _elapsed = 0f;
        IsActive = true;
    }

    public void Stop()
    {
        IsActive = false;
        _elapsed = 0f;
    }

    // Возвращает смещение за текущий кадр (в мировых единицах) и продвигает таймер.
    // Прогресс скорости: быстрый старт, торможение к концу (ease-out).
    public Vector3 Tick(float deltaTime)
    {
        if (!IsActive) return Vector3.zero;

        float prev = Progress(_elapsed);
        _elapsed += deltaTime;
        float now = Progress(_elapsed);

        Vector3 step = Direction * (now - prev) * _distance;
        if (_elapsed >= _duration)
        {
            step = Direction * (1f - prev) * _distance;
            IsActive = false;
        }
        return step;
    }

    // Доля пути 0..1 (ease-out cubic).
    private float Progress(float t)
    {
        float x = Mathf.Clamp01(t / _duration);
        return 1f - Mathf.Pow(1f - x, 3f);
    }
}
