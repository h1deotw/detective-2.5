using UnityEngine;
using UnityEngine.UI;

// Полоска выносливости внизу по центру: при полной выносливости приглушена,
// при расходе яркая, убывает с обоих краёв к центру. Строится из кода,
// сцену и префабы не трогает.
[DefaultExecutionOrder(100)]
public class StaminaUI : MonoBehaviour
{
    [Header("Полоска")]
    [SerializeField, Min(40f)] private float _barWidth = 520f;
    [SerializeField, Min(4f)] private float _barHeight = 20f;
    [Tooltip("Отступ тёмной подложки вокруг полоски (px). Нужен, чтобы полоска читалась на светлом полу.")]
    [SerializeField, Min(0f)] private float _backdropPadding = 6f;
    [SerializeField] private Vector2 _anchoredPosition = new Vector2(0f, 80f);

    [Tooltip("Яркость полоски, когда выносливость полная.")]
    [SerializeField, Range(0f, 1f)] private float _idleAlpha = 0.45f;

    [Tooltip("Скорость появления/скрытия полоски.")]
    [SerializeField, Min(0.1f)] private float _fadeSpeed = 5f;

    [SerializeField] private Color _fillColor = new Color(0.86f, 0.77f, 0.50f, 1f);
    [SerializeField] private Color _exhaustedColor = new Color(0.82f, 0.22f, 0.18f, 1f);
    [SerializeField] private Color _frameColor = new Color(0.04f, 0.04f, 0.05f, 0.75f);

    private PlayerStamina _stamina;
    private CanvasGroup _group;
    private RectTransform _fill;
    private Image _fillImage;
    private float _alpha;
    private float _lastWidth = -1f;
    private bool _lastExhausted;
    private float _nextSearchTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller == null) return;

        // UI должен создаваться после выносливости, поэтому гарантируем её здесь.
        if (controller.GetComponent<PlayerStamina>() == null)
            controller.gameObject.AddComponent<PlayerStamina>();

        if (FindFirstObjectByType<StaminaUI>() == null)
        {
            var canvasObject = new GameObject("StaminaUI",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.AddComponent<StaminaUI>();
        }
    }

    private void Awake()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Ниже инвентаря и панели быстрых слотов, выше полоски здоровья.
        canvas.sortingOrder = 50;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = _idleAlpha;
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _alpha = _idleAlpha;

        BuildBar();
    }

    private void BuildBar()
    {
        // Тёмная подложка с отступом: без неё светлая полоска теряется на светлом полу.
        var frameObject = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameObject.transform.SetParent(transform, false);

        RectTransform frame = frameObject.GetComponent<RectTransform>();
        frame.anchorMin = new Vector2(0.5f, 0f);
        frame.anchorMax = new Vector2(0.5f, 0f);
        frame.pivot = new Vector2(0.5f, 0f);
        frame.anchoredPosition = _anchoredPosition;
        frame.sizeDelta = new Vector2(
            _barWidth + _backdropPadding * 2f,
            _barHeight + _backdropPadding * 2f);

        Image frameImage = frameObject.GetComponent<Image>();
        frameImage.color = _frameColor;
        frameImage.raycastTarget = false;

        // Заливка по центру: при уменьшении края сходятся к середине.
        var fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObject.transform.SetParent(frame, false);

        _fill = fillObject.GetComponent<RectTransform>();
        _fill.anchorMin = new Vector2(0.5f, 0.5f);
        _fill.anchorMax = new Vector2(0.5f, 0.5f);
        _fill.pivot = new Vector2(0.5f, 0.5f);
        _fill.anchoredPosition = Vector2.zero;
        _fill.sizeDelta = new Vector2(_barWidth, _barHeight);

        _fillImage = fillObject.GetComponent<Image>();
        _fillImage.color = _fillColor;
        _fillImage.raycastTarget = false;
    }

    private void Update()
    {
        // Поиск игрока не каждый кадр: дорогой вызов, а панель живёт дольше игрока.
        if (_stamina == null)
        {
            if (Time.unscaledTime < _nextSearchTime) return;
            _nextSearchTime = Time.unscaledTime + 0.5f;
            _stamina = FindFirstObjectByType<PlayerStamina>();
            if (_stamina == null) return;
        }

        float normalized = _stamina.Normalized;
        // Полоска видна всегда: при полной выносливости — приглушённо, при расходе — ярко.
        bool active = _stamina.IsSprinting || normalized < 0.999f || _stamina.IsExhausted;
        float target = active ? 1f : _idleAlpha;

        if (!Mathf.Approximately(_alpha, target))
        {
            _alpha = Mathf.MoveTowards(_alpha, target, Time.deltaTime * _fadeSpeed);
            _group.alpha = _alpha;
        }

        // Ширину и цвет трогаем только при реальном изменении: каждый SetSizeWithCurrentAnchors
        // помечает Canvas грязным и вызывает пересборку батчей.
        float width = _barWidth * normalized;
        if (!Mathf.Approximately(width, _lastWidth))
        {
            _lastWidth = width;
            _fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        bool exhausted = _stamina.IsExhausted;
        if (exhausted != _lastExhausted)
        {
            _lastExhausted = exhausted;
            _fillImage.color = exhausted ? _exhaustedColor : _fillColor;
        }
    }
}
