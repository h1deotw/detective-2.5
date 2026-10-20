using System.Collections.Generic;
using UnityEngine;

// Тумблер стиля "Нуар-ротоскоп".
//
// Переключает пресеты в один клик (None <-> Noir) из инспектора или кода,
// работает и в Play Mode. Revert возвращает состояние, зафиксированное при
// первой инициализации - до любых переключений.
//
// Кнопки Apply/Revert рисует StyleSwitcherEditor; из кода доступны Apply(),
// Revert(), Noir и Rain.
[DisallowMultipleComponent]
public class StyleSwitcher : MonoBehaviour
{
    // Три готовых вида в один клик. None - RAW, Noir - базовый нуар,
    // SilverPines - более холодная/контрастная ночная версия нуара.
    public enum StyleMode
    {
        None = 0,
        Noir = 1,
        SilverPines = 2
    }

    [SerializeField] private StylePreset _noirPreset;
    [SerializeField] private StylePreset _nonePreset;
    [SerializeField] private StylePreset _silverPinesPreset;

    [Tooltip("Текущий выбор стиля. Переключение применяет пресет сразу.")]
    [SerializeField] private StyleMode _mode = StyleMode.Noir;

    [Tooltip("Пустышка под модуль 11 (дождь/погода). Пока не используется.")]
    [SerializeField] private bool _rain;

    // Ссылка задаётся билдером сцены. Никаких Find по сцене.
    [SerializeField] private OutlineManager _outlineManager;

    private StylePreset _baseline;
    private readonly List<Material> _materials = new List<Material>(64);
    private bool _initialized;

    public StyleMode Mode
    {
        get { return _mode; }
        set
        {
            if (_mode == value)
            {
                return;
            }

            _mode = value;
            Apply();
        }
    }

    // Совместимость со старым API (был булев тумблер Noir).
    public bool Noir
    {
        get { return _mode != StyleMode.None; }
        set { Mode = value ? StyleMode.Noir : StyleMode.None; }
    }

    public bool Rain
    {
        get { return _rain; }
        set { _rain = value; }
    }

    private void Awake()
    {
        Init();
    }

    // Применить текущий выбор (_mode).
    public void Apply()
    {
        Init();

        StylePreset preset = PresetFor(_mode);
        if (preset == null)
        {
            Debug.LogWarning("[StyleSwitcher] не задан пресет для режима " + _mode, this);
            return;
        }

        preset.Apply(_outlineManager);
    }

    public StylePreset PresetFor(StyleMode mode)
    {
        switch (mode)
        {
            case StyleMode.None:
                return _nonePreset;
            case StyleMode.SilverPines:
                return _silverPinesPreset != null ? _silverPinesPreset : _noirPreset;
            case StyleMode.Noir:
            default:
                return _noirPreset;
        }
    }

    // Вернуть состояние, зафиксированное до переключений.
    public void Revert()
    {
        Init();

        if (_baseline != null)
        {
            _baseline.Apply(_outlineManager);
        }
    }

    public void SetMode(StyleMode mode)
    {
        Mode = mode;
    }

    public void SetNoir(bool value)
    {
        Noir = value;
    }

    private void Init()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        if (_outlineManager == null)
        {
            _outlineManager = GetComponent<OutlineManager>();
        }

        if (_outlineManager == null)
        {
            Debug.LogWarning("[StyleSwitcher] OutlineManager не задан - обводка переключаться не будет.", this);
        }

        BuildBaseline();
    }

    // Базовый снимок материалов и обводки на момент первого включения.
    private void BuildBaseline()
    {
        _materials.Clear();
        if (_nonePreset != null)
        {
            _nonePreset.CollectMaterials(_materials);
        }

        if (_noirPreset != null)
        {
            _noirPreset.CollectMaterials(_materials);
        }

        if (_materials.Count == 0)
        {
            return;
        }

        OutlineManager.OutlineStyle[] styles = _outlineManager != null ? _outlineManager.GetStyles() : null;
        bool screenOutline = _outlineManager == null || _outlineManager.ScreenOutline;

        _baseline = ScriptableObject.CreateInstance<StylePreset>();
        _baseline.Capture(_materials.ToArray(), styles, screenOutline);
    }

    [ContextMenu("Apply")]
    private void ContextApply()
    {
        Apply();
    }

    [ContextMenu("Revert")]
    private void ContextRevert()
    {
        Revert();
    }

    private void OnDestroy()
    {
        if (_baseline != null)
        {
            Destroy(_baseline);
        }
    }
}
