using TMPro;
using UnityEngine;

// Единые настройки масштаба, шрифта и палитры для всего UI (нуар-ротоскоп).
// ReferenceResolution задаёт общий размер интерфейса на экране: чем больше число, тем мельче UI.
public static class UiTheme
{
    // 2560x1440 при экране 1920x1080 даёт ~0.75 масштаба — базовый масштаб прочих панелей.
    public static readonly Vector2 ReferenceResolution = new Vector2(2560f, 1440f);

    // Инвентарь и HUD рисуем в 1.33 раза крупнее базового: текст не мельчает до 13 px на 1080p.
    public static readonly Vector2 UiReferenceResolution = new Vector2(1920f, 1080f);

    // Единый приглушённый латунный акцент для HUD-элементов вне инвентаря.
    public static readonly Color Accent = new Color(0.82f, 0.69f, 0.40f, 1f);

    // Палитра по референсу: почти чёрный оверлей, тонкие серые линии, серый текст.
    public static readonly Color Overlay = new Color32(0x08, 0x08, 0x08, 0xFF);
    public static readonly Color Line = new Color32(0x3A, 0x3A, 0x3A, 0xFF);
    // Панель-подложка сетки инвентаря и её обводка — светлее линий, чтобы сетка читалась.
    public static readonly Color PanelFill = new Color32(0x1C, 0x1C, 0x1C, 0xFF);
    public static readonly Color PanelOutline = new Color32(0x4A, 0x4A, 0x4A, 0xFF);
    public static readonly Color Text = new Color32(0xD0, 0xD0, 0xD0, 0xFF);
    public static readonly Color TextDim = new Color32(0x8C, 0x8C, 0x8C, 0xFF);
    public static readonly Color AccentRed = new Color32(0xC0, 0x24, 0x1F, 0xFF);

    private static TMP_FontAsset _font;

    // Узкий гротеск с кириллицей для капс-заголовков. Ассет создаётся один раз
    // в рантайме из TTF в Resources, чтобы не держать сгенерированный SDF в репозитории.
    public static TMP_FontAsset Font
    {
        get
        {
            if (_font != null) return _font;

            Font source = Resources.Load<Font>("Fonts/RobotoCondensed-Bold");
            if (source != null)
            {
                _font = TMP_FontAsset.CreateFontAsset(source);
                if (_font != null) _font.name = "RobotoCondensed-Bold SDF";
            }

            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            return _font;
        }
    }
}
