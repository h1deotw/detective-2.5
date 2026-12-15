using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// InventoryUI, часть отрисовка: слоты, иконки, превью 3D, тексты, цвета типов.
public partial class InventoryUI
{
    // Переиспользуемый пул объектов содержимого: максимум столько, сколько слотов.
    private readonly List<GameObject> _contentObjects = new List<GameObject>();
    private int _contentCursor;

    // Рисует предмет одним блоком, растянутым на size.x на size.y ячеек, поверх сетки.
    private void DrawItemBlock(int index, InventorySlot slot)
    {
        // Экранная раскладка шире модели (6 колонок против 4), поэтому позиция считается по DisplayColumns.
        int col = index % DisplayColumns;
        int row = index / DisplayColumns;
        Vector2Int size = slot.CellSize;
        // Блок не должен выезжать за правый край панели: подрезаем по остатку строки.
        Vector2Int displaySize = new Vector2Int(
            Mathf.Min(size.x, DisplayColumns - col),
            Mathf.Min(size.y, DisplayRows - row));

        GameObject content = GetContentObject(_contentCursor++);
        content.SetActive(true);
        // Блок всегда поверх ячеек-фонов, иначе он рисуется под сеткой.
        content.transform.SetAsLastSibling();

        RectTransform block = content.GetComponent<RectTransform>();
        // Блок — на grid root, анкер по левому верхнему углу той же раскладки, что у ячеек.
        block.anchorMin = new Vector2(0f, 1f);
        block.anchorMax = new Vector2(0f, 1f);
        block.pivot = new Vector2(0f, 1f);

        float width = displaySize.x * _cellSize + (displaySize.x - 1) * _spacing;
        float height = displaySize.y * _cellSize + (displaySize.y - 1) * _spacing;
        block.sizeDelta = new Vector2(width, height);
        block.anchoredPosition = new Vector2(col * (_cellSize + _spacing), -row * (_cellSize + _spacing));

        bool selected = !_keyboardMode
            && _selectedIndex >= 0
            && _selectedIndex < _inventory.Capacity
            && _inventory.GetSlot(_selectedIndex) == slot;

        Image background = block.GetComponent<Image>();
        Image icon = block.Find("Icon").GetComponent<Image>();
        RawImage preview = block.Find("Preview").GetComponent<RawImage>();
        TMP_Text count = block.Find("Count").GetComponent<TMP_Text>();
        ApplyContent(background, icon, preview, slot.Item);

        // Иконка занимает блок почти целиком: спрайт обрезан по границам рисунка,
        // preserveAspect держит пропорции предмета (1x2 и 2x2 не растягиваются).
        // Поворот касается только иконки/превью; надпись количества лежит отдельно в блоке.
        ApplyItemOrientation(icon.rectTransform, preview.rectTransform, slot.Rotated, width, height, 4f);

        // Иконки/превью: у всех при _showItemIcons, иначе только у первого занятого слота (тест).
        bool showContent = _showItemIcons || index == FindFirstUsedCell();
        if (!showContent)
        {
            icon.enabled = false;
            preview.enabled = false;
        }

        // Ячейка под курсором подсвечивается мягко, выделенная кликом — ярче.
        bool hovered = _hoverIndex >= 0
            && _hoverIndex < _inventory.Capacity
            && _inventory.GetSlot(_hoverIndex) == slot;

        // Тинт ставим после ApplyContent: у 3D-превью фон перекрашивается.
        // Незанятая ячейка блока прозрачная, чтобы линии сетки были видны сквозь предмет.
        if (selected) background.color = _slotSelectedColor;
        else if (hovered) background.color = _slotHoverColor;
        else background.color = new Color(0f, 0f, 0f, 0f);

        // Метка экипировки: только у предметов, лежащих в быстром слоте.
        Transform equipped = block.Find("Equipped");
        if (equipped != null) equipped.gameObject.SetActive(IsEquippedItem(slot.Item));

        // Явная рамка у выбранного кликом слота.
        Transform frame = block.Find("Selection");
        if (frame != null)
        {
            frame.gameObject.SetActive(selected);
            if (selected)
            {
                for (int i = 0; i < frame.childCount; i++)
                {
                    Image bar = frame.GetChild(i).GetComponent<Image>();
                    if (bar != null) bar.color = _slotFrameColor;
                }
            }
        }

        count.text = slot.Count > 1 ? slot.Count.ToString() : string.Empty;
    }

    // Модель 4x4, экранная сетка 6x5: линейный индекс общий, экранные col/row считаются по 6 колонкам.
    private Vector2Int ModelToDisplay(int modelIndex)
    {
        return new Vector2Int(modelIndex % DisplayColumns, modelIndex / DisplayColumns);
    }

    // Экранная ячейка → модельные координаты (x,y) для TryMove/CanMoveTo.
    private Vector2Int DisplayToModel(int displayIndex)
    {
        int cols = _inventory != null ? _inventory.Columns : DisplayColumns;
        return new Vector2Int(displayIndex % cols, displayIndex / cols);
    }

    // Размер блока не должен выходить за край панели: подрезаем по остатку строки/столбца.
    private Vector2Int FitDisplaySize(int displayCol, int displayRow, Vector2Int size)
    {
        return new Vector2Int(
            Mathf.Min(size.x, DisplayColumns - displayCol),
            Mathf.Min(size.y, DisplayRows - displayRow));
    }

    private GameObject GetContentObject(int index)
    {
        while (_contentObjects.Count <= index)
        {
            _contentObjects.Add(CreateContentObject());
        }

        return _contentObjects[index];
    }

    private GameObject CreateContentObject()
    {
        var block = new GameObject("ItemBlock", typeof(RectTransform), typeof(Image));
        block.transform.SetParent(_gridRoot, false);
        Image background = block.GetComponent<Image>();
        // Фон блока — сплошной спрайт, иначе цвет выделения не виден за иконкой.
        background.sprite = GetSolidSprite();
        background.raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(block.transform, false);
        // Квадрат по короткой стороне блока: предмет не растягивается под 1x2 и 2x2.
        Stretch(icon.GetComponent<RectTransform>(), 0f);
        icon.GetComponent<Image>().raycastTarget = false;
        // Пропорции предмета важнее заполнения: спрайт обрезан по своему рисунку.
        icon.GetComponent<Image>().preserveAspect = true;

        var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(block.transform, false);
        Stretch(preview.GetComponent<RectTransform>(), 4f);
        preview.GetComponent<RawImage>().raycastTarget = false;

        TMP_Text count = CreateText("Count", block.transform);
        count.fontSize = 18f;
        count.color = UiTheme.Text;
        count.alignment = TextAlignmentOptions.BottomRight;
        RectTransform countRect = count.rectTransform;
        countRect.anchorMin = Vector2.zero;
        countRect.anchorMax = Vector2.one;
        countRect.offsetMin = new Vector2(8f, 6f);
        countRect.offsetMax = new Vector2(-8f, -6f);

        // Метка «в быстром слоте» — белый треугольник в левом верхнем углу блока.
        CreateEquippedMark(block.transform);

        // Рамка создаётся последней, чтобы рисоваться поверх иконки.
        CreateSelectionFrame(block.transform);

        block.SetActive(false);
        return block;
    }

    // Белый треугольник-метка: показывается только у предметов, взятых в быстрый слот.
    private void CreateEquippedMark(Transform parent)
    {
        var markObject = new GameObject("Equipped", typeof(RectTransform), typeof(Image));
        markObject.transform.SetParent(parent, false);

        Image mark = markObject.GetComponent<Image>();
        mark.sprite = GetTriangleSprite();
        mark.color = new Color32(0xE0, 0xE0, 0xE0, 0xFF);
        mark.raycastTarget = false;

        RectTransform rect = mark.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(18f, 18f);
        rect.anchoredPosition = Vector2.zero;
    }

    // Ищет предмет среди быстрых слотов: по этой проверке рисуется метка экипировки.
    private bool IsEquippedItem(ItemData item)
    {
        if (item == null || _inventory == null) return false;

        for (int i = 0; i < Inventory.QuickSlotsCount; i++)
        {
            InventorySlot quick = _inventory.GetQuickSlot(i);
            if (quick != null && !quick.IsEmpty && quick.Item == item) return true;
        }

        return false;
    }

    // Рамка выделения: четыре тонкие полосы по краям блока. Видимость и цвет задаёт DrawItemBlock.
    private GameObject CreateSelectionFrame(Transform parent)
    {
        var frame = new GameObject("Selection", typeof(RectTransform));
        frame.transform.SetParent(parent, false);
        RectTransform root = frame.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        CreateFrameBar(root, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, _frameThickness));
        CreateFrameBar(root, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, _frameThickness));
        CreateFrameBar(root, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(_frameThickness, 0f));
        CreateFrameBar(root, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(_frameThickness, 0f));

        frame.SetActive(false);
        return frame;
    }

    private void CreateFrameBar(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = GetSolidSprite();
        img.raycastTarget = false;

        RectTransform rt = img.rectTransform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    // Поворачивает иконку и превью предмета вместе с его размещением: для повёрнутого
    // слота прямоугольник меняет ширину с высотой и крутится на 90° вокруг центра.
    private static void ApplyItemOrientation(RectTransform iconRect, RectTransform previewRect, bool rotated,
        float width, float height, float iconInset)
    {
        ApplyOrientation(iconRect, rotated, width, height, iconInset);
        if (previewRect != null) ApplyOrientation(previewRect, rotated, width, height, 4f);
    }

    private static void ApplyOrientation(RectTransform rect, bool rotated, float width, float height, float inset)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        float w = Mathf.Max(0f, width - inset * 2f);
        float h = Mathf.Max(0f, height - inset * 2f);
        rect.sizeDelta = rotated ? new Vector2(h, w) : new Vector2(w, h);
        rect.localRotation = rotated ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
    }

    // Выбирает, чем показать предмет: 3D-превью (модель) → спрайт-иконка → цветная плашка.
    private void ApplyContent(Image background, Image icon, RawImage preview, ItemData item)
    {
        if (item == null) return;

        preview.enabled = false;

        // Готовая иконка из ассета главнее: она не требует фонового расчёта и не подменяется позже.
        if (item.Icon != null)
        {
            icon.sprite = item.Icon;
            icon.color = Color.white;
            icon.enabled = true;
            return;
        }

        // Иначе — процедурная иконка; пока фабрика рисует её в фоне, показываем плашку/превью.
        if (ItemIconFactory.TryGet(item.Id, out Sprite customIcon))
        {
            icon.sprite = customIcon;
            icon.color = Color.white;
            icon.enabled = true;
            return;
        }

        if (_use3DPreview && item.Model != null)
        {
            RenderTexture texture = GetPreview(item);
            if (texture != null)
            {
                background.sprite = GetSolidSprite();
                background.color = _slotColorUsed;
                icon.enabled = false;
                preview.texture = texture;
                preview.enabled = true;
                return;
            }
        }

        icon.sprite = GetSolidSprite();
        icon.color = GetTypeColor(item.Type);
        icon.enabled = true;
    }

    private void SelectSlot(int index)
    {
        _selectedIndex = index;
        if (_isOpen) Refresh();
    }

    private void UseSelected()
    {
        if (_selectedIndex < 0 || InventoryService.Instance == null) return;
        InventoryService.Instance.UseSlot(_selectedIndex);
    }

    private int FindFirstUsedCell()
    {
        if (_inventory == null) return -1;
        for (int i = 0; i < _inventory.Capacity; i++)
        {
            InventorySlot slot = _inventory.GetSlot(i);
            if (slot != null && !slot.IsEmpty) return i;
        }

        return -1;
    }

    // Описание показывает предмет под курсором, а если курсора над сеткой нет — предмет выделенной ячейки.
    private void RefreshDescription()
    {
        if (_descriptionText == null) return;

        InventorySlot hovered = GetSlotOrNull(_hoverIndex);
        InventorySlot selected = GetSlotOrNull(_selectedIndex);
        InventorySlot shown = hovered != null && !hovered.IsEmpty ? hovered : selected;

        if (shown == null || shown.IsEmpty)
        {
            if (_itemNameText != null) _itemNameText.text = string.Empty;
            _descriptionText.text = "Выберите предмет, чтобы увидеть описание";
            _descriptionText.color = UiTheme.TextDim;
        }
        else
        {
            ItemData item = shown.Item;
            string desc = string.IsNullOrEmpty(item.Description) ? "(без описания)" : item.Description;
            // Название — над линией, описание — под ней.
            if (_itemNameText != null)
            {
                _itemNameText.text = item.DisplayName;
                _itemNameText.color = UiTheme.Text;
            }
            _descriptionText.text = desc;
            _descriptionText.color = UiTheme.Text;
        }

        // Кнопка «Использовать» всегда про выделенную ячейку, а не про наведение.
        if (_useButton != null)
        {
            bool canUse = selected != null && !selected.IsEmpty && selected.Item.IsUsable;
            _useButton.gameObject.SetActive(canUse);
        }
    }

    // Слот по индексу; null, если индекс вне сетки или инвентаря ещё нет.
    private InventorySlot GetSlotOrNull(int index)
    {
        if (index < 0 || _inventory == null) return null;
        return _inventory.GetSlot(index);
    }

    private static Color GetTypeColor(ItemType type)
    {
        switch (type)
        {
            case ItemType.Heal:
                return new Color(0.45f, 0.62f, 0.52f);
            case ItemType.Ammo:
                return new Color(0.72f, 0.62f, 0.35f);
            default:
                return new Color(0.55f, 0.57f, 0.60f);
        }
    }

    private void SetPlayerBlocked(bool blocked)
    {
        if (!_blockPlayerWhileOpen) return;

        // Поиск игрока один раз, дальше ссылка кэшируется.
        if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
        if (_playerController == null) return;

        // Перед отключением контроллера гасим скорость анимации: иначе персонаж
        // «зависает» на бегу, т.к. Update перестаёт обновлять параметр Speed.
        if (blocked) _playerController.SetAnimationSpeed(0f);

        _playerController.enabled = !blocked;
    }

    private static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;

        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "InventorySolid" };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;

        _solidSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        _solidSprite.name = "InventorySolid";
        _solidSprite.hideFlags = HideFlags.HideAndDontSave;
        return _solidSprite;
    }
}
