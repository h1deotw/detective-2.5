using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// Панель инвентаря. Создаётся целиком в рантайме, поэтому сцену и префабы править не нужно.
// Показывает сетку слотов, иконки и количество, открывается по клавише Tab, клик по слоту
// применяет предмет (лечение). Реагирует только на событие Inventory.Changed — поштучно
// слой не перерисовывается.
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Ввод")]
    [Tooltip("Клавиша открытия/закрытия. По умолчанию Tab: в ассете I занят экшеном Inspect.")]
    [SerializeField] private Key _toggleKey = Key.Tab;

    [SerializeField] private bool _blockPlayerWhileOpen = true;

    [Header("Раскладка")]
    [SerializeField, Range(1, 8)] private int _columns = 3;
    [SerializeField] private float _slotSize = 96f;
    [SerializeField] private int _spacing = 8;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _panelColor = new Color(0.06f, 0.07f, 0.08f, 0.94f);
    [SerializeField] private Color _slotColor = new Color(0.13f, 0.14f, 0.15f, 1f);
    [SerializeField] private Color _slotColorUsed = new Color(0.19f, 0.20f, 0.21f, 1f);
    [SerializeField] private Color _textColor = new Color(0.85f, 0.85f, 0.82f, 1f);

    private static Sprite _solidSprite;

    private Inventory _inventory;
    private Canvas _canvas;
    private RectTransform _panel;
    private GridLayoutGroup _grid;
    private Image[] _slotImages;
    private Image[] _iconImages;
    private TMP_Text[] _countTexts;
    private PlayerController _playerController;
    private ButtonControl[] _useKeys;
    private bool _isOpen;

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

        // Сервис нужен уже при построении сетки: количество слотов берётся из него.
        InventoryService.EnsureExists();

        BuildCanvas();

        // Стартовое состояние — свёрнуто. Через SetOpen это сделать нельзя:
        // поле уже равно false, и метод вышел бы сразу.
        _canvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        // Порядок загрузки не гарантирован, поэтому сервис создаём принудительно.
        InventoryService.EnsureExists();
        _inventory = InventoryService.Instance.Inventory;
        if (_inventory != null) _inventory.Changed += Refresh;
    }

    private void OnDisable()
    {
        if (_inventory != null) _inventory.Changed -= Refresh;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        ButtonControl toggle = keyboard[_toggleKey];
        if (toggle != null && toggle.wasPressedThisFrame) SetOpen(!_isOpen);

        // Цифры читаются только при открытом инвентаре: 1-9 соответствуют слотам 0-8.
        if (!_isOpen) return;

        CacheUseKeys(keyboard);
        for (int i = 0; i < _useKeys.Length; i++)
        {
            if (_useKeys[i] == null || !_useKeys[i].wasPressedThisFrame) continue;
            if (InventoryService.Instance != null) InventoryService.Instance.UseSlot(i);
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
        if (open) Refresh();

        SetPlayerBlocked(open && _blockPlayerWhileOpen);
    }

    // Перерисовка целиком: слотов мало (по умолчанию 9), событие редкое.
    // Мышиных кликов нет — предмет применяется цифрами 1-9, слот только показывает.
    public void Refresh()
    {
        if (_inventory == null || _slotImages == null) return;

        int count = Mathf.Min(_slotImages.Length, _inventory.Capacity);
        for (int i = 0; i < _slotImages.Length; i++)
        {
            InventorySlot slot = _inventory.GetSlot(i);
            bool hasItem = i < count && slot != null && !slot.IsEmpty;

            _slotImages[i].color = hasItem ? _slotColorUsed : _slotColor;

            if (_iconImages[i] != null)
            {
                _iconImages[i].enabled = hasItem;
                if (hasItem) ApplyIcon(_iconImages[i], slot.Item);
            }

            if (_countTexts[i] != null)
            {
                _countTexts[i].text = hasItem && slot.Count > 1 ? slot.Count.ToString() : string.Empty;
            }
        }
    }

    private void ApplyIcon(Image image, ItemData item)
    {
        if (item == null) return;

        if (item.Icon != null)
        {
            image.sprite = item.Icon;
            image.color = Color.white;
            return;
        }

        // Иконки-ассеты не заводим: показываем цветной квадрат по типу предмета.
        image.sprite = GetSolidSprite();
        image.color = GetTypeColor(item.Type);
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
        // Размер панели считается после создания грида, здесь только минимум.
        _panel.sizeDelta = new Vector2(560f, 460f);

        panelObject.GetComponent<Image>().color = _panelColor;
        panelObject.GetComponent<Image>().raycastTarget = true;

        BuildHeader(panelRect);
        BuildGrid(panelRect);
        BuildFooter(panelRect);
    }

    private void BuildHeader(RectTransform parent)
    {
        TMP_Text title = CreateText("Title", parent);
        title.text = "INVENTORY";
        title.fontSize = 34f;
        title.alignment = TextAlignmentOptions.TopLeft;
        title.fontStyle = FontStyles.Bold;

        RectTransform rect = title.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -18f);
        rect.sizeDelta = new Vector2(400f, 44f);
    }

    private void BuildGrid(RectTransform parent)
    {
        int capacity = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Capacity : Inventory.DefaultCapacity;
        int columns = Mathf.Max(1, _columns);
        int rows = Mathf.CeilToInt(capacity / (float)columns);

        var gridObject = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridObject.transform.SetParent(parent, false);

        RectTransform gridRect = gridObject.GetComponent<RectTransform>();
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.anchoredPosition = Vector2.zero;

        _grid = gridObject.GetComponent<GridLayoutGroup>();
        _grid.cellSize = new Vector2(_slotSize, _slotSize);
        _grid.spacing = new Vector2(_spacing, _spacing);
        _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        _grid.constraintCount = columns;

        float width = columns * _slotSize + (columns - 1) * _spacing;
        float height = rows * _slotSize + (rows - 1) * _spacing;
        gridRect.sizeDelta = new Vector2(width, height);

        // Панель по размеру сетки + заголовок + подвал.
        _panel.sizeDelta = new Vector2(width + 48f, height + 148f);

        _slotImages = new Image[capacity];
        _iconImages = new Image[capacity];
        _countTexts = new TMP_Text[capacity];

        for (int i = 0; i < capacity; i++) CreateSlot(gridRect, i);
    }

    private void CreateSlot(RectTransform parent, int index)
    {
        // Button не добавляется: клика мышью не применяет предмет (решение пользователя).
        var slotObject = new GameObject("Slot" + index, typeof(RectTransform), typeof(Image));
        slotObject.transform.SetParent(parent, false);

        _slotImages[index] = slotObject.GetComponent<Image>();
        _slotImages[index].color = _slotColor;
        _slotImages[index].raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(slotObject.transform, false);

        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = new Vector2(10f, 10f);
        iconRect.offsetMax = new Vector2(-10f, -10f);

        _iconImages[index] = iconObject.GetComponent<Image>();
        _iconImages[index].raycastTarget = false;
        _iconImages[index].enabled = false;

        TMP_Text count = CreateText("Count", slotObject.transform);
        count.fontSize = 20f;
        count.fontStyle = FontStyles.Bold;
        count.alignment = TextAlignmentOptions.BottomRight;

        RectTransform countRect = count.rectTransform;
        countRect.anchorMin = Vector2.zero;
        countRect.anchorMax = Vector2.one;
        countRect.offsetMin = new Vector2(4f, 2f);
        countRect.offsetMax = new Vector2(-6f, -4f);

        _countTexts[index] = count;
    }

    private void BuildFooter(RectTransform parent)
    {
        TMP_Text hint = CreateText("Hint", parent);
        hint.text = "TAB - close     1-9 - use item";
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
}