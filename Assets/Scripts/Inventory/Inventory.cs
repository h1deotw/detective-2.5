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
    // Поворот на 90°: CellSize уже пересчитан, флаг нужен, чтобы иконка
    // рисовалась в правильной ориентации и поворот сохранялся при переносе.
    [SerializeField] private bool _rotated;

    public ItemData Item => _item;
    public int Count => _count;
    public bool IsEmpty => _item == null || _count <= 0;

    // Левый верхний угол размещения в ячейках сетки и его размер.
    public Vector2Int Cell => new Vector2Int(_cellX, _cellY);
    public Vector2Int CellSize => new Vector2Int(_cellW, _cellH);
    public bool Rotated => _rotated;

    public void Set(ItemData item, int count)
    {
        _item = item;
        _count = Mathf.Max(0, count);
    }

    public void SetCell(int x, int y, int w, int h, bool rotated = false)
    {
        _cellX = x;
        _cellY = y;
        _cellW = Mathf.Max(1, w);
        _cellH = Mathf.Max(1, h);
        _rotated = rotated;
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

// Инвентарь игрока: сетка ячеек (по умолчанию 4x4), предметы занимают блок w x h ячеек.
// Обычный класс без MonoBehaviour — логика покрывается EditMode-тестами.
// Изменения подписываются через событие Changed, UI на него реагирует.
// Для предметов 1x1 поведение и API совпадают с прежней плоской моделью слотов.
public sealed class Inventory
{
    public const int DefaultCapacity = 16;
    public const int DefaultColumns = 4;
    // Шесть быстрых слотов под клавиши 1-6. Живут вне сетки и хранят целый стак.
    public const int QuickSlotsCount = 3;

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
    private readonly InventorySlot[] _quickSlots = new InventorySlot[QuickSlotsCount];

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
        for (int i = 0; i < _quickSlots.Length; i++) _quickSlots[i] = new InventorySlot();
    }

    // Подбирает ширину сетки: по умолчанию 4x4, иначе квадратная при делителе, иначе одиночный столбец.
    private static int ChooseColumns(int cells)
    {
        if (cells <= 0) return 1;
        if (cells == DefaultCapacity) return DefaultColumns;
        if (cells == 9) return 3;
        if (cells == 6) return 3;
        if (cells == 4) return 2;

        int sqrt = (int)Mathf.Sqrt(cells);
        for (int c = sqrt; c >= 1; c--)
        {
            if (cells % c == 0) return c;
        }
        return 1;
    }

    public InventorySlot GetSlot(int index)
    {
        return IsValidIndex(index) ? _cellSlots[index] : null;
    }

    public InventorySlot GetQuickSlot(int index)
    {
        return index >= 0 && index < QuickSlotsCount ? _quickSlots[index] : null;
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

    // Перемещает блок предмета из sourceIndex в указанную ячейку сетки (сверху-вниз/слева-направо).
    // Если в целевой области есть другой предмет — пытается поменять их местами.
    public bool TryMove(int sourceIndex, int targetX, int targetY)
    {
        InventorySlot slot = GetOriginSlot(sourceIndex);
        return slot != null && TryMove(sourceIndex, targetX, targetY, slot.Rotated);
    }

    // То же с желаемым поворотом: UI при перетаскивании передаёт ориентацию предмета.
    public bool TryMove(int sourceIndex, int targetX, int targetY, bool rotated)
    {
        InventorySlot source = GetOriginSlot(sourceIndex);
        if (source == null) return false;

        int sx = source.Cell.x;
        int sy = source.Cell.y;
        Vector2Int size = SizeFor(source.Item, rotated);
        int sw = size.x;
        int sh = size.y;
        if (targetX == sx && targetY == sy && rotated == source.Rotated) return false;
        if (!AreaInBounds(targetX, targetY, sw, sh)) return false;

        // Предметы в целевой области, кроме самого перемещаемого блока.
        var others = new List<InventorySlot>();
        for (int yy = 0; yy < sh; yy++)
        {
            for (int xx = 0; xx < sw; xx++)
            {
                InventorySlot other = _cellSlots[(targetY + yy) * _columns + (targetX + xx)];
                if (other == null || other.IsEmpty || other == source) continue;
                if (!others.Contains(other)) others.Add(other);
            }
        }

        // Свободная область — просто переносим блок на новое место.
        if (others.Count == 0)
        {
            PlaceMoved(source, targetX, targetY, size, rotated);
            Changed?.Invoke();
            return true;
        }

        // Обмен возможен только с одним предметом и только если на новых местах
        // блоки не делят ячейки (иначе один затёр бы другой).
        if (others.Count != 1) return false;
        InventorySlot otherSlot = others[0];
        Vector2Int otherSize = otherSlot.CellSize;
        if (!AreaInBounds(sx, sy, otherSize.x, otherSize.y)) return false;
        if (!CanSwapAreas(targetX, targetY, sw, sh, sx, sy, otherSize.x, otherSize.y, source, otherSlot))
            return false;

        ItemData sourceItem = source.Item;
        int sourceCount = source.Count;
        ItemData otherItem = otherSlot.Item;
        int otherCount = otherSlot.Count;
        bool otherRotated = otherSlot.Rotated;

        ClearCells(source);
        ClearCells(otherSlot);

        var moved = new InventorySlot();
        moved.Set(sourceItem, sourceCount);
        moved.SetCell(targetX, targetY, sw, sh, rotated);
        MarkArea(_cellSlots, targetX, targetY, sw, sh, moved);
        _entries.Add(moved);

        var swapped = new InventorySlot();
        swapped.Set(otherItem, otherCount);
        swapped.SetCell(sx, sy, otherSize.x, otherSize.y, otherRotated);
        MarkArea(_cellSlots, sx, sy, otherSize.x, otherSize.y, swapped);
        _entries.Add(swapped);

        Changed?.Invoke();
        return true;
    }

    // Строгая проверка размещения блока size в ячейке cellIndex: блок обязан целиком лежать
    // в сетке и все его ячейки должны быть свободны. ignore — текущее размещение предмета
    // (при перетаскивании его собственные ячейки не считаются занятыми).
    public bool CanPlaceAt(int cellIndex, Vector2Int size, InventorySlot ignore = null)
    {
        if (!IsValidIndex(cellIndex)) return false;

        int w = Mathf.Max(1, size.x);
        int h = Mathf.Max(1, size.y);
        int x = cellIndex % _columns;
        int y = cellIndex / _columns;
        if (x + w > _columns || y + h > _rows) return false;

        for (int yy = 0; yy < h; yy++)
        {
            for (int xx = 0; xx < w; xx++)
            {
                InventorySlot slot = _cellSlots[(y + yy) * _columns + (x + xx)];
                if (slot == ignore) continue;
                if (!slot.IsEmpty) return false;
            }
        }

        return true;
    }

    // Проверка без изменения состояния: встанет ли блок из sourceIndex в targetX/targetY.
    // Повторяет правила TryMove: свободная область либо обмен с одним предметом,
    // который помещается на старое место.
    public bool CanMoveTo(int sourceIndex, int targetX, int targetY)
    {
        InventorySlot slot = GetOriginSlot(sourceIndex);
        return slot != null && CanMoveTo(sourceIndex, targetX, targetY, slot.Rotated);
    }

    public bool CanMoveTo(int sourceIndex, int targetX, int targetY, bool rotated)
    {
        InventorySlot source = GetOriginSlot(sourceIndex);
        if (source == null) return false;

        int sx = source.Cell.x;
        int sy = source.Cell.y;
        Vector2Int size = SizeFor(source.Item, rotated);
        if (targetX == sx && targetY == sy && rotated == source.Rotated) return false;
        if (!AreaInBounds(targetX, targetY, size.x, size.y)) return false;

        InventorySlot other = null;
        for (int yy = 0; yy < size.y; yy++)
        {
            for (int xx = 0; xx < size.x; xx++)
            {
                InventorySlot slot = _cellSlots[(targetY + yy) * _columns + (targetX + xx)];
                if (slot == null || slot.IsEmpty || slot == source) continue;
                if (other == null) other = slot;
                else if (slot != other) return false; // два разных предмета — обмен невозможен
            }
        }

        if (other == null) return true;

        Vector2Int otherSize = other.CellSize;
        if (!AreaInBounds(sx, sy, otherSize.x, otherSize.y)) return false;
        return CanSwapAreas(targetX, targetY, size.x, size.y, sx, sy, otherSize.x, otherSize.y, source, other);
    }

    // Поворачивает предмет на 90°. Сначала пробует оставить левый верхний угол,
    // иначе ищет первое свободное место под новый размер. Квадрат не поворачивается.
    public bool TryRotate(int cellIndex)
    {
        InventorySlot slot = GetOriginSlot(cellIndex);
        if (slot == null || slot.Item == null) return false;

        Vector2Int newSize = RotateSize(slot.CellSize);
        if (newSize == slot.CellSize) return false;

        int ox = slot.Cell.x;
        int oy = slot.Cell.y;
        bool rotated = !slot.Rotated;

        if (CanPlaceAt(oy * _columns + ox, newSize, slot))
        {
            PlaceMoved(slot, ox, oy, newSize, rotated);
            Changed?.Invoke();
            return true;
        }

        for (int y = 0; y < _rows; y++)
        {
            for (int x = 0; x < _columns; x++)
            {
                if (!CanPlaceAt(y * _columns + x, newSize, slot)) continue;
                PlaceMoved(slot, x, y, newSize, rotated);
                Changed?.Invoke();
                return true;
            }
        }

        return false;
    }

    // Переносит целый стак из ячейки сетки в быстрый слот. Слот должен быть пустым.
    public bool TryEquipToQuickSlot(int cellIndex, int quickIndex)
    {
        if (quickIndex < 0 || quickIndex >= QuickSlotsCount) return false;
        InventorySlot source = GetOriginSlot(cellIndex);
        if (source == null) return false;

        InventorySlot target = _quickSlots[quickIndex];
        if (!target.IsEmpty) return false;

        ItemData item = source.Item;
        int count = source.Count;
        bool rotated = source.Rotated;
        Vector2Int size = SizeFor(item, rotated);

        ClearCells(source);
        target.Set(item, count);
        target.SetCell(0, 0, size.x, size.y, rotated);
        Changed?.Invoke();
        return true;
    }

    // Возвращает предмет из быстрого слота в сетку. Отказ, если весь стак не влезает.
    public bool TryUnequipFromQuickSlot(int quickIndex)
    {
        if (quickIndex < 0 || quickIndex >= QuickSlotsCount) return false;
        InventorySlot quick = _quickSlots[quickIndex];
        if (quick.IsEmpty) return false;

        List<Placement> plan = PlanAdd(quick.Item, quick.Count, quick.Rotated);
        if (plan == null) return false;

        Commit(plan, quick.Item, quick.Rotated);
        quick.Set(null, 0);
        Changed?.Invoke();
        return true;
    }

    // Размер предмета в ячейках с учётом поворота: 1x2 в повёрнутом виде — 2x1.
    public static Vector2Int SizeFor(ItemData item, bool rotated)
    {
        if (item == null) return Vector2Int.one;
        Vector2Int size = item.Size;
        return rotated ? new Vector2Int(size.y, size.x) : size;
    }

    public static Vector2Int RotateSize(Vector2Int size)
    {
        return new Vector2Int(Mathf.Max(1, size.y), Mathf.Max(1, size.x));
    }

    // Если эффект вернул true — тратим одну единицу предмета.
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

    // Применяет предмет из быстрого слота по той же схеме, что Use для сетки:
    // списываем одну единицу только при успешном эффекте.
    public bool UseQuickSlot(int quickIndex, Func<ItemData, bool> effect)
    {
        if (effect == null) return false;
        if (quickIndex < 0 || quickIndex >= QuickSlotsCount) return false;

        InventorySlot slot = _quickSlots[quickIndex];
        if (slot.IsEmpty || !slot.Item.IsUsable) return false;
        if (!effect(slot.Item)) return false;

        slot.Remove(1);
        if (slot.IsEmpty) slot.Set(null, 0);
        Changed?.Invoke();
        return true;
    }

    // Забирает предметы из быстрого слота (патроны, расходники). Пустой слот освобождается.
    public bool RemoveFromQuickSlot(int quickIndex, int amount = 1)
    {
        if (amount <= 0) return false;
        if (quickIndex < 0 || quickIndex >= QuickSlotsCount) return false;

        InventorySlot slot = _quickSlots[quickIndex];
        if (slot.IsEmpty || slot.Count < amount) return false;

        slot.Remove(amount);
        if (slot.IsEmpty) slot.Set(null, 0);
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

        for (int i = 0; i < _quickSlots.Length; i++)
        {
            if (_quickSlots[i].Item == item) total += _quickSlots[i].Count;
        }

        return total;
    }

    public int UsedSlotsCount => _entries.Count;

    public void Clear()
    {
        for (int i = 0; i < _cellSlots.Length; i++) _cellSlots[i] = new InventorySlot();
        for (int i = 0; i < _quickSlots.Length; i++) _quickSlots[i] = new InventorySlot();
        _entries.Clear();
        Changed?.Invoke();
    }

    // Блок по любой его ячейке. Пустая ячейка или неверный индекс — null.
    private InventorySlot GetOriginSlot(int cellIndex)
    {
        if (!IsValidIndex(cellIndex)) return null;

        InventorySlot slot = _cellSlots[cellIndex];
        if (slot == null || slot.IsEmpty) return null;

        int origin = slot.Cell.y * _columns + slot.Cell.x;
        return IsValidIndex(origin) ? _cellSlots[origin] : null;
    }

    private bool AreaInBounds(int x, int y, int w, int h)
    {
        return x >= 0 && y >= 0 && x + w <= _columns && y + h <= _rows;
    }

    // Обмен двух блоков возможен, если ни одна ячейка их областей не занята третьим предметом
    // и целевая область не пересекается со старой: иначе MarkArea затёр бы часть блока.
    private bool CanSwapAreas(int tx, int ty, int tw, int th, int sx, int sy, int sw, int sh,
        InventorySlot source, InventorySlot other)
    {
        if (tx < sx + sw && sx < tx + tw && ty < sy + sh && sy < ty + th) return false;

        for (int y = 0; y < th; y++)
        {
            for (int x = 0; x < tw; x++)
            {
                InventorySlot slot = _cellSlots[(ty + y) * _columns + (tx + x)];
                if (slot != null && !slot.IsEmpty && slot != source && slot != other) return false;
            }
        }

        for (int y = 0; y < sh; y++)
        {
            for (int x = 0; x < sw; x++)
            {
                InventorySlot slot = _cellSlots[(sy + y) * _columns + (sx + x)];
                if (slot != null && !slot.IsEmpty && slot != source && slot != other) return false;
            }
        }

        return true;
    }

    // Переносит существующий блок на новое место с сохранением предмета и количества.
    private void PlaceMoved(InventorySlot slot, int x, int y, Vector2Int size, bool rotated)
    {
        ItemData item = slot.Item;
        int count = slot.Count;

        ClearCells(slot);

        var moved = new InventorySlot();
        moved.Set(item, count);
        moved.SetCell(x, y, size.x, size.y, rotated);
        MarkArea(_cellSlots, x, y, size.x, size.y, moved);
        _entries.Add(moved);
    }

    // Строит план добавления на сухой копии сетки. null — предмет целиком не влезает.
    private List<Placement> PlanAdd(ItemData item, int amount, bool rotated = false)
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
        Vector2Int size = SizeFor(item, rotated);
        var grid = new InventorySlot[_cellSlots.Length];
        Array.Copy(_cellSlots, grid, _cellSlots.Length);

        while (left > 0)
        {
            int put = item.Stackable ? Mathf.Min(left, item.MaxStack) : 1;
            if (!TryPlace(grid, item, size, put, rotated, out int px, out int py)) return null;

            plan.Add(new Placement { Target = null, X = px, Y = py, Amount = put });
            left -= put;
        }

        return plan;
    }

    // Ищет первый свободный блок под предмет (сверху вниз, слева направо) и метит его
    // в переданной сетке. Помеченное размещение — временный слот, для Add он пересоздаётся.
    private bool TryPlace(InventorySlot[] grid, ItemData item, Vector2Int size, int count, bool rotated,
        out int outX, out int outY)
    {
        for (int y = 0; y < _rows; y++)
        {
            for (int x = 0; x < _columns; x++)
            {
                if (!IsAreaFree(grid, x, y, size.x, size.y)) continue;

                var slot = new InventorySlot();
                slot.Set(item, count);
                slot.SetCell(x, y, size.x, size.y, rotated);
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

    private void Commit(List<Placement> plan, ItemData item, bool rotated = false)
    {
        Vector2Int size = SizeFor(item, rotated);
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
            slot.SetCell(p.X, p.Y, size.x, size.y, rotated);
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
