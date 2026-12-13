using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// EditMode-тесты логики контекстного меню: набор строк для предмета и навигация по индексу.
// Предметы создаются в рантайме через Configure, сцена не нужна.
public class ContextMenuLogicTests
{
    private readonly List<ItemData> _created = new List<ItemData>();
    private readonly List<ContextMenuItem> _buffer = new List<ContextMenuItem>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _created.Count; i++)
        {
            if (_created[i] != null) Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    private ItemData Make(string id, ItemType type, float heal = 0f)
    {
        ItemData item = ScriptableObject.CreateInstance<ItemData>();
        item.Configure(id, id, type, null, false, 1, heal);
        _created.Add(item);
        return item;
    }

    private ContextAction[] Actions(ItemData item)
    {
        ContextMenuLogic.Fill(item, _buffer);

        ContextAction[] result = new ContextAction[_buffer.Count];
        for (int i = 0; i < _buffer.Count; i++) result[i] = _buffer[i].Action;
        return result;
    }

    [Test]
    public void RevolverHasEquipAndDropOnly()
    {
        CollectionAssert.AreEqual(
            new[] { ContextAction.Equip, ContextAction.Drop },
            Actions(Make("revolver", ItemType.Weapon)));
    }

    [Test]
    public void PillsHaveEquipUseAndDrop()
    {
        CollectionAssert.AreEqual(
            new[] { ContextAction.Equip, ContextAction.Use, ContextAction.Drop },
            Actions(Make("pills", ItemType.Heal, 25f)));
    }

    [Test]
    public void SyringeHasEquipUseAndDrop()
    {
        CollectionAssert.AreEqual(
            new[] { ContextAction.Equip, ContextAction.Use, ContextAction.Drop },
            Actions(Make("syringe", ItemType.Heal, 50f)));
    }

    [Test]
    public void MedkitHasUseButNotEquip()
    {
        CollectionAssert.AreEqual(
            new[] { ContextAction.Use, ContextAction.Drop },
            Actions(Make("medkit", ItemType.Heal, 35f)));
    }

    [Test]
    public void HealWithoutAmountIsNotUsable()
    {
        CollectionAssert.AreEqual(
            new[] { ContextAction.Drop },
            Actions(Make("empty_heal", ItemType.Heal, 0f)));
    }

    [Test]
    public void WeaponsOutsideEquipListAreDropOnly()
    {
        string[] ids = { "shotgun", "kitchen_knife", "meyers_knife" };
        for (int i = 0; i < ids.Length; i++)
        {
            CollectionAssert.AreEqual(
                new[] { ContextAction.Drop },
                Actions(Make(ids[i], ItemType.Weapon)),
                ids[i]);
        }
    }

    [Test]
    public void AmmoAndCluesAreDropOnly()
    {
        string[] ids = { "ammo_9mm", "ammo_12ga", "newspaper", "bible", "vhs_tape" };
        for (int i = 0; i < ids.Length; i++)
        {
            ItemType type = ids[i].StartsWith("ammo_") ? ItemType.Ammo : ItemType.Misc;
            CollectionAssert.AreEqual(
                new[] { ContextAction.Drop },
                Actions(Make(ids[i], type)),
                ids[i]);
        }
    }

    [Test]
    public void NullItemHasNoActions()
    {
        Assert.AreEqual(0, Actions(null).Length);
    }

    [Test]
    public void MenuStateClampsIndex()
    {
        ContextMenuState state = new ContextMenuState();
        state.Reset(3);

        Assert.AreEqual(0, state.Index);

        state.Move(-1);
        Assert.AreEqual(0, state.Index, "Вверх с первой строки не выходит за список.");

        state.Move(1);
        state.Move(1);
        state.Move(1);
        Assert.AreEqual(2, state.Index, "Вниз с последней строки остаётся на последней.");

        state.SetHover(10);
        Assert.AreEqual(2, state.Index);

        state.Reset(0);
        Assert.IsTrue(state.IsEmpty);
        state.Move(1);
        Assert.AreEqual(0, state.Index);
    }

    [Test]
    public void LabelsAreRussian()
    {
        Assert.AreEqual("Экипировать", ContextMenuLogic.LabelFor(ContextAction.Equip));
        Assert.AreEqual("Использовать", ContextMenuLogic.LabelFor(ContextAction.Use));
        Assert.AreEqual("Выбросить", ContextMenuLogic.LabelFor(ContextAction.Drop));
    }
}
