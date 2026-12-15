using System.Collections.Generic;
using UnityEngine;

// Связывает DialogueRunner (логика) с DialogueUI (вид).
// Создаётся автоматически после загрузки сцены — сцену и префабы править не нужно.
// Реагирует только на события, без опроса состояния в Update.
[DefaultExecutionOrder(-40)]
public class DialoguePresenter : MonoBehaviour
{
    public static DialoguePresenter Instance { get; private set; }

    private DialogueUI _ui;
    private readonly List<string> _choiceBuffer = new List<string>(8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;

        var go = new GameObject("[DialoguePresenter]");
        DontDestroyOnLoad(go);
        go.AddComponent<DialoguePresenter>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _ui = gameObject.AddComponent<DialogueUI>();
        _ui.ChoiceSelected += OnChoiceSelected;
        _ui.ContinueRequested += OnContinueRequested;
        _ui.CancelRequested += OnCancelRequested;
    }

    private void OnEnable()
    {
        DialogueRunner.DialogueStarted += OnDialogueStarted;
        DialogueRunner.DialogueEnded += OnDialogueEnded;
    }

    private void OnDisable()
    {
        DialogueRunner.DialogueStarted -= OnDialogueStarted;
        DialogueRunner.DialogueEnded -= OnDialogueEnded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnDialogueStarted(DialogueSO dialogue)
    {
        ShowCurrent();
    }

    private void OnDialogueEnded()
    {
        if (_ui != null) _ui.Hide();
    }

    // Показывает текущий узел графа; для узла без ответов UI ждёт «продолжить».
    private void ShowCurrent()
    {
        DialogueRunner runner = DialogueRunner.Instance;
        DialogueGraph graph = runner != null ? runner.GetGraph() : null;

        if (graph == null || graph.Current == null)
        {
            if (runner != null) runner.EndDialogue();
            return;
        }

        _choiceBuffer.Clear();
        if (graph.HasChoices)
        {
            for (int i = 0; i < graph.ChoiceCount; i++)
            {
                DialogueChoice choice = graph.GetChoice(i);
                _choiceBuffer.Add(choice != null ? choice.Text : string.Empty);
            }
        }

        _ui.Show(graph.CurrentLine, _choiceBuffer);
    }

    private void OnChoiceSelected(int index)
    {
        DialogueRunner runner = DialogueRunner.Instance;
        if (runner == null)
            return;

        runner.Choose(index);
        // Если диалог ещё открыт — показываем следующий узел
        // (выбор мог привести к терминальной реплике).
        if (DialogueRunner.IsOpen) ShowCurrent();
    }

    private void OnContinueRequested()
    {
        DialogueRunner runner = DialogueRunner.Instance;
        if (runner != null) runner.Continue();
    }

    // Esc закрывает диалог целиком, независимо от текущего узла.
    private void OnCancelRequested()
    {
        DialogueRunner runner = DialogueRunner.Instance;
        if (runner != null) runner.EndDialogue();
    }
}
