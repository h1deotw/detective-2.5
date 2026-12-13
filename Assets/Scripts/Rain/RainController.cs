using BKPureNature;
using UnityEngine;

// Погода в кадре: выключено / лёгкая морось / тяжёлый ливень.
//
// Один тумблер переключает плотность объёмного тумана и частицы дождя,
// плюс флаг StyleSwitcher.Rain для систем, которым нужен признак осадков.
// Ссылки на частицы задаются в инспекторе; пока эффектов нет - режим
// переключает только туман.
public class RainController : MonoBehaviour
{
    public enum RainMode
    {
        Off = 0,
        Drizzle = 1,
        Heavy = 2
    }

    [Tooltip("Текущий режим погоды. Смена применяется сразу.")]
    [SerializeField] private RainMode _mode = RainMode.Off;

    [Tooltip("Применять режим при старте сцены.")]
    [SerializeField] private bool _applyOnAwake = true;

    [Header("Туман")]
    [Tooltip("Объёмный туман сцены; плотность переключается по режиму.")]
    [SerializeField] private PureVolumetricFog _fog;

    [SerializeField] private float _offDensity = 0.006f;
    [SerializeField] private float _drizzleDensity = 0.014f;
    [SerializeField] private float _heavyDensity = 0.024f;

    [Header("Частицы дождя")]
    [SerializeField] private ParticleSystem _drizzle;
    [SerializeField] private ParticleSystem _heavy;

    [Tooltip("Дополнительные слои мороси: ближние капли и всплески на земле.")]
    [SerializeField] private ParticleSystem[] _drizzleLayers = new ParticleSystem[0];

    [Tooltip("Дополнительные слои ливня: ближние капли и всплески на земле.")]
    [SerializeField] private ParticleSystem[] _heavyLayers = new ParticleSystem[0];

    [Header("Общий тумблер стиля")]
    [SerializeField] private StyleSwitcher _style;

    [Header("Звук дождя")]
    [Tooltip("Громкость петли дождя в режиме мороси. 0 — звук не включается.")]
    [SerializeField, Range(0f, 1f)] private float _drizzleSoundVolume = 0.35f;
    [Tooltip("Громкость петли дождя в режиме ливня.")]
    [SerializeField, Range(0f, 1f)] private float _heavySoundVolume = 0.7f;

    public RainMode Mode
    {
        get { return _mode; }
        set
        {
            if (_mode == value)
            {
                return;
            }

            _mode = value;
            Apply();
        }
    }

    public bool IsRaining
    {
        get { return _mode != RainMode.Off; }
    }

    private void Awake()
    {
        if (_style == null)
        {
            _style = GetComponent<StyleSwitcher>();
        }

        if (_applyOnAwake)
        {
            Apply();
        }
    }

    // Применить текущий режим: туман, частицы, флаг стиля.
    public void Apply()
    {
        if (_fog != null)
        {
            _fog.Density = DensityFor(_mode);
        }

        SetPlaying(_drizzle, _mode == RainMode.Drizzle);
        SetPlaying(_heavy, _mode == RainMode.Heavy);
        SetPlayingAll(_drizzleLayers, _mode == RainMode.Drizzle);
        SetPlayingAll(_heavyLayers, _mode == RainMode.Heavy);

        if (_style != null)
        {
            _style.Rain = IsRaining;
        }

        ApplyRainSound();
    }

    // Звук дождя повторяет режим: морось тише, ливень громче, в выключенном — затухает.
    // AudioManager может отсутствовать (например, в тестовой сцене), тогда просто тишина.
    private void ApplyRainSound()
    {
        if (AudioManager.Instance == null)
        {
            return;
        }

        switch (_mode)
        {
            case RainMode.Drizzle:
                if (_drizzleSoundVolume > 0f)
                {
                    AudioManager.Instance.PlayLoop(SoundId.RainLoop, _drizzleSoundVolume);
                }
                else
                {
                    AudioManager.Instance.StopLoop(SoundId.RainLoop);
                }

                break;
            case RainMode.Heavy:
                if (_heavySoundVolume > 0f)
                {
                    AudioManager.Instance.PlayLoop(SoundId.RainLoop, _heavySoundVolume);
                }
                else
                {
                    AudioManager.Instance.StopLoop(SoundId.RainLoop);
                }

                break;
            default:
                AudioManager.Instance.StopLoop(SoundId.RainLoop);
                break;
        }
    }

    public void SetMode(RainMode mode)
    {
        Mode = mode;
    }

    // Числа плотности держим в одном месте: их же читает отладка.
    public float DensityFor(RainMode mode)
    {
        switch (mode)
        {
            case RainMode.Drizzle:
                return _drizzleDensity;
            case RainMode.Heavy:
                return _heavyDensity;
            case RainMode.Off:
            default:
                return _offDensity;
        }
    }

    private static void SetPlayingAll(ParticleSystem[] systems, bool play)
    {
        if (systems == null)
        {
            return;
        }

        for (int i = 0; i < systems.Length; i++)
        {
            SetPlaying(systems[i], play);
        }
    }

    private static void SetPlaying(ParticleSystem system, bool play)
    {
        if (system == null)
        {
            return;
        }

        if (play)
        {
            if (!system.isPlaying)
            {
                system.Play();
            }

            return;
        }

        if (system.isPlaying)
        {
            // С остановкой чистим и живые частицы: иначе при переключении режимов
            // дождь предыдущего режима висит в воздухе до конца жизни партикла.
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    [ContextMenu("Mode: Off")]
    private void ContextOff()
    {
        Mode = RainMode.Off;
    }

    [ContextMenu("Mode: Drizzle")]
    private void ContextDrizzle()
    {
        Mode = RainMode.Drizzle;
    }

    [ContextMenu("Mode: Heavy")]
    private void ContextHeavy()
    {
        Mode = RainMode.Heavy;
    }
}
