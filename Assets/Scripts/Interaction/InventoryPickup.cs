using EndlessExistence.Item_Interaction.Scripts.ObjectScripts;
using UnityEngine;

// Предмет, который подбирается на E и кладётся в инвентарь игрока.
// Наследник ObjectContainer — работает через механику системы взаимодействия
// (подошёл → появилась подсказка «E» → Interact), ассет не изменяется.
// После подбора объект исчезает из сцены (destroyOnUse).
public class InventoryPickup : ObjectContainer
{
    [Tooltip("Предмет, который попадёт в инвентарь. Если пусто — берётся демо-предмет этого типа.")]
    [SerializeField] private ItemData _item;

    [Tooltip("Тип демо-предмета, если _item не назначен в инспекторе.")]
    [SerializeField] private ItemType _fallbackType = ItemType.Heal;

    [SerializeField, Min(1)] private int _amount = 1;

    private bool _collected;

    public ItemData Item => ResolveItem();
    public int Amount => Mathf.Max(1, _amount);

    private void Awake()
    {
        // Предмет забирают разово: даже если объект почему-то не уничтожится,
        // второй раз он уже не сработает.
        destroyOnUse = true;
    }

    public override void Interact()
    {
        if (_collected) return;

        ItemData item = ResolveItem();
        if (item == null)
        {
            Debug.LogWarning($"[InventoryPickup] Не задан предмет ({name}), подбор отменён.", this);
            return;
        }

        _collected = true;
        PickupEvent.Publish(item, Amount);
    }

    // Ассет ItemData назначается в инспекторе; если его нет (нет .asset-файлов),
    // подставляем демо-предмет нужного типа.
    private ItemData ResolveItem()
    {
        if (_item != null) return _item;
        return DemoItemFactory.GetFirstOfType(_fallbackType);
    }
}