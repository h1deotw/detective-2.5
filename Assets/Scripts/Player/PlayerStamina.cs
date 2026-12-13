using System;
using UnityEngine;

// Компонент выносливости игрока: тикает чистой логикой и публикует изменения.
// Добавляется на Player автоматически, сцену и префабы править не нужно.
[DefaultExecutionOrder(-100)]
public class PlayerStamina : MonoBehaviour
{
    [Header("Выносливость")]
    [SerializeField, Min(1f)] private float _max = 100f;
    [SerializeField, Min(0f)] private float _runDrainPerSecond = 18f;
    [SerializeField, Min(0f)] private float _regenPerSecond = 12f;
    [Tooltip("Пауза без бега перед началом регенерации (сек).")]
    [SerializeField, Min(0f)] private float _regenDelay = 1.5f;
    [Tooltip("Порог, до которого запас должен восстановиться после истощения.")]
    [SerializeField, Min(0f)] private float _exhaustionRecovery = 20f;

    // Звук: разовый сигнал истощения и тяжёлое дыхание после бега.
    [Header("Звук")]
    [SerializeField, Range(0f, 1f)] private float _exhaustedVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float _breathVolume = 0.45f;
    [Tooltip("Доля запаса, ниже которой после бега слышно тяжёлое дыхание.")]
    [SerializeField, Range(0f, 1f)] private float _breathBelow = 0.45f;

    private PlayerStaminaLogic _logic;
    private bool _sprintRequested;
    private float _lastNotified = -1f;
    private bool _lastExhausted;
    private bool _wasExhausted;
    private bool _wasSprinting;

    // Текущее и максимальное значение; UI подписывается на событие.
    public event Action<float, float> Changed;

    public float Current => _logic != null ? _logic.Current : 0f;
    public float Max => _logic != null ? _logic.Max : 0f;
    public float Normalized => _logic != null ? _logic.Normalized : 0f;
    public bool CanRun => _logic != null && _logic.CanRun;
    public bool IsExhausted => _logic != null && _logic.IsExhausted;
    public bool IsSprinting => _sprintRequested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null && controller.GetComponent<PlayerStamina>() == null)
            controller.gameObject.AddComponent<PlayerStamina>();
    }

    private void Awake()
    {
        _logic = new PlayerStaminaLogic(
            _max, _runDrainPerSecond, _regenPerSecond, _regenDelay, _exhaustionRecovery);
        _lastNotified = _logic.Current;
        _lastExhausted = _logic.IsExhausted;
    }

    // Запрос на бег от PlayerController; решает ли логика — CanRun.
    public void SetSprinting(bool value) => _sprintRequested = value;

    public bool TrySpend(float amount)
    {
        if (_logic == null) return false;
        bool ok = _logic.TrySpend(amount);
        if (ok) NotifyIfChanged();
        return ok;
    }

    public void Restore(float amount)
    {
        if (_logic == null) return;
        _logic.Restore(amount);
        NotifyIfChanged();
    }

    private void Update()
    {
        if (_logic == null) return;

        _logic.Tick(Time.deltaTime, _sprintRequested);
        if (!_logic.CanRun) _sprintRequested = false;
        NotifyIfChanged();
        HandleAudio();
    }

    // Звук выносливости: сигнал при истощении и однократное тяжёлое дыхание, когда бег закончился.
    private void HandleAudio()
    {
        AudioManager audio = AudioManager.Instance;
        if (audio != null && _logic.IsExhausted && !_wasExhausted)
            audio.Play(SoundId.StaminaExhausted, _exhaustedVolume);
        _wasExhausted = _logic.IsExhausted;

        bool sprintingNow = _sprintRequested && _logic.CanRun;
        // Дыхание играет только при выходе из бега с потраченным запасом; при полном истощении
        // уже звучит отдельный сигнал, дублировать его дыханием не нужно.
        if (audio != null && _wasSprinting && !sprintingNow &&
            !_logic.IsExhausted && _logic.Normalized < _breathBelow)
            audio.Play(SoundId.Breath, _breathVolume, 0.05f);
        _wasSprinting = sprintingNow;
    }

    private void NotifyIfChanged()
    {
        if (Mathf.Abs(_logic.Current - _lastNotified) < 0.001f &&
            _logic.IsExhausted == _lastExhausted) return;

        _lastNotified = _logic.Current;
        _lastExhausted = _logic.IsExhausted;
        Changed?.Invoke(_logic.Current, _logic.Max);
    }
}
