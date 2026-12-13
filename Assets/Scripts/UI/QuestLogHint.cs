using UnityEngine;
using UnityEngine.InputSystem;

// Просмотр текущей задачи по C. Тексты задач — короткий список в коде (правка только
// в этом файле). Вывод идёт через существующую систему подсказок PickupHintUI.
// Компонент вешается сам при загрузке сцены, сцену и префабы не правим.
public class QuestLogHint : MonoBehaviour
{
    // Демо-шаги пролога: игрок видит только текущий.
    private static readonly string[] QuestLines =
    {
        "Задача: Грей-стрит, 14 — осмотреть тело у забегаловки.",
        "Задача: поговорить с барменом и узнать про пропуск.",
        "Задача: найти код от кодового замка."
    };

    [SerializeField] private Key _showKey = Key.C;
    [SerializeField, Min(1f)] private float _holdSeconds = 6f;
    [SerializeField] private bool _logActions = true;

    private static int _index;

    public static int CurrentIndex => _index;
    public static string CurrentLine => QuestLines[_index];

    public static void SetIndex(int index)
    {
        _index = Mathf.Clamp(index, 0, QuestLines.Length - 1);
    }

    public static void Advance() => SetIndex(_index + 1);

    // Статика не должна переживать Play Mode с выключенным domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _index = 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<QuestLogHint>() != null) return;
        new GameObject("[QuestLog]").AddComponent<QuestLogHint>();
    }

    private void Update()
    {
        // В открытом инвентаре, во время миниигры перезарядки и на паузе клавиши не перехватываем.
        if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) return;
        if (ReloadMinigameUI.Instance != null && ReloadMinigameUI.Instance.IsActive) return;
        if (UiInputLock.Blocked) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (!keyboard[_showKey].wasPressedThisFrame) return;

        if (PickupHintUI.Instance == null) PickupHintUI.EnsureExists();
        if (PickupHintUI.Instance != null) PickupHintUI.Instance.Push(CurrentLine, _holdSeconds);

        if (_logActions) Debug.Log($"[Quest] {CurrentLine}");
    }
}
