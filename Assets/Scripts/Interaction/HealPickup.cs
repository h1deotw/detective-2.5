using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;

// Подбираемый предмет-аптечка на базе ассета EndlessExistence Item Interaction.
// Использует механоку ассета: зона-триггер (InteractionSensor) + кнопка E над объектом.
// При взаимодействии лечит игрока через привязанную систему здоровья (PlayerHealth),
// а НЕ добавляет предмет в инвентарь ассета.
public class HealPickup : ObjectContainer
{
    private PlayerHealth _playerHealth;

    public override void Interact()
    {
        if (_playerHealth == null)
            _playerHealth = FindObjectOfType<PlayerHealth>();

        if (_playerHealth == null)
        {
            Debug.LogWarning("[HealPickup] Игрок не найден (PlayerHealth отсутствует в сцене).");
            return;
        }

        if (!_playerHealth.IsDead)
        {
            _playerHealth.Heal(Value);
            Debug.Log($"[HealPickup] Аптечка на {Value} очков здоровья.");
        }
    }
}