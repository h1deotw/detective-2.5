// Индикатор здоровья на экране: полоса и текст, слушает события PlayerHealth.
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealthUI : MonoBehaviour
{
    [SerializeField] private Image hpFill;

    private PlayerHealth _playerHealth;

    private void Awake()
    {
        var player = GameObject.Find("Player");
        if (player != null) _playerHealth = player.GetComponent<PlayerHealth>();
    }

    private void Start()
    {
        UpdateBar();
    }

    private void OnEnable()
    {
        if (_playerHealth == null) return;

        _playerHealth.OnPlayerDamaged += HandleDamaged;
        _playerHealth.OnPlayerHealed += HandleHealed;
        _playerHealth.OnPlayerDied += HandleDied;
    }

    private void OnDisable()
    {
        if (_playerHealth == null) return;

        _playerHealth.OnPlayerDamaged -= HandleDamaged;
        _playerHealth.OnPlayerHealed -= HandleHealed;
        _playerHealth.OnPlayerDied -= HandleDied;
    }

    private void HandleDamaged(float amount)
    {
        UpdateBar();
        Debug.Log($"[HP] Игрок получил {amount} урона. HP: {_playerHealth.CurrentHealth}/{_playerHealth.MaxHealth}");
    }

    private void HandleHealed(float amount)
    {
        UpdateBar();
        Debug.Log($"[HP] Игрок вылечил {amount}. HP: {_playerHealth.CurrentHealth}/{_playerHealth.MaxHealth}");
    }

    private void HandleDied()
    {
        UpdateBar();
        Debug.Log("[HP] Игрок погиб");
    }

    private void UpdateBar()
    {
        if (hpFill == null || _playerHealth == null) return;

        hpFill.fillAmount = _playerHealth.MaxHealth > 0f
            ? _playerHealth.CurrentHealth / _playerHealth.MaxHealth
            : 0f;
    }
}