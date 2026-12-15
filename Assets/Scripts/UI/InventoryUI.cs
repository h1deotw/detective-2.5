using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Панель инвентаря. Создаётся целиком в рантайме, поэтому сцену и префабы править не нужно.
// Показывает сетку ячеек, предметы разного размера (блок 1x1 … 3x2), иконку или 3D-превью,
// количество и описание выбранного слота. Открывается по Tab, цифры 1-3 применяют быстрые слоты.
// Реагирует только на событие Inventory.Changed — по кадрам сетка не перерисовывается.
// Drag&drop: зажать ЛКМ на предмете, перетащить на свободную ячейку/другой предмет для свапа.
public partial class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Ввод")]
    [Tooltip("Клавиша открытия/закрытия. По умолчанию Tab: в ассете I занят экшеном Inspect.")]
    [SerializeField] private Key _toggleKey = Key.Tab;

    [SerializeField] private bool _blockPlayerWhileOpen = true;

    [Header("Раскладка")]
    [SerializeField] private float _cellSize = 69f;
    [SerializeField] private float _spacing = 0f;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _panelColor = new Color(0.06f, 0.07f, 0.08f, 0.94f);
    // Палитра сетки: заливка чуть светлее затемнения, линии — заметно светлее,
    // чтобы сетка читалась без «светящихся» плашек (согласовано с рефом).
    [SerializeField] private Color _slotColor = new Color32(0x0C, 0x0C, 0x0C, 0xFF);
    [SerializeField] private Color _slotColorUsed = new Color32(0x0A, 0x0A, 0x0A, 0xFF);
    [SerializeField] private Color _slotSelectedColor = new Color32(0x26, 0x26, 0x26, 0xFF);
    // Мягкая заливка ячейки под курсором: описание внизу следует за мышью.
    [SerializeField] private Color _slotHoverColor = new Color32(0x1C, 0x1C, 0x1C, 0xFF);
    // Рамка выделения выбранного кликом слота.
    [SerializeField] private Color _slotFrameColor = new Color32(0xBD, 0xBD, 0xBD, 0xFF);
    [SerializeField] private float _frameThickness = 1f;
    [SerializeField] private Color _textColor = new Color(0.85f, 0.85f, 0.82f, 1f);

    [Header("Содержимое слотов")]
    // Мастер-переключатель: true — иконки/превью у всех предметов.
    [SerializeField] private bool _showItemIcons = true;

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
    // Название предмета над линией-разделителем; описание — под ней.
    private TMP_Text _itemNameText;
    private TMP_Text _titleText;
    private Button _useButton;
    private TMP_Text _useButtonText;
    // Контекстное меню предмета (ПКМ по ячейке), создаётся лениво на канвасе инвентаря.
    private InventoryContextMenu _contextMenu;

    private PlayerController _playerController;
    private ButtonControl[] _useKeys;
    private bool _isOpen;
    private int _selectedIndex = -1;

    // Ячейка под курсором: описание внизу показывает её предмет, пока курсор над сеткой.
    private int _hoverIndex = -1;

    // Позиция курсора на момент закрытия: возвращаем её при следующем открытии, чтобы мышь не прыгала.
    private Vector2 _savedCursorPos = new Vector2(-1f, -1f);

    // Drag & drop
    private bool _isDragging;
    // Нажатие стало перетаскиванием только после сдвига мыши — короткий клик остаётся кликом.
    private bool _pressPending;
    private Vector2 _pressPos;
    private const float DragThreshold = 8f;
    private int _dragSourceIndex = -1;
    private GameObject _dragGhost;
    private Image _dragGhostIcon;
    private RawImage _dragGhostPreview;
    private int _dragSourceCellX;
    private int _dragSourceCellY;
    private int _dragSourceW;
    private int _dragSourceH;
    private Color _prevCursorColor = Color.white;
    private CursorLockMode _prevCursorLock;
    private bool _cursorWasLocked;

    // Подсветка области
    private GameObject _highlightRoot;
    private Image[] _highlightCells;
    private bool _highlightValid;

    // Рамка клавиатурного курсора: двигается стрелками по пустым и занятым ячейкам.
    private GameObject _keyboardFrame;
    private int _frameX;
    private int _frameY;
    private bool _keyboardMode;

    // «Липкое» перетаскивание: взяли Enter/Space, положили повторным нажатием под рамкой.
    private bool _stickyDrag;
    private bool _dragRotated;

    // «Экипировано»: три компактные строки в столбик под заголовком.
    private GameObject _quickRoot;
    private Image[] _quickCellImages;
    private Image[] _quickIcons;
    private RawImage[] _quickPreviews;
    private TMP_Text[] _quickCounts;
    private TMP_Text[] _quickNames;
    private RectTransform[] _quickRects;

    // Высота сетки: пишется при сборке, чтобы навигация знала нижнюю границу.
    private float _gridHeight;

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
        BuildHud();

        // Стартовое состояние — свёрнуто. Через SetOpen это сделать нельзя:
        // поле уже равно false, и метод вышел бы сразу.
        _canvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        InventoryService.EnsureExists();
        _inventory = InventoryService.Instance.Inventory;
        if (_inventory != null) _inventory.Changed += HandleInventoryChanged;
        if (InventoryService.Instance != null) InventoryService.Instance.HandChanged += HandleHandChanged;
        ItemIconFactory.IconReady += HandleIconReady;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        BindPlayerHealth();
        RefreshHealthTicket();
        RefreshHud();
    }

    private void OnDisable()
    {
        if (_inventory != null) _inventory.Changed -= HandleInventoryChanged;
        if (InventoryService.Instance != null) InventoryService.Instance.HandChanged -= HandleHandChanged;
        ItemIconFactory.IconReady -= HandleIconReady;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindPlayerHealth();
    }

    // Фабрика досчитала иконку в фоне: обновляем HUD, а открытый инвентарь — целиком,
    // иначе ячейка осталась бы с временной плашкой до следующей перерисовки.
    private void HandleIconReady(string iconId)
    {
        RefreshGearIcon();
        RefreshHud();
        if (_canvas != null && _canvas.gameObject.activeSelf) Refresh();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_playerController != null) _playerController.enabled = true;
        if (_isOpen) UiInputLock.Release();
        LockCursorBack();

        foreach (var kv in _previewCache)
        {
            if (kv.Value != null) kv.Value.Release();
        }

        _previewCache.Clear();
        if (_dragGhost != null) Destroy(_dragGhost);
        if (_highlightRoot != null) Destroy(_highlightRoot);
    }
}
