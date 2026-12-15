using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// InventoryUI, часть состояние: открытие/закрытие, курсор, подписки на Inventory, Refresh.
public partial class InventoryUI
{
    public void SetOpen(bool open)
    {
        if (_isOpen == open) return;

        _isOpen = open;
        // Открытый инвентарь — модальный экран: геймплейный ввод (E, присед, уклонение,
        // быстрый слот Z) идёт через UiInputLock и не срабатывает поверх панели.
        if (open) UiInputLock.Acquire(); else UiInputLock.Release();
        if (_canvas != null) _canvas.gameObject.SetActive(open);
        // Затемнение живёт только вместе с открытым инвентарём: закрыли — камеру-клон гасим.
        if (open) EnableDim(); else DisableDim();
        // HUD не просвечивает сквозь инвентарь: канвас гасим, а не уничтожаем —
        // опрос патронов продолжает работать.
        if (_hudCanvas != null) _hudCanvas.enabled = !open;
        if (open)
        {
            // При открытии ничего не выделено: описание и кнопка появятся только после клика по предмету
            // или наведения мышью на ячейку.
            _selectedIndex = -1;
            _hoverIndex = -1;
            _keyboardMode = false;
            HideKeyboardFrame();
            Refresh();
            // Разблокировать курсор при открытии инвентара
            UnlockCursor();
            RestoreCursorPosition();
        }
        else
        {
            CancelDrag();
            // Меню живёт только вместе с открытым инвентарём.
            if (_contextMenu != null) _contextMenu.Close();
            _keyboardMode = false;
            HideKeyboardFrame();
            SaveCursorPosition();
            if (_useButton != null) _useButton.gameObject.SetActive(false);
            LockCursorBack();
        }

        SetPlayerBlocked(open && _blockPlayerWhileOpen);
    }

    private void UnlockCursor()
    {
        _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked || Cursor.visible == false;
        _prevCursorLock = Cursor.lockState;
        _prevCursorColor = Cursor.visible ? Color.white : Color.white; // не трогаем
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void LockCursorBack()
    {
        if (_cursorWasLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // Запоминаем, где пользователь оставил курсор при закрытии инвентаря.
    private void SaveCursorPosition()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        _savedCursorPos = mouse.position.ReadValue();
    }

    // Возвращаем курсор туда же, где он был при прошлом закрытии: мышь не прыгает при Tab.
    private void RestoreCursorPosition()
    {
        if (_savedCursorPos.x < 0f || _savedCursorPos.y < 0f) return;
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        mouse.WarpCursorPosition(_savedCursorPos);
    }

    private void HandleInventoryChanged()
    {
        // Предмет использован или перемещён — снимаем выделение, чтобы не показывать устаревшее описание.
        _selectedIndex = -1;

        RefreshQuickSlots();
        if (_isOpen) Refresh();
    }

    // Оружие сменилось в руках — обновляем HUD и длинные слоты «Экипировано».
    private void HandleHandChanged()
    {
        RefreshHud();
        RefreshQuickSlots();
    }

    // Полная перерисовка: событие редкое (подбор/применение), слотов мало.
    // Фон рисуем по ячейкам, а содержимое предмета — одним блоком на всё размещение w x h.
    public void Refresh()
    {
        if (_inventory == null || _cellImages == null) return;

        int capacity = _inventory.Capacity;
        int columns = _inventory.Columns;
        _contentCursor = 0;

        for (int i = 0; i < _cellImages.Length; i++)
        {
            InventorySlot slot = i < capacity ? _inventory.GetSlot(i) : null;
            bool hasItem = slot != null && !slot.IsEmpty;
            _cellImages[i].color = hasItem ? _slotColorUsed : _slotColor;
        }

        // Содержимое рисуется только с «якорной» ячейки блока — той, что совпадает с Cell.
        // Так один блок 2x1 рисуется одной плашкой/иконкой на две ячейки, а не двумя.
        for (int i = 0; i < capacity; i++)
        {
            InventorySlot slot = _inventory.GetSlot(i);
            if (slot == null || slot.IsEmpty) continue;

            int col = i % columns;
            int row = i / columns;
            if (col != slot.Cell.x || row != slot.Cell.y) continue;

            // Перетаскиваемый предмет рисуется призраком у курсора — в сетке его не дублируем.
            if (_isDragging && i == _dragSourceIndex) continue;

            DrawItemBlock(i, slot);
        }

        // Всё, что выше курсора, в этом кадре не использовалось — прячем (предмет применён).
        for (int i = _contentCursor; i < _contentObjects.Count; i++)
        {
            GameObject go = _contentObjects[i];
            if (go != null && go.activeSelf) go.SetActive(false);
        }

        RefreshQuickSlots();
        RefreshHud();
        RefreshDescription();

        // Оверлеи поднимаем последними: блоки предметов сами вызывают SetAsLastSibling.
        if (_keyboardMode) ShowKeyboardFrame();
        else if (_isDragging && _highlightRoot != null) _highlightRoot.transform.SetAsLastSibling();
    }
}
