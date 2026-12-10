using UnityEngine;

// Передаёт лампы сцены (лампы навеса, витрины) в NoirToon.
// Шейдер рисует тёплые пятна света сам: список источников URP Forward+ из него
// недоступен, поэтому лампы приходят маленьким глобальным массивом.
// Выключенные лампы и лампы с нулевой интенсивностью в массив не попадают.
// ExecuteAlways — чтобы пятна света были видны и при настройке сцены без Play.
[ExecuteAlways]
public class SceneLampLights : MonoBehaviour
{
    private const int MaxLamps = 8;

    [SerializeField] private Light[] _lamps = new Light[0];

    private static readonly Vector4[] Positions = new Vector4[MaxLamps];
    private static readonly Vector4[] Colors = new Vector4[MaxLamps];

    private void OnEnable()
    {
        Push();
    }

    // Лампы в стилизованной сцене статичны, но пересборка массива — это несколько
    // векторов, зато переключение лампы в рантайме подхватывается без доп. кода.
    private void LateUpdate()
    {
        Push();
    }

    // В edit-mode LateUpdate приходит не каждый кадр, поэтому правку ламп в инспекторе
    // и добавление/удаление дочерних объектов отправляем в шейдер сразу.
    private void OnValidate()
    {
        Push();
    }

    private void OnTransformChildrenChanged()
    {
        Push();
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat("_LampCount", 0f);
    }

    // Сбрасывает кэш и перечитывает детей. Нужен при скриптовой сборке сцены:
    // OnEnable срабатывает до добавления ламп, и кэш остаётся пустым.
    public void RefreshLamps()
    {
        _lamps = null;
        Push();
    }

    private void Push()
    {
        // В редакторе всегда перечитываем детей, иначе кэш, собранный на пустой
        // иерархии в момент OnEnable, навсегда оставляет _LampCount = 0.
        if (!Application.isPlaying || _lamps == null || _lamps.Length == 0)
        {
            _lamps = GetComponentsInChildren<Light>(true);
        }

        int count = 0;
        for (int i = 0; i < _lamps.Length && count < MaxLamps; i++)
        {
            Light lamp = _lamps[i];
            if (lamp == null || !lamp.enabled || lamp.type == LightType.Directional || lamp.intensity <= 0.001f)
            {
                continue;
            }

            Vector3 position = lamp.transform.position;
            float radius = Mathf.Max(lamp.range, 0.01f);
            Positions[count] = new Vector4(position.x, position.y, position.z, radius);

            Color color = lamp.color * lamp.intensity;
            Colors[count] = new Vector4(color.r, color.g, color.b, 1f);
            count++;
        }

        for (int i = count; i < MaxLamps; i++)
        {
            Positions[i] = Vector4.zero;
            Colors[i] = Vector4.zero;
        }

        Shader.SetGlobalVectorArray("_LampPos", Positions);
        Shader.SetGlobalVectorArray("_LampColor", Colors);
        Shader.SetGlobalFloat("_LampCount", count);
    }
}
