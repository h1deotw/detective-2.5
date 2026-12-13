using UnityEngine;

// Автозапуск звуковой системы: создаёт AudioManager при старте игры, поэтому
// объект в сцене не нужен. Работает одинаково для любой сцены проекта.
public static class AudioBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateAudioManager()
    {
        if (AudioManager.Instance != null)
        {
            return;
        }

        var go = new GameObject("AudioManager");
        go.AddComponent<AudioManager>();
        go.AddComponent<StreetAmbience>();
    }
}
