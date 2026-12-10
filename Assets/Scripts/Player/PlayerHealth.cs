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
        if (_health == null) return;

        _health.OnDamage -= HandleDamaged;
        _health.OnHeal -= HandleHealed;
        _health.OnDeath -= HandleDied;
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
        OnPlayerDamaged?.Invoke(amount);
    }

    private void HandleHealed(float amount)
    {
        OnPlayerHealed?.Invoke(amount);
    }

    private void HandleDied(float damageAmount)
    {
        OnPlayerDied?.Invoke();
    }
}