using UnityEngine;

// Чистая логика миниигры перезарядки (как в Silver Pine): бегунок ходит по кольцу 0..1,
// есть «идеальная» зона с центром и допуском. Клик в зоне = успех. Покрывается тестами.
public sealed class ReloadMinigameLogic
{
    public enum Result { Success, Miss }

    private readonly float _sweepSpeed;
    private readonly float _zoneCenter;
    private readonly float _zoneHalfWidth;

    private float _position;
    private int _direction = 1;

    public ReloadMinigameLogic(float sweepSpeed, float zoneCenter, float zoneHalfWidth)
    {
        _sweepSpeed = Mathf.Max(0.01f, sweepSpeed);
        _zoneCenter = Mathf.Clamp01(zoneCenter);
        _zoneHalfWidth = Mathf.Clamp(zoneHalfWidth, 0.001f, 0.5f);
    }

    // Текущее положение бегунка по кольцу (0..1).
    public float Position => _position;

    public float ZoneCenter => _zoneCenter;
    public float ZoneHalfWidth => _zoneHalfWidth;

    // Продвигает бегунок вперёд-назад по кольцу (пинг-понг).
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f) return;

        _position += _sweepSpeed * deltaTime * _direction;
        if (_position >= 1f)
        {
            _position = 1f - (_position - 1f);
            _direction = -1;
        }
        else if (_position <= 0f)
        {
            _position = -_position;
            _direction = 1;
        }
    }

    public bool IsInZone(float position)
    {
        return CircularDistance(position, _zoneCenter) <= _zoneHalfWidth + EdgeEpsilon;
    }

    // Кратчайшее расстояние по кольцу 0..1 (учитывает зоны, переходящие через 0).
    private static float CircularDistance(float a, float b)
    {
        float d = Mathf.Abs(a - b) % 1f;
        return Mathf.Min(d, 1f - d);
    }

    private const float EdgeEpsilon = 1e-4f;

    // Клик: успех, если бегунок в зоне. Точность 0..1 (1 — в самом центре зоны).
    public bool TryTap(out float accuracy)
    {
        accuracy = Accuracy(_position);
        return IsInZone(_position);
    }

    // Оценка точности попадания: 1 в центре зоны, 0 на её границе.
    public float Accuracy(float position)
    {
        float dist = CircularDistance(position, _zoneCenter);
        if (dist >= _zoneHalfWidth + EdgeEpsilon) return 0f;
        return Mathf.Clamp01(1f - dist / _zoneHalfWidth);
    }
}
