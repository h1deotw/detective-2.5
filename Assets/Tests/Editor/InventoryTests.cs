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
}