using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// Панель инвентаря. Создаётся целиком в рантайме, поэтому сцену и префабы править не нужно.
// Показывает сетку ячеек, предметы разного размера (блок 1x1 … 3x2), иконку или 3D-превью,
// количество и описание выбранного слота. Открывается по Tab, цифры 1-9 выбирают/применяют.
// Реагирует только на событие Inventory.Changed — по кадрам сетка не перерисовывается.
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Ввод")]
    [Tooltip("Клавиша открытия/закрытия. По умолчанию Tab: в ассете I занят экшеном Inspect.")]
    [SerializeField] private Key _toggleKey = Key.Tab;

    [SerializeField] private bool _blockPlayerWhileOpen = true;

    [Header("Раскладка")]
    [SerializeField] private float _cellSize = 96f;
    [SerializeField] private int _spacing = 8;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _panelColor = new Color(0.06f, 0.07f, 0.08f, 0.94f);
    [SerializeField] private Color _slotColor = new Color(0.13f, 0.14f, 0.15f, 1f);
    [SerializeField] private Color _slotColorUsed = new Color(0.19f, 0.20f, 0.21f, 1f);
    [SerializeField] private Color _slotSelectedColor = new Color(0.32f, 0.28f, 0.16f, 1f);
    [SerializeField] private Color _textColor = new Color(0.85f, 0.85f, 0.82f, 1f);

    [Header("3D-превью")]
    [SerializeField] private bool _use3DPreview = true;
    [SerializeField] private int _previewSize = 128;

    private static Sprite _solidSprite;

    private Inventory _inventory;
    private Canvas _canvas;
    private RectTransform _panel;
    private RectTransform _gridRoot;
    private Image[] _cellImages;
    private TMP_Text _descriptionText;
    private TMP_Text _titleText;
    private PlayerController _playerController;
    private ButtonControl[] _useKeys;
    private bool _isOpen;
    private int _selectedIndex = -1;

    // Превью и «студийная» камера: рендерим модель предмета в RenderTexture один раз на предмет
    // и переиспользуем. Камера стоит далеко от сцены, чтобы не задеть игровые объекты.
    private Camera _previewCamera;
    private Transform _previewRoot;
    private readonly Dictionary<ItemData, RenderTexture> _previewCache = new Dictionary<ItemData, RenderTexture>();

    public bool IsOpen => _isOpen;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[InventoryUI]").AddComponent<InventoryUI>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Сервис нужен уже при построении сетки: размеры берутся из него.
        InventoryService.EnsureExists();

        BuildCanvas();

        // Стартовое состояние — свёрнуто. Через SetOpen это сделать нельзя:
        // поле уже равно false, и метод вышел бы сразу.
        _canvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        InventoryService.EnsureExists();
        _inventory = InventoryService.Instance.Inventory;
        if (_inventory != null) _inventory.Changed += HandleInventoryChanged;
    }

    private void OnDisable()
    {
        if (_inventory != null) _inventory.Changed -= HandleInventoryChanged;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        // Если панель уничтожили открытой — вернём управление игроку.
        if (_playerController != null) _playerController.enabled = true;

        // Освобождаем созданные RenderTexture превью.
        foreach (var kv in _previewCache)
        {
            if (kv.Value != null) kv.Value.Release();
        }

        _previewCache.Clear();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        ButtonControl toggle = keyboard[_toggleKey];
        if (toggle != null && toggle.wasPressedThisFrame) SetOpen(!_isOpen);

        // Цифры читаются только при открытом инвентаре: 1-9 соответствуют ячейкам 0-8.
        if (!_isOpen) return;

        CacheUseKeys(keyboard);
        for (int i = 0; i < _useKeys.Length; i++)
        {
            if (_useKeys[i] == null || !_useKeys[i].wasPressedThisFrame) continue;

            // Первое нажатие выбирает слот и показывает описание, повторное — применяет.
            if (_selectedIndex != i) SelectSlot(i);
            else UseSelected();
            break;
        }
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

    public void SetOpen(bool open)
    {
        if (_isOpen == open) return;

        _isOpen = open;
        if (_canvas != null) _canvas.gameObject.SetActive(open);
        if (open)
        {
            SelectSlot(FindFirstUsedCell());
            Refresh();
        }

        SetPlayerBlocked(open && _blockPlayerWhileOpen);
    }

    private void HandleInventoryChanged()
    {
        if (_selectedIndex >= 0)
        {
            InventorySlot slot = _inventory.GetSlot(_selectedIndex);
            if (slot == null || slot.IsEmpty) _selectedIndex = FindFirstUsedCell();
        }

        if (_isOpen) Refresh();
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

            DrawItemBlock(i, slot);
        }

        // Всё, что выше курсора, в этом кадре не использовалось — прячем (предмет применён).
        for (int i = _contentCursor; i < _contentObjects.Count; i++)
        {
            GameObject go = _contentObjects[i];
            if (go != null && go.activeSelf) go.SetActive(false);
        }

        RefreshDescription();
    }

    // Переиспользуемый пул объектов содержимого: максимум столько, сколько слотов.
    private readonly List<GameObject> _contentObjects = new List<GameObject>();
    private int _contentCursor;

    // Рисует предмет одним блоком, растянутым на size.x на size.y ячеек, поверх сетки.
    private void DrawItemBlock(int index, InventorySlot slot)
    {
        int columns = _inventory.Columns;
        int col = index % columns;
        int row = index / columns;
        Vector2Int size = slot.CellSize;

        GameObject content = GetContentObject(_contentCursor++);
        content.SetActive(true);
        // Блок всегда поверх ячеек-фонов, иначе он рисуется под сеткой.
        content.transform.SetAsLastSibling();

        RectTransform block = content.GetComponent<RectTransform>();
        // Блок — на grid root, анкер по левому верхнему углу той же раскладки, что у ячеек.
        block.anchorMin = new Vector2(0f, 1f);
        block.anchorMax = new Vector2(0f, 1f);
        block.pivot = new Vector2(0f, 1f);

        float width = size.x * _cellSize + (size.x - 1) * _spacing;
        float height = size.y * _cellSize + (size.y - 1) * _spacing;
        block.sizeDelta = new Vector2(width, height);
        block.anchoredPosition = new Vector2(col * (_cellSize + _spacing), -row * (_cellSize + _spacing));

        bool selected = _selectedIndex >= 0
            && _selectedIndex < _inventory.Capacity
            && _inventory.GetSlot(_selectedIndex) == slot;
        Image background = block.GetComponent<Image>();
        background.color = selected ? _slotSelectedColor : _slotColorUsed;

        Image icon = block.Find("Icon").GetComponent<Image>();
        RawImage preview = block.Find("Preview").GetComponent<RawImage>();
        TMP_Text count = block.Find("Count").GetComponent<TMP_Text>();
        ApplyContent(background, icon, preview, slot.Item);
        count.text = slot.Count > 1 ? slot.Count.ToString() : string.Empty;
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
        block.GetComponent<Image>().raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(block.transform, false);
        Stretch(icon.GetComponent<RectTransform>(), 14f);
        icon.GetComponent<Image>().raycastTarget = false;

        var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(block.transform, false);
        Stretch(preview.GetComponent<RectTransform>(), 4f);
        preview.GetComponent<RawImage>().raycastTarget = false;

        TMP_Text count = CreateText("Count", block.transform);
        count.fontSize = 20f;
        count.fontStyle = FontStyles.Bold;
        count.alignment = TextAlignmentOptions.BottomRight;
        Stretch(count.rectTransform, 6f);

        block.SetActive(false);
        return block;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    // Выбирает, чем показать предмет: 3D-превью (модель) → спрайт-иконка → цветная плашка.
    private void ApplyContent(Image background, Image icon, RawImage preview, ItemData item)
    {
        if (item == null) return;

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

        preview.enabled = false;

        if (item.Icon != null)
        {
            icon.sprite = item.Icon;
            icon.color = Color.white;
            icon.enabled = true;
            return;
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

    private void RefreshDescription()
    {
        if (_descriptionText == null) return;

        InventorySlot slot = _selectedIndex >= 0 && _inventory != null ? _inventory.GetSlot(_selectedIndex) : null;
        if (slot == null || slot.IsEmpty)
        {
            _descriptionText.text = string.Empty;
            return;
        }

        ItemData item = slot.Item;
        string desc = string.IsNullOrEmpty(item.Description) ? "(без описания)" : item.Description;
        _descriptionText.text = $"<b>{item.DisplayName}</b>\n{desc}";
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
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildPanel(canvasObject.transform);
    }

    private void BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        _panel = panelRect;
        _panel.anchorMin = new Vector2(0.5f, 0.5f);
        _panel.anchorMax = new Vector2(0.5f, 0.5f);
        _panel.pivot = new Vector2(0.5f, 0.5f);

        panelObject.GetComponent<Image>().color = _panelColor;
        panelObject.GetComponent<Image>().raycastTarget = true;

        BuildHeader(panelRect);
        BuildGrid(panelRect);
        BuildDescription(panelRect);
        BuildFooter(panelRect);
    }

    private void BuildHeader(RectTransform parent)
    {
        _titleText = CreateText("Title", parent);
        _titleText.text = "INVENTORY";
        _titleText.fontSize = 34f;
        _titleText.alignment = TextAlignmentOptions.TopLeft;
        _titleText.fontStyle = FontStyles.Bold;

        RectTransform rect = _titleText.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -18f);
        rect.sizeDelta = new Vector2(400f, 44f);
    }

    private void BuildGrid(RectTransform parent)
    {
        int capacity = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Capacity : Inventory.DefaultCapacity;
        int columns = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Columns : Inventory.DefaultColumns;
        int rows = Mathf.CeilToInt(capacity / (float)columns);

        var gridObject = new GameObject("Grid", typeof(RectTransform));
        gridObject.transform.SetParent(parent, false);

        _gridRoot = gridObject.GetComponent<RectTransform>();
        _gridRoot.anchorMin = new Vector2(0.5f, 1f);
        _gridRoot.anchorMax = new Vector2(0.5f, 1f);
        _gridRoot.pivot = new Vector2(0.5f, 1f);

        float width = columns * _cellSize + (columns - 1) * _spacing;
        float height = rows * _cellSize + (rows - 1) * _spacing;
        _gridRoot.sizeDelta = new Vector2(width, height);
        _gridRoot.anchoredPosition = new Vector2(0f, -70f);

        _panel.sizeDelta = new Vector2(width + 48f, height + 220f);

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
        rect.offsetMin = new Vector2(24f, 56f);
        rect.offsetMax = new Vector2(-24f, 56f + 96f);
    }

    private void BuildFooter(RectTransform parent)
    {
        TMP_Text hint = CreateText("Hint", parent);
        hint.text = "TAB - close     1-9 - select / use";
        hint.fontSize = 18f;
        hint.alignment = TextAlignmentOptions.BottomLeft;

        RectTransform rect = hint.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(24f, 18f);
        rect.sizeDelta = new Vector2(480f, 28f);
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
