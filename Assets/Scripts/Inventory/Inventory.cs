using System;
using System.Collections.Generic;
using UnityEngine;

// Одно размещение предмета в сетке инвентаря: предмет, количество и левый верхний угол
// в ячейках. Предмет размера w x h занимает блок ячеек, но остаётся одним объектом слота.
[Serializable]
public class InventorySlot
{
    [SerializeField] private ItemData _item;
    [SerializeField] private int _count;
    [SerializeField] private int _cellX;
    [SerializeField] private int _cellY;
    [SerializeField] private int _cellW = 1;
    [SerializeField] private int _cellH = 1;

    public ItemData Item => _item;
    public int Count => _count;
    public bool IsEmpty => _item == null || _count <= 0;

    // Левый верхний угол размещения в ячейках сетки и его размер.
    public Vector2Int Cell => new Vector2Int(_cellX, _cellY);
    public Vector2Int CellSize => new Vector2Int(_cellW, _cellH);

    public void Set(ItemData item, int count)
    {
        _item = item;
        _count = Mathf.Max(0, count);
    }

    public void SetCell(int x, int y, int w, int h)
    {
        _cellX = x;
        _cellY = y;
        _cellW = Mathf.Max(1, w);
        _cellH = Mathf.Max(1, h);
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

// Инвентарь игрока: сетка ячеек (по умолчанию 3x3), предметы занимают блок w x h ячеек.
// Обычный класс без MonoBehaviour — логика покрывается EditMode-тестами.
// Изменения подписываются через событие Changed, UI на него реагирует.
// Для предметов 1x1 поведение и API совпадают с прежней плоской моделью слотов.
public sealed class Inventory
{
    public const int DefaultCapacity = 9;
    public const int DefaultColumns = 3;

    // Размещение предмета: куда встаёт блок ячеек и сколько добавить.
    private struct Placement
    {
        public InventorySlot Target; // null — это новое размещение, иначе долив существующего стака
        public int X;
        public int Y;
        public int Amount;
        public bool IsNew => Target == null;
    }

    // По ячейке — ссылка на размещение (или своя пустая ячейка). Общий блок ссылается
    // на один и тот же InventorySlot, поэтому Count/Item читаются из любой его ячейки.
    private readonly InventorySlot[] _cellSlots;
    private readonly List<InventorySlot> _entries = new List<InventorySlot>();

    private readonly int _columns;
    private readonly int _rows;

    // Вызывается при любом изменении содержимого инвентаря.
    public event Action Changed;

    public int Capacity => _cellSlots.Length;
    public int Columns => _columns;
    public int Rows => _rows;

    // Уникальные размещения предметов (не ячейки).
    public IReadOnlyList<InventorySlot> Slots => _entries;

    public Inventory(int capacity = DefaultCapacity)
    {
        int cells = Mathf.Max(1, capacity);
        _columns = ChooseColumns(cells);
        _rows = cells / _columns;
        _cellSlots = new InventorySlot[_columns * _rows];
        for (int i = 0; i < _cellSlots.Length; i++) _cellSlots[i] = new InventorySlot();
    }

    // Подбирает ширину сетки так, чтобы ячеек было ровно capacity: по умолчанию 3,
    // иначе наибольший делитель ёмкости (иначе сетка в один столбец).
    private static int ChooseColumns(int cells)
    {
        int max = Mathf.Min(DefaultColumns, cells);
        for (int c = max; c > 1; c--)
        {
            if (cells % c == 0) return c;
        }

        return 1;
    }

    public InventorySlot GetSlot(int index)
    {
        return IsValidIndex(index) ? _cellSlots[index] : null;
    }

    // Проверяет, влезает ли предмет целиком: сначала долив существующих стаков, потом
    // свободные блоки под новые размещения. Либо всё, либо ничего.
    public bool CanAdd(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;
        return PlanAdd(item, amount) != null;
    }

    public bool Add(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;

        List<Placement> plan = PlanAdd(item, amount);
        if (plan == null) return false;

        Commit(plan, item);
        Changed?.Invoke();
        return true;
    }

    // Снимает amount штук из блока, покрывающего ячейку index. Пустой блок освобождает ячейки.
    public bool Remove(int index, int amount = 1)
    {
        if (!IsValidIndex(index) || amount <= 0) return false;

        InventorySlot slot = _cellSlots[index];
        if (slot.IsEmpty) return false;

        slot.Remove(amount);
        if (slot.IsEmpty) ClearCells(slot);
        Changed?.Invoke();
        return true;
    }

    // Применяет предмет из блока, покрывающего ячейку index. effect возвращает true,
    // если эффект прошёл — тогда списывается одна штука.
    public bool Use(int index, Func<ItemData, bool> effect)
    {
        if (effect == null || !IsValidIndex(index)) return false;

        InventorySlot slot = _cellSlots[index];
        if (slot.IsEmpty || !slot.Item.IsUsable) return false;

        if (!effect(slot.Item)) return false;

        slot.Remove(1);
        if (slot.IsEmpty) ClearCells(slot);
        Changed?.Invoke();
        return true;
    }

    public int CountOf(ItemData item)
    {
        if (item == null) return 0;

        int total = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i].Item == item) total += _entries[i].Count;
        }

        return total;
    }

    public int UsedSlotsCount => _entries.Count;

    public void Clear()
    {
        for (int i = 0; i < _cellSlots.Length; i++) _cellSlots[i] = new InventorySlot();
        _entries.Clear();
        Changed?.Invoke();
    }

    // Строит план добавления на сухой копии сетки. null — предмет целиком не влезает.
    private List<Placement> PlanAdd(ItemData item, int amount)
    {
        var plan = new List<Placement>();
        int left = amount;

        // 1. Долив существующих стаков того же предмета.
        if (item.Stackable)
        {
            for (int i = 0; i < _entries.Count && left > 0; i++)
            {
                InventorySlot entry = _entries[i];
                if (entry.Item != item) continue;

                int room = item.MaxStack - entry.Count;
                if (room <= 0) continue;

                int take = Mathf.Min(room, left);
                plan.Add(new Placement { Target = entry, Amount = take });
                left -= take;
            }
        }

        // 2. Новые размещения на свободных блоках.
        Vector2Int size = item.Size;
        var grid = new InventorySlot[_cellSlots.Length];
        Array.Copy(_cellSlots, grid, _cellSlots.Length);

        while (left > 0)
        {
            int put = item.Stackable ? Mathf.Min(left, item.MaxStack) : 1;
            if (!TryPlace(grid, item, size, put, out int px, out int py)) return null;

            plan.Add(new Placement { Target = null, X = px, Y = py, Amount = put });
            left -= put;
        }

        return plan;
    }

    // Ищет первый свободный блок под предмет (сверху вниз, слева направо) и метит его
    // в переданной сетке. Помеченное размещение — временный слот, для Add он пересоздаётся.
    private bool TryPlace(InventorySlot[] grid, ItemData item, Vector2Int size, int count,
        out int outX, out int outY)
    {
        for (int y = 0; y < _rows; y++)
        {
            for (int x = 0; x < _columns; x++)
            {
                if (!IsAreaFree(grid, x, y, size.x, size.y)) continue;

                var slot = new InventorySlot();
                slot.Set(item, count);
                slot.SetCell(x, y, size.x, size.y);
                MarkArea(grid, x, y, size.x, size.y, slot);

                outX = x;
                outY = y;
                return true;
            }
        }

        outX = 0;
        outY = 0;
        return false;
    }

    private void Commit(List<Placement> plan, ItemData item)
    {
        Vector2Int size = item.Size;
        for (int i = 0; i < plan.Count; i++)
        {
            Placement p = plan[i];
            if (!p.IsNew)
            {
                p.Target.Add(p.Amount);
                continue;
            }

            var slot = new InventorySlot();
            slot.Set(item, p.Amount);
            slot.SetCell(p.X, p.Y, size.x, size.y);
            MarkArea(_cellSlots, p.X, p.Y, size.x, size.y, slot);
            _entries.Add(slot);
        }
    }

    // Освобождает ячейки блока: каждая ячейка получает собственный пустой слот, чтобы
    // следующие размещения не делили один объект.
    private void ClearCells(InventorySlot slot)
    {
        Vector2Int cell = slot.Cell;
        Vector2Int size = slot.CellSize;
        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                int idx = (cell.y + y) * _columns + (cell.x + x);
                if (_cellSlots[idx] == slot) _cellSlots[idx] = new InventorySlot();
            }
        }

        _entries.Remove(slot);
    }

    private void MarkArea(InventorySlot[] grid, int x, int y, int w, int h, InventorySlot slot)
    {
        for (int yy = 0; yy < h; yy++)
        {
            for (int xx = 0; xx < w; xx++)
            {
                grid[(y + yy) * _columns + (x + xx)] = slot;
            }
        }
    }

    private bool IsAreaFree(InventorySlot[] grid, int x, int y, int w, int h)
    {
        if (x < 0 || y < 0 || x + w > _columns || y + h > _rows) return false;

        for (int yy = 0; yy < h; yy++)
        {
            for (int xx = 0; xx < w; xx++)
            {
                if (!grid[(y + yy) * _columns + (x + xx)].IsEmpty) return false;
            }
        }

        return true;
    }

    private bool IsValidIndex(int index)
    {
        return index >= 0 && index < _cellSlots.Length;
    }
}
