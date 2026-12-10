// Узел диалога: реплика NPC и список вариантов ответа игрока.
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DialogueNode
{
    [SerializeField] private string _id;
    [SerializeField] private string _line;
    [SerializeField] private List<DialogueChoice> _choices = new List<DialogueChoice>();

    public string Id => _id;
    public string Line => _line;
    public IReadOnlyList<DialogueChoice> Choices => _choices;
    public bool HasChoices => _choices != null && _choices.Count > 0;

    public DialogueNode()
    {
        _id = string.Empty;
        _line = string.Empty;
        _choices = new List<DialogueChoice>();
    }

    public DialogueNode(string id, string line, params DialogueChoice[] choices)
    {
        _id = id ?? string.Empty;
        _line = line ?? string.Empty;
        _choices = new List<DialogueChoice>(choices ?? Array.Empty<DialogueChoice>());
    }
}