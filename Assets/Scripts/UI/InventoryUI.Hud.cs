using TMPro;
using UnityEngine;
using UnityEngine.UI;

// InventoryUI, часть HUD: слева внизу слот «в руках» со стрелками смены оружия,
// справа внизу револьвер с патронами. HUD живёт на отдельном канвасе, без подложек,
// поэтому виден и при закрытом инвентаре; курсор не открывает и не блокирует.
public partial class InventoryUI
{
    // Размеры в пространстве UiTheme.UiReferenceResolution (1920x1080).
    private const float HudSlotSize = 120f;
    private const float HudArrowWidth = 44f;
    private const float HudArrowHeight = 44f;
    private const float HudEdgeMargin = 56f;
    // Подпись HUD: тот же серый, что в референсе, без разрядки.
    private static readonly Color HudLabelColor = new Color32(0xC8, 0xC8, 0xC8, 0xFF);
    // Счётчик патронов и иконки блока оружия — серый референса (яркость ~173).
    private static readonly Color HudAmmoColor = new Color32(0xAD, 0xAD, 0xAD, 0xFF);

    // Блок оружия справа внизу — компактный виджет как в HUD-референсе 1312x133
    // (пересчёт в 1920x1080: ×1.46): весь блок ~188x66, револьвер 120x61,
    // патрон 7x18, текст 5/5 ~30pt.
    private const float HudRevolverWidth = 120f;
    private const float HudRevolverHeight = 61f;
    private const float HudRevolverLeft = 68f;
    private const float HudRevolverBottom = 5f;
    private const float HudCartridgeWidth = 10f;
    private const float HudCartridgeHeight = 23f;
    private const float HudCartridgeLeft = 45f;
    private const float HudCartridgeBottom = 2f;
    private const float HudAmmoTextRight = 38f;
    private const float HudAmmoTextBottom = 0f;
    private const float HudAmmoFontSize = 30f;

    // Схематичные иконки HUD: заметно крупнее инвентарных, поэтому отдельные фигуры.
    private const string HudRevolverIconId = "revolver_hud";
    private const string HudCartridgeIconId = "cartridge";

    private Canvas _hudCanvas;
    private Image _hudHandBackground;
    private Image _hudHandIcon;
    private TMP_Text _hudHandName;

    private RectTransform _hudRevolverCard;
    private Image _hudRevolverIcon;
    private Image _hudCartridgeIcon;
    private TMP_Text _hudAmmoText;

    // Патроны меняются каждый выстрел, а смены оружия без события нет — опрашиваем в Update.
    // Кэш последних значений не даёт пересобирать текст TMP на каждом кадре.
    private WeaponController _hudWeaponController;
    private bool _hudRevolverVisible;
    private int _hudAmmoCurrent = -1;
    private int _hudAmmoMax = -1;
    private bool _hudReloading;

    // Какой из трёх быстрых слотов показан в HUD; стрелки его переключают.
    private int _hudQuickIndex;

    // Спрайт стрелки генерируется один раз на всё приложение.
    private static Sprite _triangleSprite;

    private void BuildHud()
    {
        var canvasObject = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _hudCanvas = canvasObject.GetComponent<Canvas>();
        _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Ниже панели инвентаря (100): открытый инвентарь перекрывает HUD.
        _hudCanvas.sortingOrder = 80;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        // HUD и инвентарь живут в одной системе координат (1920×1080).
        scaler.referenceResolution = UiTheme.UiReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildHudHand(canvasObject.transform);
        BuildHudRevolver(canvasObject.transform);
    }

    // Слот в руках: стрелки по бокам от иконки и подпись под ней. Подложек нет —
    // на экране только значки, как в референсе HUD.
    private void BuildHudHand(Transform parent)
    {
        var handObject = new GameObject("HandSlot", typeof(RectTransform), typeof(Image));
        handObject.transform.SetParent(parent, false);

        RectTransform handRect = handObject.GetComponent<RectTransform>();
        handRect.anchorMin = Vector2.zero;
        handRect.anchorMax = Vector2.zero;
        handRect.pivot = Vector2.zero;
        // Иконка стоит над подписью, поэтому слот поднят от нижнего края.
        handRect.anchoredPosition = new Vector2(HudEdgeMargin + HudArrowWidth + 10f, HudEdgeMargin + 26f);
        handRect.sizeDelta = new Vector2(HudSlotSize, HudSlotSize);

        // Контейнер прозрачный: только ловит клики, если понадобится.
        _hudHandBackground = handObject.GetComponent<Image>();
        _hudHandBackground.sprite = GetSolidSprite();
        _hudHandBackground.color = new Color(0f, 0f, 0f, 0f);
        _hudHandBackground.raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(handObject.transform, false);
        Stretch(iconObject.GetComponent<RectTransform>(), 4f);

        _hudHandIcon = iconObject.GetComponent<Image>();
        _hudHandIcon.raycastTarget = false;
        _hudHandIcon.preserveAspect = true;

        _hudHandName = CreateText("HandName", parent);
        _hudHandName.text = "Пусто";
        _hudHandName.fontSize = 22f;
        _hudHandName.characterSpacing = 0f;
        _hudHandName.color = HudLabelColor;
        _hudHandName.alignment = TextAlignmentOptions.BottomLeft;

        RectTransform nameRect = _hudHandName.rectTransform;
        nameRect.anchorMin = Vector2.zero;
        nameRect.anchorMax = Vector2.zero;
        nameRect.pivot = Vector2.zero;
        nameRect.anchoredPosition = new Vector2(HudEdgeMargin + HudArrowWidth + 10f, HudEdgeMargin - 20f);
        nameRect.sizeDelta = new Vector2(420f, 32f);

        // Маленький «+» над иконкой — метка предмета в руках, как в референсе.
        TMP_Text plus = CreateText("Plus", parent);
        plus.text = "+";
        plus.fontSize = 26f;
        plus.color = UiTheme.TextDim;
        plus.alignment = TextAlignmentOptions.Center;
        RectTransform plusRect = plus.rectTransform;
        plusRect.anchorMin = Vector2.zero;
        plusRect.anchorMax = Vector2.zero;
        plusRect.pivot = new Vector2(0.5f, 0f);
        plusRect.anchoredPosition = new Vector2(HudEdgeMargin + HudArrowWidth + 10f + HudSlotSize * 0.5f,
            HudEdgeMargin + 26f + HudSlotSize + 8f);
        plusRect.sizeDelta = new Vector2(40f, 30f);

        // Стрелки по бокам слота: левая — предыдущий быстрый слот, правая — следующий.
        float arrowY = HudEdgeMargin + 26f + (HudSlotSize - HudArrowHeight) * 0.5f;
        BuildHudArrow(parent, "Prev", HudEdgeMargin, arrowY, -1);
        float nextX = HudEdgeMargin + HudArrowWidth + 10f + HudSlotSize + 10f;
        BuildHudArrow(parent, "Next", nextX, arrowY, 1);
    }

    private void BuildHudArrow(Transform parent, string name, float x, float y, int direction)
    {
        var arrowObject = new GameObject(name + "Arrow", typeof(RectTransform), typeof(Image), typeof(Button));
        arrowObject.transform.SetParent(parent, false);

        RectTransform rect = arrowObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(HudArrowWidth, HudArrowHeight);

        // Подложка прозрачная, но кликабельная: нажимать надо по самой стрелке.
        Image background = arrowObject.GetComponent<Image>();
        background.sprite = GetSolidSprite();
        background.color = new Color(0f, 0f, 0f, 0f);
        background.raycastTarget = true;

        Button button = arrowObject.GetComponent<Button>();
        button.targetGraphic = background;
        int step = direction;
        button.onClick.AddListener(() => CycleHandWeapon(step));

        // Залитый треугольник: направление задаётся поворотом спрайта.
        var glyphObject = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        glyphObject.transform.SetParent(arrowObject.transform, false);

        Image glyph = glyphObject.GetComponent<Image>();
        glyph.sprite = GetTriangleSprite();
        glyph.color = UiTheme.Text;
        glyph.raycastTarget = false;

        RectTransform glyphRect = glyphObject.GetComponent<RectTransform>();
        glyphRect.anchorMin = new Vector2(0.5f, 0.5f);
        glyphRect.anchorMax = new Vector2(0.5f, 0.5f);
        glyphRect.pivot = new Vector2(0.5f, 0.5f);
        glyphRect.sizeDelta = new Vector2(26f, 30f);
        glyphRect.anchoredPosition = Vector2.zero;
        glyphRect.localRotation = Quaternion.Euler(0f, 0f, direction > 0 ? -90f : 90f);
    }

    // Треугольник-стрелка (смотрит вверх) — генерируется один раз.
    private static Sprite GetTriangleSprite()
    {
        if (_triangleSprite != null) return _triangleSprite;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UI_Triangle"
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            // Верхняя строка — вершина, нижняя — основание: спрайт смотрит вверх.
            float halfWidth = ((size - 1 - y) / (float)(size - 1)) * (size * 0.5f);
            float center = (size - 1) * 0.5f;
            for (int x = 0; x < size; x++)
            {
                bool inside = Mathf.Abs(x - center) <= halfWidth;
                pixels[y * size + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        _triangleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        _triangleSprite.name = "UI_Triangle";
        return _triangleSprite;
    }

    // Блок оружия справа внизу как на референсе: крупный револьвер, слева от него
    // патрон и счётчик «5/5» на одном уровне с нижней частью ствола.
    private void BuildHudRevolver(Transform parent)
    {
        var cardObject = new GameObject("RevolverCard", typeof(RectTransform));
        cardObject.transform.SetParent(parent, false);

        _hudRevolverCard = cardObject.GetComponent<RectTransform>();
        _hudRevolverCard.anchorMin = new Vector2(1f, 0f);
        _hudRevolverCard.anchorMax = new Vector2(1f, 0f);
        _hudRevolverCard.pivot = new Vector2(1f, 0f);
        _hudRevolverCard.anchoredPosition = new Vector2(-HudEdgeMargin, HudEdgeMargin);
        _hudRevolverCard.sizeDelta = new Vector2(HudRevolverLeft + HudRevolverWidth,
            HudRevolverHeight + HudRevolverBottom);

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(cardObject.transform, false);

        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0f);
        iconRect.anchorMax = new Vector2(0f, 0f);
        iconRect.pivot = new Vector2(0f, 0f);
        iconRect.anchoredPosition = new Vector2(HudRevolverLeft, HudRevolverBottom);
        iconRect.sizeDelta = new Vector2(HudRevolverWidth, HudRevolverHeight);

        _hudRevolverIcon = iconObject.GetComponent<Image>();
        _hudRevolverIcon.raycastTarget = false;
        _hudRevolverIcon.preserveAspect = true;
        _hudRevolverIcon.color = HudAmmoColor;
        // Иконка рисуется в фоне; готовая подставится через RefreshHud по событию IconReady.
        if (ItemIconFactory.TryGet(HudRevolverIconId, out Sprite revolverIcon)) _hudRevolverIcon.sprite = revolverIcon;

        // Патрон стоит вертикально над числом, слева под стволом — как на референсе.
        var cartridgeObject = new GameObject("Cartridge", typeof(RectTransform), typeof(Image));
        cartridgeObject.transform.SetParent(cardObject.transform, false);

        RectTransform cartridgeRect = cartridgeObject.GetComponent<RectTransform>();
        cartridgeRect.anchorMin = new Vector2(0f, 0f);
        cartridgeRect.anchorMax = new Vector2(0f, 0f);
        cartridgeRect.pivot = new Vector2(0f, 0f);
        cartridgeRect.sizeDelta = new Vector2(HudCartridgeWidth, HudCartridgeHeight);
        cartridgeRect.anchoredPosition = new Vector2(HudCartridgeLeft, HudCartridgeBottom);

        _hudCartridgeIcon = cartridgeObject.GetComponent<Image>();
        _hudCartridgeIcon.raycastTarget = false;
        _hudCartridgeIcon.preserveAspect = true;
        _hudCartridgeIcon.color = HudAmmoColor;
        if (ItemIconFactory.TryGet(HudCartridgeIconId, out Sprite cartridgeIcon)) _hudCartridgeIcon.sprite = cartridgeIcon;

        _hudAmmoText = CreateText("Ammo", cardObject.transform);
        _hudAmmoText.fontSize = HudAmmoFontSize;
        _hudAmmoText.fontStyle = FontStyles.Normal;
        _hudAmmoText.color = HudAmmoColor;
        _hudAmmoText.alignment = TextAlignmentOptions.BottomRight;

        RectTransform ammoRect = _hudAmmoText.rectTransform;
        ammoRect.anchorMin = new Vector2(0f, 0f);
        ammoRect.anchorMax = new Vector2(0f, 0f);
        ammoRect.pivot = new Vector2(1f, 0f);
        ammoRect.sizeDelta = new Vector2(120f, 60f);
        ammoRect.anchoredPosition = new Vector2(HudAmmoTextRight, HudAmmoTextBottom);

        _hudRevolverCard.gameObject.SetActive(false);
    }

    // Событий смены оружия нет: подписи/иконку обновляем по событиям инвентаря.
    private void RefreshHud()
    {
        if (_hudHandIcon == null) return;

        ItemData hand = null;
        Inventory inventory = InventoryService.Instance != null ? InventoryService.Instance.Inventory : null;
        if (inventory != null)
        {
            InventorySlot slot = inventory.GetQuickSlot(_hudQuickIndex);
            if (slot != null && !slot.IsEmpty) hand = slot.Item;
        }

        Sprite sprite = null;
        if (hand != null)
        {
            // Ассет главнее процедурной иконки — её не надо ждать.
            sprite = hand.Icon;
            if (sprite == null) ItemIconFactory.TryGet(hand.Id, out sprite);
        }

        // Хромированные иконки HUD рисуются в фоне тоже: подставляем, когда станут готовы.
        if (_hudRevolverIcon != null && _hudRevolverIcon.sprite == null &&
            ItemIconFactory.TryGet(HudRevolverIconId, out Sprite revolverIcon)) _hudRevolverIcon.sprite = revolverIcon;
        if (_hudCartridgeIcon != null && _hudCartridgeIcon.sprite == null &&
            ItemIconFactory.TryGet(HudCartridgeIconId, out Sprite cartridgeIcon)) _hudCartridgeIcon.sprite = cartridgeIcon;

        _hudHandIcon.sprite = sprite;
        _hudHandIcon.enabled = sprite != null;
        _hudHandIcon.color = UiTheme.Text;
        // Пустой слот не подписываем: на светлом полу текст «Пусто» только мешает.
        _hudHandName.enabled = hand != null;
        if (hand != null) _hudHandName.text = hand.DisplayName;

        UpdateHudRevolver();
    }

    // Кадровый опрос блока револьвера: патроны тратятся выстрелами, без события.
    private void UpdateHudRevolver()
    {
        if (_hudRevolverCard == null) return;

        WeaponController weapon = ResolveHudWeapon();
        // Револьвер — оружие по умолчанию: блок показываем и без надетого предмета в инвентаре,
        // чтобы HUD не пустел в демо.
        bool visible = weapon != null && weapon.ActiveWeapon != null &&
                       weapon.ActiveWeapon.WeaponId == WeaponController.RevolverId;

        if (visible != _hudRevolverVisible)
        {
            _hudRevolverVisible = visible;
            _hudRevolverCard.gameObject.SetActive(visible);
        }

        if (!visible) return;

        WeaponLogic logic = weapon.ActiveLogic;
        int current = logic != null ? logic.InMagazine : 0;
        int max = logic != null ? logic.MagazineSize : 0;
        bool reloading = logic != null && logic.IsReloading;

        // Пустой магазин и ноль патронов в инвентаре — показываем «0/0», а не «0/6».
        if (current <= 0 && weapon.ReserveAmmo <= 0) max = 0;

        if (current == _hudAmmoCurrent && max == _hudAmmoMax && reloading == _hudReloading) return;

        _hudAmmoCurrent = current;
        _hudAmmoMax = max;
        _hudReloading = reloading;
        _hudAmmoText.text = reloading ? "…" : current + "/" + max;
    }

    private WeaponController ResolveHudWeapon()
    {
        if (_hudWeaponController != null) return _hudWeaponController;
        _hudWeaponController = FindFirstObjectByType<WeaponController>();
        return _hudWeaponController;
    }

    // Стрелки HUD переключают показанный быстрый слот (их 3, как «ЭКИПИРОВАНО» в инвентаре).
    private void CycleHandWeapon(int direction)
    {
        if (direction == 0) return;

        int count = Inventory.QuickSlotsCount;
        int step = direction > 0 ? 1 : count - 1;
        _hudQuickIndex = ((_hudQuickIndex + step) % count + count) % count;
        RefreshHud();
    }
}
