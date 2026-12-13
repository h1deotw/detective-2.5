// Здоровье игрока: текущее HP, урон, лечение, смерть и события для UI.
using DC.HealthSystem;
using UnityEngine;

[RequireComponent(typeof(Health))]
public class PlayerHealth : MonoBehaviour
{
    public System.Action<float> OnPlayerDamaged;
    public System.Action<float> OnPlayerHealed;
    public System.Action OnPlayerDied;

    private Health _health;
    private DodgeController _dodge;

    // Звук: урон, лечение, смерть и сердцебиение при низком HP (петля).
    [Header("Звук")]
    [SerializeField, Range(0f, 1f)] private float _hurtVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float _healVolume = 0.6f;
    [SerializeField, Range(0f, 1f)] private float _deathVolume = 0.9f;
    [Tooltip("Доля максимального HP, ниже которой играет сердцебиение.")]
    [SerializeField, Range(0f, 1f)] private float _lowHpThreshold = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _lowHpVolume = 0.35f;

    private bool _lowHpPlaying;

    private Health Health
    {
        get
        {
            if (_health == null) _health = GetComponent<Health>();
            return _health;
        }
    }

    public float MaxHealth => Health.MaxValue;
    public float CurrentHealth => Health.HealthValue;
    public bool IsDead => Health.IsDead;

    private void OnEnable()
    {
        if (_dodge == null) _dodge = GetComponent<DodgeController>();
        Health.OnDamage += HandleDamaged;
        Health.OnHeal += HandleHealed;
        Health.OnDeath += HandleDied;
    }

    private void OnDisable()
    {
        if (_health != null)
        {
            _health.OnDamage -= HandleDamaged;
            _health.OnHeal -= HandleHealed;
            _health.OnDeath -= HandleDied;
        }

        // Петлю сердцебиения гасим при выключении объекта, иначе она останется играть.
        StopLowHp();
    }

    public void TakeDamage(float amount)
    {
        // Кадры уворота: во время рывка урон игнорируется.
        if (_dodge != null && _dodge.IsInvulnerable) return;
        Health.Damage(amount);
    }

    public void Heal(float amount)
    {
        Health.Heal(amount);
    }

    private void HandleDamaged(float amount)
    {
        PlaySfx(SoundId.Hurt, _hurtVolume);
        UpdateLowHp();
        OnPlayerDamaged?.Invoke(amount);
    }

    private void HandleHealed(float amount)
    {
        PlaySfx(SoundId.HealPills, _healVolume);
        UpdateLowHp();
        OnPlayerHealed?.Invoke(amount);
    }

    private void HandleDied(float damageAmount)
    {
        PlaySfx(SoundId.PlayerDeath, _deathVolume);
        StopLowHp();
        OnPlayerDied?.Invoke();
    }

    // Разовый звук с проверкой менеджера: в EditMode и тестовых сценах его может не быть.
    private static void PlaySfx(SoundId id, float volume)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.Play(id, volume, 0.05f);
    }

    // Сердцебиение включается только ниже порога и гаснет после лечения/смерти.
    private void UpdateLowHp()
    {
        if (MaxHealth <= 0f) return;

        AudioManager audio = AudioManager.Instance;
        if (audio == null) return;

        bool wantLowHp = !IsDead && CurrentHealth / MaxHealth < _lowHpThreshold;
        if (wantLowHp == _lowHpPlaying) return;

        _lowHpPlaying = wantLowHp;
        if (wantLowHp) audio.PlayLoop(SoundId.LowHp, _lowHpVolume, 0.6f);
        else audio.StopLoop(SoundId.LowHp, 0.6f);
    }

    private void StopLowHp()
    {
        if (!_lowHpPlaying) return;
        _lowHpPlaying = false;
        if (AudioManager.Instance != null) AudioManager.Instance.StopLoop(SoundId.LowHp, 0.4f);
    }
}