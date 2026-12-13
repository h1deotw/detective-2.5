using UnityEngine;

// Подбираемый предмет, выброшенный из инвентаря: лежит в мире и возвращается в инвентарь по E.
// Регистрируется в InteractableEvent, поэтому PlayerInteractor находит его без поиска по сцене.
public class WorldItemPickup : MonoBehaviour, IInteractable
{
    private ItemData _item;
    private int _amount = 1;

    public string Prompt => "Подобрать";

    public bool CanInteract => _item != null;

    public Transform Transform => transform;

    // Заполняется сразу после создания объекта: что лежит и сколько штук.
    public void Configure(ItemData item, int amount)
    {
        _item = item;
        _amount = Mathf.Max(1, amount);
    }

    private void OnEnable()
    {
        InteractableEvent.Register(this);
    }

    private void OnDisable()
    {
        InteractableEvent.Unregister(this);
    }

    // Забирает предмет в инвентарь. Если места нет — объект остаётся лежать и пишет подсказку.
    public void Interact()
    {
        if (_item == null) return;

        Inventory inventory = InventoryService.Instance != null ? InventoryService.Instance.Inventory : null;
        if (inventory == null || !inventory.CanAdd(_item, _amount))
        {
            if (PickupHintUI.Instance == null) PickupHintUI.EnsureExists();
            if (PickupHintUI.Instance != null) PickupHintUI.Instance.Push("Инвентарь заполнен");
            return;
        }

        PickupEvent.Publish(_item, _amount);
        Destroy(gameObject);
    }
}
