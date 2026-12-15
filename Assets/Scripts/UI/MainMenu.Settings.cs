using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Блок настроек главного меню: три ползунка громкости — общая, музыка, SFX.
// Своё хранилище не заводим: значения читаются и пишутся через AudioManager (PlayerPrefs-ключи у него).
public partial class MainMenu
{
    private const float FirstSliderTop = 150f;
    private const float SliderStep = 74f;

    private Slider _masterSlider;
    private Slider _musicSlider;
    private Slider _sfxSlider;

    private TMP_Text _masterValue;
    private TMP_Text _musicValue;
    private TMP_Text _sfxValue;

    private void BuildSettingsGroup(RectTransform panel)
    {
        _settingsGroup = CreateGroup("Settings", panel);

        TMP_Text title = CreateText("Title", _settingsGroup.transform);
        title.text = "НАСТРОЙКИ";
        title.fontSize = 42f;
        title.fontStyle = FontStyles.Bold;
        title.color = UiTheme.Accent;
        title.alignment = TextAlignmentOptions.Center;
        title.characterSpacing = 14f;
        PlaceFromTop(title.rectTransform, 34f, new Vector2(PanelWidth - 48f, 52f));

        float top = FirstSliderTop;
        _masterSlider = CreateVolumeRow("Общая громкость", top, HandleMasterVolume, out _masterValue);
        top += SliderStep;
        _musicSlider = CreateVolumeRow("Музыка", top, HandleMusicVolume, out _musicValue);
        top += SliderStep;
        _sfxSlider = CreateVolumeRow("Звуки", top, HandleSfxVolume, out _sfxValue);

        TMP_Text hint = CreateText("Hint", _settingsGroup.transform);
        hint.text = "Esc — назад";
        hint.fontSize = 18f;
        hint.color = UiTheme.TextDim;
        hint.alignment = TextAlignmentOptions.Center;
        PlaceFromTop(hint.rectTransform, 366f, new Vector2(PanelWidth - 48f, 26f));

        CreateButton(_settingsGroup.transform, "Назад", FirstSliderTop + SliderStep * 3f + 24f, ShowMainGroup);
    }

    // Подпись слева, ползунок в середине, процент справа — одна строка настроек.
    private Slider CreateVolumeRow(string label, float topOffset, UnityEngine.Events.UnityAction<float> onChange,
        out TMP_Text valueText)
    {
        TMP_Text caption = CreateText("Label " + label, _settingsGroup.transform);
        caption.text = label;
        caption.fontSize = 22f;
        caption.color = UiTheme.Text;
        caption.alignment = TextAlignmentOptions.Left;
        PlaceRow(caption.rectTransform, topOffset, 56f, 200f, 30f);

        valueText = CreateText("Value " + label, _settingsGroup.transform);
        valueText.text = "0%";
        valueText.fontSize = 22f;
        valueText.color = UiTheme.TextDim;
        valueText.alignment = TextAlignmentOptions.Right;
        PlaceRow(valueText.rectTransform, topOffset, 500f, 84f, 30f);

        return CreateSlider(_settingsGroup.transform, topOffset, 0f, onChange);
    }

    // Ползунок собирается вручную (зона клика, дорожка, заливка, ручка): префабов в проекте не держим.
    private Slider CreateSlider(Transform parent, float topOffset, float value,
        UnityEngine.Events.UnityAction<float> onChange)
    {
        var sliderObject = new GameObject("VolumeSlider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(parent, false);
        PlaceRow(sliderObject.GetComponent<RectTransform>(), topOffset, 268f, 220f, 26f);

        // Прозрачная зона клика на весь прямоугольник ползунка: иначе попасть можно
        // только в тонкую дорожку или в маленькую ручку, и ползунок кажется нерабочим.
        RectTransform hitArea = CreateBlock("Click Area", sliderObject.transform, new Color(0f, 0f, 0f, 0f));
        hitArea.GetComponent<Image>().raycastTarget = true;

        RectTransform track = CreateBlock("Track", sliderObject.transform, UiTheme.Line);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(0f, -3f);
        track.offsetMax = new Vector2(0f, 3f);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
        fillAreaRect.offsetMin = new Vector2(0f, -3f);
        fillAreaRect.offsetMax = new Vector2(0f, 3f);

        RectTransform fill = CreateBlock("Fill", fillArea.transform, UiTheme.Accent);

        var handleArea = new GameObject("Handle Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObject.transform, false);
        Stretch(handleArea.GetComponent<RectTransform>());

        var handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObject.transform.SetParent(handleArea.transform, false);

        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0f, 0f);
        handleRect.anchorMax = new Vector2(0f, 1f);
        handleRect.pivot = new Vector2(0.5f, 0.5f);
        handleRect.sizeDelta = new Vector2(14f, 0f);
        handleRect.anchoredPosition = Vector2.zero;

        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.sprite = GetSolidSprite();
        handleImage.color = UiTheme.Text;
        handleImage.raycastTarget = true;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = Mathf.Clamp01(value);
        slider.onValueChanged.AddListener(onChange);

        // Отпустили ползунок — короткий клик, чтобы изменение громкости было слышно сразу.
        AddReleasePreview(sliderObject);
        return slider;
    }

    // Клик на отпускании: подтверждает, что громкость применилась (музыка меню как раз играет).
    private static void AddReleasePreview(GameObject sliderObject)
    {
        var trigger = sliderObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var entry = new UnityEngine.EventSystems.EventTrigger.Entry
        {
            eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp
        };
        entry.callback.AddListener(_ => PlayVolumePreview());
        trigger.triggers.Add(entry);
    }

    private static void PlayVolumePreview()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.Play(SoundId.UiClick, 0.8f);
    }

    // Подтягиваем текущие значения из AudioManager при каждом открытии настроек.
    private void RefreshVolumes()
    {
        AudioManager audio = AudioManager.Instance;
        if (audio == null) return;

        _masterSlider.SetValueWithoutNotify(audio.MasterVolume);
        _musicSlider.SetValueWithoutNotify(audio.MusicVolume);
        _sfxSlider.SetValueWithoutNotify(audio.SfxVolume);

        _masterValue.text = Percent(audio.MasterVolume);
        _musicValue.text = Percent(audio.MusicVolume);
        _sfxValue.text = Percent(audio.SfxVolume);
    }

    private void HandleMasterVolume(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetMasterVolume(value);
        _masterValue.text = Percent(value);
    }

    private void HandleMusicVolume(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(value);
        _musicValue.text = Percent(value);
    }

    private void HandleSfxVolume(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetSfxVolume(value);
        _sfxValue.text = Percent(value);
    }

    private static string Percent(float value)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
    }
}
