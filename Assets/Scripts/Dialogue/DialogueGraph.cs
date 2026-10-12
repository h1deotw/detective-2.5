public class DialogueGraph
{
    private readonly DialogueSO _dialogue;
    private DialogueNode _current;
    private bool _isRunning;
    private bool _isFinished;

    public bool IsRunning => _isRunning;
    public bool IsFinished => _isFinished;
    public DialogueNode Current => _current;
    public string CurrentLine => _current != null ? _current.Line : string.Empty;
    public int ChoiceCount => _current != null && _current.HasChoices ? _current.Choices.Count : 0;

    public DialogueGraph(DialogueSO dialogue)
    {
        _dialogue = dialogue;
        if (_dialogue == null)
        {
            _isRunning = false;
            _isFinished = true;
            _current = null;
            return;
        }

        DialogueNode start = _dialogue.GetNode(_dialogue.StartNodeId);
        if (start == null)
        {
            _isRunning = false;
            _isFinished = true;
            _current = null;
            return;
        }

        _current = start;
        _isRunning = true;
        if (_current.HasChoices)
        {
            _isFinished = false;
        }
        else
        {
            _isFinished = true;
        }
    }

    public DialogueChoice GetChoice(int index)
    {
        if (_current == null || !_current.HasChoices)
            return null;
        if (index < 0 || index >= _current.Choices.Count)
            return null;
        return _current.Choices[index];
    }

    public bool Choose(int index)
    {
        if (!_isRunning || _isFinished)
            return false;
        if (_current == null || !_current.HasChoices)
            return false;

        DialogueChoice choice = GetChoice(index);
        if (choice == null)
            return false;

        string nextId = choice.NextNodeId;
        if (string.IsNullOrEmpty(nextId))
        {
            _isRunning = false;
            _isFinished = true;
            return true;
        }

        DialogueNode next = _dialogue.GetNode(nextId);
        if (next == null)
        {
            _isRunning = false;
            _isFinished = true;
            return true;
        }

        _current = next;
        if (_current.HasChoices)
        {
            _isRunning = true;
            _isFinished = false;
        }
        else
        {
            _isRunning = false;
            _isFinished = true;
        }
        return true;
    }
}