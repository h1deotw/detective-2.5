using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// InventoryUI, часть построения UI: полноэкранный оверлей, шапка, поляроид, быстрые слоты, сетка.
public partial class InventoryUI
{
    // Раскладка в долях панели: положение блока привязано к доле экрана (не уезжает
    // при другом разрешении), а размеры — в design px, чтобы пропорции совпадали с референсом.
    // Поляроид увеличен на +12% от референса (364×454 → 408×509 design): портрет и записка
    // читаются крупнее, пропорции рамки 718×891 сохранены.
    private const float PolaroidX = 0.0527f;
    // Поляроид поднят над подписью «ЭКИПИРОВАНО» (QuickColumnY 0.1124), как на референсе.
    private const float PolaroidY = 0.0770f;
    private const float PolaroidWidth = 408f;
    private const float PolaroidHeight = 509f;
    // Тикет здоровья пришпилен к нижнему полю поляроида: рамка шире записки на 24 px
    // с каждой стороны, слева записка выровнена по центру поляроида.
    private const float HealthX = 0.0652f;
    // Верх записки на 15 px ниже низа рамки — тот же зазор, что был до увеличения.
    private const float HealthY = 0.5622f;
    private const float HealthWidth = 360f;
    // Записка рисуется растром 1185×234 (три варианта на одном холсте), поэтому высота
    // считается от ширины по пропорции картинки. Константа — фолбэк, если спрайт не найдётся.
    private const float HealthAspectFallback = 234f / 1185f;
    // Тинт растров: приглушает бумагу до тона кадра. У рамки он выше, потому что её растр
    // темнее записки — иначе два листа читаются как разная бумага.
    private static readonly Color PolaroidTint = new Color(0.94f, 0.93f, 0.90f, 1f);
    // Записку не приглушаем: контраст бумаги и чернил уже заложен в спрайтах.
    private static readonly Color HealthTint = Color.white;
    // Растровые PNG из Resources: рамка поляроида со скрепкой и три бумажки здоровья.
    private const string PolaroidSpritePath = "UI/Inventory/polaroid_frame";
    private const string HealthSpritePrefix = "UI/Inventory/health_note_";
    private const string PortraitSpritePath = "UI/Inventory/detective_portrait";
    // Падающая тень от поляроида на записку. Полоса тени заведомо шире и длиннее бумаги,
    // а края отсекает маска самой записки (Mask по альфе PNG). Поэтому тень лежит только
    // на бумаге: не обрывается раньше её края и не свисает на фон — независимо от разрешения.
    private const float ShadowTopInset = 14f;      // от верха rect записки до видимой кромки рамки
    private const float ShadowSideOverhang = 24f;  // запас за кромки бумаги, его срезает маска
    private const float ShadowBottomOverhang = 8f; // запас ниже края бумаги, тоже срезает маска
    // Доля длины полосы с плотным ядром у кромки: без ядра тень выглядит короткой.
    private const float ShadowCoreLength = 0.30f;
    // Наклон нижней кромки рамки в растре, градусы (замер по кадру: 586 → 579 на 220 px).
    private const float ShadowAngle = 1.8f;
    // Стартовая плотность тени у самой кромки рамки: 0.65 читается, но не «грязнит» бумагу.
    private const float ShadowStrength = 0.65f;
    // Прозрачное окно под снимок внутри рамки — доли текстуры 718×891 (x 44..672, y 84..717).
    private const float PhotoLeft = 0.0613f;
    private const float PhotoRight = 0.9360f;
    private const float PhotoTop = 0.0943f;
    private const float PhotoBottom = 0.8047f;
    // Три строки «Экипировано»: подпись (номер + имя) над рамкой, внутри рамки — предмет.
    // Высота рамки равна ячейке сетки, чтобы предмет в быстром слоте и в инвентаре
    // был одного размера; иконка внутри — с тем же отступом 4 px, что и в ячейке.
    // Колонка сдвинута на +80 px к сетке: после увеличения поляроида зазор до рамки остаётся.
    private const float QuickColumnX = 0.2990f;
    private const float QuickColumnY = 0.1124f;
    private const float QuickSlotWidth = 282f;
    private const float QuickFrameHeight = GridCellSize;            // 69 — как ячейка сетки
    private const float QuickCaptionHeight = 24f;                   // хватает на кегль 18–22, как в референсе
    private const float QuickCaptionGap = 2f;
    private const float QuickRowStep = 117f;                        // подпись 24 + зазор 2 + слот 69 + отступ 22
    private const float QuickLabelHeight = 34f;                     // верх колонки под заголовок «ЭКИПИРОВАНО»
    private const float StageAspect = 1.9268f;
    // Сетка: панель 416x347 с обводкой 1 px, внутри 6x5 ячеек по 69 px без зазоров.
    // Размер совпадает с моделью Inventory.DefaultCapacity (30 ячеек, 6 колонок).
    private const int DisplayColumns = 6;
    private const int DisplayRows = 5;
    private const float GridRight = 0.1313f;
    private const float GridTop = 0.1466f;
    private const float GridPanelWidth = 416f;
    private const float GridPanelHeight = 347f;
    private const float GridInset = 1f;
    private const float GridCellSize = 69f;
    // Левый край сетки — от него же выравниваются заголовок и кнопка «Использовать».
    private const float GridLeft = 0.6521f;
    // Шестерёнка выровнена по правому краю сетки (1 − GridRight), размер по референсу.
    private const float GearRight = 0.8687f;
    private const float GearSize = 29f;
    private const float HeaderY = 0.0582f;
    private const float UseButtonY = 0.524f;
    // «B НАЗАД» цепляется правым краем: при фиксированной ширине 300 левый край
    // уходил за экран и кружок «B» обрезался. Отступ от угла экрана — как на референсе.
    private const float BackRightX = 0.9733f;
    private const float BackY = 0.9551f;

    // Кружок-обводка для подсказки геймпада, создаётся один раз на всё UI.
    private static Sprite _ringSprite;
    private static Sprite _discSprite;
    private static Sprite _polaroidShadowSprite;
    // Растровые PNG панели грузятся из Resources один раз и живут до перезагрузки домена.
    private static Sprite _polaroidSprite;
    private static Sprite _portraitSprite;
    private static Sprite _healthGreenSprite;
    private static Sprite _healthYellowSprite;
    private static Sprite _healthRedSprite;
    // Бумажка на поляроиде и игрок, чьи события HP меняют её цвет.
    private Image _healthTicketImage;
    private PlayerHealth _playerHealth;

    private void BuildCanvas()
    {
        var canvasObject = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Выше канваса полоски здоровья, чтобы панель инвентаря перекрывала его.
        _canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        // Инвентарь считается от 1920×1080: ячейки и текст крупнее, ближе к референсу.
        scaler.referenceResolution = UiTheme.UiReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        BuildPanel(canvasObject.transform);
    }

    private void BuildPanel(Transform parent)
    {
        var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        _panel = panelRect;
        // Инвентарь — полноэкранный слой поверх игры, как на референсе: чёрный оверлей без отступов.
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image background = panelObject.GetComponent<Image>();
        background.sprite = GetSolidSprite();
        // Фон панели прозрачный: темноту даёт слой Dim (размытая сцена + вуаль + виньетка).
        // raycastTarget оставляем — панель перехватывает клики и не пускает их в игру.
        background.color = new Color(0f, 0f, 0f, 0f);
        background.raycastTarget = true;

        // Под Stage лежит затемнение: живой размытый вид сцены + вуаль + виньетка.
        BuildDimLayer(panelRect);

        // Stage держит соотношение сторон референса (1158x601): доли считаются от него,
        // поэтому при широком окне раскладка не растягивается по горизонтали.
        var stageObject = new GameObject("Stage", typeof(RectTransform), typeof(AspectRatioFitter));
        stageObject.transform.SetParent(panelRect, false);

        RectTransform stage = stageObject.GetComponent<RectTransform>();
        stage.anchorMin = Vector2.zero;
        stage.anchorMax = Vector2.one;
        stage.offsetMin = Vector2.zero;
        stage.offsetMax = Vector2.zero;

        AspectRatioFitter fitter = stageObject.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = StageAspect;

        BuildHeader(stage);
        BuildGrid(stage);
        BuildQuickSlots(stage);
        BuildPortrait(stage);
        BuildDescription(stage);
        BuildUseButton(stage);
        BuildEscButton(stage);
    }

    // Шапка: только капс-заголовок цвета ржавчины и шестерёнка настроек справа.
    private void BuildHeader(RectTransform parent)
    {
        _titleText = CreateText("Title", parent);
        _titleText.text = "ИНВЕНТАРЬ";
        _titleText.fontSize = 34f;
        _titleText.characterSpacing = 6f;
        _titleText.fontStyle = FontStyles.Bold;
        _titleText.color = UiTheme.AccentRed;
        _titleText.alignment = TextAlignmentOptions.TopLeft;

        RectTransform rect = _titleText.rectTransform;
        // Заголовок по левому краю сетки — так же, как на референсе.
        PlaceTopLeft(rect, GridLeft, HeaderY, new Vector2(520f, 52f));

        BuildGearButton(parent);
    }

    private const string GearIconId = "gear";

    // Кнопка настроек: её иконка готовится в фоне, поэтому ссылка живёт в поле.
    private Image _gearImage;

    private void BuildGearButton(RectTransform parent)
    {
        var gearObject = new GameObject("GearButton", typeof(RectTransform), typeof(Image), typeof(Button));
        gearObject.transform.SetParent(parent, false);

        RectTransform rect = gearObject.GetComponent<RectTransform>();
        PlaceTopRight(rect, GearRight, HeaderY, new Vector2(GearSize, GearSize));

        Image background = gearObject.GetComponent<Image>();
        // Иконка шестерёнки — общий генератор иконок: одна текстура вместо сборки из примитивов.
        _gearImage = background;
        RefreshGearIcon();
        background.color = UiTheme.TextDim;
        background.preserveAspect = true;
        background.raycastTarget = false;
        gearObject.GetComponent<Button>().targetGraphic = background;
    }

    // Дорисовывает шестерёнку, когда фабрика закончила её в фоне.
    private void RefreshGearIcon()
    {
        if (_gearImage == null || _gearImage.sprite != null) return;
        if (ItemIconFactory.TryGet(GearIconId, out Sprite gear)) _gearImage.sprite = gear;
    }

    // Поляроид слева: растровая рамка со скрепкой; окно рамки прозрачное, под ним лежит снимок.
    private void BuildPortrait(RectTransform parent)
    {
        // Записка создаётся ПЕРВОЙ: поляроид добавится позже и перекроет её верхний край — записка «под» фото.
        RectTransform ticket = BuildHealthTicket(parent);

        var rootObject = new GameObject("Polaroid", typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);

        RectTransform rect = rootObject.GetComponent<RectTransform>();
        PlaceTopLeft(rect, PolaroidX, PolaroidY, new Vector2(PolaroidWidth, PolaroidHeight));

        Sprite frame = LoadUiSprite(PolaroidSpritePath, ref _polaroidSprite);

        // Своя тень не нужна: она уже нарисована в растре, вторая копия давала двойной контур.

        // Снимок: тёмная подложка + портрет героя. Лежит ПОД рамкой,
        // потому что окно в текстуре рамки полностью прозрачное.
        RectTransform photo = CreateBlock("Photo", rect, new Color32(0x15, 0x14, 0x13, 0xFF));
        photo.anchorMin = new Vector2(PhotoLeft, 1f - PhotoBottom);
        photo.anchorMax = new Vector2(PhotoRight, 1f - PhotoTop);
        photo.offsetMin = Vector2.zero;
        photo.offsetMax = Vector2.zero;

        // Портрет героя (кроп без белых полей под пропорции окна); без него — старая надпись-заглушка.
        Sprite portrait = LoadUiSprite(PortraitSpritePath, ref _portraitSprite);
        if (portrait != null)
        {
            CreateSpriteBlock("Portrait", photo, portrait, Color.white);
        }
        else
        {
            TMP_Text placeholder = CreateText("Placeholder", photo);
            placeholder.text = "ПОРТРЕТ";
            placeholder.fontSize = 14f;
            placeholder.characterSpacing = 6f;
            placeholder.color = new Color(1f, 1f, 1f, 0.12f);
            placeholder.alignment = TextAlignmentOptions.Center;
            Stretch(placeholder.rectTransform, 0f);
        }

        // Наклон листа уже нарисован в текстуре, поэтому поворот в коде не нужен.
        // Тинт приглушает бумагу до тона кадра — на референсе она не самый яркий объект.
        if (frame != null)
        {
            // Тень строится внутри записки, чтобы маска бумаги срезала её по контуру.
            BuildPolaroidShadow(ticket);
            CreateSpriteBlock("Frame", rect, frame, PolaroidTint);
        }
        else
        {
            // Фолбэк без текстуры: плоская бумага вместо рамки, панель не разваливается.
            CreateBlock("FrameFallback", rect, new Color32(0xD2, 0xCE, 0xC6, 0xFF));
        }

        // Записка уже создана в начале BuildPortrait — здесь только рамка ложится поверх неё.
    }

    // Тень от поляроида на записку. Полоса ставится шире и длиннее бумаги, а всё, что вышло
    // за непрозрачную часть растра записки, срезает её Mask — поэтому на глаз ничего не подгоняем.
    private void BuildPolaroidShadow(RectTransform ticket)
    {
        float width = ticket.rect.width;
        float height = ticket.rect.height;
        float band = Mathf.Max(0f, height - ShadowTopInset) + ShadowBottomOverhang;

        RectTransform shadow = CreateSpriteBlock("Shadow", ticket, GetPolaroidShadowSprite(), Color.black);
        // Anchor и pivot сверху по центру: поворот идёт от кромки рамки, полоса растёт вниз.
        shadow.anchorMin = new Vector2(0.5f, 1f);
        shadow.anchorMax = new Vector2(0.5f, 1f);
        shadow.pivot = new Vector2(0.5f, 1f);
        shadow.sizeDelta = new Vector2(width + ShadowSideOverhang * 2f, band);
        shadow.anchoredPosition = new Vector2(0f, -ShadowTopInset);
        shadow.localRotation = Quaternion.Euler(0f, 0f, ShadowAngle);

        Image image = shadow.GetComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = false;
    }

    // Вертикальный градиент для тени (2×64): альфа падает от верхнего края к нижнему.
    private static Sprite GetPolaroidShadowSprite()
    {
        if (_polaroidShadowSprite != null) return _polaroidShadowSprite;

        const int height = 64;
        var texture = new Texture2D(2, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UI_PolaroidShadow"
        };

        var pixels = new Color32[2 * height];
        for (int y = 0; y < height; y++)
        {
            // y = height - 1 — верх тени, там альфа максимальная. У кромки держим плотное ядро
            // (первая треть длины), дальше плавный спад — так тень читается длинной, но мягкой.
            float t = (float)y / (height - 1);
            float fall = Mathf.Clamp01((t - ShadowCoreLength) / (1f - ShadowCoreLength));
            byte alpha = (byte)Mathf.RoundToInt(255f * ShadowStrength * Mathf.Pow(fall, 1.25f));
            pixels[y * 2] = new Color32(0, 0, 0, alpha);
            pixels[y * 2 + 1] = new Color32(0, 0, 0, alpha);
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        _polaroidShadowSprite = Sprite.Create(texture, new Rect(0f, 0f, 2f, height), new Vector2(0.5f, 0.5f), 100f);
        _polaroidShadowSprite.name = "UI_PolaroidShadow";
        return _polaroidShadowSprite;
    }

    // Записка здоровья: растровая бумага из листа пользователя, надпись уже вшита в текстуру.
    // Возвращает rect записки: тень от поляроида добавляется её дочерним объектом.
    private RectTransform BuildHealthTicket(RectTransform parent)
    {
        Sprite note = LoadHealthSprite(HealthTicketKind.Red);
        // Пропорции картинки не искажаем: высоту считаем от ширины записки.
        float aspect = note != null ? note.rect.height / note.rect.width : HealthAspectFallback;
        Vector2 size = new Vector2(HealthWidth, HealthWidth * aspect);

        // Своя тень по контуру уже нарисована в растре — вторая копия давала двойной контур.
        RectTransform ticket = CreateSpriteBlock("HealthTicket", parent, note, HealthTint);
        // Пропорции держит сам Image: если size где-то разойдётся, растр не сплющится.
        _healthTicketImage = ticket.GetComponent<Image>();
        _healthTicketImage.preserveAspect = true;
        PlaceTopLeft(ticket, HealthX, HealthY, size);

        // Маска по альфе растра: дочерняя тень обрезается точно по контуру бумаги.
        Mask mask = ticket.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;
        return ticket;
    }

    // Подписка на события игрока: бумажка меняет цвет при уроне, лечении и смерти.
    private void BindPlayerHealth()
    {
        if (_playerHealth != null) return;

        _playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (_playerHealth == null) return;

        _playerHealth.OnPlayerDamaged += HandlePlayerHealthChanged;
        _playerHealth.OnPlayerHealed += HandlePlayerHealthChanged;
        _playerHealth.OnPlayerDied += HandlePlayerDied;
        RefreshHealthTicket();
    }

    private void UnbindPlayerHealth()
    {
        if (_playerHealth == null) return;

        _playerHealth.OnPlayerDamaged -= HandlePlayerHealthChanged;
        _playerHealth.OnPlayerHealed -= HandlePlayerHealthChanged;
        _playerHealth.OnPlayerDied -= HandlePlayerDied;
        _playerHealth = null;
    }

    // Сцена перезагрузилась после смерти — ищем нового игрока и обновляем бумажку.
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnbindPlayerHealth();
        BindPlayerHealth();
        RefreshHealthTicket();
    }

    private void HandlePlayerHealthChanged(float amount)
    {
        RefreshHealthTicket();
    }

    private void HandlePlayerDied()
    {
        ApplyHealthTicket(HealthTicketKind.Red);
    }

    // Пересчитывает цвет бумажки по текущему HP; без игрока держим красную.
    private void RefreshHealthTicket()
    {
        if (_playerHealth == null)
        {
            ApplyHealthTicket(HealthTicketKind.Red);
            return;
        }

        ApplyHealthTicket(HealthTicketState.Evaluate(_playerHealth.CurrentHealth, _playerHealth.MaxHealth));
    }

    private void ApplyHealthTicket(HealthTicketKind kind)
    {
        if (_healthTicketImage == null) return;

        Sprite sprite = LoadHealthSprite(kind);
        if (sprite != null) _healthTicketImage.sprite = sprite;
    }

    // Кэширует три спрайта бумажек: зелёную, жёлтую и красную (общий холст 1185×234).
    private static Sprite LoadHealthSprite(HealthTicketKind kind)
    {
        switch (kind)
        {
            case HealthTicketKind.Green:
                return LoadUiSprite(HealthSpritePrefix + "green", ref _healthGreenSprite);
            case HealthTicketKind.Yellow:
                return LoadUiSprite(HealthSpritePrefix + "yellow", ref _healthYellowSprite);
            default:
                return LoadUiSprite(HealthSpritePrefix + "red", ref _healthRedSprite);
        }
    }

    // «ЭКИПИРОВАНО»: подпись и три компактные строки (номер, иконка, имя, счётчик).
    private void BuildQuickSlots(RectTransform parent)
    {
        const int count = Inventory.QuickSlotsCount;
        float height = QuickLabelHeight + count * QuickRowStep;

        var rootObject = new GameObject("QuickSlots", typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);
        _quickRoot = rootObject;

        RectTransform root = rootObject.GetComponent<RectTransform>();
        PlaceTopLeft(root, QuickColumnX, QuickColumnY, new Vector2(QuickSlotWidth, height));

        TMP_Text caption = CreateText("Caption", root);
        caption.text = "ЭКИПИРОВАНО";
        caption.fontSize = 22f;
        caption.characterSpacing = 3f;
        caption.color = UiTheme.TextDim;
        caption.alignment = TextAlignmentOptions.TopLeft;
        RectTransform captionRect = caption.rectTransform;
        captionRect.anchorMin = new Vector2(0f, 1f);
        captionRect.anchorMax = new Vector2(0f, 1f);
        captionRect.pivot = new Vector2(0f, 1f);
        captionRect.sizeDelta = new Vector2(QuickSlotWidth, 26f);
        captionRect.anchoredPosition = Vector2.zero;

        _quickCellImages = new Image[count];
        _quickIcons = new Image[count];
        _quickPreviews = new RawImage[count];
        _quickCounts = new TMP_Text[count];
        _quickNames = new TMP_Text[count];
        _quickRects = new RectTransform[count];

        for (int i = 0; i < count; i++)
        {
            // Подпись над рамкой: мелкий номер слота + название капсом.
            float rowTop = QuickLabelHeight + i * QuickRowStep;

            TMP_Text number = CreateText("Number", root);
            number.text = (i + 1).ToString();
            number.fontSize = 15f;
            number.color = new Color(0.541f, 0.541f, 0.541f, 1f);
            number.alignment = TextAlignmentOptions.Left;
            RectTransform numberRect = number.rectTransform;
            numberRect.anchorMin = new Vector2(0f, 1f);
            numberRect.anchorMax = new Vector2(0f, 1f);
            numberRect.pivot = new Vector2(0f, 1f);
            numberRect.sizeDelta = new Vector2(20f, QuickCaptionHeight);
            numberRect.anchoredPosition = new Vector2(0f, -rowTop);

            TMP_Text nameText = CreateText("Name", root);
            nameText.fontSize = 18f;
            nameText.fontStyle = FontStyles.Bold;
            nameText.alignment = TextAlignmentOptions.Left;
            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(0f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.sizeDelta = new Vector2(QuickSlotWidth - 20f, QuickCaptionHeight);
            nameRect.anchoredPosition = new Vector2(20f, -rowTop);
            _quickNames[i] = nameText;

            var cellObject = new GameObject("Quick" + i, typeof(RectTransform), typeof(Image));
            cellObject.transform.SetParent(root, false);

            RectTransform cellRect = cellObject.GetComponent<RectTransform>();
            cellRect.anchorMin = new Vector2(0f, 1f);
            cellRect.anchorMax = new Vector2(0f, 1f);
            cellRect.pivot = new Vector2(0f, 1f);
            cellRect.sizeDelta = new Vector2(QuickSlotWidth, QuickFrameHeight);
            cellRect.anchoredPosition = new Vector2(0f, -(rowTop + QuickCaptionHeight + QuickCaptionGap));
            _quickRects[i] = cellRect;

            // Внешний слой — рамка 1 px; при взятии предмета в руки она светлеет.
            Image cellImage = cellObject.GetComponent<Image>();
            cellImage.sprite = GetSolidSprite();
            cellImage.color = UiTheme.Line;
            cellImage.raycastTarget = false;

            RectTransform inner = CreateBlock("Fill", cellRect, _slotColor);
            Stretch(inner, 1f);
            _quickCellImages[i] = inner.GetComponent<Image>();

            // Крупный предмет по центру рамки, пропорции сохраняются.
            // Отступ 4 px — как у иконки в ячейке сетки: предметы совпадают по размеру.
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(inner, false);
            RectTransform iconRect = icon.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(4f, 4f);
            iconRect.offsetMax = new Vector2(-4f, -4f);
            Image iconImage = icon.GetComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            _quickIcons[i] = iconImage;

            var preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            preview.transform.SetParent(icon.transform, false);
            Stretch(preview.GetComponent<RectTransform>(), 2f);
            preview.GetComponent<RawImage>().raycastTarget = false;
            _quickPreviews[i] = preview.GetComponent<RawImage>();

            // Счётчик количества — в правом нижнем углу рамки, кегль как у названия.
            TMP_Text countText = CreateText("Count", inner);
            countText.fontSize = 18f;
            countText.fontStyle = FontStyles.Bold;
            countText.color = new Color(0.816f, 0.816f, 0.816f, 1f);
            countText.alignment = TextAlignmentOptions.Right;
            RectTransform countRect = countText.rectTransform;
            countRect.anchorMin = new Vector2(1f, 0f);
            countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(1f, 0f);
            countRect.sizeDelta = new Vector2(44f, 26f);
            countRect.anchoredPosition = new Vector2(-6f, 2f);
            _quickCounts[i] = countText;
        }
    }

    // Обновляет длинные слоты «Экипировано»: иконка, имя и количество из быстрых слотов.
    // Оружие, взятое в руки, подсвечивается цветом выделения.
    private void RefreshQuickSlots()
    {
        if (_quickRects == null || _quickNames == null || _inventory == null) return;

        ItemData hand = InventoryService.Instance != null ? InventoryService.Instance.HandItem : null;

        for (int i = 0; i < _quickRects.Length; i++)
        {
            InventorySlot slot = _inventory.GetQuickSlot(i);
            ItemData item = slot != null && !slot.IsEmpty ? slot.Item : null;

            Image cell = _quickCellImages[i];
            Image icon = _quickIcons[i];
            RawImage preview = _quickPreviews[i];

            // Повёрнутый в сетке предмет остаётся повёрнутым и в быстром слоте.
            // Превью — дочерний объект иконки, поэтому поворот её RectTransform крутит и его.
            bool rotated = slot != null && !slot.IsEmpty && slot.Rotated;
            ApplyOrientation(icon.rectTransform, rotated, QuickSlotWidth - 2f, QuickFrameHeight - 2f, 4f);

            // Предмет в руках подсвечивается белой рамкой, заливка при этом не меняется.
            Image frameImage = cell.transform.parent.GetComponent<Image>();
            if (frameImage != null) frameImage.color = item == hand && item != null ? UiTheme.Text : UiTheme.Line;

            icon.enabled = false;
            icon.sprite = null;
            preview.enabled = false;

            if (item == null)
            {
                cell.color = _slotColor;
                _quickNames[i].text = "ПУСТО";
                _quickNames[i].color = UiTheme.TextDim;
                _quickCounts[i].text = string.Empty;
                continue;
            }

            cell.color = _slotColorUsed;
            ApplyContent(cell, icon, preview, item);
            _quickNames[i].text = item.DisplayName.ToUpperInvariant();
            _quickNames[i].color = UiTheme.Text;
            _quickCounts[i].text = slot.Count > 1 ? slot.Count.ToString() : string.Empty;
        }
    }

    // Сетка 6x5 справа: панель 416x347 с обводкой 1 px, внутри 30 ячеек по 69 px.
    private void BuildGrid(RectTransform parent)
    {
        int capacity = InventoryService.Instance != null ? InventoryService.Instance.Inventory.Capacity : Inventory.DefaultCapacity;

        // Панель-подложка: обводка 1 px, заливка почти как затемнение — без «серого квадрата».
        var panelObject = new GameObject("GridPanel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(parent, false);

        RectTransform panel = panelObject.GetComponent<RectTransform>();
        PlaceTopRight(panel, 1f - GridRight, GridTop, new Vector2(GridPanelWidth, GridPanelHeight));

        Image panelImage = panelObject.GetComponent<Image>();
        panelImage.sprite = GetSolidSprite();
        panelImage.color = new Color32(0x2E, 0x2E, 0x2E, 0xFF);
        panelImage.raycastTarget = false;

        RectTransform panelFill = CreateBlock("Fill", panel, _slotColor);
        Stretch(panelFill, GridInset);

        var gridObject = new GameObject("Grid", typeof(RectTransform));
        gridObject.transform.SetParent(panelFill, false);

        _gridRoot = gridObject.GetComponent<RectTransform>();
        // _gridRoot — только область ячеек: по её rect считаются клик, наведение и перетаскивание.
        Stretch(_gridRoot, 0f);

        // Ячейки вплотную: шаг 69 px, разделители рисуются поверх отдельным слоем.
        _spacing = 0f;
        _cellSize = GridCellSize;
        _gridHeight = DisplayRows * GridCellSize;

        _cellImages = new Image[DisplayColumns * DisplayRows];
        for (int i = 0; i < _cellImages.Length; i++) CreateCell(i);

        BuildGridLines();
    }

    // Ровные разделители 1 px поверх ячеек: отдельные линии дают одинаковую толщину
    // и не «двоятся» на стыках соседних рамок.
    private void BuildGridLines()
    {
        var linesObject = new GameObject("Lines", typeof(RectTransform));
        linesObject.transform.SetParent(_gridRoot, false);
        RectTransform lines = linesObject.GetComponent<RectTransform>();
        Stretch(lines, 0f);

        // Линии чуть светлее заливки: сетка читается, но не спорит с панелью.
        Color lineColor = new Color32(0x3C, 0x3C, 0x3C, 0xFF);

        for (int i = 1; i < DisplayColumns; i++)
        {
            RectTransform line = CreateBlock("V" + i, lines, lineColor);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0f, 1f);
            line.sizeDelta = new Vector2(1f, _gridHeight);
            line.anchoredPosition = new Vector2(i * GridCellSize, 0f);
        }

        for (int i = 1; i < DisplayRows; i++)
        {
            RectTransform line = CreateBlock("H" + i, lines, lineColor);
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0f, 1f);
            line.sizeDelta = new Vector2(DisplayColumns * GridCellSize, 1f);
            line.anchoredPosition = new Vector2(0f, -i * GridCellSize);
        }
    }

    // Ячейка сетки: ровная плашка без собственной рамки, цвет меняется по занятости.
    private void CreateCell(int index)
    {
        int col = index % DisplayColumns;
        int row = index / DisplayColumns;

        var cellObject = new GameObject("Cell" + index, typeof(RectTransform), typeof(Image));
        cellObject.transform.SetParent(_gridRoot, false);

        RectTransform rect = cellObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(_cellSize, _cellSize);
        rect.anchoredPosition = new Vector2(col * (_cellSize + _spacing), -row * (_cellSize + _spacing));

        Image cellImage = cellObject.GetComponent<Image>();
        cellImage.sprite = GetSolidSprite();
        cellImage.color = _slotColor;
        cellImage.raycastTarget = false;
        _cellImages[index] = cellImage;
    }

    // Описание выбранного предмета — под сеткой: линия-разделитель, имя предмета и текст.
    // Пока ничего не выбрано, показывается подсказка.
    private void BuildDescription(RectTransform parent)
    {
        const float width = GridPanelWidth;

        var rootObject = new GameObject("Description", typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);

        RectTransform root = rootObject.GetComponent<RectTransform>();
        PlaceTopLeft(root, GridLeft, 0.6400f, new Vector2(width, 150f));

        // Название предмета: отдельная строка над линией-разделителем.
        _itemNameText = CreateText("Name", root);
        _itemNameText.fontSize = 24f;
        _itemNameText.alignment = TextAlignmentOptions.TopLeft;
        _itemNameText.textWrappingMode = TextWrappingModes.NoWrap;
        _itemNameText.text = string.Empty;
        _itemNameText.color = UiTheme.Text;

        RectTransform nameRect = _itemNameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.pivot = new Vector2(0.5f, 1f);
        nameRect.sizeDelta = new Vector2(0f, 34f);
        nameRect.anchoredPosition = Vector2.zero;

        // Линия разделяет название и описание (не сетку и описание).
        RectTransform divider = CreateBlock("Divider", root, UiTheme.Line);
        divider.anchorMin = new Vector2(0f, 1f);
        divider.anchorMax = new Vector2(1f, 1f);
        divider.pivot = new Vector2(0.5f, 1f);
        divider.offsetMin = new Vector2(0f, -35f);
        divider.offsetMax = new Vector2(0f, -34f);

        _descriptionText = CreateText("Text", root);
        _descriptionText.fontSize = 23f;
        _descriptionText.alignment = TextAlignmentOptions.TopLeft;
        _descriptionText.textWrappingMode = TextWrappingModes.Normal;
        _descriptionText.text = "Выберите предмет, чтобы увидеть описание";
        _descriptionText.color = UiTheme.TextDim;

        RectTransform rect = _descriptionText.rectTransform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.offsetMin = new Vector2(0f, 0f);
        rect.offsetMax = new Vector2(0f, -40f);
    }

    private void BuildUseButton(RectTransform parent)
    {
        var buttonObj = new GameObject("UseButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        PlaceTopLeft(rect, GridLeft, UseButtonY, new Vector2(240f, 56f));

        Image image = buttonObj.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = UiTheme.Line;

        _useButton = buttonObj.GetComponent<Button>();
        _useButton.targetGraphic = image;
        _useButton.onClick.AddListener(UseSelected);

        var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(buttonObj.transform, false);
        _useButtonText = textObj.GetComponent<TextMeshProUGUI>();
        _useButtonText.font = UiTheme.Font;
        _useButtonText.text = "ИСПОЛЬЗОВАТЬ";
        _useButtonText.color = UiTheme.Text;
        _useButtonText.fontSize = 22f;
        _useButtonText.characterSpacing = 6f;
        _useButtonText.alignment = TextAlignmentOptions.Center;
        _useButtonText.raycastTarget = false;

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        buttonObj.SetActive(false);
    }

    // «ESC НАЗАД» в правом нижнем углу: без подложки, текст + иконка клавиши, закрывает инвентарь.
    private void BuildEscButton(RectTransform parent)
    {
        var buttonObj = new GameObject("EscButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObj.transform.SetParent(parent, false);

        RectTransform rect = buttonObj.GetComponent<RectTransform>();
        PlaceTopRight(rect, BackRightX, BackY, new Vector2(300f, 56f));

        Image image = buttonObj.GetComponent<Image>();
        image.sprite = GetSolidSprite();
        image.color = new Color(0f, 0f, 0f, 0f);

        Button button = buttonObj.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => SetOpen(false));

        TMP_Text text = CreateText("Text", buttonObj.transform);
        text.text = "НАЗАД";
        text.fontSize = 24f;
        text.characterSpacing = 8f;
        text.color = UiTheme.TextDim;
        text.alignment = TextAlignmentOptions.Right;

        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = new Vector2(-54f, 0f);

        // Иконка клавиши ESC: круг рисуется кодом (без растягивания растра), буквы — текстом TMP.
        var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(buttonObj.transform, false);

        RectTransform badgeRect = badge.GetComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(1f, 0.5f);
        badgeRect.anchorMax = new Vector2(1f, 0.5f);
        badgeRect.pivot = new Vector2(1f, 0.5f);
        badgeRect.sizeDelta = new Vector2(40f, 40f);
        badgeRect.anchoredPosition = Vector2.zero;

        Image badgeImage = badge.GetComponent<Image>();
        badgeImage.sprite = GetDiscSprite();
        badgeImage.color = UiTheme.TextDim;
        badgeImage.raycastTarget = false;

        TMP_Text keyLabel = CreateText("Key", badge.transform);
        keyLabel.text = "ESC";
        keyLabel.fontSize = 13f;
        keyLabel.fontStyle = FontStyles.Bold;
        keyLabel.characterSpacing = -1f;
        keyLabel.color = new Color(0.06f, 0.06f, 0.06f, 1f);
        keyLabel.alignment = TextAlignmentOptions.Center;
        keyLabel.enableAutoSizing = false;
        keyLabel.raycastTarget = false;

        RectTransform keyRect = keyLabel.rectTransform;
        keyRect.anchorMin = Vector2.zero;
        keyRect.anchorMax = Vector2.one;
        keyRect.offsetMin = Vector2.zero;
        keyRect.offsetMax = Vector2.zero;
    }

    // Круглая подложка под подсказку клавиши: белый диск с антиалиасингом по кромке.
    private static Sprite GetDiscSprite()
    {
        if (_discSprite != null) return _discSprite;

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UI_Disc"
        };

        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f - 1f;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                // Внутри альфа 1, на кромке гаснет за ~1.5 px — при уменьшении нет ступенек.
                float alpha = Mathf.Clamp01((radius - distance) / 1.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        _discSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        _discSprite.name = "UI_Disc";
        return _discSprite;
    }

    // Кружок-обводка (толщина ~3 px) для подсказки геймпада: генерируется один раз.
    private static Sprite GetRingSprite()
    {
        if (_ringSprite != null) return _ringSprite;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "UI_Ring"
        };

        float center = (size - 1) * 0.5f;
        float outer = size * 0.5f - 1f;
        float inner = outer - 4f;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = distance <= outer && distance >= inner ? (byte)255 : (byte)0;
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        _ringSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        _ringSprite.name = "UI_Ring";
        return _ringSprite;
    }

    // Ставит блок левым верхним углом в долю панели (fx — от ширины, fy — от высоты сверху).
    private static void PlaceTopLeft(RectTransform rect, float fx, float fy, Vector2 size)
    {
        rect.anchorMin = new Vector2(fx, 1f - fy);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
    }

    // То же, но блок цепляется правым верхним углом (шестерёнка, сетка справа).
    private static void PlaceTopRight(RectTransform rect, float fx, float fy, Vector2 size)
    {
        rect.anchorMin = new Vector2(fx, 1f - fy);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
    }

    // Прямоугольная заливка без текстуры: рамки, подложки, бирки.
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

    // Блок с растровым спрайтом: размер задаёт раскладка, картинка вписывается в rect.
    // Отдельный помощник, чтобы поляроид и записка строились одинаково.
    private RectTransform CreateSpriteBlock(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rect = CreateBlock(name, parent, color);
        Image image = rect.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = false;
        return rect;
    }

    // Спрайт из Resources с кэшем: панель строится в рантайме, поэтому грузим один раз.
    private static Sprite LoadUiSprite(string path, ref Sprite cache)
    {
        if (cache != null)
            return cache;

        cache = Resources.Load<Sprite>(path);
        if (cache == null)
            Debug.LogWarning("InventoryUI: не найден спрайт Resources/" + path + " — остаётся процедурный фолбэк.");
        return cache;
    }

    private TMP_Text CreateText(string name, Transform parent)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = UiTheme.Font;
        text.color = _textColor;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    // ---- 3D-превью ----

    // Возвращает RenderTexture с моделью предмета. Рендер выполняется один раз на предмет
    // (при первом показе), результат кэшируется — без рендера на каждый кадр.
    // На каждый предмет — своя RenderTexture: один общий буфер показывал бы последний предмет.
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

        // Модель больше не нужна: кадр уже отрендерен.
        Destroy(instance);

        _previewCache[item] = target;
        return target;
    }

    // Студия: камера и корень моделей далеко от сцены, чтобы ничего не задеть.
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

        // Свет, чтобы модели читались, даже если в сцене тёмно.
        var lightObject = new GameObject("PreviewLight", typeof(Light));
        lightObject.transform.SetParent(studuRoot.transform, false);
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightObject.transform.rotation = Quaternion.Euler(35f, 35f, 0f);
    }

    // Ставит камеру так, чтобы модель заняла кадр: считаем общие границы рендереров.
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
