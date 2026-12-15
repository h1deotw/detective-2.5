using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Окно диалога: реплика NPC и кнопки-ответы внизу по центру экрана.
// Строится целиком в рантайме, поэтому префабы и сцену править не нужно.
// Мышь — клик по кнопке; клавиатура — ↑/↓ выбор, Enter/Space подтверждение.
// Финальная реплика без ответов закрывается по Enter/Space/E или клику.
// Это только вид: логику ведёт DialoguePresenter через события.
public class DialogueUI : MonoBehaviour
{
    private const int MaxChoices = 5;

    [Header("Цвета (нуар-ротоскоп)")]
    [SerializeField] private Color _panelColor = new Color(0.06f, 0.07f, 0.08f, 0.95f);
    [SerializeField] private Color _lineColor = new Color(0.88f, 0.88f, 0.84f, 1f);
    [SerializeField] private Color _buttonColor = new Color(0.15f, 0.16f, 0.17f, 1f);
    [SerializeField] private Color _buttonColorSelected = new Color(0.34f, 0.33f, 0.30f, 1f);
    [SerializeField] private Color _buttonTextColor = new Color(0.86f, 0.86f, 0.82f, 1f);
    [SerializeField] private Color _hintColor = new Color(0.62f, 0.62f, 0.58f, 1f);

    [Header("Раскладка")]
    [SerializeField] private float _panelWidth = 1040f;
    [SerializeField] private float _lineHeight = 110f;
    [SerializeField] private float _buttonHeight = 52f;
    [SerializeField] private float _buttonSpacing = 10f;
    [SerializeField] private float _bottomMargin = 44f;

    // Выбран ответ (индекс) — кнопкой или клавиатурой.
    public event Action<int> ChoiceSelected;
    // Игрок просит закрыть финальную реплику.
    public event Action ContinueRequested;
    // Игрок закрывает диалог целиком (Esc).
    public event Action CancelRequested;

    private Canvas _canvas;
    private RectTransform _panel;
    private TMP_Text _lineText;
    private TMP_Text _hintText;
    private readonly List<Button> _buttons = new List<Button>(MaxChoices);
    private readonly List<Image> _buttonImages = new List<Image>(MaxChoices);

    private int _selected;
    private bool _allowContinue;
    private bool _visible;
    private int _openedFrame;

    public bool IsVisible => _visible;

    private void Awake()
    {
        BuildCanvas();
        _canvas.gameObject.SetActive(false);
    }

    // Показать узел. choices пустой -> финальная реплика (закрытие по Enter/Space/E/клику).
    public void Show(string npcLine, IList<string> choices)
    {
        _canvas.gameObject.SetActive(true);
        _visible = true;
        _openedFrame = Time.frameCount;

        _lineText.text = npcLine ?? string.Empty;
        _allowContinue = choices == null || choices.Count == 0;

        int count = _allowContinue ? 0 : Mathf.Min(choices.Count, MaxChoices);
        for (int i = 0; i < _buttons.Count; i++)
            _buttons[i].gameObject.SetActive(i < count);

        for (int i = 0; i < count; i++)
        {
            TMP_Text label = _buttons[i].GetComponentInChildren<TMP_Text>();
            label.text = choices[i];
        }

        _hintText.text = _allowContinue
            ? "ENTER / SPACE / E / клик — закрыть"
            : "↑/↓ — выбор, ENTER / SPACE — подтвердить, мышь — клик";

        _selected = 0;
        ApplySelection();
        LayoutPanel(count);
    }

    public void Hide()
    {
        _visible = false;
        if (_canvas != null) _canvas.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!_visible) return;
        // Пауза открыта — реплики и варианты ответа не листаем.
        if (UiInputLock.Blocked) return;
        // Кадр открытия пропускаем: тот же E, что открыл диалог, не должен его закрыть.
        if (Time.frameCount == _openedFrame) return;

        Keyboard keyboard = Keyboard.current;

        // Esc закрывает диалог целиком; следующее нажатие Esc уже откроет паузу.
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            CancelRequested?.Invoke();
            return;
        }

        if (_allowContinue)
        {
            // Клавишу E обрабатывает сам NPC (через EE), чтобы диалог можно было
            // открыть/закрыть одним и тем же взаимодействием, не выходя из радиуса.
            bool keyClose = keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
            bool clickClose = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

            if (keyClose || clickClose) ContinueRequested?.Invoke();
            return;
        }

        if (_buttons.Count == 0) return;

        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame) MoveSelection(-1);
            if (keyboard.downArrowKey.wasPressedThisFrame) MoveSelection(1);

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            {
                ChoiceSelected?.Invoke(_selected);
                return;
            }
        }

        // Мышь: щёлкать можно только по активным кнопкам.
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TrySelectUnderPointer();
        }
    }

    private void MoveSelection(int delta)
    {
        int count = ActiveButtonCount();
        if (count <= 0) return;

        _selected = (_selected + delta + count) % count;
        ApplySelection();
    }

    private int ActiveButtonCount()
    {
        int count = 0;
        for (int i = 0; i < _buttons.Count; i++)
            if (_buttons[i].gameObject.activeSelf) count++;
        return count;
    }

    private void ApplySelection()
    {
        for (int i = 0; i < _buttonImages.Count; i++)
        {
            if (!_buttons[i].gameObject.activeSelf) continue;
            _buttonImages[i].color = i == _selected ? _buttonColorSelected : _buttonColor;
        }
    }

    // Клик по кнопке (или просто наведение в момент нажатия) выбирает ответ.
    private void TrySelectUnderPointer()
    {
        for (int i = 0; i < _buttons.Count; i++)
        {
            if (!_buttons[i].gameObject.activeSelf) continue;
            if (_buttons[i].gameObject == null) continue;

            RectTransform rect = _buttons[i].GetComponent<RectTransform>();
            if (RectTransformUtility.RectangleContainsScreenPoint(rect, Mouse.current.position.ReadValue(), null))
            {
                _selected = i;
                ApplySelection();
                ChoiceSelected?.Invoke(i);
                return;
            }
        }
    }

    private void LayoutPanel(int choiceCount)
    {
        float height = _lineHeight + 30f + choiceCount * (_buttonHeight + _buttonSpacing) + 46f;
        _panel.sizeDelta = new Vector2(_panelWidth, Mathf.Max(height, _lineHeight + 76f));

        // Позиции кнопок: сверху вниз под репликой.
        float y = -(_lineHeight + 20f);
        for (int i = 0; i < _buttons.Count; i++)
        {
            if (!_buttons[i].gameObject.activeSelf) continue;
            RectTransform rect = _buttons[i].GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, y);
            y -= _buttonHeight + _buttonSpacing;
        }
    }

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("DialogueCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 110; // выше инвентаря (100)

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildPanel(canvasObject.transform);
    }

    private void BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        _panel = panelObject.GetComponent<RectTransform>();
        _panel.anchorMin = new Vector2(0.5f, 0f);
        _panel.anchorMax = new Vector2(0.5f, 0f);
        _panel.pivot = new Vector2(0.5f, 0f);
        _panel.anchoredPosition = new Vector2(0f, _bottomMargin);
        _panel.sizeDelta = new Vector2(_panelWidth, _lineHeight + 76f);

        Image bg = panelObject.GetComponent<Image>();
        bg.color = _panelColor;
        bg.raycastTarget = true;

        BuildLine(_panel);
        BuildButtons(_panel);
        BuildHint(_panel);
    }

    private void BuildLine(RectTransform parent)
    {
        _lineText = CreateText("Line", parent, _lineColor, 30f, FontStyles.Normal);
        _lineText.alignment = TextAlignmentOptions.TopLeft;
        _lineText.textWrappingMode = TextWrappingModes.Normal;

        RectTransform rect = _lineText.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(28f, 0f);
        rect.offsetMax = new Vector2(-28f, -18f);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, _lineHeight);
    }

    private void BuildButtons(RectTransform parent)
    {
        for (int i = 0; i < MaxChoices; i++)
        {
            var buttonObject = new GameObject("Choice" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(28f, 0f);
            rect.offsetMax = new Vector2(-28f, 0f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, _buttonHeight);

            Image image = buttonObject.GetComponent<Image>();
            image.color = _buttonColor;
            image.raycastTarget = true;
            _buttonImages.Add(image);

            Button button = buttonObject.GetComponent<Button>();
            int index = i;
            button.onClick.AddListener(() => TriggerChoice(index));
            _buttons.Add(button);

            TMP_Text label = CreateText("Label", rect, _buttonTextColor, 24f, FontStyles.Normal);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(16f, 0f);
            labelRect.offsetMax = new Vector2(-16f, 0f);

            buttonObject.SetActive(false);
        }
    }

    private void BuildHint(RectTransform parent)
    {
        _hintText = CreateText("Hint", parent, _hintColor, 18f, FontStyles.Normal);
        _hintText.alignment = TextAlignmentOptions.BottomRight;

        RectTransform rect = _hintText.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-24f, 12f);
        rect.sizeDelta = new Vector2(760f, 26f);
    }

    private void TriggerChoice(int index)
    {
        if (!_buttons[index].gameObject.activeSelf) return;
        if (Time.frameCount == _openedFrame) return;

        _selected = index;
        ApplySelection();
        ChoiceSelected?.Invoke(index);
    }

    private TMP_Text CreateText(string name, Transform parent, Color color, float size, FontStyles style)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.color = color;
        text.fontSize = size;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }
}
