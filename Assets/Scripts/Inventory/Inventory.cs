using System;
using System.Collections.Generic;
using UnityEngine;

// Одно место в инвентаре: предмет и его количество.
[Serializable]
public class InventorySlot
{
    [SerializeField] private ItemData _item;
    [SerializeField] private int _count;

    public ItemData Item => _item;
    public int Count => _count;
    public bool IsEmpty => _item == null || _count <= 0;

    public void Set(ItemData item, int count)
    {
        _item = item;
        _count = Mathf.Max(0, count);
    }

    public void Add(int amount)
    {
        if (_item == null || amount <= 0) return;
        _count += amount;
    }

    public void Remove(int amount)
    {
        if (amount <= 0) return;

        _count -= amount;
        if (_count <= 0)
        {
            _count = 0;
            _item = null;
        }
    }
}

// Инвентарь игрока: фиксированное число слотов, стаки, операции добавления/снятия/использования.
// Обычный класс без MonoBehaviour — вся логика покрывается EditMode-тестами без запуска игры.
// Изменения подписываются через событие Changed, UI на него реагирует.
public sealed class Inventory
{
    public const int DefaultCapacity = 9;

    private readonly InventorySlot[] _slots;

    // Вызывается при любом изменении содержимого инвентаря.
    public event Action Changed;

    public int Capacity => _slots.Length;
    public IReadOnlyList<InventorySlot> Slots => _slots;

    public Inventory(int capacity = DefaultCapacity)
    {
        int size = Mathf.Max(1, capacity);
        _slots = new InventorySlot[size];
        for (int i = 0; i < size; i++) _slots[i] = new InventorySlot();
    }

    public InventorySlot GetSlot(int index)
    {
        return IsValidIndex(index) ? _slots[index] : null;
    }

    // Проверяет, влезает ли предмет целиком. Сначала доливаются существующие стаки,
    // потом занимаются пустые слоты.
    public bool CanAdd(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;

        int room = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (room >= amount) return true;

            InventorySlot slot = _slots[i];
            if (slot.IsEmpty)
            {
                room += item.Stackable ? item.MaxStack : 1;
            }
            else if (item.Stackable && slot.Item == item)
            {
                room += item.MaxStack - slot.Count;
            }
        }

        return room >= amount;
    }

    // Добавляет предмет. Либо добавляется всё количество, либо ничего (без частичных стаков).
    public bool Add(ItemData item, int amount = 1)
    {
        if (!CanAdd(item, amount)) return false;

        int left = amount;
        for (int i = 0; i < _slots.Length && left > 0; i++)
        {
            InventorySlot slot = _slots[i];
            if (!slot.IsEmpty)
            {
                if (!item.Stackable || slot.Item != item) continue;

                int topUp = Mathf.Min(left, item.MaxStack - slot.Count);
                slot.Add(topUp);
                left -= topUp;
                continue;
            }

            int put = item.Stackable ? Mathf.Min(left, item.MaxStack) : 1;
            slot.Set(item, put);
            left -= put;
        }

        Changed?.Invoke();
        return true;
    }

    // Снимает amount штук из слота. Слот с нулём штук освобождается.
    public bool Remove(int index, int amount = 1)
    {
        if (!IsValidIndex(index) || amount <= 0) return false;

        InventorySlot slot = _slots[index];
        if (slot.IsEmpty) return false;

        slot.Remove(amount);
        Changed?.Invoke();
        return true;
    }

    // Применяет предмет из слота. effect получает предмет; если он вернул true, предмет
    // считается израсходованным (списывается одна штука). Так лечение применяется только
    // если оно реально прошло, и логика остаётся тестируемой без PlayerHealth.
    public bool Use(int index, Func<ItemData, bool> effect)
    {
        if (effect == null || !IsValidIndex(index)) return false;

        InventorySlot slot = _slots[index];
        if (slot.IsEmpty || !slot.Item.IsUsable) return false;

        if (!effect(slot.Item)) return false;

        slot.Remove(1);
        Changed?.Invoke();
        return true;
    }

    public int CountOf(ItemData item)
    {
        if (item == null) return 0;

        int total = 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].IsEmpty && _slots[i].Item == item) total += _slots[i].Count;
        }

        return total;
    }

    public int UsedSlotsCount
    {
        get
        {
            int used = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsEmpty) used++;
            }

            return used;
        }
    }

    public void Clear()
    {
        for (int i = 0; i < _slots.Length; i++) _slots[i].Set(null, 0);
        Changed?.Invoke();
    }

    private bool IsValidIndex(int index)
    {
        return index >= 0 && index < _slots.Length;
    }
}
