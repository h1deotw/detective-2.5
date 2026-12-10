using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// InventoryUI, часть HUD: слева внизу слот «в руках» и две стрелки смены оружия,
// справа внизу карточка револьвера с патронами. HUD живёт на отдельном канвасе,
// поэтому виден и при закрытом инвентаре; курсор не открывает и не блокирует.
public partial class InventoryUI
{
    private const float HudSlotSize = 96f;
    private const float HudArrowWidth = 34f;
    private const float HudArrowHeight = 30f;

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
    private readonly List<int> _hudWeaponSlots = new List<int>(8);
    private bool _hudRevolverVisible;
    private int _hudAmmoCurrent = -1;
    private int _hudAmmoMax = -1;
    private bool _hudReloading;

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
        scaler.referenceResolution = UiTheme.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildHudHand(canvasObject.transform);
        BuildHudRevolver(canvasObject.transform);
    }

    // Слот в руках: иконка предмета плюс подпись с именем над ним, стрелки — справа от слота.
    private void BuildHudHand(Transform parent)
    {
        var handObject = new GameObject("HandSlot", typeof(RectTransform), typeof(Image));
        handObject.transform.SetParent(parent, false);

        RectTransform handRect = handObject.GetComponent<RectTransform>();
        handRect.anchorMin = Vector2.zero;
        handRect.anchorMax = Vector2.zero;
        handRect.pivot = Vector2.zero;
        handRect.anchoredPosition = new Vector2(PanelPadding, PanelPadding);
        handRect.sizeDelta = new Vector2(HudSlotSize, HudSlotSize);

        _hudHandBackground = handObject.GetComponent<Image>();
        _hudHandBackground.sprite = GetSolidSprite();
        _hudHandBackground.color = _slotColor;
        _hudHandBackground.raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(handObject.transform, false);
        Stretch(iconObject.GetComponent<RectTransform>(), 8f);

        _hudHandIcon = iconObject.GetComponent<Image>();
        _hudHandIcon.raycastTarget = false;
        _hudHandIcon.preserveAspect = true;

        _hudHandName = CreateText("HandName", parent);
        _hudHandName.text = "Пусто";
        _hudHandName.fontSize = 14f;
        _hudHandName.alignment = TextAlignmentOptions.BottomLeft;

        RectTransform nameRect = _hudHandName.rectTransform;
        nameRect.anchorMin = Vector2.zero;
        nameRect.anchorMax = Vector2.zero;
        nameRect.pivot = Vector2.zero;
        nameRect.anchoredPosition = new Vector2(PanelPadding, PanelPadding + HudSlotSize + 6f);
        nameRect.sizeDelta = new Vector2(220f, 20f);

        // Стрелки стоят вплотную к слоту: верхняя — предыдущее оружие, нижняя — следующее.
        float arrowX = PanelPadding + HudSlotSize + 8f;
        BuildHudArrow(parent, "Prev", arrowX, PanelPadding + HudArrowHeight + 8f, -1);
        BuildHudArrow(parent, "Next", arrowX, PanelPadding, 1);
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

        Image background = arrowObject.GetComponent<Image>();
        background.sprite = GetSolidSprite();
        background.color = _slotColor;

        Button button = arrowObject.GetComponent<Button>();
        button.targetGraphic = background;
        int step = direction;
        button.onClick.AddListener(() => CycleHandWeapon(step));

        // Стрелка — два штриха «галочкой»; для «вниз» контейнер просто переворачивается.
        var glyph = new GameObject("Glyph", typeof(RectTransform));
        glyph.transform.SetParent(arrowObject.transform, false);
        Stretch(glyph.GetComponent<RectTransform>(), 0f);
        glyph.transform.localRotation = Quaternion.Euler(0f, 0f, direction > 0 ? 180f : 0f);

        CreateHudArrowStroke(glyph.transform, -1f);
        CreateHudArrowStroke(glyph.transform, 1f);
    }

    private void CreateHudArrowStroke(Transform parent, float side)
    {
        var strokeObject = new GameObject("Stroke", typeof(RectTransform), typeof(Image));
        strokeObject.transform.SetParent(parent, false);

        Image image = strokeObject.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = _textColor;
        image.raycastTarget = false;

        RectTransform rect = strokeObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(3f, 14f);
        rect.anchoredPosition = new Vector2(side * 4f, -2f);
        rect.localRotation = Quaternion.Euler(0f, 0f, side * 45f);
    }

    // Карточка револьвера: крупная иконка оружия и патроны с иконкой патрона.
    private void BuildHudRevolver(Transform parent)
    {
        var cardObject = new GameObject("RevolverCard", typeof(RectTransform), typeof(Image));
        cardObject.transform.SetParent(parent, false);

        _hudRevolverCard = cardObject.GetComponent<RectTransform>();
        _hudRevolverCard.anchorMin = new Vector2(1f, 0f);
        _hudRevolverCard.anchorMax = new Vector2(1f, 0f);
        _hudRevolverCard.pivot = new Vector2(1f, 0f);
        _hudRevolverCard.anchoredPosition = new Vector2(-PanelPadding, PanelPadding);
        _hudRevolverCard.sizeDelta = new Vector2(184f, 96f);

        Image background = cardObject.GetComponent<Image>();
        background.sprite = GetSolidSprite();
        background.color = _panelColor;
        background.raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(cardObject.transform, false);

        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0f);
        iconRect.anchorMax = new Vector2(0f, 1f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(104f, 0f);
        iconRect.anchoredPosition = new Vector2(8f, 0f);

        _hudRevolverIcon = iconObject.GetComponent<Image>();
        _hudRevolverIcon.raycastTarget = false;
        _hudRevolverIcon.preserveAspect = true;
        _hudRevolverIcon.sprite = ItemIconFactory.Get(HudRevolverIconId);

        var cartridgeObject = new GameObject("Cartridge", typeof(RectTransform), typeof(Image));
        cartridgeObject.transform.SetParent(cardObject.transform, false);

        RectTransform cartridgeRect = cartridgeObject.GetComponent<RectTransform>();
        cartridgeRect.anchorMin = new Vector2(1f, 0.5f);
        cartridgeRect.anchorMax = new Vector2(1f, 0.5f);
        cartridgeRect.pivot = new Vector2(1f, 0.5f);
        cartridgeRect.sizeDelta = new Vector2(16f, 30f);
        cartridgeRect.anchoredPosition = new Vector2(-10f, 22f);

        _hudCartridgeIcon = cartridgeObject.GetComponent<Image>();
        _hudCartridgeIcon.raycastTarget = false;
        _hudCartridgeIcon.preserveAspect = true;
        _hudCartridgeIcon.color = _slotFrameColor;
        _hudCartridgeIcon.sprite = ItemIconFactory.Get(HudCartridgeIconId);

        _hudAmmoText = CreateText("Ammo", cardObject.transform);
        _hudAmmoText.fontSize = 24f;
        _hudAmmoText.fontStyle = FontStyles.Bold;
        _hudAmmoText.alignment = TextAlignmentOptions.MidlineRight;

        RectTransform ammoRect = _hudAmmoText.rectTransform;
        ammoRect.anchorMin = new Vector2(1f, 0.5f);
        ammoRect.anchorMax = new Vector2(1f, 0.5f);
        ammoRect.pivot = new Vector2(1f, 0.5f);
        ammoRect.sizeDelta = new Vector2(64f, 32f);
        ammoRect.anchoredPosition = new Vector2(-8f, -16f);

        _hudRevolverCard.gameObject.SetActive(false);
    }

    // Событий смены оружия нет: подписи/иконку обновляем по событиям инвентаря.
    private void RefreshHud()
    {
        if (_hudHandIcon == null) return;

        ItemData hand = InventoryService.Instance != null ? InventoryService.Instance.HandItem : null;
        Sprite sprite = hand != null ? ItemIconFactory.Get(hand.Id) : null;
        if (sprite == null && hand != null) sprite = hand.Icon;

        _hudHandIcon.sprite = sprite;
        _hudHandIcon.enabled = sprite != null;
        _hudHandBackground.color = hand != null ? _slotColorUsed : _slotColor;
        _hudHandName.text = hand != null ? hand.DisplayName : "Пусто";

        UpdateHudRevolver();
    }

    // Кадровый опрос карточки револьвера: патроны тратятся выстрелами, без события.
    private void UpdateHudRevolver()
    {
        if (_hudRevolverCard == null) return;

        WeaponController weapon = ResolveHudWeapon();
        bool visible = weapon != null && weapon.EquippedWeaponId == WeaponController.RevolverId;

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

    // Стрелки HUD: берут в руки оружие из сетки. Направление задаёт, с какого края списка начать,
    // поэтому при одном кандидате обе стрелки делают одно и то же.
    private void CycleHandWeapon(int direction)
    {
        if (InventoryService.Instance == null || direction == 0) return;

        Inventory inventory = InventoryService.Instance.Inventory;
        if (inventory == null) return;

        _hudWeaponSlots.Clear();
        for (int i = 0; i < inventory.Capacity; i++)
        {
            InventorySlot slot = inventory.GetSlot(i);
            if (slot == null || slot.IsEmpty || slot.Item == null) continue;
            if (slot.Item.Type != ItemType.Weapon) continue;
            _hudWeaponSlots.Add(i);
        }

        if (_hudWeaponSlots.Count == 0) return;

        int pick = direction > 0 ? 0 : _hudWeaponSlots.Count - 1;
        InventoryService.Instance.UseSlot(_hudWeaponSlots[pick]);
    }
}
