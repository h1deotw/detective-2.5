using System;
using UnityEngine;

// Пресет стиля "Нуар-ротоскоп".
//
// Хранит снимок стилевых параметров и применяет их одним вызовом:
// - материалы: явные ссылки + какие float/color-пропсы снять и записать;
// - обводка: три стиля OutlineManager (Normal/Blocked/Highlighted) + тумблер
//   экранной обводки композит-пасса.
//
// Никаких Find по сцене: материалы приходят ссылками (захват делает редакторный
// инструмент, применяет StyleSwitcher по своим полям). Снимаются только стилевые
// пропсы - базовый цвет и текстуры остаются за конкретным объектом.
[CreateAssetMenu(fileName = "Preset_New", menuName = "Noir/Style Preset")]
public class StylePreset : ScriptableObject
{
    private const int StateCount = 3;

    // Снимок одного материала: значения float/color параллельны именам пропсов.
    [Serializable]
    public struct MaterialEntry
    {
        public Material Material;
        // Целевой шейдер материала. None живёт на URP/Lit, Noir - на Noir/Core/NoirToon.
        // Пустая строка - шейдер не трогать.
        public string ShaderName;
        public string[] FloatProps;
        public float[] FloatValues;
        public string[] ColorProps;
        public Color[] ColorValues;
    }

    // Снимок одного света сцены (key или fill). Ищем по имени: пресет не хранит
    // ссылку на объект сцены (иначе отвал при пересборке), а восстанавливает
    // настройки на найденном по имени источнике.
    [Serializable]
    public struct LightEntry
    {
        public string ObjectName;
        public Color Color;
        public float Intensity;
        public Vector3 EulerAngles;
        public LightShadows Shadows;
        public float ShadowStrength;
        public float ShadowBias;
        public float ShadowNormalBias;
        public float ShadowNearPlane;
        // false - свет не найден при захвате (пропустить при применении).
        public bool Valid;
    }

    // Снимок окружения: ambient сцены. Volume-профиль хранится ссылкой на ассет
    // (профиль НЕ живёт в сцене, поэтому ссылка переживает пересборку).
    [Serializable]
    public struct EnvironmentEntry
    {
        public bool Valid;
        public UnityEngine.Rendering.AmbientMode AmbientMode;
        public Color AmbientLight;
        public float AmbientIntensity;
        public Color SubtractiveShadowColor;
        public UnityEngine.Rendering.VolumeProfile VolumeProfile;
    }

    // Стилевые пропсы, общие для всех материалов (порядок = порядок в снимке).
    // _BaseColor/_BaseMap/_PaperTex сюда НЕ входят: это идентичность материала.
    private static readonly string[] TrackedFloatProps =
    {
        "_RampMid", "_RampDeep", "_MidLevel",
        "_ScreentoneOn", "_ToneScale", "_ToneCut", "_ToneStrength", "_ToneInkMax",
        "_ToneDepth", "_ToneAngle", "_ToneMode",
        "_PaperOn", "_PaperScale", "_PaperStrength",
        "_OutlineWidth", "_OutlineRefDist", "_OutlineMinWidth", "_OutlineRadius",
        "_OutlineHalfDepth", "_OutlineShrinkCompensation", "_OutlineDepthBias",
        "_OutlineOff", "_InkStrength", "_Jitter", "_CarveOn", "_EdgeNoise",
        "_BreakThreshold", "_BreakFreq", "_StepFps", "_StepHold",
        "_PulseMinWidth", "_PulseMaxWidth", "_PulseAmount", "_PulseSpeed",
        "_PulseSeed", "_FillOpacity", "_OutlineOn",
        "_Cull", "_AlphaClip", "_Cutoff", "_CutoutInk", "_Unlit", "_VertexColor"
    };

    private static readonly string[] TrackedColorProps =
    {
        "_LightColor", "_ShadowColor", "_OutlineColor"
    };

    [SerializeField] private string _displayName = "Preset";
    [SerializeField] private bool _screenOutline = true;
    [SerializeField] private MaterialEntry[] _materials = new MaterialEntry[0];
    [SerializeField] private OutlineManager.OutlineStyle[] _outlineStyles = new OutlineManager.OutlineStyle[StateCount];
    // Свет/окружение: пустой массив / Valid=false у "None", полный у "Noir".
    [SerializeField] private LightEntry[] _lights = new LightEntry[0];
    [SerializeField] private EnvironmentEntry _environment;

    public string DisplayName
    {
        get { return string.IsNullOrEmpty(_displayName) ? name : _displayName; }
    }

    public int MaterialCount
    {
        get { return _materials != null ? _materials.Length : 0; }
    }

    public bool ScreenOutline
    {
        get { return _screenOutline; }
    }

    public void SetDisplayName(string value)
    {
        _displayName = value;
    }

    public void SetScreenOutline(bool value)
    {
        _screenOutline = value;
    }

    // Снимает текущее состояние с набора материалов, стилей обводки и тумблера
    // экранной обводки. null-материалы пропускаются, прежний снимок заменяется.
    public void Capture(Material[] materials, OutlineManager.OutlineStyle[] outlineStyles, bool screenOutline)
    {
        _screenOutline = screenOutline;

        if (outlineStyles != null && outlineStyles.Length >= StateCount)
        {
            _outlineStyles = new OutlineManager.OutlineStyle[StateCount];
            for (int i = 0; i < StateCount; i++)
            {
                _outlineStyles[i] = outlineStyles[i];
            }
        }

        if (materials == null || materials.Length == 0)
        {
            _materials = new MaterialEntry[0];
            return;
        }

        var list = new System.Collections.Generic.List<MaterialEntry>(materials.Length);
        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null)
            {
                list.Add(CaptureMaterial(materials[i]));
            }
        }

        _materials = list.ToArray();
    }

    // Применяет снимок. Стили и тумблер обводки уходят в менеджер, если он передан.
    public void Apply(OutlineManager outlineManager)
    {
        if (_materials != null)
        {
            for (int i = 0; i < _materials.Length; i++)
            {
                ApplyMaterial(_materials[i]);
            }
        }

        if (outlineManager != null)
        {
            if (_outlineStyles != null && _outlineStyles.Length >= StateCount)
            {
                outlineManager.SetStyles(_outlineStyles);
            }

            outlineManager.ScreenOutline = _screenOutline;
        }

        ApplyLighting();
    }

    // Захват света и окружения. Массив lights - источники сцены (key/fill),
    // environment - ambient-настройки. Volume-профиль берётся ссылкой на ассет.
    public void CaptureLighting(Light[] lights, UnityEngine.Rendering.VolumeProfile volumeProfile)
    {
        if (lights != null && lights.Length > 0)
        {
            _lights = new LightEntry[lights.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                _lights[i] = new LightEntry
                {
                    ObjectName = l != null ? l.name : "",
                    Color = l != null ? l.color : Color.white,
                    Intensity = l != null ? l.intensity : 1f,
                    EulerAngles = l != null ? l.transform.rotation.eulerAngles : Vector3.zero,
                    Shadows = l != null ? l.shadows : LightShadows.None,
                    ShadowStrength = l != null ? l.shadowStrength : 0f,
                    ShadowBias = l != null ? l.shadowBias : 0f,
                    ShadowNormalBias = l != null ? l.shadowNormalBias : 0f,
                    ShadowNearPlane = l != null ? l.shadowNearPlane : 0f,
                    Valid = l != null
                };
            }
        }
        else
        {
            _lights = new LightEntry[0];
        }

        _environment = new EnvironmentEntry
        {
            Valid = true,
            AmbientMode = RenderSettings.ambientMode,
            AmbientLight = RenderSettings.ambientLight,
            AmbientIntensity = RenderSettings.ambientIntensity,
            SubtractiveShadowColor = RenderSettings.subtractiveShadowColor,
            VolumeProfile = volumeProfile
        };
    }

    // Прописывает свет/окружение в сцену. Источники ищем по имени: прямых ссылок
    // в пресете нет (иначе они отваливаются при пересборке сцены). Если источника
    // нет - он создаётся на месте, чтобы Noir-пресет работал и на голой сцене.
    public void ApplyLighting()
    {
        if (_lights != null)
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                LightEntry e = _lights[i];
                if (!e.Valid || string.IsNullOrEmpty(e.ObjectName))
                {
                    continue;
                }

                Light l = FindLightByName(e.ObjectName);
                if (l == null)
                {
                    l = new GameObject(e.ObjectName).AddComponent<Light>();
                    l.type = LightType.Directional;
                }

                l.name = e.ObjectName;
                l.color = e.Color;
                l.intensity = e.Intensity;
                l.transform.rotation = Quaternion.Euler(e.EulerAngles);
                l.shadows = e.Shadows;
                l.shadowStrength = e.ShadowStrength;
                l.shadowBias = e.ShadowBias;
                l.shadowNormalBias = e.ShadowNormalBias;
                l.shadowNearPlane = e.ShadowNearPlane;
            }
        }

        if (!_environment.Valid)
        {
            return;
        }

        RenderSettings.ambientMode = _environment.AmbientMode;
        RenderSettings.ambientLight = _environment.AmbientLight;
        RenderSettings.ambientIntensity = _environment.AmbientIntensity;
        RenderSettings.subtractiveShadowColor = _environment.SubtractiveShadowColor;

        // Volume-профиль прокидываем в активный URP-ассет: в сцене нет Volume-
        // объекта, глобальный профиль берётся именно оттуда. Правка ассета -
        // редакторная операция, в билде профиль уже прописан заранее.
#if UNITY_EDITOR
        if (_environment.VolumeProfile != null)
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as
                UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (rp != null)
            {
                var so = new UnityEditor.SerializedObject(rp);
                var prop = so.FindProperty("m_VolumeProfile");
                if (prop != null)
                {
                    prop.objectReferenceValue = _environment.VolumeProfile;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
#endif
    }

    // Поиск источника по имени среди объектов активной сцены. Не кэшируем:
    // свет применяется редко (клик по тумблеру), а ссылка на объект сцены не
    // переживает пересборку.
    private static Light FindLightByName(string name)
    {
        Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].name == name)
            {
                return lights[i];
            }
        }

        return null;
    }

    public int LightCount
    {
        get { return _lights != null ? _lights.Length : 0; }
    }

    public bool HasEnvironment
    {
        get { return _environment.Valid; }
    }

    // Редакторный помощник "стиль выключен": свет и окружение пресет не трогает
    // (None - это RAW-вид, ночная/дневная сцена остаётся как в проекте).
    public void ClearLighting()
    {
        _lights = new LightEntry[0];
        _environment = default(EnvironmentEntry);
    }

    // Редакторный помощник: подписать Volume-профиль в существующем окружении.
    public void SetVolumeProfile(UnityEngine.Rendering.VolumeProfile profile)
    {
        _environment.Valid = true;
        _environment.VolumeProfile = profile;
    }

    // Собирает материалы, на которые ссылается пресет, в переданный список.
    // Нужен StyleSwitcher: один общий набор материалов для снимка и переключения.
    public void CollectMaterials(System.Collections.Generic.List<Material> results)
    {
        if (_materials == null || results == null)
        {
            return;
        }

        for (int i = 0; i < _materials.Length; i++)
        {
            Material m = _materials[i].Material;
            if (m != null && !results.Contains(m))
            {
                results.Add(m);
            }
        }
    }

    // Редакторный помощник: прописать значение float-пропса всем записям.
    // Если пропса в снимке нет - ключ добавляется (строит "стиль выключен").
    public void SetAllFloat(string property, float value)
    {
        if (_materials == null)
        {
            return;
        }

        for (int i = 0; i < _materials.Length; i++)
        {
            MaterialEntry entry = _materials[i];

            int index = IndexOf(entry.FloatProps, property);
            if (index < 0)
            {
                int n = entry.FloatProps != null ? entry.FloatProps.Length : 0;
                var props = new string[n + 1];
                var values = new float[n + 1];
                for (int k = 0; k < n; k++)
                {
                    props[k] = entry.FloatProps[k];
                    values[k] = entry.FloatValues[k];
                }

                props[n] = property;
                values[n] = value;
                entry.FloatProps = props;
                entry.FloatValues = values;
            }
            else
            {
                entry.FloatValues[index] = value;
            }

            _materials[i] = entry;
        }
    }

    // Редакторный помощник: задать ширины всех трёх стилей обводки.
    public void SetOutlineWidths(float min, float max)
    {
        if (_outlineStyles == null)
        {
            _outlineStyles = new OutlineManager.OutlineStyle[StateCount];
        }

        for (int i = 0; i < _outlineStyles.Length; i++)
        {
            _outlineStyles[i].WidthMin = min;
            _outlineStyles[i].WidthMax = max;
        }
    }

    // Редакторный помощник: задать целевой шейдер всем записям снимка
    // (нужен Preset_None: RAW-вид на Universal Render Pipeline/Lit).
    public void SetShaderForAll(string shaderName)
    {
        if (_materials == null)
        {
            return;
        }

        for (int i = 0; i < _materials.Length; i++)
        {
            MaterialEntry entry = _materials[i];
            entry.ShaderName = shaderName;
            _materials[i] = entry;
        }
    }

    private static int IndexOf(string[] array, string value)
    {
        if (array == null)
        {
            return -1;
        }

        for (int i = 0; i < array.Length; i++)
        {
            if (array[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    private static MaterialEntry CaptureMaterial(Material material)
    {
        var floatProps = new System.Collections.Generic.List<string>(TrackedFloatProps.Length);
        var floatValues = new System.Collections.Generic.List<float>(TrackedFloatProps.Length);
        for (int i = 0; i < TrackedFloatProps.Length; i++)
        {
            string p = TrackedFloatProps[i];
            if (material.HasProperty(p))
            {
                floatProps.Add(p);
                floatValues.Add(material.GetFloat(p));
            }
        }

        var colorProps = new System.Collections.Generic.List<string>(TrackedColorProps.Length);
        var colorValues = new System.Collections.Generic.List<Color>(TrackedColorProps.Length);
        for (int i = 0; i < TrackedColorProps.Length; i++)
        {
            string p = TrackedColorProps[i];
            if (material.HasProperty(p))
            {
                colorProps.Add(p);
                colorValues.Add(material.GetColor(p));
            }
        }

        return new MaterialEntry
        {
            Material = material,
            ShaderName = material.shader != null ? material.shader.name : null,
            FloatProps = floatProps.ToArray(),
            FloatValues = floatValues.ToArray(),
            ColorProps = colorProps.ToArray(),
            ColorValues = colorValues.ToArray()
        };
    }

    private static void ApplyMaterial(MaterialEntry entry)
    {
        Material m = entry.Material;
        if (m == null)
        {
            return;
        }

        // Шейдер переключаем ДО записи пропсов: смена шейдера сбрасывает
        // неприменимые пропсы, а нужные (например _BaseColor) совпадают у обоих
        // шейдеров и потому переживают переход.
        if (!string.IsNullOrEmpty(entry.ShaderName) &&
            (m.shader == null || m.shader.name != entry.ShaderName))
        {
            Shader target = Shader.Find(entry.ShaderName);
            if (target != null)
            {
                m.shader = target;
            }
            else
            {
                Debug.LogWarning("[StylePreset] шейдер не найден: " + entry.ShaderName + " (" + m.name + ")");
            }
        }

        if (entry.FloatProps != null && entry.FloatValues != null)
        {
            int n = Mathf.Min(entry.FloatProps.Length, entry.FloatValues.Length);
            for (int i = 0; i < n; i++)
            {
                if (m.HasProperty(entry.FloatProps[i]))
                {
                    m.SetFloat(entry.FloatProps[i], entry.FloatValues[i]);
                }
            }
        }

        if (entry.ColorProps != null && entry.ColorValues != null)
        {
            int n = Mathf.Min(entry.ColorProps.Length, entry.ColorValues.Length);
            for (int i = 0; i < n; i++)
            {
                if (m.HasProperty(entry.ColorProps[i]))
                {
                    m.SetColor(entry.ColorProps[i], entry.ColorValues[i]);
                }
            }
        }
    }
}
