using UnityEngine;
using UnityEngine.UI;

// InventoryUI, часть затемнение: под открытым инвентарём живёт РАЗМЫТАЯ сцена.
// Камера-клон рендерит вид в 960x540, дальше два гауссовых размытия (шейдер InventoryDimBlur)
// с уменьшением до 240x136 — мягкое размытие, сквозь которое сцена читается. Сверху тёмный
// множитель, чёрная вуаль и лёгкая виньетка.
public partial class InventoryUI
{
    [Header("Затемнение под инвентарём")]
    [SerializeField] private bool _dimEnabled = true;
    // Ширина итоговой размытой текстуры: чем меньше, тем сильнее «мыло» (240 -> читаемые пятна).
    [SerializeField] private int _dimWidth = 240;
    // Радиус гаусса в текселях текущего прохода: больше — сильнее размытие.
    [SerializeField] private float _dimBlurRadius = 1.2f;
    // Потолок яркости источника перед размытием: гасит прожекторы и белые пятна.
    [SerializeField] private float _dimClampMax = 0.55f;
    // Множитель яркости размытой сцены (нейтральный, без цветного уклона).
    // Вместе с вуалью даёт итоговый множитель ~0.16: сцена угадывается, но панель главная.
    [SerializeField] private Color _dimTint = new Color(0.78f, 0.78f, 0.78f, 1f);
    // Чёрная вуаль поверх размытой сцены. Больше 0.85 — сцена пропадает в черноту.
    [SerializeField] private float _dimBlackAlpha = 0.90f;
    // Сила виньетки: 0 — нет, 1 — края полностью чёрные.
    [SerializeField] private float _dimVignette = 0.25f;

    private static Sprite _vignetteSprite;
    private const int VignetteVersion = 3;
    private static int _vignetteVersion;

    private Camera _dimCamera;
    private Camera _dimSource;
    private Material _dimBlurMaterial;
    private RenderTexture _dimSourceRt;   // 960x540 — куда рендерит камера-клон
    private RenderTexture _dimRtA;        // 480x272 — первый проход размытия
    private RenderTexture _dimRtB;        // 480x272 — второй проход размытия
    private RenderTexture _dimRtC;        // 240x136 — итог, его растягивает RawImage
    private RenderTexture _dimRtD;        // 240x136 — временная для второго размытия
    private RawImage _dimImage;
    private Image _dimVeil;
    private Image _dimVignetteImage;
    private bool _dimActive;

    // Слой затемнения: размытая сцена -> чёрная вуаль -> виньетка. Собирается под Stage,
    // поэтому весь UI рисуется поверх поверх и остаётся резким.
    private void BuildDimLayer(RectTransform panel)
    {
        var sceneObject = new GameObject("DimScene", typeof(RectTransform), typeof(RawImage));
        sceneObject.transform.SetParent(panel, false);
        sceneObject.transform.SetSiblingIndex(0);

        RectTransform sceneRect = sceneObject.GetComponent<RectTransform>();
        sceneRect.anchorMin = Vector2.zero;
        sceneRect.anchorMax = Vector2.one;
        sceneRect.offsetMin = Vector2.zero;
        sceneRect.offsetMax = Vector2.zero;

        _dimImage = sceneObject.GetComponent<RawImage>();
        _dimImage.raycastTarget = false;
        _dimImage.color = _dimTint;
        _dimImage.enabled = false;

        var veilObject = new GameObject("DimVeil", typeof(RectTransform), typeof(Image));
        veilObject.transform.SetParent(panel, false);
        veilObject.transform.SetSiblingIndex(1);

        RectTransform veilRect = veilObject.GetComponent<RectTransform>();
        veilRect.anchorMin = Vector2.zero;
        veilRect.anchorMax = Vector2.one;
        veilRect.offsetMin = Vector2.zero;
        veilRect.offsetMax = Vector2.zero;

        _dimVeil = veilObject.GetComponent<Image>();
        _dimVeil.sprite = GetSolidSprite();
        _dimVeil.color = new Color(0f, 0f, 0f, _dimBlackAlpha);
        _dimVeil.raycastTarget = false;
        _dimVeil.enabled = false;

        var vignetteObject = new GameObject("DimVignette", typeof(RectTransform), typeof(Image));
        vignetteObject.transform.SetParent(panel, false);
        vignetteObject.transform.SetSiblingIndex(2);

        RectTransform vignetteRect = vignetteObject.GetComponent<RectTransform>();
        vignetteRect.anchorMin = Vector2.zero;
        vignetteRect.anchorMax = Vector2.one;
        vignetteRect.offsetMin = Vector2.zero;
        vignetteRect.offsetMax = Vector2.zero;

        _dimVignetteImage = vignetteObject.GetComponent<Image>();
        _dimVignetteImage.sprite = GetVignetteSprite();
        _dimVignetteImage.color = new Color(0f, 0f, 0f, _dimVignette);
        _dimVignetteImage.raycastTarget = false;
        _dimVignetteImage.enabled = false;

        // Ставим цвета из инспектора (и чтобы правка чисел на лету применялась тем же методом).
        ApplyDimLook();
    }

    // Открытие: включаем слой и камеру-клон. Первый кадр может быть чёрным — сцена появится
    // со следующего кадра, для затемнения это незаметно.
    private void EnableDim()
    {
        if (!_dimEnabled)
        {
            if (_dimImage != null) _dimImage.enabled = false;
            if (_dimVeil != null) _dimVeil.enabled = false;
            if (_dimVignetteImage != null) _dimVignetteImage.enabled = false;
            _dimActive = false;
            return;
        }

        _dimActive = true;
        UpdateDim();

        if (_dimImage != null) _dimImage.enabled = true;
        if (_dimVeil != null) _dimVeil.enabled = true;
        if (_dimVignetteImage != null) _dimVignetteImage.enabled = true;
    }

    private void DisableDim()
    {
        _dimActive = false;
    }

    // Раз в кадр: подтягиваем камеру-клон под главную, рендерим сцену вручную и прогоняем
    // два гауссовых размытия с уменьшением. Ручной Render нужен, чтобы текстура была
    // актуальной в этом же кадре (камера с targetTexture иначе отрисуется в конце кадра).
    private void UpdateDim()
    {
        if (!_dimActive) return;

        if (_dimSource == null) _dimSource = Camera.main;
        if (_dimSource == null) return;

        EnsureDimCamera();
        if (_dimCamera == null) return;
        if (_dimRtC == null) return;

        Camera source = _dimSource;
        Camera target = _dimCamera;
        target.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        target.orthographic = source.orthographic;
        target.orthographicSize = source.orthographicSize;
        target.fieldOfView = source.fieldOfView;
        target.nearClipPlane = source.nearClipPlane;
        target.farClipPlane = source.farClipPlane;
        target.cullingMask = source.cullingMask;
        target.clearFlags = source.clearFlags;
        target.backgroundColor = source.backgroundColor;
        target.rect = new Rect(0f, 0f, 1f, 1f);

        target.Render();

        // 960 -> 480 (сжатие вдвое сглаживает пиксели), размытие в две стороны,
        // затем 480 -> 240 и ещё одно мягкое размытие: сцена читается, но остаётся «мылом».
        Graphics.Blit(_dimSourceRt, _dimRtA);
        BlurDim(_dimRtA, _dimRtB, 0);
        BlurDim(_dimRtB, _dimRtA, 1);
        Graphics.Blit(_dimRtA, _dimRtC);
        BlurDim(_dimRtC, _dimRtD, 0);
        BlurDim(_dimRtD, _dimRtC, 1);

        if (_dimImage != null) _dimImage.texture = _dimRtC;
    }

    // Один проход гаусса в горизонталь (pass 0) или вертикаль (pass 1).
    private void BlurDim(RenderTexture source, RenderTexture destination, int pass)
    {
        if (_dimBlurMaterial == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        _dimBlurMaterial.SetFloat("_BlurRadius", _dimBlurRadius);
        _dimBlurMaterial.SetFloat("_ClampMax", _dimClampMax);
        Graphics.Blit(source, destination, _dimBlurMaterial, pass);
    }

    // Камера-клон и цепочка RenderTexture создаются один раз и живут вместе с инвентарём.
    private void EnsureDimCamera()
    {
        if (_dimCamera == null)
        {
            var cameraObject = new GameObject("InventoryDimCamera");
            cameraObject.transform.SetParent(transform, false);
            _dimCamera = cameraObject.AddComponent<Camera>();
            _dimCamera.enabled = false; // рендерим вручную из UpdateDim
            _dimCamera.clearFlags = CameraClearFlags.SolidColor;
            _dimCamera.backgroundColor = Color.black;
            _dimCamera.allowMSAA = false;
            _dimCamera.allowHDR = false;
        }

        if (_dimBlurMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("Shaders/InventoryDimBlur");
            if (shader == null) shader = Shader.Find("Hidden/InventoryDimBlur");
            if (shader != null && shader.isSupported)
            {
                _dimBlurMaterial = new Material(shader);
                _dimBlurMaterial.hideFlags = HideFlags.HideAndDontSave;
            }
        }

        if (_dimRtC == null)
        {
            int width = Mathf.Clamp(_dimWidth, 48, 480);
            int height = Mathf.Max(27, Mathf.RoundToInt(width * 9f / 16f));

            _dimSourceRt = CreateDimRt(960, 540, 24, "InventoryDimSourceRT");
            _dimRtA = CreateDimRt(width * 2, height * 2, 0, "InventoryDimRtA");
            _dimRtB = CreateDimRt(width * 2, height * 2, 0, "InventoryDimRtB");
            _dimRtC = CreateDimRt(width, height, 0, "InventoryDimRtC");
            _dimRtD = CreateDimRt(width, height, 0, "InventoryDimRtD");
        }

        if (_dimCamera.targetTexture != _dimSourceRt) _dimCamera.targetTexture = _dimSourceRt;
    }

    // Переносит числа из инспектора в собранные элементы (цвет, прозрачность, виньетку).
    private void ApplyDimLook()
    {
        if (_dimImage != null) _dimImage.color = _dimTint;
        if (_dimVeil != null) _dimVeil.color = new Color(0f, 0f, 0f, _dimBlackAlpha);
        if (_dimVignetteImage != null) _dimVignetteImage.color = new Color(0f, 0f, 0f, _dimVignette);
    }

    // Маленькая RenderTexture с билинейной фильтрацией — она и даёт «мыло» при растяжке.
    private static RenderTexture CreateDimRt(int width, int height, int depth, string name)
    {
        var rt = new RenderTexture(width, height, depth, RenderTextureFormat.Default);
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.name = name;
        rt.Create();
        return rt;
    }

    // Радиальная виньетка: прозрачный центр, чёрные края. Текстура 256x256, генерируется один раз.
    private static Sprite GetVignetteSprite()
    {
        if (_vignetteSprite != null && _vignetteVersion == VignetteVersion) return _vignetteSprite;

        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f;
                float alpha = Mathf.Clamp01((distance - 0.45f) / 0.55f);
                alpha *= alpha;
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        _vignetteSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        _vignetteSprite.name = "InventoryDimVignette";
        _vignetteVersion = VignetteVersion;
        return _vignetteSprite;
    }
}
