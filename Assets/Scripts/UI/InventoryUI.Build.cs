using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// InventoryUI, часть построения UI: канвас, панель, заголовок, слоты «Экипировано», сетка, кнопки.
public partial class InventoryUI
{
    private void BuildCanvas()
    {
        var canvasObject = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Выше канваса полоски здоровья, чтобы панель инвентаря перекрывала его.
        _canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildPanel(canvasObject.transform);
    }

    private void BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        _panel = panelRect;
        // Панель прижата к правому краю посередине экрана: не закрывает центр обзора.
        _panel.anchorMin = new Vector2(1f, 0.5f);
        _panel.anchorMax = new Vector2(1f, 0.5f);
        _panel.pivot = new Vector2(1f, 0.5f);
        _panel.anchoredPosition = new Vector2(-40f, 0f);

        panelObject.GetComponent<Image>().color = _panelColor;
        panelObject.GetComponent<Image>().raycastTarget = true;

        // Сетка строится первой: она задаёт размер панели, от которого считается ширина слотов.
        BuildHeader(panelRect);
        BuildGrid(panelRect);
        BuildQuickSlots(panelRect);
        BuildDescription(panelRect);
        BuildUseButton(panelRect);
        BuildEscButton(panelRect);
    }

    private void BuildHeader(RectTransform parent)
    {
        _titleText = CreateText("Title", parent);
        _titleText.text = "INVENTORY";
        _titleText.fontSize = 32f;
        _titleText.alignment = TextAlignmentOptions.Left;
        _titleText.fontStyle = FontStyles.Bold;

        RectTransform rect = _titleText.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(PanelPadding, -16f);
        rect.sizeDelta = new Vector2(240f, 44f);

        BuildGearButton(parent);
        BuildPortrait(parent);
    }

    // Шестерёнка: схематичная иконка из восьми зубцов и кольца, отдельный спрайт не нужен.
    private void BuildGearButton(RectTransform parent)
    {
        var gearObject = new GameObject("GearButton", typeof(RectTransform), typeof(Image), typeof(Button));
        gearObject.transform.SetParent(parent, false);

        RectTransform rect = gearObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(PanelPadding + 226f, -16f);
        rect.sizeDelta = new Vector2(38f, 38f);

        Image background = gearObject.GetComponent<Image>();
        background.color = _slotColor;
        gearObject.GetComponent<Button>().targetGraphic = background;

        var teeth = new GameObject("Teeth", typeof(RectTransform));
        teeth.transform.SetParent(gearObject.transform, false);
        Stretch(teeth.GetComponent<RectTransform>(), 4f);

        const int toothCount = 8;
        for (int i = 0; i < toothCount; i++)
        {
            var tooth = new GameObject("Tooth" + i, typeof(RectTransform), typeof(Image));
            tooth.transform.SetParent(teeth.transform, false);
            Image image = tooth.GetComponent<Image>();
            image.sprite = GetSolidSprite();
            image.color = _textColor;
            image.raycastTarget = false;

            RectTransform toothRect = tooth.GetComponent<RectTransform>();
            toothRect.anchorMin = new Vector2(0.5f, 0.5f);
            toothRect.anchorMax = new Vector2(0.5f, 0.5f);
            toothRect.pivot = new Vector2(0.5f, 0.5f);
            toothRect.sizeDelta = new Vector2(5f, 12f);
            toothRect.anchoredPosition = Vector2.zero;
            toothRect.localRotation = Quaternion.Euler(0f, 0f, i * (360f / toothCount));
        }

        var hole = new GameObject("Hole", typeof(RectTransform), typeof(Image));
        hole.transform.SetParent(gearObject.transform, false);
        Image holeImage = hole.GetComponent<Image>();
        holeImage.sprite = GetSolidSprite();
        holeImage.color = _slotColor;
        holeImage.raycastTarget = false;
        RectTransform holeRect = hole.GetComponent<RectTransform>();
        holeRect.anchorMin = new Vector2(0.5f, 0.5f);
        holeRect.anchorMax = new Vector2(0.5f, 0.5f);
        holeRect.pivot = new Vector2(0.5f, 0.5f);
        holeRect.sizeDelta = new Vector2(8f, 8f);
        holeRect.anchoredPosition = Vector2.zero;
    }

    // Портрет героя справа в заголовке: плейсхолдер с рамкой и знаком вопроса.
    private void BuildPortrait(RectTransform parent)
    {
        var portraitObject = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        portraitObject.transform.SetParent(parent, false);

        RectTransform rect = portraitObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-PanelPadding, -10f);
        rect.sizeDelta = new Vector2(68f, 68f);

        Image background = portraitObject.GetComponent<Image>();
        background.sprite = GetSolidSprite();
        background.color = _slotColor;
        background.raycastTarget = false;

        TMP_Text placeholder = CreateText("Placeholder", portraitObject.transform);
        placeholder.text = "?";
        placeholder.fontSize = 30f;
        placeholder.alignment = TextAlignmentOptions.Center;
        Stretch(placeholder.rectTransform, 0f);

        // Тонкая рамка из четырёх полос, чтобы портрет читался на фоне панели.
        const float thickness = 2f;
        Vector2[] offsets =
        {
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f)
        };
        for (int i = 0; i < 4; i++)
        {
            var border = new GameObject("Border" + i, typeof(RectTransform), typeof(Image));
            border.transform.SetParent(portraitObject.transform, false);
            Image borderImage = border.GetComponent<Image>();
            borderImage.sprite = GetSolidSprite();
            borderImage.color = _slotFrameColor;
            borderImage.raycastTarget = false;

            RectTransform borderRect = border.GetComponent<RectTransform>();
            bool horizontal = i < 2;
            borderRect.anchorMin = horizontal ? new Vector2(0f, offsets[i].y) : new Vector2(offsets[i].x, 0f);
            borderRect.anchorMax = horizontal ? new Vector2(1f, offsets[i].y) : new Vector2(offsets[i].x, 1f);
            borderRect.pivot = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = horizontal ? new Vector2(0f, thickness) : new Vector2(thickness, 0f);
            borderRect.anchoredPosition = Vector2.zero;
        }
    }

    // «Экипировано»: три карточки 3:2 в столбик под заголовком — компактные, без растяжки на всю панель.
    private void BuildQuickSlots(RectTransform parent)
    {
        const int count = Inventory.QuickSlotsCount;
        float height = count * EquippedSlotHeight + (count - 1) * EquippedGap;

        var rootObject = new GameObject("QuickSlots", typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);
        _quickRoot = rootObject;

        RectTransform root = rootObject.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.sizeDelta = new Vector2(EquippedSlotWidth, height);
        root.anchoredPosition = new Vector2(PanelPadding, -EquippedTopOffset);

        _quickCellImages = new Image[count];
        _quickIcons = new Image[count];
        _quickPreviews = new RawImage[count];
        _quickCounts = new TMP_Text[count];
        _quickNames = new TMP_Text[count];
        _quickRects = new RectTransform[count];

        for (int i = 0; i < count; i++)
        {
            var cellObject = new GameObject("Quick" + i, typeof(RectTransform), typeof(Image));
            cellObject.transform.SetParent(root, false);

            RectTransform cellRect = cellObject.GetComponent<RectTransform>();
            cellRect.anchorMin = new Vector2(0f, 1f);
            cellRect.anchorMax = new Vector2(0f, 1f);
            cellRect.pivot = new Vector2(0f, 1f);
            cellRect.sizeDelta = new Vector2(EquippedSlotWidth, EquippedSlotHeight);
            cellRect.anchoredPosition = new Vector2(0f, -i * (EquippedSlotHeight + EquippedGap));
            _quickRects[i] = cellRect;

            Image cellImage = cellObject.GetComponent<Image>();
            cellImage.sprite = GetSolidSprite();
            cellImage.color = _slotColor;
            cellImage.raycastTarget = false;
            _quickCellImages[i] = cellImage;

            // Бейдж хоткея 28x28 в левом верхнем углу карточки.
            var badgeObject = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeObject.transform.SetParent(cellObject.transform, false);
            RectTransform badgeRect = badgeObject.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 1f);
            badgeRect.anchorMax = new Vector2(0f, 1f);
            badgeRect.pivot = new Vector2(0f, 1f);
            badgeRect.sizeDelta = new Vector2(28f, 28f);
            badgeRect.anchoredPosition = new Vector2(8f, -8f);
            Image badgeImage = badgeObject.GetComponent<Image>();
            badgeImage.sprite = GetSolidSprite();
            badgeImage.color = _panelColor;
            badgeImage.raycastTarget = false;

            TMP_Text number = CreateText("Number", badgeObject.transform);
            number.text = (i + 1).ToString();
            number.fontSize = 16f;
            number.fontStyle = FontStyles.Bold;
            number.color = _textColor;
            number.alignment = TextAlignmentOptions.Center;
            Stretch(number.rectTransform, 0f);

            // Иконка 96x96 слева, имя и счётчик — в правой колонке карточки.
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(cellObject.transform, false);
            RectTransform iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(96f, 96f);
            iconRect.anchoredPosition = new Vector2(16f, -12f);
            icon.GetComponent<Image>().raycastTarget = false;
            _quickIcons[i] = icon.GetComponent<Image>();

            var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            preview.transform.SetParent(icon.transform, false);
            Stretch(preview.GetComponent<RectTransform>(), 2f);
            preview.GetComponent<RawImage>().raycastTarget = false;
            _quickPreviews[i] = preview.GetComponent<RawImage>();

            TMP_Text nameText = CreateText("Name", cellObject.transform);
            nameText.fontSize = 20f;
            nameText.alignment = TextAlignmentOptions.BottomLeft;
            nameText.enableWordWrapping = true;
            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.offsetMin = new Vector2(128f, 44f);
            nameRect.offsetMax = new Vector2(-12f, -44f);
            _quickNames[i] = nameText;

            TMP_Text countText = CreateText("Count", cellObject.transform);
            countText.fontSize = 18f;
            countText.fontStyle = FontStyles.Bold;
            countText.alignment = TextAlignmentOptions.BottomRight;
            RectTransform countRect = countText.rectTransform;
            countRect.anchorMin = new Vector2(1f, 0f);
            countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(1f, 0f);
            countRect.sizeDelta = new Vector2(96f, 28f);
            countRect.anchoredPosition = new Vector2(-12f, 12f);
            _quickCounts[i] = countText;
        }
    }

    // Обновляет длинные слоты «Экипировано»: иконка, имя и количество из быстрых слотов.
    // Оружие, взятое в руки, подсвечивается цветом выделения.
    private void RefreshQuickSlots()
    {
        if (_quickRects == null || _quickNames == null || _inventory == null) return;

        ItemData hand = InventoryService.Instance != null ? InventoryService.Instance.HandItem : null;

        for (int i = 0; i < _quickRects.Length; i++)
        {
            InventorySlot slot = _inventory.GetQuickSlot(i);
            ItemData item = slot != null && !slot.IsEmpty ? slot.Item : null;

            Image cell = _quickCellImages[i];
            Image icon = _quickIcons[i];
            RawImage preview = _quickPreviews[i];

            icon.enabled = false;
            icon.sprite = null;
            preview.enabled = false;

            if (item == null)
            {
                cell.color = _slotColor;
                _quickNames[i].text = "Пусто";
                _quickCounts[i].text = string.Empty;
                continue;
            }

            cell.color = item == hand ? _slotSelectedColor : _slotColorUsed;
            ApplyContent(cell, icon, preview, item);
            _quickNames[i].text = item.DisplayName;
            _quickCounts[i].text = slot.Count > 1 ? "x" + slot.Count : string.Empty;
        }
    }

    private void BuildGrid(RectTransform parent)
    {
        int capacity = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Capacity : Inventory.DefaultCapacity;
        int columns = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Columns : Inventory.DefaultColumns;
        int rows = Mathf.CeilToInt(capacity / (float)columns);

        var gridObject = new GameObject("Grid", typeof(RectTransform));
        gridObject.transform.SetParent(parent, false);

        _gridRoot = gridObject.GetComponent<RectTransform>();
        // Анкер по левому верхнему углу панели: раскладка идёт от края, а не от центра.
        _gridRoot.anchorMin = new Vector2(0f, 1f);
        _gridRoot.anchorMax = new Vector2(0f, 1f);
        _gridRoot.pivot = new Vector2(0f, 1f);

        float width = columns * _cellSize + (columns - 1) * _spacing;
        float height = rows * _cellSize + (rows - 1) * _spacing;
        _gridRoot.sizeDelta = new Vector2(width, height);
        _gridRoot.anchoredPosition = new Vector2(PanelPadding, -GridTop);
        _gridHeight = height;

        // Высота панели: сетка + место под стек карточек 1-3 и нижние кнопки.
        _panel.sizeDelta = new Vector2(width + PanelPadding * 2f, height + 804f);

        _cellImages = new Image[capacity];
        for (int i = 0; i < capacity; i++) CreateCell(i, columns);
    }

    // Рисуем по одной плашке на ячейку (базовая сетка). Блоки предметов подсвечиваются цветом
    // на занятых ячейках; размер блока виден и по иконке/превью, и по подсветке.
    private void CreateCell(int index, int columns)
    {
        int col = index % columns;
        int row = index / columns;

        var cellObject = new GameObject("Cell" + index, typeof(RectTransform), typeof(Image));
        cellObject.transform.SetParent(_gridRoot, false);

        RectTransform rect = cellObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(_cellSize, _cellSize);
        rect.anchoredPosition = new Vector2(col * (_cellSize + _spacing), -row * (_cellSize + _spacing));

        _cellImages[index] = cellObject.GetComponent<Image>();
        _cellImages[index].color = _slotColor;
        _cellImages[index].raycastTarget = false;
    }

    private void BuildDescription(RectTransform parent)
    {
        _descriptionText = CreateText("Description", parent);
        _descriptionText.fontSize = 20f;
        _descriptionText.alignment = TextAlignmentOptions.TopLeft;
        _descriptionText.enableWordWrapping = true;

        RectTransform rect = _descriptionText.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        // Описание — сразу под сеткой, на всю ширину панели.
        float gridBottom = _panel.sizeDelta.y - GridTop - _gridHeight;
        rect.offsetMin = new Vector2(PanelPadding, gridBottom - 92f);
        rect.offsetMax = new Vector2(-PanelPadding, gridBottom - 2f);
    }

    private void BuildUseButton(RectTransform parent)
    {
        var buttonObj = new GameObject("UseButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(PanelPadding, 16f);
        rect.sizeDelta = new Vector2(160f, 38f);

        var image = buttonObj.GetComponent<Image>();
        image.color = new Color(0.25f, 0.28f, 0.22f, 0.95f);

        _useButton = buttonObj.GetComponent<Button>();
        _useButton.targetGraphic = image;
        _useButton.onClick.AddListener(UseSelected);

        var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(buttonObj.transform, false);
        _useButtonText = textObj.GetComponent<TextMeshProUGUI>();
        _useButtonText.text = "Использовать";
        _useButtonText.color = _textColor;
        _useButtonText.fontSize = 18f;
        _useButtonText.alignment = TextAlignmentOptions.Center;
        _useButtonText.raycastTarget = false;

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        buttonObj.SetActive(false);
    }

    // «Назад (Esc)» внизу справа: закрывает инвентарь.
    private void BuildEscButton(RectTransform parent)
    {
        var buttonObj = new GameObject("EscButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-PanelPadding, 16f);
        rect.sizeDelta = new Vector2(160f, 38f);

        Image image = buttonObj.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = _slotColor;

        Button button = buttonObj.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => SetOpen(false));

        TMP_Text text = CreateText("Text", buttonObj.transform);
        text.text = "Назад (Esc)";
        text.fontSize = 18f;
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform, 0f);
    }


    private TMP_Text CreateText(string name, Transform parent)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.color = _textColor;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        return text;
    }

    // ---- 3D-превью ----

    // Возвращает RenderTexture с моделью предмета. Рендер выполняется один раз на предмет
    // (при первом показе), результат кэшируется — без рендера на каждый кадр.
    // На каждый предмет — своя RenderTexture: один общий буфер показывал бы последний предмет.
    private RenderTexture GetPreview(ItemData item)
    {
        if (item == null || item.Model == null) return null;
        if (_previewCache.TryGetValue(item, out RenderTexture cached) && cached != null) return cached;

        EnsurePreviewStudio();
        if (_previewCamera == null) return null;

        GameObject instance = Instantiate(item.Model, _previewRoot);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        FrameInstance(instance);

        var target = new RenderTexture(_previewSize, _previewSize, 16, RenderTextureFormat.ARGB32);
        target.name = "InventoryPreview_" + item.Id;

        RenderTexture previous = RenderTexture.active;
        _previewCamera.targetTexture = target;
        _previewCamera.Render();
        _previewCamera.targetTexture = null;
        RenderTexture.active = previous;

        // Модель больше не нужна: кадр уже отрендерен.
        Destroy(instance);

        _previewCache[item] = target;
        return target;
    }

    // Студия: камера и корень моделей далеко от сцены, чтобы ничего не задеть.
    private void EnsurePreviewStudio()
    {
        if (_previewCamera != null) return;

        var studuRoot = new GameObject("InventoryPreviewStudio");
        studuRoot.transform.SetParent(transform, false);
        studuRoot.transform.position = new Vector3(10000f, 10000f, 10000f);

        var root = new GameObject("PreviewRoot");
        root.transform.SetParent(studuRoot.transform, false);
        _previewRoot = root.transform;

        var camObject = new GameObject("PreviewCamera", typeof(Camera));
        camObject.transform.SetParent(studuRoot.transform, false);

        _previewCamera = camObject.GetComponent<Camera>();
        _previewCamera.clearFlags = CameraClearFlags.SolidColor;
        _previewCamera.backgroundColor = new Color(0.13f, 0.14f, 0.15f, 1f);
        _previewCamera.fieldOfView = 35f;
        _previewCamera.nearClipPlane = 0.01f;
        _previewCamera.farClipPlane = 100f;
        _previewCamera.enabled = false;

        // Свет, чтобы модели читались, даже если в сцене тёмно.
        var lightObject = new GameObject("PreviewLight", typeof(Light));
        lightObject.transform.SetParent(studuRoot.transform, false);
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightObject.transform.rotation = Quaternion.Euler(35f, 35f, 0f);
    }

    // Ставит камеру так, чтобы модель заняла кадр: считаем общие границы рендереров.
    private void FrameInstance(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        instance.transform.position -= bounds.center;

        float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
        float distance = radius / Mathf.Sin(_previewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        distance *= 1.25f;

        _previewCamera.transform.position = new Vector3(0f, radius * 0.35f, -distance);
        _previewCamera.transform.LookAt(Vector3.zero);
    }
}
