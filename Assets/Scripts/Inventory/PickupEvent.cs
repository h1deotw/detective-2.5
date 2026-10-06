using System;

// Шина событий подбора предмета. Публикует InventoryPickup (наследник ObjectContainer
// из системы взаимодействия), слушает InventoryService. Событие своё: в системе
// взаимодействия ассета такого события нет, ассет не трогаем.
public static class PickupEvent
{
    // Подбор предмета: (предмет, количество).
    public static event Action<ItemData, int> ItemPickedUp;

    public static void Publish(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return;
        ItemPickedUp?.Invoke(item, amount);
    }

    // Сброс подписок. Нужен юнит-тестам, чтобы не течь между прогонами.
    public static void Reset()
    {
        ItemPickedUp = null;
    }
}
