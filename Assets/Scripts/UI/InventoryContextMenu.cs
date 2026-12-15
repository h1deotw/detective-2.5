using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Контекстное меню предмета в инвентаре (ПКМ по ячейке): только доступные строки,
// белая полоса-индикатор справа, навигация мышью и клавишами. Строится в рантайме.
public class InventoryContextMenu : MonoBehaviour
{
    // Размеры в дизайн-пикселях канваса инвентаря (1920x1080).
    private const float MenuWidth = 184f;
    private const float RowHeight = 30f;
    private const float RowGap = 4f;
    private const float PadTop = 3f;
    private const float PadBottom = 3f;
    private const float PadLeft = 36f;
    private const float TextRightPad = 16f;
    private const float FontSize = 18f;
    private const float BarWidth = 2f;

    private static readonly Color PanelColor = new Color32(0x0B, 0x0B, 0x0B, 225);
    private static readonly Color RowIdleColor = new Color(0f, 0f, 0f, 0f);
    private static readonly Color RowSelectedColor = new Color32(0x26, 0x26, 0x26, 0xFF);
    private static readonly Color TextActiveColor = new Color32(0xE6, 0xE6, 0xE6, 0xFF);
    private static readonly Color TextIdleColor = new Color32(0x7A, 0x7A, 0x7A, 0xFF);
    private static readonly Color BarColor = new Color32(0xF2, 0xF2, 0xF2, 0xFF);

    private Canvas _canvas;
    private RectTransform _rect;
    private RectTransform _bar;
    private Sprite _solidSprite;

    private readonly List<ContextMenuItem> _items = new List<ContextMenuItem>();
    private readonly List<RectTransform> _rowRects = new List<RectTransform>();
    private readonly List<Image> _rowImages = new List<Image>();
    private readonly List<TextMeshProUGUI> _rowTexts = new List<TextMeshProUGUI>();
    private readonly ContextMenuState _state = new ContextMenuState();

    private Action<ContextAction, int> _onAction;
    private int _slotIndex = -1;
    private bool _flip;

    public bool IsOpen { get; private set; }

    // Меню одно на канвас: создаём по первому ПКМ и дальше только показываем/прячем.
    public static InventoryContextMenu EnsureCreated(Canvas canvas)
    {
        if (canvas == null) return null;

        InventoryContextMenu existing = canvas.GetComponentInChildren<InventoryContextMenu>(true);
        if (existing != null) return existing;

        var menuObject = new GameObject(
            "InventoryContextMenu", typeof(RectTransform), typeof(Image), typeof(InventoryContextMenu));
        menuObject.transform.SetParent(canvas.transform, false);

        InventoryContextMenu menu = menuObject.GetComponent<InventoryContextMenu>();
        menu.Build(canvas);
        return menu;
    }

    // Разметка меню: фон, строки-заготовки и белая полоса справа.
    private void Build(Canvas canvas)
    {
        _canvas = canvas;
        _solidSprite = CreateSolidSprite();

        _rect = (RectTransform)transform;
        _rect.anchorMin = new Vector2(0.5f, 0.5f);
        _rect.anchorMax = new Vector2(0.5f, 0.5f);
        _rect.pivot = new Vector2(1f, 1f);
        _rect.sizeDelta = new Vector2(MenuWidth, RowHeight);

        Image background = GetComponent<Image>();
        background.sprite = _solidSprite;
        background.color = PanelColor;
        background.raycastTarget = false;

        var barObject = new GameObject("Indicator", typeof(RectTransform), typeof(Image));
        barObject.transform.SetParent(transform, false);

        // Полоса стоит точно на левой грани выделенной ячейки (правый край меню),
        // поэтому она читается как продолжение рамки ячейки вниз.
        _bar = barObject.GetComponent<RectTransform>();
        _bar.anchorMin = new Vector2(1f, 1f);
        _bar.anchorMax = new Vector2(1f, 1f);
        _bar.pivot = new Vector2(1f, 1f);
        _bar.sizeDelta = new Vector2(BarWidth, RowHeight);
        _bar.anchoredPosition = new Vector2(BarWidth, 0f);

        Image barImage = barObject.GetComponent<Image>();
        barImage.sprite = _solidSprite;
        barImage.color = BarColor;
        barImage.raycastTarget = false;

        gameObject.SetActive(false);
    }

    // Открывает меню у указанной ячейки: строки берутся из логики, лишние скрываются.
    public void Show(RectTransform cell, ItemData item, int slotIndex, Action<ContextAction, int> onAction)
    {
        if (cell == null || item == null)
        {
            Close();
            return;
        }

        ContextMenuLogic.Fill(item, _items);
        if (_items.Count == 0)
        {
            Close();
            return;
        }

        _onAction = onAction;
        _slotIndex = slotIndex;
        _state.Reset(_items.Count);

        // Строки создаются по требованию, лишние от прошлого раза прячем.
        for (int i = 0; i < _items.Count; i++)
        {
            RectTransform row = GetRow(i);
            row.gameObject.SetActive(true);
            _rowTexts[i].text = _items[i].Label;
        }

        for (int i = _items.Count; i < _rowRects.Count; i++)
        {
            _rowRects[i].gameObject.SetActive(false);
        }

        // Высота панели и полосы зависит от числа доступных строк; между строками зазоры.
        float rowsHeight = _items.Count * RowHeight + (_items.Count - 1) * RowGap;
        float panelHeight = PadTop + PadBottom + rowsHeight;
        _rect.sizeDelta = new Vector2(MenuWidth, panelHeight);

        PlaceAt(cell);

        // Полоса идёт по правому краю меню (левая грань ячейки) и на высоту всех строк.
        // При флипе меню раскрывается вправо — полоса зеркалится на левый край.
        _bar.anchorMin = new Vector2(_flip ? 0f : 1f, 1f);
        _bar.anchorMax = new Vector2(_flip ? 0f : 1f, 1f);
        _bar.pivot = new Vector2(_flip ? 0f : 1f, 1f);
        _bar.sizeDelta = new Vector2(BarWidth, panelHeight);
        _bar.anchoredPosition = new Vector2(_flip ? -BarWidth : BarWidth, 0f);
        _bar.SetAsLastSibling();

        ApplyHighlight();

        IsOpen = true;
        gameObject.SetActive(true);
    }

    public void Close()
    {
        IsOpen = false;
        _onAction = null;
        _slotIndex = -1;
        gameObject.SetActive(false);
    }

    // Верхний правый угол меню ставится в верхний левый угол ячейки.
    // Если слева от ячейки места нет — меню раскрывается вправо.
    private void PlaceAt(RectTransform cell)
    {
        RectTransform canvasRect = (RectTransform)_canvas.transform;
        Vector3 topLeftWorld = cell.TransformPoint(new Vector3(cell.rect.xMin, cell.rect.yMax, 0f));
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(null, topLeftWorld);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, screenPoint, null, out Vector2 localPoint);

        _flip = localPoint.x - MenuWidth < canvasRect.rect.xMin + 8f;
        _rect.pivot = new Vector2(_flip ? 0f : 1f, 1f);
        _rect.anchoredPosition = localPoint;
    }

    private void Update()
    {
        // Меню открывается только из инвентаря, а инвентарь сам держит UiInputLock —
        // проверять замок здесь нельзя, иначе меню перестанет реагировать на ввод.
        if (!IsOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            int move = 0;
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) move = -1;
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) move = 1;

            if (move != 0)
            {
                _state.Move(move);
                ApplyHighlight();
            }

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                Run(_state.Index);
                return;
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 mousePos = mouse.position.ReadValue();
        int hover = GetRowUnderMouse(mousePos);
        if (hover >= 0 && hover != _state.Index)
        {
            _state.SetHover(hover);
            ApplyHighlight();
        }

        // Клик по строке выполняет действие; клик в зазор между строками игнорируем,
        // а клик мимо панели закрывает меню.
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (hover >= 0) Run(hover);
            else if (!RectTransformUtility.RectangleContainsScreenPoint(_rect, mousePos, null)) Close();
        }
    }

    // Выполняет пункт меню: сначала закрываемся, чтобы панель не висела поверх обновлённого инвентаря.
    private void Run(int index)
    {
        if (index < 0 || index >= _items.Count)
        {
            Close();
            return;
        }

        ContextAction action = _items[index].Action;
        int slot = _slotIndex;
        Action<ContextAction, int> callback = _onAction;
        Close();

        if (callback != null) callback(action, slot);
    }

    private int GetRowUnderMouse(Vector2 screenPoint)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(_rowRects[i], screenPoint, null)) return i;
        }

        return -1;
    }

    private void ApplyHighlight()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            bool selected = i == _state.Index;
            _rowImages[i].color = selected ? RowSelectedColor : RowIdleColor;
            _rowTexts[i].color = selected ? TextActiveColor : TextIdleColor;
        }
    }

    // Строка создаётся по требованию и дальше переиспользуется: меню не пересобирается на каждый ПКМ.
    private RectTransform GetRow(int index)
    {
        while (_rowRects.Count <= index)
        {
            int rowIndex = _rowRects.Count;

            var rowObject = new GameObject("Row" + rowIndex, typeof(RectTransform), typeof(Image));
            rowObject.transform.SetParent(transform, false);

            RectTransform rowRect = rowObject.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.sizeDelta = new Vector2(0f, RowHeight);
            rowRect.anchoredPosition = new Vector2(0f, -(PadTop + rowIndex * (RowHeight + RowGap)));

            Image rowImage = rowObject.GetComponent<Image>();
            rowImage.sprite = _solidSprite;
            rowImage.color = RowIdleColor;
            rowImage.raycastTarget = false;

            var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(rowObject.transform, false);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = UiTheme.Font;
            text.fontSize = FontSize;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(PadLeft, 0f);
            textRect.offsetMax = new Vector2(-TextRightPad, 0f);

            _rowRects.Add(rowRect);
            _rowImages.Add(rowImage);
            _rowTexts.Add(text);
        }

        return _rowRects[index];
    }

    private static Sprite CreateSolidSprite()
    {
        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;

        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
