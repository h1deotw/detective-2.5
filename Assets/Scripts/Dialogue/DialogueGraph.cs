// Состояние прохождения диалога: хранит текущий узел и продвигает его по выбору игрока.
// Отделено от MonoBehaviour, чтобы логику можно было покрыть юнит-тестами.
public class DialogueGraph
{
    private readonly DialogueSO _dialogue;
    private DialogueNode _current;
    private bool _finished;

    public bool IsRunning => !_finished && _current != null;
    public bool IsFinished => _finished;
    public DialogueNode Current => _current;
    public string CurrentLine => _current != null ? _current.Line : string.Empty;
    public int ChoiceCount => _current != null && _current.HasChoices ? _current.Choices.Count : 0;

    // Узел с ответами ждёт выбора; узел без ответов — терминальная реплика, ждёт Continue.
    public bool HasChoices => _current != null && _current.HasChoices;

    public DialogueGraph(DialogueSO dialogue)
    {
        _dialogue = dialogue;
        if (_dialogue == null)
        {
            _finished = true;
            return;
        }

        _current = _dialogue.GetNode(_dialogue.StartNodeId);
        _finished = _current == null;
    }

    public DialogueChoice GetChoice(int index)
    {
        if (!HasChoices)
            return null;
        if (index < 0 || index >= _current.Choices.Count)
            return null;
        return _current.Choices[index];
    }

    // Игрок выбрал ответ; продвигаем диалог на следующий узел.
    public bool Choose(int index)
    {
        if (_finished || !HasChoices)
            return false;

        DialogueChoice choice = GetChoice(index);
        if (choice == null)
            return false;

        Advance(choice.NextNodeId);
        return true;
    }

    // Игрок закрывает терминальную реплику (узел без ответов).
    public void Continue()
    {
        if (_finished || HasChoices)
            return;
        _finished = true;
        _current = null;
    }

    private void Advance(string nextNodeId)
    {
        if (string.IsNullOrEmpty(nextNodeId))
        {
            _finished = true;
            _current = null;
            return;
        }

        DialogueNode next = _dialogue.GetNode(nextNodeId);
        if (next == null)
        {
            _finished = true;
            _current = null;
            return;
        }

        _current = next;
        // Если у следующего узла нет ответов — это терминальная реплика, её показываем и ждём Continue.
    }
}
