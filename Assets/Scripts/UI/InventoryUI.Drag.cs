using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// InventoryUI, часть drag&drop: захват предмета, призрак под курсором, подсветка сетки, отмена.
public partial class InventoryUI
{
    private void TryStartDrag(Vector2 mousePos)
    {
        if (!TryStartDrag(GetCellUnderMouse(mousePos))) return;
        UpdateDrag(mousePos);
    }

    private bool TryStartDrag(int cell)
    {
        if (cell < 0 || _inventory == null) return false;
        InventorySlot slot = _inventory.GetSlot(cell);
        if (slot == null || slot.IsEmpty) return false;

        // Берём именно «якорную» ячейку блока, даже если кликнули по его краю.
        int origin = slot.Cell.y * _inventory.Columns + slot.Cell.x;
        _dragSourceIndex = origin;
        _dragSourceCellX = slot.Cell.x;
        _dragSourceCellY = slot.Cell.y;

        // Храним размер без поворота: при вращении ghost пересчитывается из него.
        Vector2Int occupied = slot.CellSize;
        _dragRotated = slot.Rotated;
        _dragSourceW = _dragRotated ? occupied.y : occupied.x;
        _dragSourceH = _dragRotated ? occupied.x : occupied.y;

        CreateDragGhost(slot);
        _isDragging = true;
        // Спрятать блок в сетке: предмет «оторван» и следует за курсором.
        if (_isOpen) Refresh();
        return true;
    }

    // Текущий размер перетаскиваемого блока с учётом поворота.
    private Vector2Int DragSize()
    {
        return _dragRotated
            ? new Vector2Int(_dragSourceH, _dragSourceW)
            : new Vector2Int(_dragSourceW, _dragSourceH);
    }

    private void CreateDragGhost(InventorySlot slot)
    {
        if (_dragGhost != null) Destroy(_dragGhost);
        _dragGhost = new GameObject("DragGhost", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        _dragGhost.transform.SetParent(_canvas.transform, false);
        _dragGhost.GetComponent<CanvasGroup>().blocksRaycasts = false;
        _dragGhost.GetComponent<Image>().raycastTarget = false;

        RectTransform rt = _dragGhost.GetComponent<RectTransform>();
        Vector2Int size = DragSize();
        float width = size.x * _cellSize + (size.x - 1) * _spacing;
        float height = size.y * _cellSize + (size.y - 1) * _spacing;
        rt.sizeDelta = new Vector2(width, height);
        rt.pivot = new Vector2(0.5f, 0.5f);

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(_dragGhost.transform, false);
        RectTransform iconRect = icon.GetComponent<RectTransform>();
        Stretch(iconRect, 10f);
        icon.GetComponent<Image>().raycastTarget = false;
        _dragGhostIcon = icon.GetComponent<Image>();

        var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(_dragGhost.transform, false);
        RectTransform previewRect = preview.GetComponent<RectTransform>();
        Stretch(previewRect, 4f);
        preview.GetComponent<RawImage>().raycastTarget = false;
        _dragGhostPreview = preview.GetComponent<RawImage>();

        // Призрак тоже носит поворот предмета: иконка/превью крутятся, рамка слота — нет.
        ApplyItemOrientation(iconRect, previewRect, _dragRotated, width, height, 10f);
        ApplyContent(_dragGhost.GetComponent<Image>(), _dragGhostIcon, _dragGhostPreview, slot.Item);
        _dragGhost.SetActive(true);
    }

    private void UpdateDrag(Vector2 mousePos)
    {
        if (_dragGhost == null) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas.transform as RectTransform, mousePos, _canvas.worldCamera, out Vector2 local);
        _dragGhost.GetComponent<RectTransform>().localPosition = local;
        UpdateHighlight(mousePos);
    }

    private void UpdateHighlight(Vector2 mousePos)
    {
        EnsureHighlight();
        int cell = GetCellUnderMouse(mousePos);
        if (cell < 0 || _inventory == null)
        {
            HideHighlight();
            return;
        }

        int cols = _inventory.Columns;
        int tx = cell % cols;
        int ty = cell / cols;
        // Валидность считает модель: целевая область должна быть свободна.
        bool valid = _inventory.CanMoveTo(_dragSourceIndex, tx, ty, _dragRotated);
        Vector2Int size = DragSize();
        // Подсветка рисуется в экранных координатах 6x5.
        Vector2Int display = ModelToDisplay(cell);
        ShowHighlight(display.x, display.y, size.x, size.y, valid);
    }

    private void TryEndDrag(Vector2 mousePos)
    {
        int cell = GetCellUnderMouse(mousePos);
        bool moved = false;
        if (cell >= 0 && _inventory != null)
        {
            int cols = _inventory.Columns;
            moved = _inventory.TryMove(_dragSourceIndex, cell % cols, cell / cols, _dragRotated);
        }

        CancelDrag();
        if (moved) SelectSlot(GetOriginCell(cell));
        if (_isOpen) Refresh();
    }

    private void CancelDrag()
    {
        if (_dragGhost != null) { Destroy(_dragGhost); _dragGhost = null; }
        _isDragging = false;
        _pressPending = false;
        _stickyDrag = false;
        _dragRotated = false;
        _dragSourceIndex = -1;
        HideHighlight();
    }

    private void EnsureHighlight()
    {
        if (_highlightRoot != null) return;
        _highlightRoot = new GameObject("Highlight", typeof(RectTransform));
        _highlightRoot.transform.SetParent(_gridRoot, false);
        RectTransform rt = _highlightRoot.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        _highlightCells = new Image[256];
    }

    private void ShowHighlight(int tx, int ty, int w, int h, bool valid)
    {
        EnsureHighlight();
        // Блок у края панели не должен рисовать подсветку за пределами сетки.
        w = Mathf.Min(w, DisplayColumns - tx);
        h = Mathf.Min(h, DisplayRows - ty);
        if (w <= 0 || h <= 0) { HideHighlight(); return; }
        int count = 0;
        Color c = valid ? new Color(0.3f, 0.8f, 0.4f, 0.4f) : new Color(0.9f, 0.2f, 0.2f, 0.4f);
        for (int yy = 0; yy < h; yy++)
        {
            for (int xx = 0; xx < w; xx++)
            {
                if (count >= _highlightCells.Length) break;
                if (_highlightCells[count] == null)
                {
                    var go = new GameObject("H" + count, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(_highlightRoot.transform, false);
                    var img = go.GetComponent<Image>();
                    img.raycastTarget = false;
                    _highlightCells[count] = img;
                }
                var img2 = _highlightCells[count];
                img2.color = c;
                img2.gameObject.SetActive(true);
                RectTransform r = img2.rectTransform;
                r.anchorMin = new Vector2(0f,1f); r.anchorMax = new Vector2(0f,1f); r.pivot = new Vector2(0f,1f);
                r.sizeDelta = new Vector2(_cellSize, _cellSize);
                r.anchoredPosition = new Vector2((tx+xx)*(_cellSize+_spacing), -(ty+yy)*(_cellSize+_spacing));
                count++;
            }
        }
        for (int i = count; i < _highlightCells.Length; i++) if (_highlightCells[i] != null) _highlightCells[i].gameObject.SetActive(false);
        _highlightValid = valid;
    }

    private void HideHighlight()
    {
        if (_highlightCells == null) return;
        for (int i = 0; i < _highlightCells.Length; i++) if (_highlightCells[i] != null) _highlightCells[i].gameObject.SetActive(false);
    }

    // Рамка клавиатурного режима: четыре полосы вокруг ячейки, где стоит курсор-рамка.
}
