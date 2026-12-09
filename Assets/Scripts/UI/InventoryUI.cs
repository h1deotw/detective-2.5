using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// РџР°РЅРµР»СЊ РёРЅРІРµРЅС‚Р°СЂСЏ. РЎРѕР·РґР°С‘С‚СЃСЏ С†РµР»РёРєРѕРј РІ СЂР°РЅС‚Р°Р№РјРµ, РїРѕСЌС‚РѕРјСѓ СЃС†РµРЅСѓ Рё РїСЂРµС„Р°Р±С‹ РїСЂР°РІРёС‚СЊ РЅРµ РЅСѓР¶РЅРѕ.
// РџРѕРєР°Р·С‹РІР°РµС‚ СЃРµС‚РєСѓ СЏС‡РµРµРє, РїСЂРµРґРјРµС‚С‹ СЂР°Р·РЅРѕРіРѕ СЂР°Р·РјРµСЂР° (Р±Р»РѕРє 1x1 вЂ¦ 3x2), РёРєРѕРЅРєСѓ РёР»Рё 3D-РїСЂРµРІСЊСЋ,
// РєРѕР»РёС‡РµСЃС‚РІРѕ Рё РѕРїРёСЃР°РЅРёРµ РІС‹Р±СЂР°РЅРЅРѕРіРѕ СЃР»РѕС‚Р°. РћС‚РєСЂС‹РІР°РµС‚СЃСЏ РїРѕ Tab, С†РёС„СЂС‹ 1-9 РІС‹Р±РёСЂР°СЋС‚/РїСЂРёРјРµРЅСЏСЋС‚.
// Р РµР°РіРёСЂСѓРµС‚ С‚РѕР»СЊРєРѕ РЅР° СЃРѕР±С‹С‚РёРµ Inventory.Changed вЂ” РїРѕ РєР°РґСЂР°Рј СЃРµС‚РєР° РЅРµ РїРµСЂРµСЂРёСЃРѕРІС‹РІР°РµС‚СЃСЏ.
// Drag&drop: Р·Р°Р¶Р°С‚СЊ Р›РљРњ РЅР° РїСЂРµРґРјРµС‚Рµ, РїРµСЂРµС‚Р°С‰РёС‚СЊ РЅР° СЃРІРѕР±РѕРґРЅСѓСЋ СЏС‡РµР№РєСѓ/РґСЂСѓРіРѕР№ РїСЂРµРґРјРµС‚ РґР»СЏ СЃРІР°РїР°.
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Р’РІРѕРґ")]
    [Tooltip("РљР»Р°РІРёС€Р° РѕС‚РєСЂС‹С‚РёСЏ/Р·Р°РєСЂС‹С‚РёСЏ. РџРѕ СѓРјРѕР»С‡Р°РЅРёСЋ Tab: РІ Р°СЃСЃРµС‚Рµ I Р·Р°РЅСЏС‚ СЌРєС€РµРЅРѕРј Inspect.")]
    [SerializeField] private Key _toggleKey = Key.Tab;

    [SerializeField] private bool _blockPlayerWhileOpen = true;

    [Header("Р Р°СЃРєР»Р°РґРєР°")]
    [SerializeField] private float _cellSize = 96f;
    [SerializeField] private int _spacing = 8;

    [Header("Р¦РІРµС‚Р° (РЅСѓР°СЂ-СЂРѕС‚РѕСЃРєРѕРї)")]
    [SerializeField] private Color _panelColor = new Color(0.06f, 0.07f, 0.08f, 0.94f);
    [SerializeField] private Color _slotColor = new Color(0.13f, 0.14f, 0.15f, 1f);
    [SerializeField] private Color _slotColorUsed = new Color(0.19f, 0.20f, 0.21f, 1f);
    [SerializeField] private Color _slotSelectedColor = new Color(0.32f, 0.28f, 0.16f, 1f);
    // Рамка выделения выбранного кликом слота.
    [SerializeField] private Color _slotFrameColor = new Color(1f, 0.82f, 0.35f, 1f);
    [SerializeField] private float _frameThickness = 4f;
    [SerializeField] private Color _textColor = new Color(0.85f, 0.85f, 0.82f, 1f);

    [Header("3D-РїСЂРµРІСЊСЋ")]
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
    private Button _useButton;
    private TMP_Text _useButtonText;

    // Панель «в руках» справа от инвентаря.
    private Image _handCellImage;
    private GameObject _handBlock;
    private Image _handBlockBackground;
    private Image _handBlockIcon;
    private RawImage _handBlockPreview;
    private TMP_Text _handEmptyText;
    private PlayerController _playerController;
    private ButtonControl[] _useKeys;
    private bool _isOpen;
    private int _selectedIndex = -1;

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

    // РџРѕРґСЃРІРµС‚РєР° РѕР±Р»Р°СЃС‚Рё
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

    // Быстрые слоты 1-6 слева от сетки.
    private GameObject _quickRoot;
    private Image[] _quickCellImages;
    private Image[] _quickIcons;
    private RawImage[] _quickPreviews;
    private TMP_Text[] _quickCounts;

    private const float QuickCellSize = 60f;
    private const float QuickGap = 8f;
    private const float PanelPadding = 24f;
    private const float GridTop = 70f;

    private float _gridHeight;

    // РџСЂРµРІСЊСЋ Рё В«СЃС‚СѓРґРёР№РЅР°СЏВ» РєР°РјРµСЂР°: СЂРµРЅРґРµСЂРёРј РјРѕРґРµР»СЊ РїСЂРµРґРјРµС‚Р° РІ RenderTexture РѕРґРёРЅ СЂР°Р· РЅР° РїСЂРµРґРјРµС‚
    // Рё РїРµСЂРµРёСЃРїРѕР»СЊР·СѓРµРј. РљР°РјРµСЂР° СЃС‚РѕРёС‚ РґР°Р»РµРєРѕ РѕС‚ СЃС†РµРЅС‹, С‡С‚РѕР±С‹ РЅРµ Р·Р°РґРµС‚СЊ РёРіСЂРѕРІС‹Рµ РѕР±СЉРµРєС‚С‹.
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

        // РЎРµСЂРІРёСЃ РЅСѓР¶РµРЅ СѓР¶Рµ РїСЂРё РїРѕСЃС‚СЂРѕРµРЅРёРё СЃРµС‚РєРё: СЂР°Р·РјРµСЂС‹ Р±РµСЂСѓС‚СЃСЏ РёР· РЅРµРіРѕ.
        InventoryService.EnsureExists();

        BuildCanvas();

        // РЎС‚Р°СЂС‚РѕРІРѕРµ СЃРѕСЃС‚РѕСЏРЅРёРµ вЂ” СЃРІС‘СЂРЅСѓС‚Рѕ. Р§РµСЂРµР· SetOpen СЌС‚Рѕ СЃРґРµР»Р°С‚СЊ РЅРµР»СЊР·СЏ:
        // РїРѕР»Рµ СѓР¶Рµ СЂР°РІРЅРѕ false, Рё РјРµС‚РѕРґ РІС‹С€РµР» Р±С‹ СЃСЂР°Р·Сѓ.
        _canvas.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        InventoryService.EnsureExists();
        _inventory = InventoryService.Instance.Inventory;
        if (_inventory != null) _inventory.Changed += HandleInventoryChanged;
        if (InventoryService.Instance != null) InventoryService.Instance.HandChanged += HandleHandChanged;
    }

    private void OnDisable()
    {
        if (_inventory != null) _inventory.Changed -= HandleInventoryChanged;
        if (InventoryService.Instance != null) InventoryService.Instance.HandChanged -= HandleHandChanged;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_playerController != null) _playerController.enabled = true;
        LockCursorBack();

        foreach (var kv in _previewCache)
        {
            if (kv.Value != null) kv.Value.Release();
        }

        _previewCache.Clear();
        if (_dragGhost != null) Destroy(_dragGhost);
        if (_highlightRoot != null) Destroy(_highlightRoot);
    }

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
        Stretch(icon.GetComponent<RectTransform>(), 10f);
        icon.GetComponent<Image>().raycastTarget = false;
        _dragGhostIcon = icon.GetComponent<Image>();

        var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(_dragGhost.transform, false);
        Stretch(preview.GetComponent<RectTransform>(), 4f);
        preview.GetComponent<RawImage>().raycastTarget = false;
        _dragGhostPreview = preview.GetComponent<RawImage>();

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
        // Валидность считает модель: свободная область или обмен с одним предметом.
        bool valid = _inventory.CanMoveTo(_dragSourceIndex, tx, ty, _dragRotated);
        Vector2Int size = DragSize();
        ShowHighlight(tx, ty, size.x, size.y, valid);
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

        int cols = _inventory.Columns;
        int rows = _inventory.Rows;
        float stepX = _cellSize + _spacing;
        float stepY = _cellSize + _spacing;
        int cx = Mathf.FloorToInt(x / stepX);
        int cy = Mathf.FloorToInt(y / stepY);
        // Зазор между ячейками не считается попаданием.
        if (x - cx * stepX > _cellSize || y - cy * stepY > _cellSize) return -1;
        if (cx < 0 || cy < 0 || cx >= cols || cy >= rows) return -1;
        return cy * cols + cx;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        ButtonControl toggle = keyboard[_toggleKey];
        if (toggle != null && toggle.wasPressedThisFrame) SetOpen(!_isOpen);

        if (!_isOpen) return;

        HandleKeyboardInput(keyboard);

        // «Липкое» перетаскивание и клавиатурный режим управляются только клавишами.
        if (_stickyDrag) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 mousePos = mouse.position.ReadValue();

        // ЛКМ: клик выделяет предмет, движение с зажатой кнопкой — перетаскивание.
        if (mouse.leftButton.wasPressedThisFrame && !_isDragging)
        {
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

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) ConfirmFrame();
    }

    private void MoveFrame(int dx, int dy)
    {
        if (_inventory == null) return;

        int columns = _inventory.Columns;
        int rows = _inventory.Rows;
        int nx = Mathf.Clamp(_frameX + dx, 0, columns - 1);
        int ny = Mathf.Clamp(_frameY + dy, 0, rows - 1);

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
        InventorySlot slot = _inventory.GetSlot(_frameY * columns + _frameX);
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

        int cell = _frameY * _inventory.Columns + _frameX;
        if (!TryStartDrag(cell)) return;

        _stickyDrag = true;
        PositionGhostAtFrame();
        UpdateFrameHighlight();
    }

    // Кладёт «липкий» предмет под рамку с учётом поворота.
    private void DropSticky()
    {
        int columns = _inventory.Columns;
        bool moved = _inventory.TryMove(_dragSourceIndex, _frameX, _frameY, _dragRotated);
        int target = _frameY * columns + _frameX;

        CancelDrag();
        if (moved) SelectSlot(GetOriginCell(target));
        Refresh();
    }

    // Призрак «липкого» перетаскивания стоит по центру ячейки под рамкой.
    private void PositionGhostAtFrame()
    {
        if (_dragGhost == null || _gridRoot == null || _canvas == null) return;

        Rect rect = _gridRoot.rect;
        Vector2Int size = DragSize();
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
        bool valid = _inventory.CanMoveTo(_dragSourceIndex, _frameX, _frameY, _dragRotated);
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
            cell = _frameY * _inventory.Columns + _frameX;
        }
        else
        {
            Mouse mouse = Mouse.current;
            cell = mouse != null ? GetCellUnderMouse(mouse.position.ReadValue()) : -1;
        }

        if (cell < 0) return;

        InventorySlot slot = _inventory.GetSlot(cell);
        if (slot == null || slot.IsEmpty) return;

        // TryRotate сам вызывает Changed и сбрасывает выделение — возвращаем его по факту.
        if (!_inventory.TryRotate(cell)) return;

        if (_keyboardMode)
        {
            _frameX = slot.Cell.x;
            _frameY = slot.Cell.y;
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

    // РљР»Р°РІРёС€Рё С†РёС„СЂ РєСЌС€РёСЂСѓСЋС‚СЃСЏ РѕРґРёРЅ СЂР°Р·: РёСЃРєР°С‚СЊ РёС… РїРѕ РёРјРµРЅР°Рј РєР°Р¶РґС‹Р№ РєР°РґСЂ РЅРµР»СЊР·СЏ.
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
            // При открытии ничего не выделено: описание и кнопка появятся только после клика по предмету.
            _selectedIndex = -1;
            _keyboardMode = false;
            HideKeyboardFrame();
            Refresh();
            // Р Р°Р·Р±Р»РѕРєРёСЂРѕРІР°С‚СЊ РєСѓСЂСЃРѕСЂ РїСЂРё РѕС‚РєСЂС‹С‚РёРё РёРЅРІРµРЅС‚Р°СЂР°
            UnlockCursor();
            RestoreCursorPosition();
        }
        else
        {
            CancelDrag();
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
        _prevCursorColor = Cursor.visible ? Color.white : Color.white; // РЅРµ С‚СЂРѕРіР°РµРј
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

        if (_isOpen) Refresh();
    }

    // Оружие сменилось в руках — обновляем только правую панель.
    private void HandleHandChanged()
    {
        RefreshHand();
    }

    // РџРѕР»РЅР°СЏ РїРµСЂРµСЂРёСЃРѕРІРєР°: СЃРѕР±С‹С‚РёРµ СЂРµРґРєРѕРµ (РїРѕРґР±РѕСЂ/РїСЂРёРјРµРЅРµРЅРёРµ), СЃР»РѕС‚РѕРІ РјР°Р»Рѕ.
    // Р¤РѕРЅ СЂРёСЃСѓРµРј РїРѕ СЏС‡РµР№РєР°Рј, Р° СЃРѕРґРµСЂР¶РёРјРѕРµ РїСЂРµРґРјРµС‚Р° вЂ” РѕРґРЅРёРј Р±Р»РѕРєРѕРј РЅР° РІСЃС‘ СЂР°Р·РјРµС‰РµРЅРёРµ w x h.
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

        // РЎРѕРґРµСЂР¶РёРјРѕРµ СЂРёСЃСѓРµС‚СЃСЏ С‚РѕР»СЊРєРѕ СЃ В«СЏРєРѕСЂРЅРѕР№В» СЏС‡РµР№РєРё Р±Р»РѕРєР° вЂ” С‚РѕР№, С‡С‚Рѕ СЃРѕРІРїР°РґР°РµС‚ СЃ Cell.
        // РўР°Рє РѕРґРёРЅ Р±Р»РѕРє 2x1 СЂРёСЃСѓРµС‚СЃСЏ РѕРґРЅРѕР№ РїР»Р°С€РєРѕР№/РёРєРѕРЅРєРѕР№ РЅР° РґРІРµ СЏС‡РµР№РєРё, Р° РЅРµ РґРІСѓРјСЏ.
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

        // Р’СЃС‘, С‡С‚Рѕ РІС‹С€Рµ РєСѓСЂСЃРѕСЂР°, РІ СЌС‚РѕРј РєР°РґСЂРµ РЅРµ РёСЃРїРѕР»СЊР·РѕРІР°Р»РѕСЃСЊ вЂ” РїСЂСЏС‡РµРј (РїСЂРµРґРјРµС‚ РїСЂРёРјРµРЅС‘РЅ).
        for (int i = _contentCursor; i < _contentObjects.Count; i++)
        {
            GameObject go = _contentObjects[i];
            if (go != null && go.activeSelf) go.SetActive(false);
        }

        RefreshQuickSlots();
        RefreshHand();
        RefreshDescription();

        // Оверлеи поднимаем последними: блоки предметов сами вызывают SetAsLastSibling.
        if (_keyboardMode) ShowKeyboardFrame();
        else if (_isDragging && _highlightRoot != null) _highlightRoot.transform.SetAsLastSibling();
    }

    // РџРµСЂРµРёСЃРїРѕР»СЊР·СѓРµРјС‹Р№ РїСѓР» РѕР±СЉРµРєС‚РѕРІ СЃРѕРґРµСЂР¶РёРјРѕРіРѕ: РјР°РєСЃРёРјСѓРј СЃС‚РѕР»СЊРєРѕ, СЃРєРѕР»СЊРєРѕ СЃР»РѕС‚РѕРІ.
    private readonly List<GameObject> _contentObjects = new List<GameObject>();
    private int _contentCursor;

    // Р РёСЃСѓРµС‚ РїСЂРµРґРјРµС‚ РѕРґРЅРёРј Р±Р»РѕРєРѕРј, СЂР°СЃС‚СЏРЅСѓС‚С‹Рј РЅР° size.x РЅР° size.y СЏС‡РµРµРє, РїРѕРІРµСЂС… СЃРµС‚РєРё.
    private void DrawItemBlock(int index, InventorySlot slot)
    {
        int columns = _inventory.Columns;
        int col = index % columns;
        int row = index / columns;
        Vector2Int size = slot.CellSize;

        GameObject content = GetContentObject(_contentCursor++);
        content.SetActive(true);
        // Р‘Р»РѕРє РІСЃРµРіРґР° РїРѕРІРµСЂС… СЏС‡РµРµРє-С„РѕРЅРѕРІ, РёРЅР°С‡Рµ РѕРЅ СЂРёСЃСѓРµС‚СЃСЏ РїРѕРґ СЃРµС‚РєРѕР№.
        content.transform.SetAsLastSibling();

        RectTransform block = content.GetComponent<RectTransform>();
        // Р‘Р»РѕРє вЂ” РЅР° grid root, Р°РЅРєРµСЂ РїРѕ Р»РµРІРѕРјСѓ РІРµСЂС…РЅРµРјСѓ СѓРіР»Сѓ С‚РѕР№ Р¶Рµ СЂР°СЃРєР»Р°РґРєРё, С‡С‚Рѕ Сѓ СЏС‡РµРµРє.
        block.anchorMin = new Vector2(0f, 1f);
        block.anchorMax = new Vector2(0f, 1f);
        block.pivot = new Vector2(0f, 1f);

        float width = size.x * _cellSize + (size.x - 1) * _spacing;
        float height = size.y * _cellSize + (size.y - 1) * _spacing;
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

        // Тинт ставим после ApplyContent: он перекрашивает фон у 3D-превью.
        background.color = selected ? _slotSelectedColor : _slotColorUsed;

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

        // Рамка создаётся последней, чтобы рисоваться поверх иконки.
        CreateSelectionFrame(block.transform);

        block.SetActive(false);
        return block;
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

    // Р’С‹Р±РёСЂР°РµС‚, С‡РµРј РїРѕРєР°Р·Р°С‚СЊ РїСЂРµРґРјРµС‚: 3D-РїСЂРµРІСЊСЋ (РјРѕРґРµР»СЊ) в†’ СЃРїСЂР°Р№С‚-РёРєРѕРЅРєР° в†’ С†РІРµС‚РЅР°СЏ РїР»Р°С€РєР°.
    private void ApplyContent(Image background, Image icon, RawImage preview, ItemData item)
    {
        if (item == null) return;

        preview.enabled = false;

        Sprite customIcon = ItemIconFactory.Get(item.Id);
        if (customIcon != null)
        {
            icon.sprite = customIcon;
            icon.color = Color.white;
            icon.enabled = true;
            return;
        }

        if (item.Icon != null)
        {
            icon.sprite = item.Icon;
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

    private void RefreshDescription()
    {
        if (_descriptionText == null) return;

        InventorySlot slot = _selectedIndex >= 0 && _inventory != null ? _inventory.GetSlot(_selectedIndex) : null;
        if (slot == null || slot.IsEmpty)
        {
            _descriptionText.text = string.Empty;
            if (_useButton != null) _useButton.gameObject.SetActive(false);
            return;
        }

        ItemData item = slot.Item;
        string desc = string.IsNullOrEmpty(item.Description) ? "(Р±РµР· РѕРїРёСЃР°РЅРёСЏ)" : item.Description;
        _descriptionText.text = $"<b>{item.DisplayName}</b>\n{desc}";

        if (_useButton != null)
        {
            bool canUse = item != null && item.IsUsable;
            _useButton.gameObject.SetActive(canUse);
        }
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

        // РџРѕРёСЃРє РёРіСЂРѕРєР° РѕРґРёРЅ СЂР°Р·, РґР°Р»СЊС€Рµ СЃСЃС‹Р»РєР° РєСЌС€РёСЂСѓРµС‚СЃСЏ.
        if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
        if (_playerController == null) return;

        // РџРµСЂРµРґ РѕС‚РєР»СЋС‡РµРЅРёРµРј РєРѕРЅС‚СЂРѕР»Р»РµСЂР° РіР°СЃРёРј СЃРєРѕСЂРѕСЃС‚СЊ Р°РЅРёРјР°С†РёРё: РёРЅР°С‡Рµ РїРµСЂСЃРѕРЅР°Р¶
        // В«Р·Р°РІРёСЃР°РµС‚В» РЅР° Р±РµРіСѓ, С‚.Рє. Update РїРµСЂРµСЃС‚Р°С‘С‚ РѕР±РЅРѕРІР»СЏС‚СЊ РїР°СЂР°РјРµС‚СЂ Speed.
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
        // Р’С‹С€Рµ РєР°РЅРІР°СЃР° РїРѕР»РѕСЃРєРё Р·РґРѕСЂРѕРІСЊСЏ, С‡С‚РѕР±С‹ РїР°РЅРµР»СЊ РёРЅРІРµРЅС‚Р°СЂСЏ РїРµСЂРµРєСЂС‹РІР°Р»Р° РµРіРѕ.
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
        // Панель прижата к правому краю посередине экрана: не закрывает центр обзора.
        _panel.anchorMin = new Vector2(1f, 0.5f);
        _panel.anchorMax = new Vector2(1f, 0.5f);
        _panel.pivot = new Vector2(1f, 0.5f);
        _panel.anchoredPosition = new Vector2(-40f, 0f);

        panelObject.GetComponent<Image>().color = _panelColor;
        panelObject.GetComponent<Image>().raycastTarget = true;

        BuildHeader(panelRect);
        BuildQuickSlots(panelRect);
        BuildGrid(panelRect);
        BuildDescription(panelRect);
        BuildUseButton(panelRect);
        BuildFooter(panelRect);
        BuildHandPanel(parent);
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

    // Колонка быстрых слотов 1-6 слева от сетки, верх выровнен по сетке.
    private void BuildQuickSlots(RectTransform parent)
    {
        const int count = Inventory.QuickSlotsCount;

        var rootObject = new GameObject("QuickSlots", typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);
        _quickRoot = rootObject;

        RectTransform root = rootObject.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.sizeDelta = new Vector2(QuickCellSize, count * QuickCellSize + (count - 1) * QuickGap);
        root.anchoredPosition = new Vector2(PanelPadding, -GridTop);

        _quickCellImages = new Image[count];
        _quickIcons = new Image[count];
        _quickPreviews = new RawImage[count];
        _quickCounts = new TMP_Text[count];

        for (int i = 0; i < count; i++)
        {
            var cellObject = new GameObject("Quick" + i, typeof(RectTransform), typeof(Image));
            cellObject.transform.SetParent(root, false);

            RectTransform cellRect = cellObject.GetComponent<RectTransform>();
            cellRect.anchorMin = new Vector2(0f, 1f);
            cellRect.anchorMax = new Vector2(0f, 1f);
            cellRect.pivot = new Vector2(0f, 1f);
            cellRect.sizeDelta = new Vector2(QuickCellSize, QuickCellSize);
            cellRect.anchoredPosition = new Vector2(0f, -i * (QuickCellSize + QuickGap));

            Image cellImage = cellObject.GetComponent<Image>();
            cellImage.sprite = GetSolidSprite();
            cellImage.color = _slotColor;
            cellImage.raycastTarget = false;
            _quickCellImages[i] = cellImage;

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(cellObject.transform, false);
            Stretch(icon.GetComponent<RectTransform>(), 8f);
            icon.GetComponent<Image>().raycastTarget = false;
            _quickIcons[i] = icon.GetComponent<Image>();

            var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            preview.transform.SetParent(cellObject.transform, false);
            Stretch(preview.GetComponent<RectTransform>(), 4f);
            preview.GetComponent<RawImage>().raycastTarget = false;
            _quickPreviews[i] = preview.GetComponent<RawImage>();

            TMP_Text number = CreateText("Number", cellObject.transform);
            number.text = (i + 1).ToString();
            number.fontSize = 14f;
            number.color = _textColor;
            number.alignment = TextAlignmentOptions.TopLeft;
            Stretch(number.rectTransform, 4f);

            TMP_Text countText = CreateText("Count", cellObject.transform);
            countText.fontSize = 16f;
            countText.fontStyle = FontStyles.Bold;
            countText.alignment = TextAlignmentOptions.BottomRight;
            Stretch(countText.rectTransform, 4f);
            _quickCounts[i] = countText;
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
        _gridRoot.anchoredPosition = new Vector2(PanelPadding + QuickCellSize + 16f, -GridTop);
        _gridHeight = height;

        _panel.sizeDelta = new Vector2(width + QuickCellSize + PanelPadding * 2f + 16f, height + 300f);

        _cellImages = new Image[capacity];
        for (int i = 0; i < capacity; i++) CreateCell(i, columns);
    }

    // Р РёСЃСѓРµРј РїРѕ РѕРґРЅРѕР№ РїР»Р°С€РєРµ РЅР° СЏС‡РµР№РєСѓ (Р±Р°Р·РѕРІР°СЏ СЃРµС‚РєР°). Р‘Р»РѕРєРё РїСЂРµРґРјРµС‚РѕРІ РїРѕРґСЃРІРµС‡РёРІР°СЋС‚СЃСЏ С†РІРµС‚РѕРј
    // РЅР° Р·Р°РЅСЏС‚С‹С… СЏС‡РµР№РєР°С…; СЂР°Р·РјРµСЂ Р±Р»РѕРєР° РІРёРґРµРЅ Рё РїРѕ РёРєРѕРЅРєРµ/РїСЂРµРІСЊСЋ, Рё РїРѕ РїРѕРґСЃРІРµС‚РєРµ.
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
        // Описание — сразу под сеткой, отступ слева совпадает с её началом.
        float gridBottom = _panel.sizeDelta.y - GridTop - _gridHeight;
        rect.offsetMin = new Vector2(PanelPadding + QuickCellSize + 16f, gridBottom - 106f);
        rect.offsetMax = new Vector2(-PanelPadding, gridBottom - 10f);
    }

    private void BuildUseButton(RectTransform parent)
    {
        var buttonObj = new GameObject("UseButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(PanelPadding + QuickCellSize + 16f, 62f);
        rect.sizeDelta = new Vector2(160f, 36f);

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

    private void BuildFooter(RectTransform parent)
    {
        TMP_Text hint = CreateText("Hint", parent);
        hint.text = "TAB — закрыть    E — взять    R — повернуть\n←→↑↓ — рамка    Enter — взять/положить";
        hint.fontSize = 13f;
        hint.alignment = TextAlignmentOptions.BottomLeft;

        RectTransform rect = hint.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.offsetMin = new Vector2(PanelPadding + QuickCellSize + 16f, 10f);
        rect.offsetMax = new Vector2(-PanelPadding, 50f);
    }

    // Панель «в руках»: видимая ячейка 1x1 справа от инвентаря, верх выровнен по сетке.
    private void BuildHandPanel(Transform parent)
    {
        float width = _cellSize + 24f;
        float height = _cellSize + 54f;
        float panelWidth = _panel.sizeDelta.x;
        float panelHeight = _panel.sizeDelta.y;

        var panelObject = new GameObject("HandPanel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        // Слева от инвентаря, верх выровнен по сетке.
        panelRect.anchorMin = new Vector2(1f, 0.5f);
        panelRect.anchorMax = new Vector2(1f, 0.5f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.sizeDelta = new Vector2(width, height);
        panelRect.anchoredPosition = new Vector2(-(40f + panelWidth + 16f), panelHeight * 0.5f - GridTop);

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.sprite = GetSolidSprite();
        panelImage.color = _panelColor;
        panelImage.raycastTarget = false;

        TMP_Text label = CreateText("Label", panelRect);
        label.text = "В РУКАХ";
        label.fontSize = 16f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.TopLeft;

        RectTransform labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 1f);
        labelRect.anchoredPosition = new Vector2(12f, -8f);
        labelRect.sizeDelta = new Vector2(width - 24f, 22f);

        var cellObject = new GameObject("Cell", typeof(RectTransform), typeof(Image));
        cellObject.transform.SetParent(panelRect, false);

        RectTransform cellRect = cellObject.GetComponent<RectTransform>();
        cellRect.anchorMin = new Vector2(0f, 1f);
        cellRect.anchorMax = new Vector2(0f, 1f);
        cellRect.pivot = new Vector2(0f, 1f);
        cellRect.sizeDelta = new Vector2(_cellSize, _cellSize);
        cellRect.anchoredPosition = new Vector2(12f, -36f);

        _handCellImage = cellObject.GetComponent<Image>();
        _handCellImage.sprite = GetSolidSprite();
        _handCellImage.color = _slotColor;
        _handCellImage.raycastTarget = false;

        _handEmptyText = CreateText("Empty", cellRect);
        _handEmptyText.text = "—";
        _handEmptyText.fontSize = 26f;
        _handEmptyText.alignment = TextAlignmentOptions.Center;
        Stretch(_handEmptyText.rectTransform, 0f);

        var block = new GameObject("Item", typeof(RectTransform), typeof(Image));
        block.transform.SetParent(cellRect, false);
        _handBlock = block;

        Stretch(block.GetComponent<RectTransform>(), 6f);

        _handBlockBackground = block.GetComponent<Image>();
        _handBlockBackground.sprite = GetSolidSprite();
        _handBlockBackground.color = _slotColorUsed;
        _handBlockBackground.raycastTarget = false;

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(block.transform, false);
        Stretch(icon.GetComponent<RectTransform>(), 10f);
        _handBlockIcon = icon.GetComponent<Image>();
        _handBlockIcon.raycastTarget = false;

        var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(block.transform, false);
        Stretch(preview.GetComponent<RectTransform>(), 4f);
        _handBlockPreview = preview.GetComponent<RawImage>();
        _handBlockPreview.raycastTarget = false;

        block.SetActive(false);
    }

    // Рисует предмет в руке; пустая рука скрывает блок и оставляет пустую ячейку.
    private void RefreshHand()
    {
        if (_handCellImage == null) return;

        ItemData item = InventoryService.Instance != null ? InventoryService.Instance.HandItem : null;
        bool hasItem = item != null;

        _handCellImage.color = hasItem ? _slotColorUsed : _slotColor;
        if (_handBlock != null) _handBlock.SetActive(hasItem);
        if (_handEmptyText != null) _handEmptyText.gameObject.SetActive(!hasItem);
        if (!hasItem) return;

        ApplyContent(_handBlockBackground, _handBlockIcon, _handBlockPreview, item);
        // Тинт после ApplyContent: 3D-превью перекрашивает фон под собой.
        _handBlockBackground.color = _slotColorUsed;
    }

    // Быстрые слоты пока только отображаются: экипировка и использование — следующий шаг.
    private void RefreshQuickSlots()
    {
        if (_quickCellImages == null) return;

        for (int i = 0; i < _quickCellImages.Length; i++)
        {
            InventorySlot slot = _inventory != null ? _inventory.GetQuickSlot(i) : null;
            bool hasItem = slot != null && !slot.IsEmpty;

            _quickCellImages[i].color = hasItem ? _slotColorUsed : _slotColor;
            if (!hasItem)
            {
                _quickIcons[i].enabled = false;
                _quickPreviews[i].enabled = false;
                _quickCounts[i].text = string.Empty;
                continue;
            }

            ApplyContent(_quickCellImages[i], _quickIcons[i], _quickPreviews[i], slot.Item);
            // Тинт после ApplyContent — тот перекрашивает фон под 3D-превью.
            _quickCellImages[i].color = _slotColorUsed;
            _quickCounts[i].text = slot.Count > 1 ? slot.Count.ToString() : string.Empty;
        }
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

    // ---- 3D-РїСЂРµРІСЊСЋ ----

    // Р’РѕР·РІСЂР°С‰Р°РµС‚ RenderTexture СЃ РјРѕРґРµР»СЊСЋ РїСЂРµРґРјРµС‚Р°. Р РµРЅРґРµСЂ РІС‹РїРѕР»РЅСЏРµС‚СЃСЏ РѕРґРёРЅ СЂР°Р· РЅР° РїСЂРµРґРјРµС‚
    // (РїСЂРё РїРµСЂРІРѕРј РїРѕРєР°Р·Рµ), СЂРµР·СѓР»СЊС‚Р°С‚ РєСЌС€РёСЂСѓРµС‚СЃСЏ вЂ” Р±РµР· СЂРµРЅРґРµСЂР° РЅР° РєР°Р¶РґС‹Р№ РєР°РґСЂ.
    // РќР° РєР°Р¶РґС‹Р№ РїСЂРµРґРјРµС‚ вЂ” СЃРІРѕСЏ RenderTexture: РѕРґРёРЅ РѕР±С‰РёР№ Р±СѓС„РµСЂ РїРѕРєР°Р·С‹РІР°Р» Р±С‹ РїРѕСЃР»РµРґРЅРёР№ РїСЂРµРґРјРµС‚.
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

        // РњРѕРґРµР»СЊ Р±РѕР»СЊС€Рµ РЅРµ РЅСѓР¶РЅР°: РєР°РґСЂ СѓР¶Рµ РѕС‚СЂРµРЅРґРµСЂРµРЅ.
        Destroy(instance);

        _previewCache[item] = target;
        return target;
    }

    // РЎС‚СѓРґРёСЏ: РєР°РјРµСЂР° Рё РєРѕСЂРµРЅСЊ РјРѕРґРµР»РµР№ РґР°Р»РµРєРѕ РѕС‚ СЃС†РµРЅС‹, С‡С‚РѕР±С‹ РЅРёС‡РµРіРѕ РЅРµ Р·Р°РґРµС‚СЊ.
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

        // РЎРІРµС‚, С‡С‚РѕР±С‹ РјРѕРґРµР»Рё С‡РёС‚Р°Р»РёСЃСЊ, РґР°Р¶Рµ РµСЃР»Рё РІ СЃС†РµРЅРµ С‚С‘РјРЅРѕ.
        var lightObject = new GameObject("PreviewLight", typeof(Light));
        lightObject.transform.SetParent(studuRoot.transform, false);
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightObject.transform.rotation = Quaternion.Euler(35f, 35f, 0f);
    }

    // РЎС‚Р°РІРёС‚ РєР°РјРµСЂСѓ С‚Р°Рє, С‡С‚РѕР±С‹ РјРѕРґРµР»СЊ Р·Р°РЅСЏР»Р° РєР°РґСЂ: СЃС‡РёС‚Р°РµРј РѕР±С‰РёРµ РіСЂР°РЅРёС†С‹ СЂРµРЅРґРµСЂРµСЂРѕРІ.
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

