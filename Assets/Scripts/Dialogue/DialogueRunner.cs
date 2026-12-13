// Проигрывание диалога по графу DialogueSO: текущая нода, выбор игрока, события начала и конца.
using System;
using UnityEngine;

public class DialogueRunner : MonoBehaviour
{
    public static DialogueRunner Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance._graph != null && !Instance._graph.IsFinished;

    public static event Action<DialogueSO> DialogueStarted;
    public static event Action DialogueEnded;

    private DialogueGraph _graph;
    private DialogueSO _currentDialogue;

    public static DialogueRunner EnsureExists()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("[DialogueRunner]");
        DontDestroyOnLoad(go);
        return go.AddComponent<DialogueRunner>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void StartDialogue(DialogueSO dialogue)
    {
        if (dialogue == null)
        {
            Debug.LogWarning("[DialogueRunner] StartDialogue: dialogue is null");
            return;
        }

        // Пока занят экран смерти, пауза или другое модальное окно — диалог не начинаем.
        if (UiInputLock.Blocked)
            return;

        _currentDialogue = dialogue;
        _graph = new DialogueGraph(dialogue);
        DialogueStarted?.Invoke(dialogue);
    }

    public void EndDialogue()
    {
        _graph = null;
        _currentDialogue = null;
        DialogueEnded?.Invoke();
    }

    public DialogueGraph GetGraph()
    {
        return _graph;
    }

    public void Choose(int index)
    {
        if (_graph == null || !_graph.IsRunning)
            return;

        _graph.Choose(index);
        if (_graph.IsFinished)
        {
            EndDialogue();
        }
    }

    // Игрок закрывает терминальную реплику (узел без ответов).
    public void Continue()
    {
        if (_graph == null || !_graph.IsRunning)
            return;

        _graph.Continue();
        if (_graph.IsFinished)
        {
            EndDialogue();
        }
    }
}