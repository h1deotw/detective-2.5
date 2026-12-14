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
    public void Use_Refuses_ItemsWithoutEffect_ButAllowsWeapon()
    {
        var inventory = new Inventory(4);
        ItemData revolver = CreateItem("revolver", ItemType.Weapon, false, 1);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 30);
        ItemData paper = CreateItem("paper", ItemType.Misc, false, 1);

        inventory.Add(revolver, 1);
        inventory.Add(ammo, 10);
        inventory.Add(paper, 1);

        // Оружие экипируемо: кнопку «Использовать» даёт IsUsable, а ветку экипировки — InventoryService.
        Assert.IsTrue(revolver.IsUsable, "Оружие обязано быть пригодным к применению (экипировке).");
        Assert.IsFalse(inventory.Use(1, _ => true), "Патроны применять нельзя.");
        Assert.IsFalse(inventory.Use(2, _ => true), "Улики и мусор применять нельзя.");
        Assert.AreEqual(10, inventory.GetSlot(1).Count, "Патроны остались на месте.");
        Assert.AreEqual(1, inventory.GetSlot(2).Count);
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
    public void Ammo_StacksUpToSixPerSlot()
    {
        var inventory = new Inventory(9);
        ItemData ammo = CreateSized("ammo12ga", 1, 1, stackable: true, maxStack: 6, type: ItemType.Ammo);

        Assert.IsTrue(inventory.Add(ammo, 6));
        Assert.AreEqual(1, inventory.UsedSlotsCount);
        Assert.AreEqual(6, inventory.GetSlot(0).Count);

        Assert.IsTrue(inventory.Add(ammo, 1));
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Седьмая единица уходит в новый стек.");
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

        Assert.AreEqual(1, inventory.Columns, "Пять ячеек без делителя кроме 1 — один столбец.");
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
        ItemData ammo = CreateSized("ammo", 2, 1, stackable: true, maxStack: 6, type: ItemType.Ammo);

        inventory.Add(ammo, 6);
        Assert.IsTrue(inventory.Remove(0, 1));

        Assert.AreEqual(5, inventory.GetSlot(0).Count);
        Assert.AreEqual(1, inventory.UsedSlotsCount, "Блок остаётся занят, пока в нём есть предмет.");
        Assert.AreSame(ammo, inventory.GetSlot(1).Item, "Вторая ячейка блока всё ещё занята.");
    }

    [Test]
    public void Add_SplitsBetweenStackAndNewBlock_WithFootprint()
    {
        var inventory = new Inventory(9);
        ItemData ammo = CreateSized("ammo", 2, 1, stackable: true, maxStack: 6, type: ItemType.Ammo);

        Assert.IsTrue(inventory.Add(ammo, 8), "Шесть в первый блок, два — во второй.");

        Assert.AreEqual(2, inventory.UsedSlotsCount);
        Assert.AreEqual(6, inventory.GetSlot(0).Count);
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

    [Test]
    public void DefaultInventory_IsFourByFour_SixteenCells()
    {
        var inventory = new Inventory();

        Assert.AreEqual(16, inventory.Capacity);
        Assert.AreEqual(4, inventory.Columns);
        Assert.AreEqual(4, inventory.Rows);
    }

    [Test]
    public void TryMove_ToFreeArea_MovesBlockWithoutDuplicates()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData tape = CreateSized("tape", 1, 1);
        inventory.Add(tape, 1);

        Assert.IsTrue(inventory.TryMove(0, 2, 2), "Свободная ячейка (2,2) доступна.");

        Assert.IsTrue(inventory.GetSlot(0).IsEmpty, "Старое место освобождено.");
        Assert.AreSame(tape, inventory.GetSlot(8).Item);
        Assert.AreEqual(1, inventory.UsedSlotsCount, "Перемещение не создаёт второй экземпляр размещения.");
    }

    [Test]
    public void TryMove_LargeBlock_KeepsSingleEntry()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData medkit = CreateSized("medkit", 2, 2);
        inventory.Add(medkit, 1);

        Assert.IsTrue(inventory.TryMove(0, 2, 0), "Блок 2x2 влезает правее.");

        Assert.IsTrue(inventory.GetSlot(0).IsEmpty);
        Assert.AreSame(medkit, inventory.GetSlot(2).Item);
        Assert.AreSame(inventory.GetSlot(2), inventory.GetSlot(7), "Все четыре ячейки — один блок.");
        Assert.AreEqual(1, inventory.UsedSlotsCount);
    }

    [Test]
    public void TryMove_Refuses_OutOfBoundsAndSamePosition()
    {
        var inventory = new Inventory(9); // 3x3
        inventory.Add(CreateSized("tape", 1, 1), 1);

        Assert.IsFalse(inventory.TryMove(0, 3, 0), "За правой границей сетки места нет.");
        Assert.IsFalse(inventory.TryMove(0, 0, 3), "За нижней границей сетки места нет.");
        Assert.IsFalse(inventory.TryMove(0, 0, 0), "Перемещение в ту же ячейку — не операция.");
    }

    [Test]
    public void TryMove_SwapsTwoSingleCellItems()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData tape = CreateSized("tape", 1, 1);
        ItemData ammo = CreateSized("ammo", 1, 1, type: ItemType.Ammo);
        inventory.Add(tape, 1);
        inventory.Add(ammo, 1);

        Assert.IsTrue(inventory.TryMove(0, 1, 0), "Два 1x1 меняются местами.");

        Assert.AreSame(ammo, inventory.GetSlot(0).Item);
        Assert.AreSame(tape, inventory.GetSlot(1).Item);
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Обмен не должен размножать размещения.");
    }

    [Test]
    public void TryMove_Refuses_WhenLargerItemCannotFitAtSource()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData wide = CreateSized("wide", 2, 1);
        ItemData tape = CreateSized("tape", 1, 1);
        inventory.Add(wide, 1);   // ячейки 0,1
        inventory.Add(tape, 1);   // ячейка 2

        Assert.IsFalse(inventory.TryMove(2, 1, 0), "Блок 2x1 не встанет на место одной ячейки.");

        Assert.AreSame(wide, inventory.GetSlot(0).Item, "Инвентарь не изменился.");
        Assert.AreSame(tape, inventory.GetSlot(2).Item);
        Assert.AreEqual(2, inventory.UsedSlotsCount);
    }

    [Test]
    public void CanPlaceAt_ChecksBoundsAndOccupancy()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData medkit = CreateSized("medkit", 2, 2);
        inventory.Add(medkit, 1); // занимает (0,0)-(1,1)

        var twoByTwo = new Vector2Int(2, 2);
        Assert.IsTrue(inventory.CanPlaceAt(10, twoByTwo), "(2,2) свободна под блок 2x2.");
        Assert.IsFalse(inventory.CanPlaceAt(0, twoByTwo), "Занятая зона не подходит.");
        Assert.IsFalse(inventory.CanPlaceAt(1, twoByTwo), "Ячейка (1,0) занята аптечкой.");
        Assert.IsFalse(inventory.CanPlaceAt(3, twoByTwo), "Блок 2x2 вылезает за правую границу.");
        Assert.IsFalse(inventory.CanPlaceAt(12, twoByTwo), "Блок 2x2 вылезает за нижнюю границу.");
        Assert.IsFalse(inventory.CanPlaceAt(-1, twoByTwo), "Отрицательный индекс недопустим.");
    }

    [Test]
    public void CanPlaceAt_IgnoresDraggedItemOwnCells()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData medkit = CreateSized("medkit", 2, 2);
        ItemData tape = CreateSized("tape", 1, 1);
        inventory.Add(medkit, 1);   // ячейки 0,1,4,5
        inventory.Add(tape, 1);     // ячейка 2
        InventorySlot self = inventory.GetSlot(0);

        Assert.IsTrue(inventory.CanPlaceAt(0, new Vector2Int(2, 2), self), "Предмет можно оставить на своём месте.");
        Assert.IsFalse(inventory.CanPlaceAt(0, new Vector2Int(3, 3), self), "Блок шире — задевает кассету в ячейке 2.");
    }

    [Test]
    public void CanMoveTo_FreeArea_ReturnsTrueWithoutChangingInventory()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData medkit = CreateSized("medkit", 2, 2);
        inventory.Add(medkit, 1); // занимает (0,0)-(1,1)
        InventorySlot before = inventory.GetSlot(0);

        Assert.IsTrue(inventory.CanMoveTo(0, 2, 2), "Свободная зона под блок 2x2 — можно.");

        Assert.AreSame(before, inventory.GetSlot(0), "Проверка не должна двигать предмет.");
        Assert.IsTrue(inventory.GetSlot(10).IsEmpty, "Целевая зона осталась пустой.");
        Assert.AreEqual(1, inventory.UsedSlotsCount, "Занятость не меняется.");
    }

    [Test]
    public void CanMoveTo_RefusesOwnCellBoundsAndEmptySource()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData medkit = CreateSized("medkit", 2, 2);
        inventory.Add(medkit, 1); // (0,0)-(1,1)

        Assert.IsFalse(inventory.CanMoveTo(0, 0, 0), "На своё же место двигать бессмысленно.");
        Assert.IsFalse(inventory.CanMoveTo(0, 3, 3), "Блок 2x2 вылезает за границы.");
        Assert.IsFalse(inventory.CanMoveTo(15, 0, 0), "Пустая ячейка источником быть не может.");
        Assert.IsFalse(inventory.CanMoveTo(-1, 0, 0), "Отрицательный индекс источника недопустим.");
    }

    [Test]
    public void TryMove_RefusesPartialOverlapSwap_AndKeepsBothItems()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData revolver = CreateSized("revolver", 2, 1);
        ItemData ammo = CreateSized("ammo", 2, 1);
        inventory.Add(revolver, 1); // (0,0)-(1,0)
        inventory.Add(ammo, 1);     // (2,0)-(3,0)

        Assert.IsFalse(inventory.TryMove(0, 1, 0), "Цель (1,0)-(2,0) перекрывает старую область — обмен запрещён.");
        Assert.IsFalse(inventory.CanMoveTo(0, 1, 0), "Проверка без изменений должна отказать так же.");
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Оба предмета на месте.");
        Assert.AreSame(revolver, inventory.GetSlot(0).Item);
        Assert.AreSame(revolver, inventory.GetSlot(1).Item, "Вторая ячейка револьвера не затёрта.");
        Assert.AreSame(ammo, inventory.GetSlot(2).Item);
        Assert.AreSame(ammo, inventory.GetSlot(3).Item, "Вторая ячейка патронов не затёрта.");
    }

    [Test]
    public void CanMoveTo_AllowsSwapOfSingleCellItemWithWideItem()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData wide = CreateSized("wide", 2, 1);
        ItemData tape = CreateSized("tape", 1, 1);
        inventory.Add(wide, 1);  // ячейки 0,1
        inventory.Add(tape, 1);  // ячейка 2

        Assert.IsTrue(inventory.CanMoveTo(2, 0, 0), "1x1 меняется местами с 2x1: широкий влезает в ячейки 2-3.");
        Assert.AreEqual(2, inventory.UsedSlotsCount, "Проверка не меняет инвентарь.");
    }

    [Test]
    public void CanMoveTo_RefusesWhenTwoDifferentItemsInTargetArea()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData wide = CreateSized("wide", 2, 1);
        ItemData tape = CreateSized("tape", 1, 1);
        ItemData coin = CreateSized("coin", 1, 1);
        inventory.Add(wide, 1);  // ячейки 0,1
        inventory.Add(tape, 1);  // ячейка 2
        inventory.Add(coin, 1);  // ячейка 3

        Assert.IsFalse(inventory.CanMoveTo(0, 2, 0), "В целевой зоне два разных предмета — ни обмен, ни вставка.");

        Assert.AreSame(wide, inventory.GetSlot(0).Item, "Инвентарь не изменился.");
        Assert.AreEqual(3, inventory.UsedSlotsCount);
    }

    [Test]
    public void Rotate_SwapsFootprintInPlace()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData wide = CreateSized("wide", 2, 1);
        inventory.Add(wide, 1); // (0,0)-(1,0)

        Assert.IsTrue(inventory.TryRotate(1), "Поворот можно вызвать с любой ячейки блока.");

        InventorySlot slot = inventory.GetSlot(0);
        Assert.AreEqual(new Vector2Int(1, 2), slot.CellSize, "2x1 после поворота — 1x2.");
        Assert.IsTrue(slot.Rotated);
        Assert.AreSame(slot, inventory.GetSlot(3), "Новая нижняя ячейка принадлежит тому же блоку.");
        Assert.AreEqual(1, inventory.UsedSlotsCount);
    }

    [Test]
    public void Rotate_RelocatesWhenOriginIsBlocked()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData wide = CreateSized("wide", 2, 1);
        ItemData tape = CreateSized("tape", 1, 1);
        inventory.Add(wide, 1);   // (0,0)-(1,0)
        inventory.Add(tape, 1);   // (2,0)
        Assert.IsTrue(inventory.TryMove(2, 0, 1), "Ставим кассету под левую ячейку широкого.");

        Assert.IsTrue(inventory.TryRotate(0), "Поворот ищет свободное место, если угол занят.");

        InventorySlot slot = inventory.GetSlot(1);
        Assert.AreSame(wide, slot.Item);
        Assert.IsTrue(slot.Rotated);
        Assert.AreEqual(new Vector2Int(1, 2), slot.CellSize);
        Assert.AreNotEqual(new Vector2Int(0, 0), slot.Cell);
    }

    [Test]
    public void Rotate_RefusesSquareItems()
    {
        var inventory = new Inventory(4);
        inventory.Add(CreateSized("box", 2, 2), 1);

        Assert.IsFalse(inventory.TryRotate(0), "Квадратный предмет при повороте не меняется.");
    }

    [Test]
    public void Rotate_RefusesEmptyCell()
    {
        var inventory = new Inventory(4);

        Assert.IsFalse(inventory.TryRotate(0), "Пустую ячейку поворачивать нечего.");
        Assert.IsFalse(inventory.TryRotate(-1));
    }

    [Test]
    public void MoveWithRotation_ChangesFootprint()
    {
        var inventory = new Inventory(16); // 4x4
        ItemData wide = CreateSized("wide", 2, 1);
        inventory.Add(wide, 1);

        Assert.IsTrue(inventory.TryMove(0, 0, 0, rotated: true), "Поворот на том же месте — новый вариант размещения.");

        InventorySlot slot = inventory.GetSlot(0);
        Assert.AreEqual(new Vector2Int(1, 2), slot.CellSize);
        Assert.IsTrue(slot.Rotated);
    }

    [Test]
    public void QuickSlots_HasThreeSlots()
    {
        var inventory = new Inventory(16);

        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
            Assert.IsNotNull(inventory.GetQuickSlot(i), $"Быстрый слот {i + 1} должен существовать.");

        Assert.AreEqual(3, Inventory.QuickSlotsCount);
        Assert.IsNull(inventory.GetQuickSlot(3), "Четвёртого быстрого слота нет.");
        Assert.IsNull(inventory.GetQuickSlot(-1));
    }

    [Test]
    public void EquipToQuickSlot_MovesWholeStackOutOfGrid()
    {
        var inventory = new Inventory(16);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 5);

        Assert.IsTrue(inventory.TryEquipToQuickSlot(0, 2));

        InventorySlot quick = inventory.GetQuickSlot(2);
        Assert.AreSame(ammo, quick.Item);
        Assert.AreEqual(5, quick.Count);
        Assert.IsTrue(inventory.GetSlot(0).IsEmpty, "Сетка освобождается.");
        Assert.AreEqual(0, inventory.UsedSlotsCount);
    }

    [Test]
    public void EquipToQuickSlot_RefusesOccupiedOrInvalid()
    {
        var inventory = new Inventory(16);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        ItemData coin = CreateItem("coin", ItemType.Misc, false, 1);
        inventory.Add(ammo, 2);
        inventory.Add(coin, 1);

        Assert.IsTrue(inventory.TryEquipToQuickSlot(0, 0));
        Assert.IsFalse(inventory.TryEquipToQuickSlot(1, 0), "Занятый слот не перезаписывается.");
        Assert.IsFalse(inventory.TryEquipToQuickSlot(1, 3), "Слота 4 нет.");
        Assert.IsFalse(inventory.TryEquipToQuickSlot(1, -1));
        Assert.IsFalse(inventory.TryEquipToQuickSlot(15, 1), "Пустая ячейка источником быть не может.");
    }

    [Test]
    public void UnequipFromQuickSlot_ReturnsStackToGrid()
    {
        var inventory = new Inventory(16);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 5);
        inventory.TryEquipToQuickSlot(0, 2);

        Assert.IsTrue(inventory.TryUnequipFromQuickSlot(2));

        Assert.IsTrue(inventory.GetQuickSlot(2).IsEmpty, "Быстрый слот освобождён.");
        Assert.AreSame(ammo, inventory.GetSlot(0).Item);
        Assert.AreEqual(5, inventory.GetSlot(0).Count);
        Assert.AreEqual(1, inventory.UsedSlotsCount);
    }

    [Test]
    public void UnequipFromQuickSlot_RefusesWhenGridIsFull()
    {
        var inventory = new Inventory(1); // 1x1
        inventory.Add(CreateItem("medkit", ItemType.Heal, false, 1), 1);
        inventory.TryEquipToQuickSlot(0, 0);
        inventory.Add(CreateItem("coin", ItemType.Misc, false, 1), 1);

        Assert.IsFalse(inventory.TryUnequipFromQuickSlot(0), "Возврат не влезает — отказ целиком.");
        Assert.IsFalse(inventory.GetQuickSlot(0).IsEmpty, "Предмет остаётся в быстром слоте.");
        Assert.AreEqual(1, inventory.UsedSlotsCount);
    }

    [Test]
    public void UnequipFromQuickSlot_PreservesRotation()
    {
        var inventory = new Inventory(9); // 3x3
        ItemData wide = CreateSized("wide", 2, 1);
        inventory.Add(wide, 1);
        inventory.TryRotate(0);
        inventory.TryEquipToQuickSlot(0, 0);

        Assert.IsTrue(inventory.TryUnequipFromQuickSlot(0));

        InventorySlot slot = inventory.GetSlot(0);
        Assert.AreEqual(new Vector2Int(1, 2), slot.CellSize);
        Assert.IsTrue(slot.Rotated, "Поворот сохраняется при возврате в сетку.");
    }

    [Test]
    public void CountOf_IncludesQuickSlots()
    {
        var inventory = new Inventory(16);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 5);
        inventory.TryEquipToQuickSlot(0, 0);
        inventory.Add(ammo, 2);

        Assert.AreEqual(7, inventory.CountOf(ammo), "Быстрые слоты входят в общий счёт.");
    }

    [Test]
    public void Clear_EmptiesQuickSlots()
    {
        var inventory = new Inventory(4);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 3);
        inventory.TryEquipToQuickSlot(0, 1);

        inventory.Clear();

        Assert.IsTrue(inventory.GetQuickSlot(1).IsEmpty, "Очистка снимает и быстрые слоты.");
        Assert.AreEqual(0, inventory.CountOf(ammo));
    }

    [Test]
    public void UseQuickSlot_SpendsOneOnSuccess()
    {
        var inventory = new Inventory(4);
        ItemData heal = CreateHeal("medkit", 3);
        inventory.Add(heal, 2);
        inventory.TryEquipToQuickSlot(0, 0);
        int applied = 0;

        bool used = inventory.UseQuickSlot(0, _ => { applied++; return true; });

        Assert.IsTrue(used, "Успешный эффект списывает предмет.");
        Assert.AreEqual(1, applied);
        Assert.AreEqual(1, inventory.GetQuickSlot(0).Count, "Одна единица списана из двух.");
    }

    [Test]
    public void UseQuickSlot_KeepsItemWhenEffectFails()
    {
        var inventory = new Inventory(4);
        ItemData heal = CreateHeal("medkit", 3);
        inventory.Add(heal, 1);
        inventory.TryEquipToQuickSlot(0, 0);

        bool used = inventory.UseQuickSlot(0, _ => false);

        Assert.IsFalse(used, "Неудачный эффект не тратит предмет.");
        Assert.AreEqual(1, inventory.GetQuickSlot(0).Count);
    }

    [Test]
    public void UseQuickSlot_EmptyOrInvalidRefused()
    {
        var inventory = new Inventory(4);
        ItemData heal = CreateHeal("medkit", 3);
        inventory.Add(heal, 1);
        inventory.TryEquipToQuickSlot(0, 0);
        int applied = 0;

        Assert.IsFalse(inventory.UseQuickSlot(1, _ => { applied++; return true; }), "Пустой слот не применяется.");
        Assert.IsFalse(inventory.UseQuickSlot(-1, _ => { applied++; return true; }), "Отрицательный индекс невалиден.");
        Assert.IsFalse(inventory.UseQuickSlot(3, _ => { applied++; return true; }), "Слота 4 нет.");
        Assert.AreEqual(0, applied, "Эффект не вызывается для пустых/невалидных слотов.");
    }

    [Test]
    public void RemoveFromQuickSlot_ExpiresSlotWhenEmpty()
    {
        var inventory = new Inventory(4);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 5);
        inventory.TryEquipToQuickSlot(0, 2);

        Assert.IsTrue(inventory.RemoveFromQuickSlot(2, 5), "Забираем весь стек.");
        Assert.IsTrue(inventory.GetQuickSlot(2).IsEmpty, "Пустой слот освобождается.");
    }

    [Test]
    public void RemoveFromQuickSlot_RefusesTooManyOrInvalid()
    {
        var inventory = new Inventory(4);
        ItemData ammo = CreateItem("ammo", ItemType.Ammo, true, 6);
        inventory.Add(ammo, 3);
        inventory.TryEquipToQuickSlot(0, 0);

        Assert.IsFalse(inventory.RemoveFromQuickSlot(0, 4), "Больше, чем есть, не забрать.");
        Assert.IsFalse(inventory.RemoveFromQuickSlot(0, 0), "Ноль невалиден.");
        Assert.IsFalse(inventory.RemoveFromQuickSlot(1, 1), "Пустой слот не отдаёт.");
        Assert.AreEqual(3, inventory.GetQuickSlot(0).Count, "Неудачные попытки не трогают стек.");
    }
}