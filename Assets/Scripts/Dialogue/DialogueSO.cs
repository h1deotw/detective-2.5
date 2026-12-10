// ScriptableObject диалога: имя, стартовая нода и список узлов с вариантами ответа.
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Dialogue", menuName = "Game/Dialogue/DialogueSO")]
public class DialogueSO : ScriptableObject
{
    [SerializeField] private string _dialogueName = "Dialogue";
    [SerializeField] private string _startNodeId = string.Empty;
    [SerializeField] private List<DialogueNode> _nodes = new List<DialogueNode>();

    public string StartNodeId => _startNodeId;
    public IReadOnlyList<DialogueNode> Nodes => _nodes;

    public void Configure(string dialogueName, string startNodeId, params DialogueNode[] nodes)
    {
        _dialogueName = dialogueName ?? string.Empty;
        _startNodeId = startNodeId ?? string.Empty;
        _nodes = new List<DialogueNode>(nodes ?? new DialogueNode[0]);
    }

    public DialogueNode GetNode(string id)
    {
        if (string.IsNullOrEmpty(id) || _nodes == null)
            return null;

        for (int i = 0; i < _nodes.Count; i++)
        {
            if (_nodes[i] != null && _nodes[i].Id == id)
                return _nodes[i];
        }

        return null;
    }
}