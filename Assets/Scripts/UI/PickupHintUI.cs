using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Всплывающие подсказки о поднятых предметах в правом верхнем углу.
// Строится в рантайме (как InventoryUI), сцену не трогает. Подписан на PickupEvent.
// Показывает стек записей вида "+ Аптечка x1", которые плавно гаснут и исчезают.
public class PickupHintUI : MonoBehaviour
{
    public static PickupHintUI Instance { get; private set; }

    [Header("Раскладка")]
    [Tooltip("Отступ от правого верхнего угла (px).")]
    [SerializeField] private Vector2 _margin = new Vector2(24f, 24f);

    [Tooltip("Ширина плашки (px).")]
    [SerializeField] private float _width = 340f;

    [Tooltip("Высота одной строки (px).")]
    [SerializeField] private float _rowHeight = 34f;

    [Tooltip("Шаг между строками (px).")]
    [SerializeField] private float _rowSpacing = 6f;

    [Header("Время")]
    [Tooltip("Сколько держится запись (сек).")]
    [SerializeField, Min(0.2f)] private float _holdTime = 3f;

    [Tooltip("Сколько длится затухание (сек).")]
    [SerializeField, Min(0f)] private float _fadeTime = 0.6f;

    [Tooltip("Максимум одновременных записей.")]
    [SerializeField, Min(1)] private int _maxEntries = 5;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _textColor = new Color(0.90f, 0.90f, 0.86f, 1f);
    [SerializeField] private Color _bgColor = new Color(0.06f, 0.07f, 0.08f, 0.72f);

    private sealed class Entry
    {
        public GameObject Root;
        public TMP_Text Text;
        public Image Icon;
        public CanvasGroup Group;
        public float ExpiresAt;
        // id предмета: по нему ловим событие готовности фоновой иконки.
        public string ItemId;
    }

    private static Sprite _solidSprite;

    private Canvas _canvas;
    private RectTransform _stackRoot;
    private readonly List<Entry> _entries = new List<Entry>();
    private readonly List<Entry> _pool = new List<Entry>();
    private float _invFade = 1f;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[PickupHintUI]").AddComponent<PickupHintUI>();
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
        _invFade = 1f / Mathf.Max(0.0001f, _fadeTime);
        BuildCanvas();
    }

    private void OnEnable()
    {
        PickupEvent.ItemPickedUp += HandleItemPickedUp;
        ItemIconFactory.IconReady += HandleIconReady;
    }

    private void OnDisable()
    {
        PickupEvent.ItemPickedUp -= HandleItemPickedUp;
        ItemIconFactory.IconReady -= HandleIconReady;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void HandleItemPickedUp(ItemData item, int amount)
    {
        if (item == null) return;

        string label = amount > 1 ? $"+ {item.DisplayName} x{amount}" : $"+ {item.DisplayName}";
        // id передаём только когда иконку даст фабрика: запись с готовым ассетом подменять не нужно.
        Push(label, ResolveIcon(item), _holdTime, item.Icon != null ? null : item.Id);
    }

    // Иконка предмета: сначала готовая в ассете, затем нарисованная фабрикой.
    private static Sprite ResolveIcon(ItemData item)
    {
        if (item == null) return null;
        if (item.Icon != null) return item.Icon;
        ItemIconFactory.TryGet(item.Id, out Sprite icon);
        return icon;
    }

    // Фабрика досчитала иконку в фоне: подменяем картинку у живых записей с тем же id.
    private void HandleIconReady(string iconId)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            if (entry.ItemId != iconId) continue;
            if (!ItemIconFactory.TryGet(iconId, out Sprite icon) || icon == null) continue;

            entry.Icon.sprite = icon;
            entry.Icon.enabled = true;
        }
    }

    // Добавляет запись в стек и ставит таймер жизни.
    public void Push(string label) => Push(label, null, _holdTime, null);

    public void Push(string label, float holdSeconds) => Push(label, null, holdSeconds, null);

    // icon необязателен: подсказки без предмета (задачи, оружие) показываются без картинки.
    public void Push(string label, Sprite icon, float holdSeconds) => Push(label, icon, holdSeconds, null);

    // itemId нужен, чтобы дождаться фоновой иконки и подменить её без пересборки строки.
    private void Push(string label, Sprite icon, float holdSeconds, string itemId)
    {
        if (string.IsNullOrEmpty(label)) return;

        // Переполнение: самую старую строку убираем сразу.
        while (_entries.Count >= _maxEntries)
        {
            Entry oldest = _entries[0];
            _entries.RemoveAt(0);
            Retire(oldest);
        }

        Entry entry = GetEntry();
        entry.Text.text = label;
        entry.ItemId = itemId;
        entry.Icon.sprite = icon;
        entry.Icon.enabled = icon != null;
        entry.Group.alpha = 1f;
        entry.Root.SetActive(true);
        entry.ExpiresAt = Time.time + Mathf.Max(0.2f, holdSeconds);
        _entries.Add(entry);
        Reposition();
    }

    private void Update()
    {
        if (_entries.Count == 0) return;

        bool changed = false;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            float remaining = entry.ExpiresAt - Time.time;
            if (remaining <= 0f)
            {
                entry.Group.alpha = Mathf.Clamp01(1f + remaining * _invFade);
                if (entry.Group.alpha <= 0f)
                {
                    _entries.RemoveAt(i);
                    Retire(entry);
                    changed = true;
                }
            }
        }

        if (changed) Reposition();
    }

    // Раскладывает записи сверху вниз от правого верхнего угла.
    private void Reposition()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            RectTransform rect = _entries[i].Root.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, -i * (_rowHeight + _rowSpacing));
        }
    }

    private Entry GetEntry()
    {
        if (_pool.Count > 0)
        {
            Entry reused = _pool[_pool.Count - 1];
            _pool.RemoveAt(_pool.Count - 1);
            return reused;
        }

        return CreateEntry();
    }

    private void Retire(Entry entry)
    {
        entry.Root.SetActive(false);
        _pool.Add(entry);
    }

    private Entry CreateEntry()
    {
        var row = new GameObject("PickupHint", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        row.transform.SetParent(_stackRoot, false);

        RectTransform rect = row.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(_width, _rowHeight);

        Image bg = row.GetComponent<Image>();
        bg.sprite = GetSolidSprite();
        bg.color = _bgColor;
        bg.raycastTarget = false;

        var textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(row.transform, false);
        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.color = _textColor;
        text.fontSize = 22f;
        text.alignment = TextAlignmentOptions.Right;
        text.enableWordWrapping = false;
        text.raycastTarget = false;

        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(42f, 0f);
        textRect.offsetMax = new Vector2(-12f, 0f);

        // Иконка предмета слева от текста, чтобы подбор читался без чтения названия.
        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(row.transform, false);
        Image iconImage = iconObject.GetComponent<Image>();
        iconImage.raycastTarget = false;
        iconImage.preserveAspect = true;
        iconImage.enabled = false;

        RectTransform iconRect = iconImage.rectTransform;
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(10f, 0f);
        iconRect.sizeDelta = new Vector2(24f, 24f);

        row.SetActive(false);
        return new Entry { Root = row, Text = text, Icon = iconImage, Group = row.GetComponent<CanvasGroup>() };
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("PickupHintCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Ниже панели инвентаря (100), но выше игрового мира.
        _canvas.sortingOrder = 90;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        var stack = new GameObject("Stack", typeof(RectTransform));
        stack.transform.SetParent(canvasObject.transform, false);

        _stackRoot = stack.GetComponent<RectTransform>();
        _stackRoot.anchorMin = new Vector2(1f, 1f);
        _stackRoot.anchorMax = new Vector2(1f, 1f);
        _stackRoot.pivot = new Vector2(1f, 1f);
        _stackRoot.anchoredPosition = new Vector2(-_margin.x, -_margin.y);
        _stackRoot.sizeDelta = new Vector2(_width, 0f);
    }

    private static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;

        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "PickupHintSolid" };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        texture.hideFlags = HideFlags.HideAndDontSave;

        _solidSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        _solidSprite.name = "PickupHintSolid";
        _solidSprite.hideFlags = HideFlags.HideAndDontSave;
        return _solidSprite;
    }
}
