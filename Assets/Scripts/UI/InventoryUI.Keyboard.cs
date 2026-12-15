using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// InventoryUI, часть клавиатура/мышь: Update, Tab, 1-9, Q, рамка выбора, поворот и бросок.
public partial class InventoryUI
{
    private void EnsureKeyboardFrame()
    {
        if (_keyboardFrame != null) return;

        _keyboardFrame = new GameObject("KeyboardFrame", typeof(RectTransform));
        _keyboardFrame.transform.SetParent(_gridRoot, false);
        RectTransform root = _keyboardFrame.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        for (int i = 0; i < 4; i++)
        {
            var go = new GameObject("Bar" + i, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_keyboardFrame.transform, false);
            go.GetComponent<Image>().raycastTarget = false;
        }
    }

    private void ShowKeyboardFrame()
    {
        EnsureKeyboardFrame();
        _keyboardFrame.SetActive(true);

        // При «липком» перетаскивании рамка обводит размер предмета, иначе — одну ячейку.
        Vector2Int size = _stickyDrag ? DragSize() : Vector2Int.one;
        size = FitDisplaySize(_frameX, _frameY, size);
        float step = _cellSize + _spacing;
        float width = size.x * step - _spacing;
        float height = size.y * step - _spacing;
        const float thickness = 3f;
        float x = _frameX * step;
        float y = -_frameY * step;

        for (int i = 0; i < _keyboardFrame.transform.childCount; i++)
        {
            RectTransform bar = _keyboardFrame.transform.GetChild(i) as RectTransform;
            if (bar == null) continue;

            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(0f, 1f);
            bar.pivot = new Vector2(0f, 1f);
            bar.GetComponent<Image>().color = _slotFrameColor;

            switch (i)
            {
                case 0: // верх
                    bar.sizeDelta = new Vector2(width, thickness);
                    bar.anchoredPosition = new Vector2(x, y);
                    break;
                case 1: // низ
                    bar.sizeDelta = new Vector2(width, thickness);
                    bar.anchoredPosition = new Vector2(x, y - height + thickness);
                    break;
                case 2: // лево
                    bar.sizeDelta = new Vector2(thickness, height);
                    bar.anchoredPosition = new Vector2(x, y);
                    break;
                default: // право
                    bar.sizeDelta = new Vector2(thickness, height);
                    bar.anchoredPosition = new Vector2(x + width - thickness, y);
                    break;
            }
        }

        _keyboardFrame.transform.SetAsLastSibling();
    }

    private void HideKeyboardFrame()
    {
        if (_keyboardFrame != null) _keyboardFrame.SetActive(false);
    }

    private int GetCellUnderMouse(Vector2 mousePos)
    {
        if (_gridRoot == null || _inventory == null) return -1;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_gridRoot, mousePos, _canvas.worldCamera, out Vector2 local);

        // pivot сетки — вверху по центру: приводим точку к левому верхнему углу.
        Rect rect = _gridRoot.rect;
        float x = local.x - rect.xMin;
        float y = rect.yMax - local.y;
        if (x < 0f || y < 0f) return -1;

        int cols = DisplayColumns;
        int rows = DisplayRows;
        float stepX = _cellSize + _spacing;
        float stepY = _cellSize + _spacing;
        int cx = Mathf.FloorToInt(x / stepX);
        int cy = Mathf.FloorToInt(y / stepY);
        // Зазор между ячейками не считается попаданием.
        if (x - cx * stepX > _cellSize || y - cy * stepY > _cellSize) return -1;
        if (cx < 0 || cy < 0 || cx >= cols || cy >= rows) return -1;
        int index = cy * cols + cx;
        // Ячейки за пределами вместимости инвентаря декоративные — они не кликаются.
        return index < _inventory.Capacity ? index : -1;
    }

    // Курсор над сеткой — описание показывает предмет под курсором; ушёл с сетки — снова выделенный.
    private void UpdateHover(Vector2 mousePos)
    {
        int cell = GetCellUnderMouse(mousePos);
        int index = cell >= 0 ? GetOriginCell(cell) : -1;
        if (index == _hoverIndex) return;

        // Смена ячейки под курсором: перерисовываем сетку ради подсветки и обновляем описание.
        // Перерисовка идёт только в момент перехода между ячейками, не каждый кадр.
        _hoverIndex = index;
        if (_isOpen) Refresh();
    }

    private void Update()
    {
        // Пауза или другой модальный экран — клавиши инвентаря и быстрых слотов не читаем.
        // Исключение — замок держит сам инвентарь: иначе его нельзя было бы закрыть.
        if (UiInputLock.Blocked && !_isOpen) return;

        // Во время диалога инвентарь и быстрые слоты не открываются и не срабатывают.
        if (DialogueRunner.IsOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        ButtonControl toggle = keyboard[_toggleKey];
        if (toggle != null && toggle.wasPressedThisFrame) SetOpen(!_isOpen);

        if (!_isOpen)
        {
            HandleQuickKeys(keyboard);
            // HUD обновляется каждый кадр: патроны тратятся без событий, а смена оружия
            // должна сразу менять слот в руках и карточку револьвера.
            RefreshHud();
            return;
        }

        // Раз в кадр подтягиваем камеру-клон под главную: сцена под инвентарём живая.
        UpdateDim();

        HandleKeyboardInput(keyboard);

        // «Липкое» перетаскивание и клавиатурный режим управляются только клавишами.
        if (_stickyDrag) return;

        // Открытое меню само читает мышь: инвентарь в это время не выделяет и не таскает.
        if (_contextMenu != null && _contextMenu.IsOpen) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 mousePos = mouse.position.ReadValue();

        // Наведение на ячейку обновляет описание внизу, даже без клика.
        if (!_isDragging) UpdateHover(mousePos);

        // ПКМ: предмет из сетки — в быстрый слот, предмет из быстрого слота — обратно в сетку.
        if (mouse.rightButton.wasPressedThisFrame && !_isDragging) HandleRightClick(mousePos);

        // ЛКМ: клик выделяет предмет, движение с зажатой кнопкой — перетаскивание.
        if (mouse.leftButton.wasPressedThisFrame && !_isDragging)
        {
            // Клик по быстрому слоту применяет предмет, а не начинает перетаскивание.
            int quickIndex = GetQuickSlotUnderMouse(mousePos);
            if (quickIndex >= 0)
            {
                if (InventoryService.Instance != null) InventoryService.Instance.UseQuickSlot(quickIndex);
                return;
            }

            // Любой клик мышью возвращает управление мыши.
            if (_keyboardMode)
            {
                _keyboardMode = false;
                HideKeyboardFrame();
            }

            _pressPending = true;
            _pressPos = mousePos;
            SelectUnderMouse(mousePos);
        }

        // Перетаскивание стартует только после сдвига мыши, короткий клик остаётся кликом.
        if (_pressPending && !_isDragging
            && (mousePos - _pressPos).sqrMagnitude >= DragThreshold * DragThreshold)
        {
            _pressPending = false;
            TryStartDrag(_pressPos);
        }

        if (_isDragging && mouse.leftButton.isPressed) UpdateDrag(mousePos);

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (_isDragging) TryEndDrag(mousePos);
            _pressPending = false;
        }
    }

    // Клавиатура: стрелки двигают рамку, Enter/Space берут и кладут, R вращает, Esc закрывает.
    private void HandleKeyboardInput(Keyboard keyboard)
    {
        // Меню забирает клавиатуру: Esc закрывает его, а не инвентарь.
        if (_contextMenu != null && _contextMenu.IsOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) _contextMenu.Close();
            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (_stickyDrag)
            {
                CancelDrag();
                Refresh();
            }
            else
            {
                SetOpen(false);
            }
            return;
        }

        if (keyboard.leftArrowKey.wasPressedThisFrame) MoveFrame(-1, 0);
        else if (keyboard.rightArrowKey.wasPressedThisFrame) MoveFrame(1, 0);
        else if (keyboard.upArrowKey.wasPressedThisFrame) MoveFrame(0, -1);
        else if (keyboard.downArrowKey.wasPressedThisFrame) MoveFrame(0, 1);

        if (keyboard.rKey.wasPressedThisFrame) RotateUnderCursor();

        // T — выделенный предмет в первый свободный быстрый слот, F — применить выделенный.
        if (keyboard.tKey.wasPressedThisFrame) EquipSelectedToQuickSlot();
        if (keyboard.fKey.wasPressedThisFrame) UseSelected();

        HandleQuickKeys(keyboard);

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) ConfirmFrame();
    }

    // Быстрый выбор: 1-3 в игре применяют предмет из соответствующего слота.
    private void HandleQuickKeys(Keyboard keyboard)
    {
        if (InventoryService.Instance == null) return;

        CacheUseKeys(keyboard);
        if (_useKeys == null) return;

        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            ButtonControl key = _useKeys[i];
            if (key == null || !key.wasPressedThisFrame) continue;

            InventoryService.Instance.UseQuickSlot(i);
            // HUD показывает тот же слот, что выбран цифрой.
            _hudQuickIndex = i;
            return;
        }
    }

    // T: выделенный предмет — в первый свободный быстрый слот.
    private void EquipSelectedToQuickSlot()
    {
        if (_selectedIndex < 0 || InventoryService.Instance == null) return;
        InventoryService.Instance.EquipSlotToQuickSlot(_selectedIndex);
    }

    // ПКМ в инвентаре: из быстрого слота — снять в сетку, по ячейке сетки — открыть меню действий.
    private void HandleRightClick(Vector2 mousePos)
    {
        if (InventoryService.Instance == null) return;

        int quickIndex = GetQuickSlotUnderMouse(mousePos);
        if (quickIndex >= 0)
        {
            InventoryService.Instance.UnequipQuickSlot(quickIndex);
            return;
        }

        int origin = GetOriginCell(GetCellUnderMouse(mousePos));
        if (origin < 0) return;

        InventorySlot slot = InventoryService.Instance.Inventory.GetSlot(origin);
        if (slot == null || slot.IsEmpty || slot.Item == null) return;

        OpenContextMenu(origin, slot.Item);
    }

    // Открывает меню у ячейки: набор строк и их доступность решает ContextMenuLogic.
    private void OpenContextMenu(int slotIndex, ItemData item)
    {
        if (_canvas == null) return;

        if (_contextMenu == null) _contextMenu = InventoryContextMenu.EnsureCreated(_canvas);
        if (_contextMenu == null) return;

        RectTransform cell = _cellImages != null && slotIndex < _cellImages.Length
            ? _cellImages[slotIndex].rectTransform
            : null;

        _selectedIndex = slotIndex;
        _contextMenu.Show(cell, item, slotIndex, ApplyContextAction);
    }

    // Пункт меню: экипировать в быстрый слот, применить или выбросить — затем обновить панель.
    private void ApplyContextAction(ContextAction action, int slotIndex)
    {
        if (InventoryService.Instance != null)
        {
            switch (action)
            {
                case ContextAction.Equip:
                    InventoryService.Instance.EquipSlotToQuickSlot(slotIndex);
                    break;
                case ContextAction.Use:
                    InventoryService.Instance.UseSlot(slotIndex);
                    break;
                case ContextAction.Drop:
                    InventoryService.Instance.DropSlot(slotIndex);
                    break;
            }
        }

        Refresh();
    }

    // Быстрый слот панели инвентаря под курсором; -1, если клик мимо.
    private int GetQuickSlotUnderMouse(Vector2 mousePos)
    {
        if (_quickRects == null || _canvas == null) return -1;

        for (int i = 0; i < _quickRects.Length; i++)
        {
            RectTransform rect = _quickRects[i];
            if (rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, mousePos, _canvas.worldCamera))
                return i;
        }

        return -1;
    }

    private void MoveFrame(int dx, int dy)
    {
        if (_inventory == null) return;

        int nx = Mathf.Clamp(_frameX + dx, 0, DisplayColumns - 1);
        int ny = Mathf.Clamp(_frameY + dy, 0, DisplayRows - 1);

        // Первое нажатие включает клавиатурный режим даже в самом углу.
        bool same = nx == _frameX && ny == _frameY;
        if (same && _keyboardMode) return;

        _keyboardMode = true;
        _frameX = nx;
        _frameY = ny;

        ShowKeyboardFrame();
        SyncSelectionToFrame();

        if (_stickyDrag)
        {
            PositionGhostAtFrame();
            UpdateFrameHighlight();
        }
    }

    // Выделение следует за рамкой: занятая ячейка даёт описание, пустая снимает его.
    private void SyncSelectionToFrame()
    {
        if (_inventory == null) return;

        int columns = _inventory.Columns;
        int index = _frameY * DisplayColumns + _frameX;
        InventorySlot slot = index < _inventory.Capacity ? _inventory.GetSlot(index) : null;
        int origin = slot != null && !slot.IsEmpty ? slot.Cell.y * columns + slot.Cell.x : -1;
        if (_selectedIndex != origin) SelectSlot(origin);
    }

    // Enter/Space: взять предмет под рамкой или положить взятый.
    private void ConfirmFrame()
    {
        if (_inventory == null) return;

        if (_stickyDrag)
        {
            DropSticky();
            return;
        }

        int cell = _frameY * DisplayColumns + _frameX;
        if (cell >= _inventory.Capacity) return;
        if (!TryStartDrag(cell)) return;

        _stickyDrag = true;
        PositionGhostAtFrame();
        UpdateFrameHighlight();
    }

    // Кладёт «липкий» предмет под рамку с учётом поворота.
    private void DropSticky()
    {
        int target = _frameY * DisplayColumns + _frameX;
        Vector2Int model = DisplayToModel(target);
        bool moved = target < _inventory.Capacity
            && _inventory.TryMove(_dragSourceIndex, model.x, model.y, _dragRotated);

        CancelDrag();
        if (moved) SelectSlot(GetOriginCell(target));
        Refresh();
    }

    // Призрак «липкого» перетаскивания стоит по центру ячейки под рамкой.
    private void PositionGhostAtFrame()
    {
        if (_dragGhost == null || _gridRoot == null || _canvas == null) return;

        Rect rect = _gridRoot.rect;
        Vector2Int size = FitDisplaySize(_frameX, _frameY, DragSize());
        float step = _cellSize + _spacing;
        float width = size.x * step - _spacing;
        float height = size.y * step - _spacing;

        Vector2 local = new Vector2(
            rect.xMin + _frameX * step + width * 0.5f,
            rect.yMax - _frameY * step - height * 0.5f);

        RectTransform canvasRect = _canvas.transform as RectTransform;
        Vector3 world = _gridRoot.TransformPoint(local);
        _dragGhost.GetComponent<RectTransform>().localPosition = canvasRect.InverseTransformPoint(world);
    }

    private void UpdateFrameHighlight()
    {
        if (_inventory == null) return;

        Vector2Int size = DragSize();
        int target = _frameY * DisplayColumns + _frameX;
        Vector2Int model = DisplayToModel(target);
        bool valid = target < _inventory.Capacity
            && _inventory.CanMoveTo(_dragSourceIndex, model.x, model.y, _dragRotated);
        ShowHighlight(_frameX, _frameY, size.x, size.y, valid);
    }

    // R: вращает призрак при перетаскивании, иначе предмет под рамкой или под курсором.
    private void RotateUnderCursor()
    {
        if (_inventory == null) return;

        if (_isDragging)
        {
            _dragRotated = !_dragRotated;
            ResizeDragGhost();
            if (_stickyDrag)
            {
                PositionGhostAtFrame();
                UpdateFrameHighlight();
            }
            return;
        }

        int cell;
        if (_keyboardMode)
        {
            cell = _frameY * DisplayColumns + _frameX;
        }
        else
        {
            Mouse mouse = Mouse.current;
            cell = mouse != null ? GetCellUnderMouse(mouse.position.ReadValue()) : -1;
        }

        if (cell < 0 || cell >= _inventory.Capacity) return;

        InventorySlot slot = _inventory.GetSlot(cell);
        if (slot == null || slot.IsEmpty) return;

        // TryRotate сам вызывает Changed и сбрасывает выделение — возвращаем его по факту.
        if (!_inventory.TryRotate(cell)) return;

        if (_keyboardMode)
        {
            Vector2Int display = ModelToDisplay(slot.Cell.y * _inventory.Columns + slot.Cell.x);
            _frameX = display.x;
            _frameY = display.y;
            ShowKeyboardFrame();
        }

        SelectSlot(slot.Cell.y * _inventory.Columns + slot.Cell.x);
    }

    private void ResizeDragGhost()
    {
        if (_dragGhost == null) return;

        Vector2Int size = DragSize();
        float width = size.x * _cellSize + (size.x - 1) * _spacing;
        float height = size.y * _cellSize + (size.y - 1) * _spacing;
        _dragGhost.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

        // Пересчитываем ориентацию иконки и превью под новое направление предмета.
        if (_dragGhostIcon != null)
        {
            ApplyItemOrientation(_dragGhostIcon.rectTransform,
                _dragGhostPreview != null ? _dragGhostPreview.rectTransform : null,
                _dragRotated, width, height, 10f);
        }
    }

    // Клик по предмету выделяет его, клик по пустой ячейке снимает выбор.
    private void SelectUnderMouse(Vector2 mousePos)
    {
        int cell = GetCellUnderMouse(mousePos);
        if (cell < 0 || _inventory == null) return;

        InventorySlot slot = _inventory.GetSlot(cell);
        int origin = slot != null && !slot.IsEmpty ? slot.Cell.y * _inventory.Columns + slot.Cell.x : -1;
        if (_selectedIndex != origin) SelectSlot(origin);
    }

    // Верхняя левая ячейка блока, в который попадает клик.
    private int GetOriginCell(int cell)
    {
        if (cell < 0 || _inventory == null) return -1;
        InventorySlot slot = _inventory.GetSlot(cell);
        if (slot == null || slot.IsEmpty) return -1;
        return slot.Cell.y * _inventory.Columns + slot.Cell.x;
    }

    // Клавиши цифр кэшируются один раз: искать их по именам каждый кадр нельзя.
    private void CacheUseKeys(Keyboard keyboard)
    {
        if (_useKeys != null) return;

        _useKeys = new ButtonControl[9];
        _useKeys[0] = keyboard.digit1Key;
        _useKeys[1] = keyboard.digit2Key;
        _useKeys[2] = keyboard.digit3Key;
        _useKeys[3] = keyboard.digit4Key;
        _useKeys[4] = keyboard.digit5Key;
        _useKeys[5] = keyboard.digit6Key;
        _useKeys[6] = keyboard.digit7Key;
        _useKeys[7] = keyboard.digit8Key;
        _useKeys[8] = keyboard.digit9Key;
    }
}
