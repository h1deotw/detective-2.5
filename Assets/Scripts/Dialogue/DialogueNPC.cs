using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;

// NPC: подсказку «E» и вход-триггер даёт система EndlessExistence (EE_Object +
// InteractionSensor), а по взаимодействию этот компонент запускает диалог.
// Работает как предметы проекта (HealPickup/InventoryPickup) — единый стиль взаимодействия.
public class DialogueNPC : ObjectContainer
{
    [SerializeField] private DialogueSO _dialogue;

    public DialogueSO Dialogue => _dialogue;

    public override void Interact()
    {
        if (_dialogue == null)
        {
            Debug.LogWarning($"[DialogueNPC] Не задан DialogueSO у '{name}'.", this);
            return;
        }

        DialogueRunner runner = DialogueRunner.EnsureExists();

        // Если диалог уже открыт — то же нажатие закрывает терминальную реплику
        // (на узле с ответами Continue ничего не делает, там нужен выбор).
        if (DialogueRunner.IsOpen)
        {
            runner.Continue();
            return;
        }

        runner.StartDialogue(_dialogue);
    }
}
