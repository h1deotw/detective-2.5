using System;
using UnityEngine;

// Шина «шума»: любые громкие события в мире (выстрел, шаги, удар) публикуются сюда,
// а враги-заражённые слушают и реагируют. Это ядро хоррор-стелса: враг не «видит»
// игрока, а слышит — как в The Last of Us.
public static class NoiseEvent
{
    // Один шум: где, насколько громкий (радиус слышимости в метрах) и кто издал.
    public readonly struct Noise
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly GameObject Source;

        public Noise(Vector3 position, float radius, GameObject source)
        {
            Position = position;
            Radius = radius;
            Source = source;
        }
    }

    // Публикация шума. Любой слушатель проверяет сам, слышит ли он его.
    public static event Action<Noise> OnNoise;

    public static void Publish(Vector3 position, float radius, GameObject source = null)
    {
        if (radius <= 0f) return;
        OnNoise?.Invoke(new Noise(position, radius, source));
    }

    // Сброс подписок. Нужен юнит-тестам, чтобы не течь между прогонами.
    public static void Reset()
    {
        OnNoise = null;
    }
}
