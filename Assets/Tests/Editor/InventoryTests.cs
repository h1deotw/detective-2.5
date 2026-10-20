using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// EditMode-тесты модели инвентаря. Запускаются без запуска игры.
// asmdef здесь намеренно нет: сборка с ним не видела бы код из Assembly-CSharp.
// Папка Editor — тесты попадают в Assembly-CSharp-Editor, который видит и предметы, и NUnit.
public class InventoryTests
{
    private readonly List<ItemData> _created = new List<ItemData>();

    [TearDown]
    public void TearDown()
    {
        foreach (ItemData item in _created)
        {
            if (item != null) Object.DestroyImmediate(item);
        }
        _created.Clear();
    }

    private ItemData CreateItem(string id, ItemType type = ItemType.Weapon, bool stackable = true,
        int maxStack = 1, float healAmount = 0f)
    {
        var item = ScriptableObject.CreateInstance<ItemData>();
        item.Configure(id, id, type, null, stackable, maxStack, healAmount);
        _created.Add(item);
        return item;
    }

    private ItemData CreateHeal(string id, int maxStack = 3, float healAmount = 35f)
    {
        return CreateItem(id, ItemType.Heal, true, maxStack, healAmount);
    }

    private ItemData CreateSized(string id, int w, int h, bool stackable = false, int maxStack = 1,
        ItemType type = ItemType.Weapon)
    {
        var item = ScriptableObject.CreateInstance<ItemData>();
        item.Configure(id, id, type, null, stackable, maxStack, 0f, 0, null, new Vector2Int(w, h));
        _created.Add(item);
        return item;
    }

    [Test]
    public void StackableItem_FillsExistingStackBeforeTakingNewSlot()
    {
        var inventory = new Inventory(capacity: 4);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 5);

        Assert.IsTrue(inventory.Add(ammo, 7));

        Assert.AreEqual(5, inventory.GetSlot(0).Count, "Первый слот заполняется до MaxStack.");
        Assert.AreEqual(2, inventory.GetSlot(1).Count, "Остаток уходит в следующий слот.");
        Assert.IsTrue(inventory.GetSlot(2).IsEmpty, "Лишние слоты не занимаются.");
        Assert.AreEqual(2, inventory.UsedSlotsCount);
    }

    [Test]
    public void Add_IsAtomic_WhenAmountDoesNotFit()
    {
        var inventory = new Inventory(capacity: 2);
        ItemData revolver = CreateItem("revolver", ItemType.Weapon, false, 1);

        Assert.IsFalse(inventory.Add(revolver, 3), "Три несстакиваемых предмета не влезают в два слота.");
        Assert.AreEqual(0, inventory.UsedSlotsCount, "Частично добавлять нельзя: инвентарь остаётся пустым.");
    }

    [Test]
    public void NonStackableItem_TakesOneSlotPerUnit()
    {
        var inventory = new Inventory(capacity: 3);
        ItemData revolver = CreateItem("revolver", ItemType.Weapon, false, 1);

        Assert.IsTrue(inventory.Add(revolver, 3));

        Assert.AreEqual(3, inventory.UsedSlotsCount);
        for (int i = 0; i < 3; i++) Assert.AreEqual(1, inventory.GetSlot(i).Count);
    }

    [Test]
    public void DifferentItems_DoNotStackTogether()
    {
        var inventory = new Inventory(capacity: 4);
        ItemData first = CreateItem("bandage", ItemType.Heal, true, 5, 10f);
        ItemData second = CreateItem("bandage", ItemType.Heal, true, 5, 10f);

        Assert.IsTrue(inventory.Add(first, 3));
        Assert.IsTrue(inventory.Add(second, 3));

        Assert.AreEqual(2, inventory.UsedSlotsCount, "Стакаются только ссылки на один и тот же предмет.");
        Assert.AreEqual(3, inventory.GetSlot(0).Count);
        Assert.AreEqual(3, inventory.GetSlot(1).Count);
    }

    [Test]
    public void Remove_FreesSlot_WhenCountReachesZero()
    {
        var inventory = new Inventory(capacity: 2);
        ItemData medkit = CreateHeal("medkit", maxStack: 3);

        Assert.IsTrue(inventory.Add(medkit, 3));
        Assert.IsTrue(inventory.Remove(0, 3));

        Assert.IsTrue(inventory.GetSlot(0).IsEmpty, "Слот освобождается.");
        Assert.AreEqual(0, inventory.UsedSlotsCount);
    }

    [Test]
    public void Remove_Fails_ForInvalidIndexOrEmptySlot()
    {
        var inventory = new Inventory(capacity: 2);

        Assert.IsFalse(inventory.Remove(-1, 1), "Отрицательный индекс недопустим.");
        Assert.IsFalse(inventory.Remove(5, 1), "Индекс за пределами инвентаря недопустим.");
        Assert.IsFalse(inventory.Remove(0, 1), "Пустой слот снять нельзя.");
    }

    [Test]
    public void Use_ConsumesOne_OnlyWhenEffectSucceeded()
    {
        var inventory = new Inventory(capacity: 2);
        ItemData medkit = CreateHeal("medkit", maxStack: 3);
        inventory.Add(medkit, 3);

        Assert.IsTrue(inventory.Use(0, _ => true));
        Assert.AreEqual(2, inventory.GetSlot(0).Count, "Успешное применение списывает одну штуку.");

        Assert.IsFalse(inventory.Use(0, _ => false), "Неудачный эффект — это отказ, а не успех.");
        Assert.AreEqual(2, inventory.GetSlot(0).Count, "Неудачный эффект не должен списывать предмет.");
    }

    [Test]
    public void Use_Refuses_ItemsWithoutEffect()
    {
        var inventory = new Inventory(capacity: 3);
        ItemData revolver = CreateItem("revolver", ItemType.Weapon, false, 1);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 30);

        inventory.Add(revolver, 1);
        inventory.Add(ammo, 10);

        Assert.IsFalse(inventory.Use(0, _ => true), "Оружие применять нельзя.");
        Assert.IsFalse(inventory.Use(1, _ => true), "Патроны применять нельзя.");
        Assert.AreEqual(1, inventory.GetSlot(0).Count, "Предмет остался на месте.");
        Assert.AreEqual(10, inventory.GetSlot(1).Count);
    }

    [Test]
    public void Use_Fails_WhenEffectCallbackIsMissing()
    {
        var inventory = new Inventory(capacity: 1);
        inventory.Add(CreateHeal("medkit"), 1);

        Assert.IsFalse(inventory.Use(0, null));
    }

    [Test]
    public void CountOf_SumsAllStacksOfSameItem()
    {
        var inventory = new Inventory(capacity: 5);
        ItemData medkit = CreateHeal("medkit", maxStack: 2);
        inventory.Add(medkit, 5);

        Assert.AreEqual(5, inventory.CountOf(medkit));
        Assert.AreEqual(0, inventory.CountOf(null), "null не должен считаться предметом.");
    }

    [Test]
    public void Changed_FiresOnEveryModification()
    {
        var inventory = new Inventory(capacity: 3);
        int changes = 0;
        inventory.Changed += () => changes++;

        ItemData medkit = CreateHeal("medkit", maxStack: 2);
        inventory.Add(medkit, 2);
        inventory.Remove(0, 1);
        inventory.Use(0, _ => true);
        inventory.Clear();

        Assert.AreEqual(4, changes, "Add, Remove, Use и Clear обязаны поднимать событие.");
    }

    [Test]
    public void Changed_DoesNotFire_WhenAddFails()
    {
        var inventory = new Inventory(capacity: 1);
        int changes = 0;
        inventory.Changed += () => changes++;

        inventory.Add(CreateItem("revolver", ItemType.Weapon, false, 1), 2);

        Assert.AreEqual(0, changes, "Неудачная операция не должна слать событие.");
    }

    [Test]
    public void CanAdd_MatchesWhatAddActuallyDoes()
    {
        var inventory = new Inventory(capacity: 2);
        ItemData medkit = CreateHeal("medkit", maxStack: 3);

        Assert.IsTrue(inventory.CanAdd(medkit, 6), "Два слота по три должны вместить шесть.");
        Assert.IsFalse(inventory.CanAdd(medkit, 7), "Седьмая штука уже не помещается.");
        Assert.IsFalse(inventory.CanAdd(null, 1), "Предмет null добавить нельзя.");
        Assert.IsFalse(inventory.CanAdd(medkit, 0), "Нулевое количество — бессмысленная операция.");
    }

    [Test]
    public void ItemData_DefaultSizeIsOneByOne()
    {
        ItemData item = CreateItem("plain");

        Assert.AreEqual(new Vector2Int(1, 1), item.Size, "Без явного размера предмет занимает одну ячейку.");
    }

    [Test]
    public void ItemData_SizeIsClampedToAtLeastOne()
    {
        ItemData item = CreateSized("broken", 0, -3);

        Assert.AreEqual(new Vector2Int(1, 1), item.Size, "Некорректный размер сводится к 1x1.");
    }

    [Test]
    public void ItemData_StoresDescription()
    {
        const string text = "Кто-то читал её слишком внимательно.";
        var item = ScriptableObject.CreateInstance<ItemData>();
        _created.Add(item);

        item.Configure("bible", "Библия", ItemType.Weapon, null, false, 1, 0f, 0, text);

        Assert.AreEqual(text, item.Description);
    }

    [Test]
    public void LargeItem_OccupiesABlockOfCells()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData shotgun = CreateSized("shotgun", 3, 2);

        Assert.IsTrue(inventory.Add(shotgun, 1));
        Assert.AreEqual(1, inventory.UsedSlotsCount, "Предмет 3x2 — одно размещение.");

        InventorySlot origin = inventory.GetSlot(0);
        Assert.AreSame(origin, inventory.GetSlot(1), "Верхняя строка занята одним блоком.");
        Assert.AreSame(origin, inventory.GetSlot(2));
        Assert.AreSame(origin, inventory.GetSlot(3), "Нижняя строка того же блока.");
        Assert.AreSame(origin, inventory.GetSlot(4));
        Assert.AreSame(origin, inventory.GetSlot(5));
        Assert.IsTrue(inventory.GetSlot(6).IsEmpty, "Третья строка не задета.");
    }

    [Test]
    public void LargeItem_DoesNotFit_WhenNoFreeBlock()
    {
        var inventory = new Inventory(4); // 2x2
        ItemData medkit = CreateSized("medkit", 2, 2);

        Assert.IsTrue(inventory.Add(medkit, 1), "2x2 влезает в сетку 2x2 ровно один раз.");
        Assert.IsFalse(inventory.Add(medkit, 1), "Под второй блок 2x2 места уже нет.");
        Assert.AreEqual(1, inventory.UsedSlotsCount);
    }

    [Test]
    public void Ammo_StacksUpToFourPerSlot()
    {
        var inventory = new Inventory(9);
        ItemData ammo = CreateSized("ammo12ga", 1, 1, stackable: true, maxStack: 4, type: ItemType.Ammo);

        Assert.IsTrue(inventory.Add(ammo, 4));
        Assert.AreEqual(1, inventory.UsedSlotsCount);
        Assert.AreEqual(4, inventory.GetSlot(0).Count);

        Assert.IsTrue(inventory.Add(ammo, 1));
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Пятая единица уходит в новый стек.");
        Assert.AreEqual(1, inventory.GetSlot(1).Count);
    }

    [Test]
    public void MixedSizes_PackWithoutOverlapping()
    {
        var inventory = new Inventory(9);
        ItemData shotgun = CreateSized("shotgun", 3, 2);
        ItemData tape = CreateSized("tape", 1, 1);

        Assert.IsTrue(inventory.Add(shotgun, 1));
        Assert.IsTrue(inventory.Add(tape, 3));

        Assert.AreEqual(4, inventory.UsedSlotsCount, "Один дробовик и три отдельных кассеты.");
        Assert.AreSame(tape, inventory.GetSlot(6).Item);
        Assert.AreSame(tape, inventory.GetSlot(7).Item);
        Assert.AreSame(tape, inventory.GetSlot(8).Item);
    }

    [Test]
    public void CanAdd_RespectsItemFootprint()
    {
        var inventory = new Inventory(9);
        ItemData shotgun = CreateSized("shotgun", 3, 2);
        ItemData tape = CreateSized("tape", 1, 1);

        Assert.IsTrue(inventory.CanAdd(shotgun, 1));
        inventory.Add(shotgun, 1);
        Assert.IsFalse(inventory.CanAdd(shotgun, 1), "После 3x2 двух свободных строк на второй блок нет.");
        Assert.IsTrue(inventory.CanAdd(tape, 3), "Нижняя строка ещё свободна.");
    }

    [Test]
    public void RemovingLargeItem_FreesItsBlock()
    {
        var inventory = new Inventory(4); // 2x2
        ItemData medkit = CreateSized("medkit", 2, 2);
        ItemData tape = CreateSized("tape", 1, 1);

        inventory.Add(medkit, 1);
        Assert.IsFalse(inventory.CanAdd(tape, 1), "Сетка 2x2 целиком занята аптечкой.");

        Assert.IsTrue(inventory.Remove(0, 1));
        Assert.IsTrue(inventory.GetSlot(0).IsEmpty, "Блок аптечки освобождён.");
        Assert.IsTrue(inventory.CanAdd(tape, 4), "Освободившиеся ячейки снова доступны.");
    }

    [Test]
    public void Clear_EmptiesEveryCellOfTheGrid()
    {
        var inventory = new Inventory(9);
        ItemData shotgun = CreateSized("shotgun", 3, 2);
        inventory.Add(shotgun, 1);
        inventory.Add(CreateSized("tape", 1, 1), 3);

        inventory.Clear();

        Assert.AreEqual(0, inventory.UsedSlotsCount);
        for (int i = 0; i < inventory.Capacity; i++)
        {
            Assert.IsTrue(inventory.GetSlot(i).IsEmpty, $"Ячейка {i} должна опустеть.");
        }
    }

    [Test]
    public void GridShape_UsesThreeColumns_ForNineCells()
    {
        var inventory = new Inventory(9);

        Assert.AreEqual(3, inventory.Columns);
        Assert.AreEqual(3, inventory.Rows);
        Assert.AreEqual(9, inventory.Capacity);
    }

    [Test]
    public void GridShape_FallsBackToSingleColumn_WhenCapacityIsPrime()
    {
        var inventory = new Inventory(5);

        Assert.AreEqual(1, inventory.Columns, "Пять ячеек без общего делителя с 3 — один столбец.");
        Assert.AreEqual(5, inventory.Rows);
    }

    [Test]
    public void Remove_FromNonOriginCell_FreesWholeBlock()
    {
        var inventory = new Inventory(4); // 2x2
        ItemData medkit = CreateSized("medkit", 2, 2);

        inventory.Add(medkit, 1);
        // Ячейка 3 — тоже часть блока 2x2 (правый низ): снятие с неё чистит весь блок.
        Assert.IsTrue(inventory.Remove(3, 1));

        for (int i = 0; i < inventory.Capacity; i++)
        {
            Assert.IsTrue(inventory.GetSlot(i).IsEmpty, $"Ячейка {i} должна освободиться.");
        }
        Assert.AreEqual(0, inventory.UsedSlotsCount);
    }

    [Test]
    public void Remove_LessThanCount_KeepsBlockOccupied()
    {
        var inventory = new Inventory(9);
        ItemData ammo = CreateSized("ammo", 2, 1, stackable: true, maxStack: 4, type: ItemType.Ammo);

        inventory.Add(ammo, 4);
        Assert.IsTrue(inventory.Remove(0, 1));

        Assert.AreEqual(3, inventory.GetSlot(0).Count);
        Assert.AreEqual(1, inventory.UsedSlotsCount, "Блок остаётся занят, пока в нём есть предмет.");
        Assert.AreSame(ammo, inventory.GetSlot(1).Item, "Вторая ячейка блока всё ещё занята.");
    }

    [Test]
    public void Add_SplitsBetweenStackAndNewBlock_WithFootprint()
    {
        var inventory = new Inventory(9);
        ItemData ammo = CreateSized("ammo", 2, 1, stackable: true, maxStack: 4, type: ItemType.Ammo);

        Assert.IsTrue(inventory.Add(ammo, 6), "Четыре в первый блок, два — во второй.");

        Assert.AreEqual(2, inventory.UsedSlotsCount);
        Assert.AreEqual(4, inventory.GetSlot(0).Count);
        Assert.AreEqual(2, inventory.GetSlot(3).Count, "Второй блок начинается в следующей свободной паре ячеек (строка ниже).");
    }

    [Test]
    public void Add_FailsAtomically_WhenSecondBlockDoesNotFit()
    {
        var inventory = new Inventory(6); // 3x2
        ItemData wide = CreateSized("wide", 3, 1);

        Assert.IsTrue(inventory.Add(wide, 2), "Две полосы 3x1 заполняют сетку ровно.");
        Assert.AreEqual(2, inventory.UsedSlotsCount);

        Assert.IsFalse(inventory.Add(wide, 1), "Третья полоса не влезает — отказ целиком.");
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Неудачное добавление не меняет инвентарь.");
    }
}