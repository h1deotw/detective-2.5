using UnityEngine;

// Интерактивный NPC: регистрируется в InteractableEvent и по взаимодействию
// запускает диалог через DialogueRunner. Подсказку [E] рисует PlayerInteractor —
// единый стиль для NPC и предметов.
[RequireComponent(typeof(Collider))]
public class DialogueInteractable : MonoBehaviour, IInteractable
{
    [Header("Диалог")]
    [SerializeField] private DialogueSO _dialogue;

    [Header("Подсказка")]
    [Tooltip("Метка действия без клавиши, например \"Поговорить\".")]
    [SerializeField] private string _promptLabel = "Поговорить";

    public DialogueSO Dialogue => _dialogue;

    public string Prompt => _promptLabel;
    public bool CanInteract => _dialogue != null && !DialogueRunner.IsOpen;
    public Transform Transform => transform;

    private void OnEnable()
    {
        InteractableEvent.Register(this);
    }

    private void OnDisable()
    {
        InteractableEvent.Unregister(this);
    }

    public void Interact()
    {
        if (_dialogue == null)
        {
            Debug.LogWarning($"[DialogueInteractable] Не задан DialogueSO у '{name}'.", this);
            return;
        }
        DialogueRunner.EnsureExists().StartDialogue(_dialogue);
    }
}
