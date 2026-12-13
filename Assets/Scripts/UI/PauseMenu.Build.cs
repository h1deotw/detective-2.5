using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Сборка меню-паузы кодом в рантайме: канвас, затемнение, панель, кнопки.
// Палитра и шрифт берутся из UiTheme, чтобы меню не выбивалось из остального UI.
public partial class PauseMenu
{
    // Размеры в единицах референса 1920×1080 (тот же масштаб, что у инвентаря).
    private const float PanelWidth = 640f;
    private const float PanelBottomPadding = 34f;
    private const float ButtonWidth = 440f;
    private const float ButtonHeight = 64f;
    private const float ButtonStep = 76f;
    private const float FirstButtonTop = 150f;

    // Высота панели считается по содержимому группы: под кнопками не остаётся пустого блока.
    private static float MainPanelHeight => FirstButtonTop + ButtonHeight + ButtonStep * 2f + PanelBottomPadding;
    private static float SettingsPanelHeight => FirstSliderTop + SliderStep * 3f + 14f + ButtonHeight + PanelBottomPadding;

    private Sprite _solidSprite;
    private RectTransform _panelRect;

    private void BuildCanvas()
    {
        EnsureEventSystem();

        var canvasObject = new GameObject("PauseCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Выше инвентаря (sortingOrder 100): пауза перекрывает любые другие панели.
        canvas.sortingOrder = 200;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.UiReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _overlay = canvasObject;

        // Затемнение кадра под панелью: цвет общий с инвентарём, но полупрозрачный.
        RectTransform dim = CreateBlock("Dim", canvasObject.transform, UiTheme.Overlay);
        Image dimImage = dim.GetComponent<Image>();
        dimImage.color = new Color(UiTheme.Overlay.r, UiTheme.Overlay.g, UiTheme.Overlay.b, 0.75f);
        dimImage.raycastTarget = true;

        RectTransform panel = BuildPanel(canvasObject.transform);
        BuildMainGroup(panel);
        BuildSettingsGroup(panel);
    }

    // Кнопки работают через EventSystem: если его нет в сцене, создаём один на весь рантайм.
    private void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;

        var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(eventSystemObject);

        var module = eventSystemObject.GetComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    private RectTransform BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(PanelWidth, MainPanelHeight);
        rect.anchoredPosition = Vector2.zero;
        _panelRect = rect;

        Image image = panelObject.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = UiTheme.PanelOutline;

        // Внутренняя подложка с отступом 2 px — получается тонкая рамка.
        RectTransform fill = CreateBlock("Fill", panelObject.transform, UiTheme.PanelFill);
        fill.offsetMin = new Vector2(2f, 2f);
        fill.offsetMax = new Vector2(-2f, -2f);

        return rect;
    }

    // Панель обтягивает содержимое активной группы: главное меню ниже, настройки выше.
    private void SetPanelHeight(float height)
    {
        if (_panelRect == null) return;

        _panelRect.sizeDelta = new Vector2(PanelWidth, height);
    }

    private void BuildMainGroup(RectTransform panel)
    {
        _mainGroup = CreateGroup("Main", panel);

        TMP_Text title = CreateText("Title", _mainGroup.transform);
        title.text = "ПАУЗА";
        title.fontSize = 42f;
        title.fontStyle = FontStyles.Bold;
        title.color = UiTheme.Accent;
        title.alignment = TextAlignmentOptions.Center;
        title.characterSpacing = 14f;
        PlaceFromTop(title.rectTransform, 34f, new Vector2(PanelWidth - 48f, 52f));

        CreateButton(_mainGroup.transform, "Продолжить", FirstButtonTop, HandleContinue);
        CreateButton(_mainGroup.transform, "Настройки", FirstButtonTop + ButtonStep, HandleSettings);
        CreateButton(_mainGroup.transform, "Выход", FirstButtonTop + ButtonStep * 2f, HandleQuit);
    }

    private Button CreateButton(Transform parent, string label, float topOffset, UnityEngine.Events.UnityAction onClick)
    {
        var buttonObject = new GameObject("Button " + label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);

        PlaceFromTop(buttonObject.GetComponent<RectTransform>(), topOffset, new Vector2(ButtonWidth, ButtonHeight));

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = UiTheme.Line;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        // Подсветка тёплым (латунным) оттенком: цвет изображения умножается на тинт.
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.55f, 1.35f, 0.95f, 1f);
        colors.pressedColor = new Color(1.15f, 1.0f, 0.7f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        button.colors = colors;

        TMP_Text text = CreateText("Label", buttonObject.transform);
        text.text = label;
        text.fontSize = 26f;
        text.fontStyle = FontStyles.Bold;
        text.color = UiTheme.Text;
        text.alignment = TextAlignmentOptions.Center;
        text.characterSpacing = 6f;
        Stretch(text.rectTransform);

        button.onClick.AddListener(onClick);
        return button;
    }

    private GameObject CreateGroup(string name, Transform parent)
    {
        var group = new GameObject(name, typeof(RectTransform));
        group.transform.SetParent(parent, false);
        Stretch(group.GetComponent<RectTransform>());
        return group;
    }

    // Элемент по центру по горизонтали, отсчёт сверху панели.
    private static void PlaceFromTop(RectTransform rect, float topOffset, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, -topOffset);
    }

    // Строка слева: отсчёт и по горизонтали, и сверху — для подписей и ползунков настроек.
    private static void PlaceRow(RectTransform rect, float topOffset, float leftOffset, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(leftOffset, -topOffset);
    }

    private static void Stretch(RectTransform rect, float padding = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    // Прямоугольная заливка без текстуры: подложки, рамки, дорожки ползунков.
    private RectTransform CreateBlock(string name, Transform parent, Color color)
    {
        var blockObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        blockObject.transform.SetParent(parent, false);

        Image image = blockObject.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = color;
        image.raycastTarget = false;

        RectTransform rect = blockObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private TMP_Text CreateText(string name, Transform parent)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = UiTheme.Font;
        text.color = UiTheme.Text;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    // Белая 1×1 текстура один раз на всё меню: ею заливаются все блоки.
    private Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;

        var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "UI_Solid"
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply(false, true);

        _solidSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f);
        _solidSprite.name = "UI_Solid";
        return _solidSprite;
    }
}
