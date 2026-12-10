// Вариант ответа в диалоге: текст кнопки и id следующей ноды графа.
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class DialogueChoice
{
    [SerializeField] private string _text;
    [SerializeField] private string _nextNodeId;

    public string Text => _text;
    public string NextNodeId => _nextNodeId;

    public DialogueChoice()
    {
        _text = string.Empty;
        _nextNodeId = string.Empty;
    }

    public DialogueChoice(string text, string nextNodeId)
    {
        _text = text ?? string.Empty;
        _nextNodeId = nextNodeId ?? string.Empty;
    }
}