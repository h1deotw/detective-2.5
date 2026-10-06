using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;

// Шина событий запуска мини-игры. Конкретные мини-игры подписываются сами,
// поэтому один и тот же класс объекта переиспользуется под разные игры.
public static class MinigameEvent
{
    // Запрос мини-игры: идентификатор из инспектора.
    public static event System.Action<string> MinigameRequested;

    public static void Publish(string minigameId)
    {
        if (string.IsNullOrEmpty(minigameId)) return;
        MinigameRequested?.Invoke(minigameId);
    }

    // Сброс подписок. Нужен юнит-тестам, чтобы не течь между прогонами.
    public static void Reset()
    {
        MinigameRequested = null;
    }
}

// Интерактивный объект, который запускает мини-игру. Сама мини-игра пока не реализована:
// класс только публикует событие с идентификатором, а конкретную игру позже подпишется
// на MinigameEvent. В отличие от предмета, объект из сцены не исчезает (destroyOnUse = false).
public class MinigameObject : ObjectContainer
{
    [Tooltip("Идентификатор мини-игры. По нему слушатель решает, какую игру открыть.")]
    [SerializeField] private string _minigameId = "default";

    public string MinigameId => _minigameId;

    private void Awake()
    {
        // Объект остаётся на месте: игрок может вернуться и запустить игру снова.
        destroyOnUse = false;
    }

    public override void Interact()
    {
        if (string.IsNullOrEmpty(_minigameId))
        {
            Debug.LogWarning($"[MinigameObject] Не задан идентификатор мини-игры ({name}).", this);
            return;
        }

        Debug.Log($"[MinigameObject] Запрошена мини-игра «{_minigameId}».");
        MinigameEvent.Publish(_minigameId);
    }
}