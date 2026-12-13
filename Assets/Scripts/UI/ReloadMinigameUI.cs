using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Миниигра перезарядки: кольцо с зелёной зоной и бегунком. Строится в рантайме
// (сцену не трогаем). Показывается WeaponController-ом на время перезарядки оружия
// с флагом UseReloadMinigame. Успех (клик/ЛКМ в зоне) завершает перезарядку досрочно.
public class ReloadMinigameUI : MonoBehaviour
{
    public static ReloadMinigameUI Instance { get; private set; }

    [Header("Вид")]
    [SerializeField] private float _ringSize = 260f;
    [SerializeField] private float _ringThickness = 26f;
    [SerializeField] private int _textureSize = 256;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _ringColor = new Color(0.18f, 0.19f, 0.20f, 0.95f);
    [SerializeField] private Color _zoneColor = new Color(0.42f, 0.66f, 0.40f, 0.95f);
    [SerializeField] private Color _markerColor = new Color(0.92f, 0.88f, 0.62f, 1f);
    [SerializeField] private Color _textColor = new Color(0.85f, 0.85f, 0.82f, 1f);

    private Canvas _canvas;
    private RawImage _ringA;      // базовое кольцо
    private RawImage _zoneA;      // зелёная зона
    private RectTransform _marker;
    private TMP_Text _prompt;
    private RectTransform _root;

    private ReloadMinigameLogic _logic;
    private System.Action<bool> _onFinished; // true — успех (клик в зоне)
    private bool _active;
    private bool _resolved;

    public bool IsActive => _active;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[ReloadMinigameUI]").AddComponent<ReloadMinigameUI>();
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
        BuildCanvas();
        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Запускает миниигру. onFinished(true) — идеальная перезарядка, false — промах.
    public void Show(WeaponData weapon, System.Action<bool> onFinished)
    {
        if (weapon == null || !weapon.UseReloadMinigame)
        {
            onFinished?.Invoke(false);
            return;
        }

        _logic = new ReloadMinigameLogic(weapon.MinigameSweepSpeed, weapon.MinigameZoneCenter,
            weapon.MinigameZoneHalfWidth);
        _onFinished = onFinished;
        _active = true;
        _resolved = false;

        BuildZoneTexture(weapon.MinigameZoneCenter, weapon.MinigameZoneHalfWidth);
        _prompt.text = $"{weapon.DisplayName}: [ЛКМ/Space] в зелёной зоне";
        SetVisible(true);
    }

    public void Hide()
    {
        _active = false;
        _resolved = false;
        _logic = null;
        _onFinished = null;
        SetVisible(false);
    }

    private void Update()
    {
        if (!_active || _logic == null) return;

        // Пауза внутри миниигры: если игра на паузе, deltaTime = 0 — просто стоим.
        _logic.Tick(Time.deltaTime);
        UpdateMarker();

        bool tap = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
        // На паузе тап не засчитываем: миниигра не должна провалиться кликом по меню.
        if (tap && !UiInputLock.Blocked) Resolve();
    }

    private void Resolve()
    {
        if (_resolved) return;
        _resolved = true;

        bool success = _logic.TryTap(out _);
        _prompt.text = success ? "ИДЕАЛЬНО" : "ПРОМАХ";
        _active = false;

        System.Action<bool> callback = _onFinished;
        _onFinished = null;
        callback?.Invoke(success);
    }

    private void UpdateMarker()
    {
        if (_marker == null) return;

        // Кольцо идёт по часовой стрелке от верха: позиция 0 → вверх, 1 → полный круг.
        float angle = -_logic.Position * 360f;
        float radius = _ringSize * 0.5f - _ringThickness * 0.5f;
        float rad = angle * Mathf.Deg2Rad;
        _marker.anchoredPosition = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * radius;
    }

    private void SetVisible(bool visible)
    {
        if (_canvas != null) _canvas.gameObject.SetActive(visible);
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("ReloadMinigameCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 120; // выше инвентаря

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        var rootObject = new GameObject("Root", typeof(RectTransform));
        rootObject.transform.SetParent(canvasObject.transform, false);
        _root = rootObject.GetComponent<RectTransform>();
        _root.anchorMin = new Vector2(0.5f, 0.5f);
        _root.anchorMax = new Vector2(0.5f, 0.5f);
        _root.pivot = new Vector2(0.5f, 0.5f);
        _root.sizeDelta = new Vector2(_ringSize, _ringSize);

        _ringA = CreateImage("Ring", _root, _ringColor);
        _zoneA = CreateImage("Zone", _root, _zoneColor);
        _ringA.texture = BuildRingTexture();
        _zoneA.texture = BuildRingTexture();

        var markerObject = new GameObject("Marker", typeof(RectTransform), typeof(Image));
        markerObject.transform.SetParent(_root, false);
        _marker = markerObject.GetComponent<RectTransform>();
        _marker.anchorMin = new Vector2(0.5f, 0.5f);
        _marker.anchorMax = new Vector2(0.5f, 0.5f);
        _marker.pivot = new Vector2(0.5f, 0.5f);
        _marker.sizeDelta = new Vector2(_ringThickness * 0.7f, _ringThickness * 0.7f);
        Image marker = markerObject.GetComponent<Image>();
        marker.sprite = GetCircleSprite();
        marker.color = _markerColor;
        marker.raycastTarget = false;

        _prompt = CreateText("Prompt", canvasObject.transform);
    }

    private static RawImage CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        RawImage image = go.GetComponent<RawImage>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text CreateText(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        TMP_Text text = go.GetComponent<TextMeshProUGUI>();
        text.color = _textColor;
        text.fontSize = 24f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -_ringSize * 0.5f - 34f);
        rect.sizeDelta = new Vector2(560f, 40f);
        return text;
    }

    // Пустое кольцо (все сегменты альфа 1) — база под зону.
    private Texture2D BuildRingTexture()
    {
        return BuildRingPixels(_ => 1f);
    }

    private const float Tau = Mathf.PI * 2f;

    // Строит кольцевую маску: для каждого пикселя считаем полярный угол, кладём альфу.
    private void BuildZoneTexture(float center, float halfWidth)
    {
        float start = center - halfWidth;
        float end = center + halfWidth;

        Texture2D tex = BuildRingPixels(angle01 =>
        {
            // Кольцо начинается сверху и идёт по часовой: позиция 0 → угол 0 (верх).
            if (start >= 0f && end <= 1f)
                return angle01 >= start && angle01 <= end ? 1f : 0f;

            // Зона переходит через 0 (середину сверху): две обёрнутые дуги.
            bool wrapped = angle01 >= start + 1f || angle01 <= end;
            return wrapped ? 1f : 0f;
        });

        if (_zoneA != null) _zoneA.texture = tex;
    }

    private Texture2D BuildRingPixels(System.Func<float, float> angleMask)
    {
        int size = Mathf.Max(32, _textureSize);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ReloadRing" };
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float radiusOuter = size * 0.5f;
        float radiusInner = radiusOuter - _ringThickness * (size / _ringSize);
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = 0f;
                if (dist >= radiusInner && dist <= radiusOuter)
                {
                    // atan2(dx, dy): 0 сверху, растёт по часовой. Нормируем в 0..1.
                    float ang = Mathf.Atan2(dx, dy);
                    if (ang < 0f) ang += Tau;
                    alpha = angleMask(ang / Tau);
                }

                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    private static Sprite _circleSprite;

    private static Sprite GetCircleSprite()
    {
        if (_circleSprite != null) return _circleSprite;

        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ReloadMarkerDot" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                byte a = (byte)(Mathf.Clamp01(1f - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;

        _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        _circleSprite.name = "ReloadMarkerDot";
        _circleSprite.hideFlags = HideFlags.HideAndDontSave;
        return _circleSprite;
    }
}
