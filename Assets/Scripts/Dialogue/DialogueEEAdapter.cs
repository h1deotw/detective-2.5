using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;
using UnityEngine.Events;

public class DialogueEEAdapter : MonoBehaviour
{
    [SerializeField] private DialogueSO _dialogue;

    private ObjectContainer _container;
    private bool _subscribed;

    private void Awake()
    {
        _container = GetComponent<ObjectContainer>();
        if (_container != null)
        {
            if (_container.onInteractWithItem == null)
                _container.onInteractWithItem = new UnityEvent();
            _container.onInteractWithItem.AddListener(OnInteract);
            _subscribed = true;
        }
        else
        {
            Debug.LogWarning($"[DialogueEEAdapter] ObjectContainer not found on '{name}'. Attach to NPC that uses EE interaction.", this);
        }
    }

    private void OnDestroy()
    {
        if (_container != null && _subscribed)
        {
            _container.onInteractWithItem.RemoveListener(OnInteract);
            _subscribed = false;
        }
    }

    private void OnInteract()
    {
        if (_dialogue == null)
        {
            Debug.LogWarning($"[DialogueEEAdapter] No DialogueSO assigned to '{name}'", this);
            return;
        }

        DialogueRunner.EnsureExists().StartDialogue(_dialogue);
    }
}