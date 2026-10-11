using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;

// Адаптер: переводит предметы EndlessExistence (ObjectContainer) на общую систему
// IInteractable — чтобы у предметов и NPC была одна подсказка и один обработчик E.
// Логику подбора оставляем в самом ObjectContainer (InventoryPickup/HealPickup),
// InteractionSensor у таких предметов выключается, чтобы не было двойного срабатывания.
public class InteractableObject : MonoBehaviour, IInteractable
{
    [Tooltip("Метка действия без клавиши, например \"Подобрать\".")]
    [SerializeField] private string _promptLabel = "Подобрать";

    private ObjectContainer _container;
    private EE_Object _object;

    public string Prompt => _promptLabel;
    public bool CanInteract => _container != null && !DialogueRunner.IsOpen;
    public Transform Transform => transform;

    private void Awake()
    {
        _container = GetComponent<ObjectContainer>();
        _object = GetComponent<EE_Object>();

        if (_container == null)
            Debug.LogWarning($"[InteractableObject] Нет ObjectContainer на '{name}', предмет не будет работать.", this);
    }

    private void OnEnable() => InteractableEvent.Register(this);
    private void OnDisable() => InteractableEvent.Unregister(this);

    public void Interact()
    {
        if (_container == null) return;

        // Повторяем порядок EndlessExistence: подбор → звук → событие → уничтожение.
        _container.Interact();
        if (_object != null) _object.PlaySound();
        _container.onInteractWithItem?.Invoke();
        if (_container.destroyOnUse) _container.DestroyOnUse();
    }
}
