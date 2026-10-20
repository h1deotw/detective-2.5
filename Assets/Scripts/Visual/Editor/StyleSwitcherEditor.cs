using UnityEditor;
using UnityEngine;

// Инспектор StyleSwitcher: тумблер стиля + кнопки Apply / Revert.
// Тумблер применяет пресет сразу (работает и в Play Mode).
[CustomEditor(typeof(StyleSwitcher))]
public class StyleSwitcherEditor : Editor
{
    private StyleSwitcher.StyleMode _lastMode;

    private void OnEnable()
    {
        _lastMode = ((StyleSwitcher)target).Mode;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var switcher = (StyleSwitcher)target;

        if (switcher.Mode != _lastMode)
        {
            _lastMode = switcher.Mode;
            switcher.Apply();
        }

        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Apply", GUILayout.Height(24f)))
            {
                switcher.Apply();
            }

            if (GUILayout.Button("Revert", GUILayout.Height(24f)))
            {
                switcher.Revert();
            }
        }

        EditorGUILayout.HelpBox(
            "Стиль в один клик: None (RAW) / Noir / SilverPines. Смена режима применяет пресет сразу. Revert возвращает состояние до переключений. Работает в Play Mode.",
            MessageType.None);
    }
}
