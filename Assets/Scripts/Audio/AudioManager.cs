using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Центральный звук игры: музыка с кроссфейдом, пул SFX-источников и три шины громкости (мастер/музыка/SFX).
// Клипы берутся из Resources/Audio по AudioCatalog, поэтому в инспекторе ничего заполнять не нужно.
// Живёт на отдельном объекте сцены; при DontDestroyOnLoad музыка продолжается между сценами.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Громкость шин")]
    [Tooltip("Общая громкость: умножается на громкость музыки и SFX.")]
    [SerializeField, Range(0f, 1f)] private float _masterVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float _musicVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float _sfxVolume = 0.9f;

    [Header("Источники")]
    [Tooltip("Сколько звуков может играть одновременно, не считая музыки.")]
    [SerializeField, Range(1, 32)] private int _sfxVoices = 10;
    [Tooltip("Сколько секунд длится смена музыки, если фейд не задан явно.")]
    [SerializeField] private float _defaultMusicFade = 1.5f;
    [Tooltip("Не уничтожать менеджер при смене сцены, чтобы музыка не обрывалась.")]
    [SerializeField] private bool _persistBetweenScenes = true;

    // Ключи PlayerPrefs: громкость должна переживать перезапуск (настройки в меню).
    private const string MasterKey = "audio.master";
    private const string MusicKey = "audio.music";
    private const string SfxKey = "audio.sfx";

    private AudioSource[] _sfxPool;
    private int _nextVoice;
    private AudioSource _musicA;
    private AudioSource _musicB;
    private AudioSource _activeMusic;
    private SoundId _currentMusic = SoundId.None;
    private Coroutine _musicFade;

    // Кэш уже загруженных клипов и список предупреждений, чтобы не спамить в консоль каждый вызов.
    private readonly Dictionary<SoundId, AudioClip> _clips = new Dictionary<SoundId, AudioClip>();
    private readonly HashSet<SoundId> _missing = new HashSet<SoundId>();

    // Петли на собственных источниках: клип -> источник, клип -> множитель громкости, клип -> фейд.
    private readonly Dictionary<SoundId, AudioSource> _loops = new Dictionary<SoundId, AudioSource>();
    private readonly Dictionary<SoundId, float> _loopVolumes = new Dictionary<SoundId, float>();
    private readonly Dictionary<SoundId, Coroutine> _loopFades = new Dictionary<SoundId, Coroutine>();

    public float MasterVolume => _masterVolume;
    public float MusicVolume => _musicVolume;
    public float SfxVolume => _sfxVolume;
    public SoundId CurrentMusic => _currentMusic;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (_persistBetweenScenes)
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        _musicA = CreateVoice("Music A");
        _musicB = CreateVoice("Music B");
        _sfxPool = new AudioSource[Mathf.Max(1, _sfxVoices)];
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            _sfxPool[i] = CreateVoice("Sfx " + i);
        }

        LoadVolumes();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // Один звук: короткий эффект, шаг, выстрел. pitchVariation рандомизирует высоту, чтобы повторы не «долбили».
    public bool Play(SoundId id, float volume = 1f, float pitchVariation = 0f)
    {
        AudioClip clip = GetClip(id);
        if (clip == null || _sfxPool == null)
        {
            return false;
        }

        AudioSource source = NextVoice();
        source.Stop();
        source.clip = clip;
        source.loop = false;
        source.volume = AudioMix.Combine(volume, _sfxVolume, _masterVolume);
        source.pitch = pitchVariation > 0f ? 1f + Random.Range(-pitchVariation, pitchVariation) : 1f;
        source.Play();
        return true;
    }

    // Фоновая петля: дождь, радио, эмбиент. Петли живут на своих источниках,
    // поэтому очередь коротких эффектов их не обрывает.
    public bool PlayLoop(SoundId id, float volume = 1f, float fadeSeconds = 0.4f)
    {
        AudioClip clip = GetClip(id);
        if (clip == null)
        {
            return false;
        }

        _loopVolumes[id] = Mathf.Clamp01(volume);
        if (_loops.TryGetValue(id, out AudioSource existing) && existing != null)
        {
            if (!existing.isPlaying)
            {
                existing.Play();
            }

            FadeLoop(id, existing, TargetLoopVolume(id), fadeSeconds);
            return true;
        }

        var child = new GameObject("Loop " + id);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = true;
        source.clip = clip;
        source.volume = 0f;
        source.Play();

        _loops[id] = source;
        FadeLoop(id, source, TargetLoopVolume(id), fadeSeconds);
        return true;
    }

    // Плавная остановка петли: источник уничтожается после затухания.
    public void StopLoop(SoundId id, float fadeSeconds = 0.4f)
    {
        if (!_loops.TryGetValue(id, out AudioSource source) || source == null)
        {
            return;
        }

        _loopVolumes.Remove(id);
        FadeLoop(id, source, 0f, fadeSeconds, true);
    }

    // Меняет громкость уже играющей петли без перезапуска клипа (переключение морось -> ливень).
    public void SetLoopVolume(SoundId id, float volume, float fadeSeconds = 0.4f)
    {
        if (!_loops.TryGetValue(id, out AudioSource source) || source == null)
        {
            return;
        }

        _loopVolumes[id] = Mathf.Clamp01(volume);
        FadeLoop(id, source, TargetLoopVolume(id), fadeSeconds);
    }

    // Смена музыки с кроссфейдом; отрицательный fadeSeconds означает значение из инспектора.
    public void PlayMusic(SoundId id, float fadeSeconds = -1f)
    {
        if (id == _currentMusic && _activeMusic != null && _activeMusic.isPlaying)
        {
            return;
        }

        AudioClip clip = GetClip(id);
        if (clip == null)
        {
            return;
        }

        _currentMusic = id;
        AudioSource next = _activeMusic == _musicA ? _musicB : _musicA;
        next.Stop();
        next.clip = clip;
        next.loop = true;
        next.volume = 0f;
        next.Play();
        StartFade(next, ResolveFade(fadeSeconds));
    }

    // Затухание текущей музыки; после фейда источник останавливается и освобождается.
    public void StopMusic(float fadeSeconds = -1f)
    {
        _currentMusic = SoundId.None;
        if (_activeMusic == null)
        {
            return;
        }

        AudioSource silent = _activeMusic == _musicA ? _musicB : _musicA;
        silent.Stop();
        StartFade(silent, ResolveFade(fadeSeconds));
    }

    public void SetMasterVolume(float value)
    {
        _masterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MasterKey, _masterVolume);
        ApplyMusicVolume();
        ApplyLoopVolumes();
    }

    public void SetMusicVolume(float value)
    {
        _musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, _musicVolume);
        ApplyMusicVolume();
    }

    public void SetSfxVolume(float value)
    {
        _sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, _sfxVolume);
        ApplyLoopVolumes();
    }

    private void LoadVolumes()
    {
        _masterVolume = PlayerPrefs.GetFloat(MasterKey, _masterVolume);
        _musicVolume = PlayerPrefs.GetFloat(MusicKey, _musicVolume);
        _sfxVolume = PlayerPrefs.GetFloat(SfxKey, _sfxVolume);
    }

    // Громкость музыки применяется без фейда, чтобы ползунок в меню слышался сразу.
    private void ApplyMusicVolume()
    {
        if (_activeMusic == null || _musicFade != null)
        {
            return;
        }

        _activeMusic.volume = AudioMix.Combine(1f, _musicVolume, _masterVolume);
    }

    // Итоговая громкость петли: её собственный множитель, шина SFX и мастер.
    private float TargetLoopVolume(SoundId id)
    {
        return AudioMix.Combine(_loopVolumes.TryGetValue(id, out float factor) ? factor : 0f, _sfxVolume, _masterVolume);
    }

    // Ползунки громкости применяются к петлям мгновенно, без фейда.
    private void ApplyLoopVolumes()
    {
        foreach (KeyValuePair<SoundId, AudioSource> pair in _loops)
        {
            if (pair.Value != null && !_loopFades.ContainsKey(pair.Key))
            {
                pair.Value.volume = TargetLoopVolume(pair.Key);
            }
        }
    }

    private void FadeLoop(SoundId id, AudioSource source, float targetVolume, float duration, bool destroyAfter = false)
    {
        if (_loopFades.TryGetValue(id, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        if (duration <= 0f)
        {
            source.volume = targetVolume;
            FinishLoopFade(id, source, destroyAfter);
            return;
        }

        _loopFades[id] = StartCoroutine(LoopFadeRoutine(id, source, targetVolume, duration, destroyAfter));
    }

    // Затухание петли на нескалированном времени: пауза игры не «замораживает» дождь посередине.
    private IEnumerator LoopFadeRoutine(SoundId id, AudioSource source, float targetVolume, float duration, bool destroyAfter)
    {
        float startVolume = source.volume;
        float elapsed = 0f;

        while (elapsed < duration && source != null)
        {
            elapsed += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, targetVolume, AudioMix.Curve(elapsed / duration));
            yield return null;
        }

        if (source != null)
        {
            source.volume = targetVolume;
        }

        _loopFades.Remove(id);
        FinishLoopFade(id, source, destroyAfter);
    }

    private void FinishLoopFade(SoundId id, AudioSource source, bool destroyAfter)
    {
        if (!destroyAfter || source == null)
        {
            return;
        }

        source.Stop();
        _loops.Remove(id);
        Destroy(source.gameObject);
    }

    private float ResolveFade(float fadeSeconds)
    {
        return fadeSeconds < 0f ? _defaultMusicFade : fadeSeconds;
    }

    private void StartFade(AudioSource fadeIn, float duration)
    {
        if (_musicFade != null)
        {
            StopCoroutine(_musicFade);
        }

        _musicFade = StartCoroutine(FadeRoutine(fadeIn, duration));
    }

    // Кроссфейд между двумя музыкальными источниками; время не масштабируется, поэтому пауза игры музыку не рвёт.
    private IEnumerator FadeRoutine(AudioSource fadeIn, float duration)
    {
        AudioSource fadeOut = fadeIn == _musicA ? _musicB : _musicA;
        float targetVolume = AudioMix.Combine(1f, _musicVolume, _masterVolume);
        float startVolume = fadeOut.isPlaying ? fadeOut.volume : 0f;

        if (duration <= 0f)
        {
            fadeOut.Stop();
            fadeOut.volume = 0f;
            fadeIn.volume = targetVolume;
            _activeMusic = fadeIn;
            _musicFade = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = AudioMix.Curve(elapsed / duration);
            fadeIn.volume = targetVolume * t;
            fadeOut.volume = startVolume * (1f - t);
            yield return null;
        }

        fadeOut.Stop();
        fadeOut.volume = 0f;
        fadeIn.volume = targetVolume;
        _activeMusic = fadeIn;
        _musicFade = null;
    }

    // Сначала ищем свободный источник, иначе забираем следующий по кругу — самый старый звук обрывается.
    private AudioSource NextVoice()
    {
        for (int i = 0; i < _sfxPool.Length; i++)
        {
            int index = (_nextVoice + i) % _sfxPool.Length;
            if (!_sfxPool[index].isPlaying)
            {
                _nextVoice = (index + 1) % _sfxPool.Length;
                return _sfxPool[index];
            }
        }

        AudioSource fallback = _sfxPool[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _sfxPool.Length;
        return fallback;
    }

    // Клип из кэша или из Resources; отсутствующий файл логируется один раз на звук.
    private AudioClip GetClip(SoundId id)
    {
        if (_clips.TryGetValue(id, out AudioClip cached))
        {
            return cached;
        }

        string path = AudioCatalog.GetPath(id);
        AudioClip clip = string.IsNullOrEmpty(path) ? null : Resources.Load<AudioClip>(path);
        if (clip == null)
        {
            if (_missing.Add(id))
            {
                Debug.LogWarning($"[Audio] Не найден клип для {id}: Resources/{path}");
            }

            return null;
        }

        _clips[id] = clip;
        return clip;
    }

    // Дочерний объект с одним 2D-источником: пространственный звук пока не нужен, сцена плоская.
    private AudioSource CreateVoice(string voiceName)
    {
        var child = new GameObject(voiceName);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        return source;
    }
}
