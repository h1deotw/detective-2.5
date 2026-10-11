using System;
using System.Collections.Generic;

// Реестр и события интерактивных объектов. Объекты сами регистрируются при
// включении, поэтому PlayerInteractor не ищет их по всей сцене (Find запрещён).
public static class InteractableEvent
{
    private static readonly List<IInteractable> _active = new List<IInteractable>();

    // Цель у объекта сменилась (или установлена в null, когда игрок отошёл).
    public static event Action<IInteractable> FocusChanged;

    // Игрок нажал E по цели.
    public static event Action<IInteractable> Interacted;

    public static IReadOnlyList<IInteractable> Active => _active;

    public static void Register(IInteractable interactable)
    {
        if (interactable == null || _active.Contains(interactable)) return;
        _active.Add(interactable);
    }

    public static void Unregister(IInteractable interactable)
    {
        if (interactable == null) return;
        _active.Remove(interactable);
        FocusChanged?.Invoke(null);
    }

    public static void RaiseFocusChanged(IInteractable interactable)
    {
        FocusChanged?.Invoke(interactable);
    }

    public static void RaiseInteracted(IInteractable interactable)
    {
        Interacted?.Invoke(interactable);
    }

    // Domain reload в редакторе не чистит статические списки — на всякий случай сбрасываем.
    public static void Clear()
    {
        _active.Clear();
        FocusChanged = null;
        Interacted = null;
    }
}
