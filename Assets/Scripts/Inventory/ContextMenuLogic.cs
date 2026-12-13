using System.Collections.Generic;
using UnityEngine;

// Логика контекстного меню предмета в инвентаре: какие строки показывать и какая выбрана.
// Отделена от UI, чтобы проверяться EditMode-тестами без запуска сцены.
public enum ContextAction
{
    Equip,
    Use,
    Drop
}

// Один пункт меню: действие и подпись кнопки.
public readonly struct ContextMenuItem
{
    public readonly ContextAction Action;
    public readonly string Label;

    public ContextMenuItem(ContextAction action, string label)
    {
        Action = action;
        Label = label;
    }
}

public static class ContextMenuLogic
{
    // Экипировка — только жёсткий список id: револьвер и расходники под быстрый слот.
    // Дробовик, ножи, аптечка и улики в быстрый слот не кладутся.
    private static readonly HashSet<string> EquipableIds = new HashSet<string>
    {
        "revolver", "syringe", "pills"
    };

    public static bool CanEquip(ItemData item)
    {
        return item != null && !string.IsNullOrEmpty(item.Id) && EquipableIds.Contains(item.Id);
    }

    // Использовать можно только лечащие предметы с положительным эффектом, не оружие.
    public static bool CanUse(ItemData item)
    {
        return item != null && item.Type == ItemType.Heal && item.HealAmount > 0f;
    }

    // Выбросить можно любой предмет.
    public static bool CanDrop(ItemData item)
    {
        return item != null;
    }

    public static string LabelFor(ContextAction action)
    {
        switch (action)
        {
            case ContextAction.Equip: return "Экипировать";
            case ContextAction.Use: return "Использовать";
            default: return "Выбросить";
        }
    }

    // Собирает только доступные строки в постоянном порядке: экипировать, использовать, выбросить.
    public static void Fill(ItemData item, List<ContextMenuItem> buffer)
    {
        if (buffer == null) return;

        buffer.Clear();
        if (item == null) return;

        if (CanEquip(item)) buffer.Add(new ContextMenuItem(ContextAction.Equip, LabelFor(ContextAction.Equip)));
        if (CanUse(item)) buffer.Add(new ContextMenuItem(ContextAction.Use, LabelFor(ContextAction.Use)));
        if (CanDrop(item)) buffer.Add(new ContextMenuItem(ContextAction.Drop, LabelFor(ContextAction.Drop)));
    }
}

// Состояние меню: число строк и выбранный индекс. Индекс зажимается в границах,
// чтобы клавиши не вылетали за список и не сбивали подсветку.
public sealed class ContextMenuState
{
    public int Count { get; private set; }
    public int Index { get; private set; }
    public bool IsEmpty => Count == 0;

    public void Reset(int count)
    {
        Count = count < 0 ? 0 : count;
        Index = 0;
    }

    public void Move(int delta)
    {
        if (Count <= 0)
        {
            Index = 0;
            return;
        }

        Index = Mathf.Clamp(Index + delta, 0, Count - 1);
    }

    public void SetHover(int index)
    {
        if (Count <= 0)
        {
            Index = 0;
            return;
        }

        Index = Mathf.Clamp(index, 0, Count - 1);
    }
}
