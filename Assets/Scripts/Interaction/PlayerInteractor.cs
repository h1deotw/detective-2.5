using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ищет ближайший интерактивный объект в радиусе игрока, рисует ЕДИНУЮ подсказку над объектом
// (круглый бейдж с клавишей E + подпись) и по нажатию E запускает взаимодействие. Объекты
// берутся из реестра InteractableEvent, поиск по сцене не используется. Подсказка одна на всю
// игру — предметы и NPC выглядят одинаково.
[DefaultExecutionOrder(-50)]
public class PlayerInteractor : MonoBehaviour
{
    public static PlayerInteractor Instance { get; private set; }

    [Header("Ввод")]
    [SerializeField] private Key _interactKey = Key.E;

    [Header("Поиск цели")]
    [Tooltip("Радиус, в котором ищется интерактивный объект вокруг игрока.")]
    [SerializeField] private float _radius = 2f;

    [Tooltip("Как часто (сек) пересчитывать ближайший объект. Поиск каждый кадр не нужен.")]
    [SerializeField] private float _searchInterval = 0.1f;

    [Tooltip("Автоматически создавать объект-интерактор, если его нет в сцене.")]
    [SerializeField] private bool _autoCreate = true;

    [Header("Подсказка")]
    [Tooltip("Зазор над верхней гранью объекта, в мировых единицах.")]
    [SerializeField] private float _promptGap = 0.25f;

    [Tooltip("Высота текста подписи в мировых единицах.")]
    [SerializeField] private float _promptSize = 0.24f;

    [Tooltip("Диаметр круглого бейджа клавиши в мировых единицах.")]
    [SerializeField] private float _badgeDiameter = 0.34f;

    [Tooltip("Размер буквы клавиши внутри бейджа.")]
    [SerializeField] private float _badgeLetterSize = 0.2f;

    [Tooltip("Зазор между бейджем и подписью в мировых единицах.")]
    [SerializeField] private float _labelGap = 0.1f;

    [Tooltip("Цвет заливки круглого бейджа.")]
    [SerializeField] private Color _badgeColor = new Color(0.596f, 0.592f, 0.608f, 1f);

    [Tooltip("Цвет буквы клавиши на бейдже.")]
    [SerializeField] private Color _badgeLetterColor = new Color(0.1f, 0.08f, 0.08f, 1f);

    [Tooltip("Цвет подписи рядом с бейджем.")]
    [SerializeField] private Color _promptColor = new Color(0.784f, 0.8f, 0.824f, 1f);

    [Tooltip("Цвет тени под подписью для читаемости на любом фоне.")]
    [SerializeField] private Color _promptShadowColor = new Color(0f, 0f, 0f, 0.5f);

    [Tooltip("Смещение тени подписи вниз в мировых единицах.")]
    [SerializeField] private float _promptShadowOffset = 0.015f;

    [SerializeField] private int _promptSortingOrder = 10;

    private Transform _player;
    private IInteractable _focused;
    private bool _inputBlocked;

    private Transform _promptRoot;
    private SpriteRenderer _badge;
    private TextMeshPro _badgeLetter;
    private TextMeshPro _promptLabel;
    private TextMeshPro _promptShadow;
    private Texture2D _badgeTexture;
    private Sprite _badgeSprite;
    private Camera _camera;
    private readonly List<Renderer> _focusRenderers = new List<Renderer>(8);
    private float _nextSearchTime;
    private float _nextPlayerSearchTime;

    public IInteractable Focused => _focused;
    public bool InputBlocked => _inputBlocked;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[PlayerInteractor]").AddComponent<PlayerInteractor>();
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
        _camera = Camera.main;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_promptRoot != null) Destroy(_promptRoot.gameObject);
        if (_badgeSprite != null) Destroy(_badgeSprite);
        if (_badgeTexture != null) Destroy(_badgeTexture);
    }

    // Блокировка ввода на время диалога: цель и подсказка гаснут, E не срабатывает.
    public void SetInputBlocked(bool blocked)
    {
        _inputBlocked = blocked;
        if (blocked) SetFocus(null);
    }

    // Ссылка на цель может устареть: объект уничтожили (например, подобрали предмет),
    // а интерфейс не даёт сравнить её с null как UnityEngine.Object — проверяем явно.
    private static bool IsAlive(IInteractable target)
    {
        if (target == null) return false;
        if (target is Object unityObject) return unityObject != null;
        return true;
    }

    private void Update()
    {
        // Сброс мёртвой цели до любых обращений к ней: иначе на следующем кадре
        // до перерасчёта ближайшего объекта получим MissingReferenceException.
        if (_focused != null && !IsAlive(_focused)) SetFocus(null);

        if (_inputBlocked)
        {
            SetFocus(null);
            return;
        }

        // Пауза: подсказка и E не работают, пока открыт модальный экран.
        if (UiInputLock.Blocked)
        {
            SetFocus(null);
            return;
        }

        if (!ResolvePlayer())
        {
            SetFocus(null);
            return;
        }

        // Ближайший объект пересчитываем не чаще указанного интервала: игрок
        // движется плавно, а перебор реестра каждый кадр ничего не добавляет.
        if (Time.unscaledTime >= _nextSearchTime)
        {
            _nextSearchTime = Time.unscaledTime + Mathf.Max(0.02f, _searchInterval);
            SetFocus(FindNearest());
        }

        if (_focused == null || !_focused.CanInteract) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[_interactKey].wasPressedThisFrame)
        {
            InteractableEvent.RaiseInteracted(_focused);
            _focused.Interact();
        }
    }

    private void LateUpdate()
    {
        if (_focused != null && !IsAlive(_focused))
        {
            SetFocus(null);
            return;
        }

        if (_promptRoot == null || !_promptRoot.gameObject.activeSelf || _focused == null) return;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        // Подсказка всегда над объектом и лицом к камере.
        _promptRoot.position = GetPromptPosition();
        _promptRoot.rotation = _camera.transform.rotation;
    }

    // Игрок ищется не чаще интервала поиска, пока не найден; дальше ссылка кэшируется.
    private bool ResolvePlayer()
    {
        if (_player != null) return true;
        if (Time.unscaledTime < _nextPlayerSearchTime) return false;

        _nextPlayerSearchTime = Time.unscaledTime + 0.5f;
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null) _player = controller.transform;
        return _player != null;
    }

    private IInteractable FindNearest()
    {
        IInteractable best = null;
        float bestSqr = _radius * _radius;

        var active = InteractableEvent.Active;
        for (int i = 0; i < active.Count; i++)
        {
            IInteractable candidate = active[i];
            if (candidate == null || !candidate.CanInteract || candidate.Transform == null) continue;

            float sqr = (candidate.Transform.position - _player.position).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = candidate;
            }
        }
        return best;
    }

    private void SetFocus(IInteractable target)
    {
        if (ReferenceEquals(_focused, target)) return;
        _focused = target;

        // Рендерики собираем только при смене цели, в переиспользуемый список —
        // без аллокации массива на каждое переключение.
        _focusRenderers.Clear();
        if (target != null && target.Transform != null)
        {
            target.Transform.GetComponentsInChildren(false, _focusRenderers);
        }

        UpdatePrompt();
        InteractableEvent.RaiseFocusChanged(target);
    }

    private void UpdatePrompt()
    {
        bool show = _focused != null && _focused.CanInteract;
        if (show && _promptRoot == null) BuildPrompt();
        if (_promptRoot == null) return;

        if (show)
        {
            // Буква бейджа следует за назначенной клавишей взаимодействия.
            _badgeLetter.text = _interactKey == Key.None ? string.Empty : _interactKey.ToString();
            string label = _focused.Prompt ?? string.Empty;
            _promptLabel.text = label;
            _promptShadow.text = label;
            LayoutPrompt(label);
            _promptRoot.position = GetPromptPosition();
        }
        _promptRoot.gameObject.SetActive(show);
    }

    // Раскладка виджета по горизонтали: бейдж + зазор + подпись, центр всей группы
    // совпадает с точкой над объектом, чтобы подсказка не съезжала при смене текста.
    private void LayoutPrompt(string label)
    {
        float diameter = Mathf.Max(0.05f, _badgeDiameter);
        float gap = Mathf.Max(0f, _labelGap);
        float labelWidth = _promptLabel.GetPreferredValues(label).x;
        float totalWidth = diameter + gap + labelWidth;
        float left = -totalWidth * 0.5f;

        Vector3 badgePos = new Vector3(left + diameter * 0.5f, 0f, 0f);
        _badge.transform.localPosition = badgePos;
        _badgeLetter.transform.localPosition = badgePos;
        _badgeLetter.rectTransform.sizeDelta = new Vector2(diameter, diameter);

        float labelX = left + diameter + gap;
        // Ширина rect = ширине текста, pivot слева по центру: Left-выравнивание начинается ровно в labelX.
        var labelSize = new Vector2(labelWidth, _promptSize * 2f);
        _promptLabel.rectTransform.sizeDelta = labelSize;
        _promptShadow.rectTransform.sizeDelta = labelSize;
        _promptLabel.transform.localPosition = new Vector3(labelX, 0f, 0f);
        _promptShadow.transform.localPosition = new Vector3(labelX, -_promptShadowOffset, 0f);
    }

    // Верхняя грань объекта: берём максимум по всем рендерикам, чтобы подсказка
    // висела чуть выше головы NPC или над предметом.
    private Vector3 GetPromptPosition()
    {
        Vector3 position = _focused.Transform.position;
        float top = position.y;

        if (_focusRenderers.Count > 0)
        {
            for (int i = 0; i < _focusRenderers.Count; i++)
            {
                Renderer renderer = _focusRenderers[i];
                if (renderer == null) continue;

                float rendererTop = renderer.bounds.max.y;
                if (rendererTop > top) top = rendererTop;
            }
        }

        position.y = top + _promptGap;
        return position;
    }

    // Собирает виджет подсказки кодом: круглый бейдж клавиши + подпись с тенью.
    private void BuildPrompt()
    {
        var root = new GameObject("InteractPrompt");
        _promptRoot = root.transform;

        _badgeSprite = CreateCircleSprite(64);
        var badgeGo = new GameObject("Badge");
        badgeGo.transform.SetParent(_promptRoot, false);
        _badge = badgeGo.AddComponent<SpriteRenderer>();
        _badge.sprite = _badgeSprite;
        _badge.color = _badgeColor;
        _badge.sortingOrder = _promptSortingOrder;
        // Шейдер с ZTest Always держит бейдж поверх игрока, при этом виджет остаётся
        // привязан к объекту и не «едет» за игроком по глубине.
        Shader badgeOverlay = Shader.Find("Darkwood/AlwaysOnTopSprite");
        if (badgeOverlay != null)
        {
            _badge.sharedMaterial = new Material(badgeOverlay);
        }
        badgeGo.transform.localScale = Vector3.one * _badgeDiameter;

        _badgeLetter = CreatePromptText("Key", _badgeLetterSize, _badgeLetterColor,
            TextAlignmentOptions.Center, _promptSortingOrder + 1);
        _badgeLetter.transform.SetParent(_promptRoot, false);

        _promptShadow = CreatePromptText("LabelShadow", _promptSize, _promptShadowColor,
            TextAlignmentOptions.Left, _promptSortingOrder + 1);
        _promptShadow.transform.SetParent(_promptRoot, false);

        _promptLabel = CreatePromptText("Label", _promptSize, _promptColor,
            TextAlignmentOptions.Left, _promptSortingOrder + 2);
        _promptLabel.transform.SetParent(_promptRoot, false);

        root.SetActive(false);
    }

    private static TextMeshPro CreatePromptText(string name, float size, Color color,
        TextAlignmentOptions alignment, int sortingOrder)
    {
        var go = new GameObject(name);
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        // В мировом пространстве TMP fontSize задаётся в пунктах: 10 пунктов ≈ 1 мировая единица.
        text.fontSize = size * 10f;
        text.color = color;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.sortingOrder = sortingOrder;
        ApplyAlwaysOnTopShader(text);

        // В world-space TMP rect по умолчанию большой и из-за выравнивания текст уезжает от точки.
        // Задаём rect точечно: Center — квадрат по бейджу, Left — полоса от левого края (pivot 0, 0.5).
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = alignment == TextAlignmentOptions.Center ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        return text;
    }

    // Копия шрифтового материала с overlay-шейдером (ZTest Always): текст подсказки
    // всегда поверх сцены и игрока, даже если объект ближе к камере, чем игрок.
    private static void ApplyAlwaysOnTopShader(TextMeshPro text)
    {
        Shader shader = Shader.Find("TextMeshPro/Distance Field Overlay");
        if (shader == null || text.fontSharedMaterial == null) return;

        var material = new Material(text.fontSharedMaterial) { shader = shader };
        text.fontSharedMaterial = material;
    }

    // Процедурная текстура круга с сглаженными краями: не тянет ассеты и не зависит от сцены.
    private static Sprite CreateCircleSprite(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "InteractPromptCircle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color32[size * size];
        float center = size * 0.5f;
        float radius = center - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - center;
                float dy = y + 0.5f - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
